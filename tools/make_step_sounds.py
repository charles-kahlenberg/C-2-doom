# Makes the placeholder footstep sounds:
#   art/sounds/DSSTEP.wav       cute world, a soft pat
#   art/sounds_real/DSSTEP.wav  real world, a heavier boot thud
# Replace either file with any 16-bit mono or stereo WAV to change the step.
import math, random, struct, wave, os

RATE = 22050

def step(path, length, freq, drop, noise, volume, seed):
    rnd = random.Random(seed)
    n = int(RATE * length)
    out, phase, low = [], 0.0, 0.0
    for i in range(n):
        t = i / n
        env = (1 - t) ** 3 * min(1, i / 40)
        phase += 2 * math.pi * freq * (1 - drop * t) / RATE
        low += 0.25 * (rnd.uniform(-1, 1) - low)   # soft, low noise
        s = (math.sin(phase) * (1 - noise) + low * noise) * env * volume
        out.append(int(max(-1, min(1, s)) * 32767))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
        w.writeframes(struct.pack(f"<{n}h", *out))

root = os.path.join(os.path.dirname(__file__), "..", "art")
step(os.path.join(root, "sounds", "DSSTEP.wav"), 0.09, 420, 0.4, 0.5, 0.6, 1)
step(os.path.join(root, "sounds_real", "DSSTEP.wav"), 0.14, 110, 0.5, 0.65, 0.9, 2)
