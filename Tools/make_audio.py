#!/usr/bin/env python3
"""Builds the generated sounds (macOS: needs afconvert and numpy).

    python3 Tools/make_audio.py <folder with whale_cut.mov, whale_high.mp3, whale_low.mp3>

Writes:
  Assets/Resources/Voice/    whale_0 (one very short slice of whale_cut), mc_0..2 (synthesised bubbles)
  Assets/Resources/SFX/      whale_high, whale_low (lead silence trimmed, made louder)
  Assets/Resources/Ambient/  dive_pressure, dive_rush (seamless loops), dive_groan_0..1
"""
import os, subprocess, sys, tempfile, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
RES = os.path.join(HERE, '..', 'Assets', 'Resources')
SOURCE = sys.argv[1]
TEMP = tempfile.mkdtemp()


def load(file):
    out = os.path.join(TEMP, os.path.splitext(file)[0] + '.wav')
    subprocess.run(['afconvert', '-f', 'WAVE', '-d', 'LEI16@44100', os.path.join(SOURCE, file), out], check=True)
    with wave.open(out) as w:
        a = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16)
        return a.reshape(-1, w.getnchannels()).astype(np.float64) / 32768, w.getframerate()


def save(folder, name, data, rate):
    os.makedirs(os.path.join(RES, folder), exist_ok=True)
    data = np.clip(data, -1, 1)
    with wave.open(os.path.join(RES, folder, name + '.wav'), 'wb') as w:
        w.setnchannels(1 if data.ndim == 1 else data.shape[1])
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((data * 32767).astype(np.int16).tobytes())
    print(f'{folder}/{name}.wav  {len(data) / rate:.3f}s')


def normalise(m, db):
    return m * (10 ** (db / 20) / np.abs(m).max())


def punch(m, drive=2.2, peak_db=-1.0):
    """Soft saturation, then peak at peak_db: a short blip sounds a good deal louder at the same peak."""
    m = np.tanh(m * drive)
    return m * (10 ** (peak_db / 20) / np.abs(m).max())


def fade(m, rate, fade_in, fade_out):
    m = m.copy()
    a, b = int(fade_in * rate), int(fade_out * rate)
    shape = (-1,) + (1,) * (m.ndim - 1)
    m[:a] *= (np.sin(np.linspace(0, np.pi / 2, a)) ** 2).reshape(shape)
    m[-b:] *= (np.cos(np.linspace(0, np.pi / 2, b)) ** 2).reshape(shape)
    return m


# ---------------------------------------------------------------- the whale's voice: one very short slice
WHALE_MS = 68
sound, rate = load('whale_cut.mov')
mono = sound.mean(1)
length = int(WHALE_MS / 1000 * rate)
best = None
for s in range(int(.12 * rate), len(mono) - length - int(.02 * rate), int(.002 * rate)):
    if not (mono[s - 1] < 0 <= mono[s]):
        continue
    parts = np.array([np.sqrt(np.mean(c ** 2)) for c in np.array_split(mono[s:s + length], 6)])
    score = parts.mean() * (parts.min() / parts.max())          # loud and steady
    if best is None or score > best[0]:
        best = (score, s)
start = best[1]
print(f'whale slice taken at {start / rate:.3f}s')
save('Voice', 'whale_0', punch(fade(mono[start:start + length], rate, 0.004, 0.024)), rate)


# ---------------------------------------------------------------- MC: "blu", a bubble's rising ring
def blu(f0, rise, seconds=0.075):
    t = np.arange(int(seconds * rate)) / rate
    phase = 2 * np.pi * np.cumsum(f0 * (1 + rise * (t / seconds) ** 1.4)) / rate
    tone = np.sin(phase) + 0.18 * np.sin(2 * phase) + 0.06 * np.sin(3 * phase)
    env = (1 - np.exp(-t / 0.0045)) * np.exp(-np.maximum(t - 0.016, 0) / 0.022)
    env *= 1 - 0.28 * np.exp(-((t - 0.017) / 0.005) ** 2)       # the flutter of the "l"
    thump = np.sin(2 * np.pi * 140 * t) * np.exp(-t / 0.007) * 0.5   # the "b"
    return punch(fade(tone * env + thump, rate, 0.002, 0.018), drive=1.8)


for i, (f0, rise) in enumerate([(330, 0.85), (385, 0.7), (292, 1.0)]):
    save('Voice', f'mc_{i}', blu(f0, rise), rate)

# ---------------------------------------------------------------- the whale cries, trimmed and louder
for name in ('whale_high', 'whale_low'):
    sound, rate = load(name + '.mp3')
    loud = np.where(np.abs(sound).max(1) > 0.004)[0]
    sound = sound[max(0, loud[0] - int(.01 * rate)):min(len(sound), loud[-1] + int(.25 * rate))]
    save('SFX', name, normalise(fade(sound, rate, 0.01, 0.2), -3), rate)

# ---------------------------------------------------------------- the dive
rate = 22050
random = np.random.default_rng(11)


def noise(seconds, low, high, tilt):
    """Noise built from whole cycles only, so the end meets the start exactly."""
    n = int(seconds * rate)
    f = np.fft.rfftfreq(n, 1 / rate)
    gain = np.where((f >= low) & (f <= high), 1 / np.maximum(f, 1) ** tilt, 0)
    gain *= np.clip((f - low) / (low * 0.5 + 1), 0, 1) * np.clip((high - f) / (high * 0.3), 0, 1)
    m = np.fft.irfft(gain * np.exp(2j * np.pi * random.random(len(f))), n)
    return m / np.abs(m).max()


def whole(seconds, cycles):
    return np.sin(2 * np.pi * cycles * np.arange(int(seconds * rate)) / (seconds * rate))


# The weight of the water: a low drone that slowly swells.
S = 16
drone = noise(S, 24, 260, 0.9) + 0.22 * whole(S, 41 * S) + 0.13 * whole(S, 55 * S) * (1 + whole(S, 5))
save('Ambient', 'dive_pressure', normalise(drone * (1 + 0.3 * whole(S, 3) + 0.15 * whole(S, 7)), -5), rate)
# Water streaming past.
S = 10
rush = noise(S, 140, 1500, 0.75) * (1 + 0.28 * whole(S, 4) + 0.2 * whole(S, 11) + 0.12 * whole(S, 19))
save('Ambient', 'dive_rush', normalise(rush, -8), rate)
# Pressure groans: a deep tone sliding down, with echoes.
for i, (a, b, seconds) in enumerate([(104, 58, 2.6), (72, 94, 3.2)]):
    t = np.arange(int(seconds * rate)) / rate
    phase = 2 * np.pi * np.cumsum(a + (b - a) * (t / seconds) ** 0.7 + 2.5 * np.sin(2 * np.pi * 3.1 * t)) / rate
    tone = np.sin(phase) + 0.4 * np.sin(2.01 * phase) + 0.2 * np.sin(3.02 * phase)
    tone *= np.sin(np.pi * np.clip(t / seconds, 0, 1)) ** 2 * (1 + 0.35 * np.sin(2 * np.pi * 7.3 * t))
    tone += noise(seconds, 60, 500, 0.8) * 0.25 * np.sin(np.pi * t / seconds) ** 3
    out = np.zeros(len(tone) + rate)
    for delay, level in [(0, 1), (0.19, 0.45), (0.43, 0.26), (0.71, 0.13)]:
        d = int(delay * rate)
        out[d:d + len(tone)] += tone * level
    save('Ambient', f'dive_groan_{i}', normalise(fade(out, rate, 0.05, 0.5), -6), rate)
