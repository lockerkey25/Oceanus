#!/usr/bin/env python3
"""Imports a few one-shots from the ESM Ocean Game pack (macOS: afconvert + numpy).
    python3 Tools/import_ocean_sfx.py "<.../ESM - Ocean Game/One_Shots>"
Writes Assets/Resources/SFX/: fish_dash_1..3 (underwater whooshes), smash_1..3 (the shark breaking trash)."""
import os, subprocess, sys, tempfile, wave
import numpy as np

ROOT = sys.argv[1]
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources', 'SFX')
TMP = tempfile.mkdtemp()

def load(rel):
    out = os.path.join(TMP, os.path.basename(rel))
    subprocess.run(['afconvert', '-f', 'WAVE', '-d', 'LEI16@44100', os.path.join(ROOT, rel), out], check=True)
    with wave.open(out) as w:
        a = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).reshape(-1, w.getnchannels()).astype(np.float64) / 32768
    return a.mean(1), 44100

def make(name, rel, start, length, fade_in=0.004, fade_out=0.12, peak_db=-3.0, gain=1.0):
    m, r = load(rel)
    m = m[int(start * r):int((start + length) * r)]
    a, b = int(fade_in * r), int(fade_out * r)
    m[:a] *= np.linspace(0, 1, a); m[-b:] *= np.linspace(1, 0, b)
    m = m * (10 ** (peak_db / 20) / np.abs(m).max()) * gain
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(r)
        w.writeframes((np.clip(m, -1, 1) * 32767).astype(np.int16).tobytes())
    print(name, round(len(m) / r, 2), 's')

C = 'ESM_Ocean_Game_One_Shot_'
make('fish_dash_1', f'Creatures/{C}Creature_Small_Move_08.wav', 0.04, 0.62)
make('fish_dash_2', f'Creatures/{C}Creature_Small_Move_02.wav', 0.06, 0.7)
make('fish_dash_3', f'Movement/{C}Movement_Water_Small_Dive.wav', 0.55, 0.75)
make('smash_1', f'Breaks/{C}Break_Metal_Tech_Box_01.wav', 0.0, 0.7, fade_out=0.25)
make('smash_2', f'Breaks/{C}Break_Metal_Tech_Box_02.wav', 0.0, 0.55, fade_out=0.2)
make('smash_3', f'Breaks/{C}Break_Huge_Crate - LookAE.com.wav', 0.0, 0.8, fade_out=0.3)
