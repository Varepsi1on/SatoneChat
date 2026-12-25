"""Private pipe between Unity and the local Japanese speech model. No network or audio files."""
import os
import sys
import base64
import contextlib
import re

os.environ.update(HF_HUB_OFFLINE="1", HF_HUB_DISABLE_TELEMETRY="1", OMP_NUM_THREADS="4")
output = sys.stdout.buffer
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
        # Leave headroom for music and soften both edges.
        samples *= min(1.1, 0.91 / max(0.05, np.max(np.abs(samples))))
        fade = np.linspace(0.0,1.0,200,dtype=np.float32)
        samples[:200] *= fade
        samples[-200:] *= fade[::-1]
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
