"""One offline Mandarin turn per GO. The game owns the mic lease via stdin."""
import base64
import ctypes
from collections import deque
import os
from pathlib import Path
import queue
import re
import sys
import threading
import time

os.environ["HF_HUB_OFFLINE"] = "1"
os.environ["HF_HUB_DISABLE_TELEMETRY"] = "1"
os.environ["OMP_NUM_THREADS"] = "3"
import numpy as np
from faster_whisper import WhisperModel
from faster_whisper.vad import get_vad_model

RATE = 16000
BLOCK = 512
commands = queue.Queue()


def control():
    try:
        for line in sys.stdin:
            commands.put(line.strip())
    finally:
        commands.put("QUIT")


def emit(event, turn, extra=""):
    print(event, turn, extra, flush=True)


def capture(stop, test_file):
    """Yield 32 ms mono chunks. The fixture path never imports PortAudio."""
    if test_file:
        import wave
        with wave.open(str(test_file), "rb") as f:
            assert (f.getframerate(), f.getnchannels(), f.getsampwidth()) == (RATE, 1, 2)
            data = np.frombuffer(f.readframes(f.getnframes()), "<i2").astype("float32") / 32768
        data = np.pad(data, (8192, 20000))
        for start in range(0, len(data) - BLOCK, BLOCK):
            if stop.is_set():
                return
            time.sleep(BLOCK / RATE)
            yield data[start:start + BLOCK]
        return

    import sounddevice as sd
    device = sd.query_devices(kind="input")
    rate = RATE
    try:
        sd.check_input_settings(channels=1, dtype="float32", samplerate=RATE)
    except sd.PortAudioError:
        rate = int(device["default_samplerate"])
    size = round(rate * BLOCK / RATE)
    target = np.arange(BLOCK) * size / BLOCK
    source = np.arange(size)
    frames = queue.Queue(maxsize=24)
    failed = threading.Event()

    def callback(data, count, timing, status):
        try:
            frames.put_nowait(data[:, 0].copy())
        except queue.Full:
            failed.set()

    with sd.InputStream(samplerate=rate, channels=1, blocksize=size, dtype="float32",
                        callback=callback) as stream:
        last = time.monotonic()
        while not stop.is_set():
            try:
                frame = frames.get(timeout=.08)
            except queue.Empty:
                if not stream.active or time.monotonic() - last > 2:
                    raise OSError("input stalled")
                continue
            if failed.is_set():
                raise OSError("input overflow")
            last = time.monotonic()
            if size != BLOCK:
                frame = np.interp(target, source, frame).astype("float32")
            yield frame


def endpoint(vad, chunks, turn):
    # Silero v6 (faster-whisper 1.2.1). Keep context only for this turn.
    h = np.zeros((1, 1, 128), np.float32)
    c = np.zeros_like(h)
    prev = np.zeros(64, np.float32)
    recent = deque(maxlen=15)
    voice = deque(maxlen=9)
    speech = []
    quiet = voiced = 0
    for index, frame in enumerate(chunks):
        if index == 0:
            emit("LIVE", turn)
        window = np.concatenate((prev, frame)).reshape(1, -1)
        prob, h, c = vad.run(None, {"input": window, "h": h, "c": c})
        prev = frame[-64:]
        p = prob.item()
        if not speech:
            recent.append(frame)
            voice.append(p > .65)
            if sum(voice) < 6:
                continue
            speech.extend(recent)
            voiced = sum(voice)
            emit("SPEECH", turn)
        else:
            speech.append(frame)
            voiced += int(p > .55)
            quiet = quiet + 1 if p < .36 else 0
            if quiet >= 24:
                if voiced < 9:
                    return None
                return np.concatenate(speech[:-17])
            if len(speech) >= 750:
                raise OverflowError()
    return None


def simplify(text):
    # Windows natively maps traditional Whisper output to simplified Chinese.
    if not text:
        return ""
    dest = ctypes.create_unicode_buffer(2 * len(text) + 2)
    if ctypes.windll.kernel32.LCMapStringW(0x0804, 0x02000000, text, -1, dest, len(dest)):
        text = dest.value
    return re.sub(r"(?<=[\u3400-\u9fff]) +(?=[\u3400-\u9fff])", "", text.strip())


def decode(model, audio):
    if audio is None or np.max(np.abs(audio)) < .003:
        return ""
    segments, _ = model.transcribe(audio, language="zh", beam_size=2, temperature=0,
        condition_on_previous_text=False, without_timestamps=True, max_new_tokens=180,
        vad_filter=False, initial_prompt="聪音，写作，番茄钟，雨声，音乐。")
    text = simplify("".join(s.text for s in segments if s.no_speech_prob < .65
                            and s.avg_logprob > -1.05 and s.compression_ratio < 2.35))
    plain = re.sub(r"\W", "", text)
    if (not plain or re.search(r"(.)\1{6}|(.{2,10})\2{4}", plain)
            or re.search("字幕组|字幕由|请不吝点赞|欢迎订阅|感谢观看|谢谢观看|写作番茄钟雨声", plain)):
        return ""
    return text


def run_turn(turn, stop, model, vad, fixture):
    try:
        chunks = capture(stop, fixture)
        try:
            audio = endpoint(vad, chunks, turn)
        finally:
            chunks.close()  # release the physical device before inference or playback
    except OverflowError:
        emit("LONG", turn)
        return
    except Exception:
        emit("DEVICE", turn)
        return
    if stop.is_set():
        return
    try:
        emit("DECODE", turn)
        text = decode(model, audio)
        if not stop.is_set():
            emit("TEXT" if text else "EMPTY", turn, base64.b64encode(text.encode()).decode())
    except Exception:
        emit("FAILED", turn)


def main():
    fixture = None
    if len(sys.argv) != 1:
        assert len(sys.argv) == 3 and sys.argv[1] == "--fixture"
        fixture = Path(sys.argv[2])
    threading.Thread(target=control, daemon=True).start()
    model = WhisperModel(str(Path(__file__).with_name("model")), device="cpu", compute_type="int8",
                         cpu_threads=3, local_files_only=True)
    vad = get_vad_model().session
    print("READY", flush=True)
    worker = None
    turn = None
    while True:
        try:
            command = commands.get(timeout=.15)
        except queue.Empty:
            if worker and worker.is_alive() and time.monotonic() > lease:
                stop.set()
                emit("EXPIRED", turn)
                break
            continue
        if command == "PING":
            lease = time.monotonic() + 3
            continue
        if worker:
            stop.set()
            worker.join(timeout=3)
            if worker.is_alive():
                os._exit(1)
            worker = None
        if command == "QUIT":
            return
        if command.startswith("GO "):
            turn = int(command.split()[1])
            stop = threading.Event()
            lease = time.monotonic() + 3
            worker = threading.Thread(target=run_turn, args=(turn, stop, model, vad, fixture))
            worker.start()


if __name__ == "__main__":
    main()
