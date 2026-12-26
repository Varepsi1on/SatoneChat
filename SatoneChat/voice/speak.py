"""Private pipe between Unity and the local Japanese speech model. No network or audio files."""
import os
import sys
import base64
import contextlib
import re

os.environ.update(HF_HUB_OFFLINE="1", HF_HUB_DISABLE_TELEMETRY="1", OMP_NUM_THREADS="4")
output = sys.stdout.buffer

def finish_voice(samples):
    """Tame sharp consonants at 24 kHz without gating breaths or stretching the PCM."""
    # A symmetric crossover keeps the upper band time-aligned with the vowels.
    n = np.arange(-15, 16)
    kernel = np.sinc(n * (2 * 4400 / 24000)) * np.hanning(len(n))
    low = np.convolve(samples, (kernel / kernel.sum()).astype(np.float32), mode="same")
    high = samples - low
    hop = 240
    def levels(x):
        blocks = np.pad(x, (0, -len(x) % hop)).reshape(-1, hop)
        return np.sqrt(np.mean(blocks * blocks, axis=1))

    level = levels(samples)
    bright = levels(high)
    strong = max(float(np.percentile(level, 90)), 0.035)
    # Only strong, treble-dominated 10 ms frames get the full reduction (~3.8 dB).
    weight = np.clip((bright / (level + 1e-5) - 0.30) / 0.55, 0, 1)
    weight *= np.clip((bright / strong - 0.10) / 0.29, 0, 1)
    weight = np.convolve(weight, [0.2, 0.6, 0.2], mode="same")
    gain = np.interp(np.arange(len(samples)), (np.arange(len(weight)) + .5) * hop,
                     0.92 - 0.28 * weight)
    result = low + high * gain.astype(np.float32)
    # Keep one gain for the whole line. Never boost a quiet line or a noisy pause.
    result *= min(1.0, 0.88 / max(0.05, float(np.max(np.abs(result)))), 0.23 / strong)
    fade = np.linspace(0.0, 1.0, 200, dtype=np.float32)
    result[:200] *= fade
    result[-200:] *= fade[::-1]
    return result

with contextlib.redirect_stdout(sys.stderr):
    import numpy as np
    import torch
    from pocket_tts import TTSModel

    torch.set_num_threads(4)
    model = TTSModel.load_model(config="./japanese.yaml")
    # A player-provided reference.wav always wins; otherwise use the Satone default, then the generic fallback.
    prompt = next(x for x in ("./reference.wav", "./satone.safetensors", "./default.wav")
                  if os.path.isfile(x))
    voice = model.get_state_for_audio_prompt(prompt, truncate=True)
    assert model.sample_rate == 24000

    def speak(line):
        text = base64.b64decode(line, validate=True).decode("utf8").strip()
        text = re.sub(r"[…・]{2,}", "、", text).replace("サトネ", "さとね")
        if len(text) > 400 or not re.search("[ぁ-ヿ一-龥]", text):
            raise ValueError()
        parts = []
        for chunk in re.findall(r".{1,85}(?:[。！？!?]+|$)|.{1,85}", text, re.S):
            if not re.search("[ぁ-ヿ一-龥]",chunk):
                continue
            if parts:
                parts.append(np.zeros(3800, dtype=np.float32))
            parts.append(model.generate_audio(voice, chunk).numpy().reshape(-1))
        samples = np.concatenate(parts)
        if not 2400 < len(samples) <= 24000*90 or not np.isfinite(samples).all():
            raise ValueError()
        samples = finish_voice(samples)
        return base64.b64encode((samples * 32767).astype("<i2").tobytes())

    output.write(b"READY\n")
    output.flush()
    for message in sys.stdin.buffer:
        try:
            result = speak(message.strip())
        except Exception:
            result = b"ERROR"
        output.write(result + b"\n")
        output.flush()
