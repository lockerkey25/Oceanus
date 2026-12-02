#!/usr/bin/env python3
"""Makes chosen sound effects louder in the file itself (so the game's volume sliders and every
other sound stay as they are).

The files already peak at full scale, so plain gain would clip. This raises the gain and runs a
simple look-ahead peak limiter: loud peaks are turned down smoothly, the rest of the sound comes
up, so it sounds louder without crackling.

    python3 Tools/boost_sfx.py                 # boosts the list below, in place
    git checkout -- Assets/Resources/SFX       # undo

Run it once: running it again boosts the files again.
"""
import sys
import wave

import numpy as np

SFX = "Assets/Resources/SFX/"
# file name -> boost in dB
BOOSTS = {
    # (dash.wav is left as recorded: the fish dash is now fish_dash.wav, made by Tools/make_fish_dash.py)
    "bump_dash": 12.0,       # dashing into a wall
    "bump_tick": 14.0,       # swimming into a wall
    "net_break": 10.0,       # dashing through / breaking out of a net
    "net_shark_break": 8.0,  # the shark ripping a net
}
CEILING = 0.97
LOOKAHEAD_MS = 3.0
RELEASE_MS = 80.0


def limit(x, rate, gain):
    y = x * gain
    peak = np.abs(y).max(axis=1)                      # both channels together, so the stereo image holds
    look = max(1, int(rate * LOOKAHEAD_MS / 1000))
    # Needed gain per sample, then the lowest within the look-ahead window ahead of it.
    need = np.minimum(1.0, CEILING / np.maximum(peak, 1e-9))
    padded = np.concatenate([need, np.ones(look)])
    ahead = np.lib.stride_tricks.sliding_window_view(padded, look + 1).min(axis=1)[: len(need)]
    # Instant attack (the look-ahead already starts early), smooth release.
    rel = np.exp(-1.0 / (rate * RELEASE_MS / 1000))
    g = np.empty_like(ahead)
    cur = 1.0
    for i, a in enumerate(ahead):
        cur = a if a < cur else a + (cur - a) * rel
        g[i] = cur
    return np.clip(y * g[:, None], -1.0, 1.0)


def main():
    for name, db in BOOSTS.items():
        path = SFX + name + ".wav"
        with wave.open(path) as w:
            params = w.getparams()
            assert params.sampwidth == 2, f"{name}: only 16-bit files are handled"
            raw = np.frombuffer(w.readframes(params.nframes), dtype=np.int16)
        x = raw.reshape(-1, params.nchannels).astype(np.float64) / 32768.0
        before = np.sqrt((x ** 2).mean())
        y = limit(x, params.framerate, 10 ** (db / 20))
        after = np.sqrt((y ** 2).mean())
        with wave.open(path, "wb") as w:
            w.setparams(params)
            w.writeframes((y * 32767).astype(np.int16).tobytes())
        print(f"{name:16s} +{db:.0f} dB asked, loudness {20*np.log10(after/before):+.1f} dB, peak {np.abs(y).max():.2f}")


if __name__ == "__main__":
    sys.exit(main())
