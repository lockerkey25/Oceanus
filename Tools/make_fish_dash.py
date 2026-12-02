#!/usr/bin/env python3
"""Synthesizes the fish's dash sound: Assets/Resources/SFX/fish_dash.wav.

An underwater "fwoosh": a burst of filtered noise whose pitch sweeps up and settles (water pushed
aside), a soft low thump for body (the tail kick), and a short trail of bubbles. Everything is gently
low-passed so it sounds like it's under water. Rendered clean at 44.1 kHz, peaking just under full scale.

    python3 Tools/make_fish_dash.py            # writes the file (re-run to regenerate; seeded, so same result)
"""
import wave

import numpy as np

RATE = 44100
OUT = "Assets/Resources/SFX/fish_dash.wav"
rng = np.random.default_rng(7)


def svf_bandpass(x, cutoff, q):
    """State-variable band-pass with a cutoff that changes per sample (Chamberlin, oversampled 2x)."""
    lp = bp = 0.0
    y = np.empty_like(x)
    damp = 1.0 / q
    for i, s in enumerate(x):
        f = 2.0 * np.sin(np.pi * min(cutoff[i], RATE / 6) / (RATE * 2))
        for _ in range(2):
            hp = s - lp - damp * bp
            bp += f * hp
            lp += f * bp
        y[i] = bp
    return y


def one_pole_lowpass(x, cutoff):
    a = np.exp(-2 * np.pi * cutoff / RATE)
    y = np.empty_like(x)
    z = 0.0
    for i, s in enumerate(x):
        z = (1 - a) * s + a * z
        y[i] = z
    return y


def envelope(t, attack, decay):
    return np.where(t < attack, t / attack, np.exp(-(t - attack) / decay))


def main():
    dur = 0.62
    n = int(RATE * dur)
    t = np.arange(n) / RATE

    # 1. The whoosh: noise through a resonant band-pass sweeping 380 Hz -> 1.9 kHz -> 700 Hz.
    k = np.clip(t / 0.09, 0, 1)
    sweep = np.where(t < 0.09, 380 + (1900 - 380) * (1 - (1 - k) ** 2),
                     700 + (1900 - 700) * np.exp(-(t - 0.09) / 0.08))
    noise = rng.standard_normal(n)
    whoosh = svf_bandpass(noise, sweep, 2.2) * envelope(t, 0.018, 0.085)
    whoosh /= np.abs(whoosh).max()

    # 2. The tail kick: a soft sine thump gliding 110 -> 55 Hz.
    f = 55 + 55 * np.exp(-t / 0.05)
    thump = np.sin(2 * np.pi * np.cumsum(f) / RATE) * envelope(t, 0.004, 0.06)

    # 3. Bubbles: short sine "blips" rising in pitch, spread out after the burst and getting quieter.
    bubbles = np.zeros(n)
    for j in range(9):
        start = 0.05 + j * 0.045 + rng.uniform(-0.012, 0.012)
        f0 = rng.uniform(650, 1300)
        length = rng.uniform(0.018, 0.032)
        amp = 0.55 * (1 - j / 10) * rng.uniform(0.6, 1.0)
        i0, i1 = int(start * RATE), int((start + length) * RATE)
        tt = np.arange(i1 - i0) / RATE
        freq = f0 * (1 + 1.6 * tt / length)              # a bubble's pitch rises as it forms
        blip = np.sin(2 * np.pi * np.cumsum(freq) / RATE) * np.sin(np.pi * tt / length) ** 2
        bubbles[i0:i1] += amp * blip

    mix = 0.9 * whoosh + 0.55 * thump + 0.35 * bubbles
    mix = one_pole_lowpass(mix, 5200)                    # under water: no harsh top end
    fade = np.ones(n)
    fade[-int(0.06 * RATE):] = np.linspace(1, 0, int(0.06 * RATE))
    mix *= fade
    mix -= mix.mean()
    mix /= np.abs(mix).max()
    mix = np.tanh(2.0 * mix) / np.tanh(2.0)             # gentle saturation: louder without clipping
    mix *= 0.93 / np.abs(mix).max()

    # A touch of width: the right channel a hair later and slightly darker.
    delay = int(0.0007 * RATE)
    left = mix
    right = np.concatenate([np.zeros(delay), one_pole_lowpass(mix, 4200)[:-delay]])
    right *= 0.93 / max(np.abs(right).max(), 1e-9)
    stereo = np.stack([left, right], axis=1)

    with wave.open(OUT, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((stereo * 32767).astype(np.int16).tobytes())
    rms = np.sqrt((stereo ** 2).mean())
    print(f"wrote {OUT}: {dur:.2f}s, peak {np.abs(stereo).max():.2f}, rms {rms:.3f}")


if __name__ == "__main__":
    main()
