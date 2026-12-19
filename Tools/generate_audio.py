#!/usr/bin/env python3
"""Synthesises the game's placeholder sound effects into Assets/Audio (standard library only)."""
import math
import random
import struct
import wave
from pathlib import Path

RATE = 22050
OUT = Path(__file__).resolve().parent.parent / "Assets" / "Audio"


def buf(seconds):
    return [0.0] * int(RATE * seconds)


def tone(out, freq, start=0.0, dur=None, amp=1.0, decay=0.0, sweep=0.0):
    """Sine partial with exponential decay; sweep changes the frequency by that many Hz per second."""
    i0 = int(start * RATE)
    n = len(out) - i0 if dur is None else min(int(dur * RATE), len(out) - i0)
    for i in range(n):
        t = i / RATE
        attack = min(1.0, t / 0.002)
        out[i0 + i] += amp * attack * math.exp(-decay * t) * math.sin(2 * math.pi * (freq * t + 0.5 * sweep * t * t))


def noise(out, start=0.0, dur=None, amp=1.0, decay=0.0, low=1.0, high=0.0, env=None):
    """Band-limited noise. low/high are one-pole filter coefficients (low-pass, high-pass)."""
    i0 = int(start * RATE)
    n = len(out) - i0 if dur is None else min(int(dur * RATE), len(out) - i0)
    lp = hp = 0.0
    for i in range(n):
        t = i / RATE
        lp += low * (random.uniform(-1, 1) - lp)
        hp += high * (lp - hp)
        e = env(i / n) if env else min(1.0, t / 0.001) * math.exp(-decay * t)
        out[i0 + i] += amp * e * (lp - hp if high else lp)


def swell(p):
    return math.sin(math.pi * p) ** 2


def save(name, data, peak=0.8, loop=False):
    if loop:
        # Cross-fade the tail into the head so the loop has no click.
        f = int(RATE * 0.25)
        for i in range(f):
            a = i / f
            data[i] = data[i] * a + data[len(data) - f + i] * (1 - a)
        data = data[:-f]
    else:
        f = min(200, len(data))
        for i in range(f):
            data[-1 - i] *= i / f
    top = max(1e-9, max(abs(v) for v in data))
    frames = b"".join(struct.pack("<h", int(v / top * peak * 32767)) for v in data)
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(frames)


def main():
    random.seed(7)
    OUT.mkdir(parents=True, exist_ok=True)

    s = buf(0.16)  # hard sole on polished stone
    noise(s, amp=1.0, decay=90, low=0.55, high=0.08)
    tone(s, 190, amp=0.6, decay=55)
    tone(s, 2300, amp=0.12, decay=80)
    save("footstep_marble", s, 0.6)

    s = buf(0.28)
    noise(s, amp=1.0, low=0.22, high=0.03, env=lambda p: swell(p) * (0.6 + 0.4 * random.random()))
    save("crouch_rustle", s, 0.35)

    s = buf(0.45)
    noise(s, amp=1.0, low=0.12, high=0.01, env=swell)
    tone(s, 75, start=0.26, dur=0.15, amp=0.8, decay=28)
    save("roll_whoosh", s, 0.65)

    s = buf(0.2)
    noise(s, amp=1.0, low=0.9, high=0.35, env=lambda p: swell(p) ** 2)
    tone(s, 3200, amp=0.08, decay=18, sweep=-6000)
    save("knife_slash", s, 0.6)

    s = buf(0.34)
    noise(s, amp=1.0, low=0.25, high=0.06, env=swell)
    save("baton_swing", s, 0.6)

    s = buf(0.45)
    for f, a in ((820, 1.0), (1370, 0.7), (2210, 0.5), (3520, 0.3)):
        tone(s, f, amp=a, decay=11)
    noise(s, dur=0.03, amp=1.2, decay=120, low=0.9)
    save("baton_parry", s, 0.8)

    s = buf(0.35)  # irregular arc crackle
    t = 0.0
    while t < 0.3:
        noise(s, start=t, dur=0.008, amp=random.uniform(0.5, 1.0), decay=300, low=0.95, high=0.3)
        t += random.uniform(0.008, 0.022)
    tone(s, 120, amp=0.25, decay=6)
    save("taser_snap", s, 0.75)

    s = buf(0.25)
    noise(s, amp=1.0, decay=38, low=0.3, high=0.02)
    tone(s, 130, amp=0.7, decay=35, sweep=-300)
    noise(s, start=0.06, dur=0.02, amp=0.25, decay=150, low=0.9, high=0.4)
    save("pistol_suppressed", s, 0.55)

    s = buf(0.9)
    noise(s, amp=1.4, decay=22, low=0.85)
    noise(s, amp=0.5, decay=5, low=0.2)
    tone(s, 90, amp=1.0, decay=14, sweep=-60)
    save("pistol_unsuppressed", s, 0.95)

    s = buf(0.55)
    for start, f in ((0.02, 1500), (0.22, 950), (0.42, 2100)):
        noise(s, start=start, dur=0.035, amp=1.0, decay=130, low=0.8, high=0.2)
        tone(s, f, start=start, dur=0.06, amp=0.4, decay=70)
    save("reload_click", s, 0.6)

    s = buf(0.6)
    for start, a in ((0.0, 1.0), (0.14, 0.5), (0.23, 0.25)):
        for f in (2650, 4180, 6100):
            tone(s, f, start=start, amp=a * 2650 / f, decay=16)
    save("decoy_clink", s, 0.65)

    s = buf(0.5)
    noise(s, amp=0.45, low=0.6, high=0.25, env=lambda p: 1.0 if p < 0.92 else (1 - p) / 0.08)
    tone(s, 1450, start=0.03, dur=0.07, amp=0.6)
    tone(s, 1150, start=0.12, dur=0.07, amp=0.6)
    for k in range(5):  # garbled voice-like bursts
        tone(s, random.uniform(350, 700), start=0.22 + k * 0.048, dur=0.04, amp=0.5, decay=20)
    save("guard_radio", s, 0.6)

    s = buf(2.25)  # whole numbers of cycles keep the loop seamless after the cross-fade
    for f, a in ((100, 1.0), (200, 0.35), (300, 0.12)):
        tone(s, f, amp=a)
    noise(s, amp=0.08, low=0.3)
    save("security_hum", s, 0.35, loop=True)

    s = buf(8.25)
    noise(s, amp=1.0, low=0.03, high=0.004)
    for f, a in ((55, 0.05), (82, 0.03)):
        tone(s, f, amp=a)
    for start in (1.4, 5.1):  # far-off traffic swells
        noise(s, start=start, dur=2.2, amp=0.6, low=0.08, high=0.01, env=swell)
    save("city_hum", s, 0.5, loop=True)

    print(f"Wrote {len(list(OUT.glob('*.wav')))} clips to {OUT}")


if __name__ == "__main__":
    main()
