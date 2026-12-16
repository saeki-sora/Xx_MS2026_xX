"""作り直し その 2（2026-12-16）: 「全員で握れ！」とボス撃破。

ユーザーの声:
  ・「全員で握れ！」は全体的に明るすぎる。特に最後の「ジャーン」。→ 高いベル・キラキラをやめ、低い太鼓・重いパワーコード・暗いうなりで「来るぞ」の緊張を作る。
  ・撃破は v2 の C（大爆発→光る泡があふれる）が一番。ただ最初の「バゴォォン」が強すぎる → 頭の爆発を弱め、泡を主役にする。

使い方: python finale_v3_synth.py <出力フォルダ>
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from missing_se_synth import SR, bubble, buf, env_ad, kick, note, onepole_lp, osc, place, reverb, sweep, t_of, write  # noqa: E402
from finale_heat_v2_synth import blast, brown, crackle, glue, lp_var, power_chord, saw, slow_fade, sub_drop  # noqa: E402
import finale_heat_v2_synth as v2  # noqa: E402

rng = np.random.default_rng(20261217)
v2.rng = rng  # v2 の部品（ノイズ）もこの乱数で作る


def match_foam(x, target_db=-7.2):
    """泡の所（0.3〜1.5 秒）の大きさを v2 C と同じにそろえる（頭の爆発の大きさで全体が決まらないように）。"""
    m = x.mean(1)[int(0.3 * SR):int(1.5 * SR)]
    cur = 20 * np.log10(np.sqrt((m ** 2).mean()) + 1e-9)
    x = x * 10 ** ((target_db - cur) / 20)
    return np.tanh(x * 1.1) / 1.1 * 0.94  # はみ出しそうな所だけやわらかく抑える


def norm(x, peak_db):
    return x * (10 ** (peak_db / 20) / np.abs(x).max())


def taiko(f0=110, gain_body=1.0, decay=0.22):
    """低い太鼓「ドン」: 低い芯＋皮を打つこもった音。"""
    n = int(SR * 0.9)
    s = np.tanh(osc(sweep(f0, f0 * 0.45, 0.9, curve=5.0)) * env_ad(n, 0.002, decay) * 2.2) * gain_body
    hit = lp_var(rng.standard_normal(int(SR * 0.08)), 1800) * env_ad(int(SR * 0.08), 0.001, 0.02)
    s[:len(hit)] += hit * 0.9
    skin = osc(sweep(f0 * 2.6, f0 * 1.9, 0.9, curve=6.0)) * env_ad(n, 0.002, decay * 0.5)  # 皮の鳴り（中くらいの高さ）
    s += skin * 0.45
    return s


# ================================================================== 「全員で握れ！」（3 案）
def start_a():
    """A「ドン、ドン、ドドンッ！ ドゥゥン…」: 低い太鼓で 4 人を呼び集め、最後は低く重い和音（明るいベルなし）。"""
    out = buf(3.2)
    for at, g, f in ((0.0, 0.7, 105), (0.36, 0.75, 105), (0.62, 0.7, 120), (0.74, 0.8, 120)):
        place(out, taiko(f), at, pan=(-0.15 if f == 105 else 0.15), gain=g)
    at = 0.98
    place(out, taiko(95, decay=0.4), at, gain=1.0)
    place(out, np.tanh(sub_drop(70, 32, 1.4, 0.5) * 2.0), at, gain=0.3)
    place(out, power_chord(note("G2"), 2.1, 0.03, 1.5, 2400, 900, drive=2.0, cut_curve=1.0), at, pan=-0.15, gain=0.75)
    place(out, power_chord(note("D3"), 2.1, 0.03, 1.5, 2200, 800, drive=1.8, cut_curve=1.0), at + 0.01, pan=0.15, gain=0.5)
    n = int(SR * 2.0)
    place(out, lp_var(brown(n), 110) * env_ad(n, 0.05, 0.8), at, gain=0.12)
    out = reverb(out, wet=0.25, size=1.3, damp=2500)
    x = slow_fade(glue(out, 1.4), 0.6)
    return norm(x, -2.0)


def start_b():
    """B「ゴゴゴゴ…ドゥゥゥン」: 暗いうなりと地鳴りが 1 秒ふくらみ、低く重い一撃で止まる。"""
    out = buf(3.2)
    rise = 1.0
    n = int(SR * rise)
    t = t_of(n)
    u = t / rise
    fr = note("D3") * (1 + 0.5 * u ** 2)
    drone = np.tanh(np.sin(2 * np.pi * np.cumsum(fr) / SR) * 3.0) * u ** 1.5
    place(out, lp_var(drone, 600 + 1800 * u ** 2), 0.0, gain=0.4)
    place(out, lp_var(brown(n), 100 + 700 * u ** 2) * u ** 2, 0.0, pan=-0.15, gain=0.22)
    place(out, lp_var(brown(n), 100 + 700 * u ** 2) * u ** 2, 0.0, pan=0.15, gain=0.22)
    at = rise
    place(out, np.tanh(sub_drop(85, 28, 1.8, 0.7) * 2.4), at, gain=0.45)
    place(out, kick(140, 38, 0.5, 0.18, drive=2.6), at, gain=0.6)
    place(out, blast(0.6, 2500, 120, 0.12), at, gain=0.4)
    place(out, power_chord(note("G2"), 2.1, 0.04, 1.6, 2200, 800, drive=2.2, cut_curve=1.0), at, gain=0.85)
    out = reverb(out, wet=0.25, size=1.3, damp=2200)
    x = slow_fade(glue(out, 1.4), 0.6)
    return norm(x, -2.0)


def start_c():
    """C 前の A と同じ流れ（上がる音で引っぱって一発）を暗くしたもの。上がる音は低く太く、「ジャーン」は低い重い和音に。"""
    out = buf(3.2)
    rise = 0.62
    # 上がる音: 低いノコギリ波の 5 度が、こもった所から少し開きながら上がる
    for f0, f1, p in ((note("G2"), note("G3"), -0.2), (note("D3"), note("D4"), 0.2)):
        n = int(SR * rise)
        u = t_of(n) / rise
        fr = f0 * (f1 / f0) ** (u ** 1.8)
        s = np.zeros(n)
        for k in range(1, 30):
            s += np.sin(2 * np.pi * k * np.cumsum(fr) / SR) / k
        s = lp_var(np.tanh(s * 1.5), 500 + 2000 * u ** 2) * (0.2 + 0.8 * u ** 1.5)
        place(out, s, 0.0, pan=p, gain=0.35)
    for i in range(10):  # 泡はごく小さく、低め・こもらせる
        u = i / 9
        place(out, onepole_lp(bubble(350 + 400 * u), 1800), rise * (1 - (1 - u) ** 1.7), pan=rng.uniform(-0.6, 0.6), gain=0.08 + 0.06 * u)
    at = rise
    place(out, np.tanh(sub_drop(90, 30, 1.6, 0.6) * 2.4), at, gain=0.45)
    place(out, kick(150, 38, 0.6, 0.22, drive=2.6), at, gain=0.6)
    place(out, power_chord(note("G2"), 2.4, 0.02, 1.8, 2500, 900, drive=2.2, cut_curve=1.2), at, pan=-0.15, gain=0.75)
    place(out, power_chord(note("D3"), 2.4, 0.02, 1.8, 2200, 800, drive=2.0, cut_curve=1.2), at + 0.012, pan=0.15, gain=0.52)
    out = reverb(out, wet=0.28, size=1.3, damp=2500)
    x = slow_fade(glue(out, 1.4), 0.6)
    return norm(x, -2.0)


# ================================================================== 撃破（v2 C の頭を弱めた 2 案）
def _foam(out, at0):
    for i in range(90):
        u = i / 89
        t = at0 + 1.6 * u ** 1.3 + rng.uniform(0, 0.03)
        b = bubble(rng.uniform(260, 700), 0.07 + 0.05 * rng.uniform())
        place(out, onepole_lp(b, 2500), t, pan=rng.uniform(-0.95, 0.95), gain=0.22 * (1 - 0.7 * u))
    place(out, power_chord(note("G1"), 3.6, 0.3, 2.4, 200, 1400, drive=1.4), at0 - 0.02, gain=0.3)
    n = int(SR * 3.5)
    place(out, lp_var(brown(n), 100) * env_ad(n, 0.2, 1.0), at0 - 0.02, gain=0.4)


def defeat_c1():
    """C1「ボォン！ブワァァ…」: v2 C の頭の爆発を半分くらいにして、短く。泡が主役。"""
    out = buf(4.5)
    place(out, np.tanh(sub_drop(80, 28, 1.2, 0.35) * 1.8), 0.0, gain=0.22)
    place(out, kick(130, 40, 0.4, 0.12, drive=1.8), 0.0, gain=0.12)
    place(out, blast(1.6, 3500, 120, 0.4, curve=4.0), 0.0, pan=-0.2, gain=0.2)
    place(out, blast(1.6, 3500, 120, 0.4, curve=4.0), 0.01, pan=0.2, gain=0.2)
    _foam(out, 0.10)
    out = reverb(out, wet=0.35, size=1.4, damp=3000)
    x = slow_fade(glue(out, 1.3), 0.8)
    return match_foam(x)


def defeat_c2():
    """C2「ボフッ…ブワァァ…」: 爆発をさらに丸い「ボフッ」にして、ほぼ泡があふれる音だけ。"""
    out = buf(4.5)
    place(out, np.tanh(sub_drop(70, 30, 0.9, 0.25) * 1.5), 0.0, gain=0.25)
    n = int(SR * 0.6)
    puff = lp_var(brown(n) + 0.3 * rng.standard_normal(n), 900) * env_ad(n, 0.015, 0.12)
    place(out, puff, 0.0, pan=-0.1, gain=0.3)
    place(out, puff, 0.008, pan=0.1, gain=0.3)
    _foam(out, 0.06)
    out = reverb(out, wet=0.35, size=1.4, damp=3000)
    x = slow_fade(glue(out, 1.3), 0.8)
    return match_foam(x)


SOUNDS = [
    ("V3_FinaleStart_A", start_a), ("V3_FinaleStart_B", start_b), ("V3_FinaleStart_C", start_c),
    ("V3_Defeat_C1", defeat_c1), ("V3_Defeat_C2", defeat_c2),
]

if __name__ == "__main__":
    dst = sys.argv[1]
    os.makedirs(dst, exist_ok=True)
    for name, fn in SOUNDS:
        write(os.path.join(dst, name + ".wav"), fn())
        print("ok", name, flush=True)
