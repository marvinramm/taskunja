# Generates the "task done" sounds for both apps (pure Python, no dependencies).
# Run:  python tools/sounds.py
#   -> app/src/main/res/raw/done_*.wav and windows/Taskunja.App/Assets/Sounds/done_*.wav
import math
import os
import struct
import wave

RATE = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
TARGETS = [
    os.path.join(ROOT, "app", "src", "main", "res", "raw"),
    os.path.join(ROOT, "windows", "Taskunja.App", "Assets", "Sounds"),
]


def tone(buf, start, freq, length, partials=((1, 1.0),), decay=6.0, attack=0.004, gain=1.0, sweep_to=None):
    """Adds a decaying note (sum of sine partials) to buf, starting at `start` seconds."""
    first = int(start * RATE)
    n = int(length * RATE)
    phase = [0.0] * len(partials)
    for i in range(n):
        t = i / RATE
        f = freq if sweep_to is None else freq + (sweep_to - freq) * min(t / length, 1.0)
        env = min(t / attack, 1.0) * math.exp(-decay * t)
        s = 0.0
        for k, (mult, amp) in enumerate(partials):
            phase[k] += 2 * math.pi * f * mult / RATE
            s += amp * math.sin(phase[k])
        if first + i < len(buf):
            buf[first + i] += gain * env * s


def write(name, buf, peak=0.7):
    top = max(abs(x) for x in buf) or 1.0
    fade = int(0.02 * RATE)
    for i in range(fade):  # soft end, no click
        buf[len(buf) - 1 - i] *= i / fade
    data = b"".join(struct.pack("<h", int(max(-1.0, min(1.0, x / top * peak)) * 32767)) for x in buf)
    for folder in TARGETS:
        os.makedirs(folder, exist_ok=True)
        with wave.open(os.path.join(folder, f"done_{name}.wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(data)


def silence(seconds):
    return [0.0] * int(seconds * RATE)


# Chime: one bright, soft "ding"
buf = silence(0.6)
tone(buf, 0, 1318.5, 0.6, partials=((1, 1.0), (2, 0.25), (3, 0.08)), decay=7)
write("chime", buf)

# Pop: short rising bubble
buf = silence(0.14)
tone(buf, 0, 420, 0.12, partials=((1, 1.0), (2, 0.15)), decay=45, attack=0.002, sweep_to=980)
write("pop", buf)

# Bell: two-note bell, upwards
bell = ((1, 1.0), (2.0, 0.35), (3.01, 0.12), (4.2, 0.05))
buf = silence(0.85)
tone(buf, 0.0, 1046.5, 0.7, partials=bell, decay=5, gain=0.8)
tone(buf, 0.11, 1568.0, 0.74, partials=bell, decay=5)
write("bell", buf)

# Success: quick rising arpeggio
buf = silence(0.75)
for i, f in enumerate((523.25, 659.25, 783.99, 1046.5)):
    tone(buf, i * 0.07, f, 0.75 - i * 0.07, partials=((1, 1.0), (2, 0.2)), decay=6, gain=0.7 + 0.1 * i)
write("success", buf)
