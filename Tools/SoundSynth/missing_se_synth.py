"""まだ音が入っていない場面の効果音（試聴用）を合成する。2026-12-14

手本はタイトルの「握ってスタート」(Title/S1.mp3) と、赤・黄の発射音（skill_fire_synth.py）。
  ・澄んだ音（サイン・ガラスのベル）とピッチの滑りが中心。濁ったノイズはほとんど使わない
  ・和音は G / C / D の開いた響き（G sus）。ピンチの音だけ少し暗い音（短調・ぶつかる音）を混ぜる
  ・歯みがき粉の泡の「ぷちっ」を味つけに使う

使い方: python missing_se_synth.py <出力フォルダ>
迷った音は A / B の 2 案を出す。ループの音（渦の間）は継ぎ目なしでつながる。
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import skill_fire_synth as base  # noqa: E402
from skill_fire_synth import (SR, buf, bell, bubble, env_ad, note, onepole_lp, osc, place,  # noqa: E402
                              svf_bp, sweep, t_of, write)

rng = np.random.default_rng(20261215)


# ------------------------------------------------------------------ 速いリバーブ（ブロックごとに計算）
def _comb(x, d, g):
    y = x.copy()
    for s in range(d, len(y), d):
        e = min(s + d, len(y))
        y[s:e] += g * y[s - d:e - d]
    return y


def _allpass(x, d, g):
    y = -g * x
    y[d:] += x[:-d]
    for s in range(d, len(y), d):
        e = min(s + d, len(y))
        y[s:e] += g * y[s - d:e - d]
    return y


def reverb(x, wet=0.25, size=1.0, damp=4500):
    out = np.zeros_like(x)
    for ch, off in ((0, 0), (1, 23)):
        src = onepole_lp(x[:, ch], damp)
        acc = np.zeros(len(src))
        for d, g in ((1557, 0.84), (1617, 0.83), (1491, 0.85), (1422, 0.86), (1277, 0.87), (1356, 0.86)):
            acc += _comb(src, int((d + off) * size), g)
        acc /= 6
        for d in (225, 556, 441):
            acc = _allpass(acc, d + off, 0.5)
        out[:, ch] = acc
    return x + wet * out


def finish(x, peak_db=-3.0, fade=0.25):
    x = x - x.mean(0)
    n = int(fade * SR)
    x[-n:] *= np.linspace(1, 0, n)[:, None] ** 3
    x = np.tanh(x * 1.2) / np.tanh(1.2)
    return x * (10 ** (peak_db / 20) / np.abs(x).max())


# ------------------------------------------------------------------ 部品
def kick(f0=170, f1=40, sec=0.5, decay=0.2, drive=2.2, curve=7.0):
    fr = sweep(f0, f1, sec, curve=curve)
    return np.tanh(osc(fr) * env_ad(len(fr), 0.002, decay) * drive) * 0.8


def click(f0=1400, f1=300, sec=0.02):
    fr = sweep(f0, f1, sec, curve=4.0)
    return osc(fr) * env_ad(len(fr), 0.0005, 0.006)


def glide(f0, f1, sec, attack, decay, curve=2.0, shape="pow"):
    fr = sweep(f0, f1, sec, curve=curve, shape=shape)
    return osc(fr) * env_ad(len(fr), attack, decay)


def bells(out, names, at, gain, decay, step=0.012, bright=0.8, sec=None, pans=None):
    sec = sec or decay * 6
    for i, nm in enumerate(names):
        p = pans[i] if pans else (-0.35 if i % 2 else 0.35) * (1 if i else 0)
        place(out, bell(note(nm), sec, decay, bright=bright), at + i * step, pan=p, gain=gain * (1 - i * 0.06))


def sparkle(out, names, at, step, gain, decay=0.18):
    for i, nm in enumerate(names):
        t = at + i * step + rng.uniform(-0.008, 0.008)
        place(out, bell(note(nm), decay * 3.5, decay, bright=0.3), t, pan=rng.uniform(-0.8, 0.8),
              gain=gain * (1 - i / (len(names) * 1.6)))


def bubbles(out, count, at, span, gain, lo=800, hi=1800, rising=False):
    for i in range(count):
        u = i / max(1, count - 1)
        t = at + u * span + rng.uniform(0, span / max(1, count) * 0.8)
        f = lo + (hi - lo) * (u if rising else rng.uniform(0, 1))
        place(out, bubble(f), t, pan=rng.uniform(-0.75, 0.75), gain=gain)


def pad(names, sec, attack, release, detune=0.005, shimmer=5.0, depth=0.15):
    """やわらかいサインの和音（ゆっくり立ち上がって消える）。"""
    n = int(SR * sec)
    t = t_of(n)
    s = np.zeros(n)
    for nm in names:
        f = note(nm) if isinstance(nm, str) else nm
        for det in (-detune, 0.0, detune):
            s += np.sin(2 * np.pi * f * (1 + det) * t + rng.uniform(0, 6.28))
    s /= max(1, len(names)) * 3
    env = np.clip(t / attack, 0, 1) ** 2 * np.clip((sec - t) / release, 0, 1) ** 1.5
    return s * env * (1 - depth + depth * np.sin(2 * np.pi * shimmer * t))


def power_body(sec=0.6, decay=0.2, open_sec=0.08):
    n = int(SR * sec)
    t = t_of(n)
    body = np.zeros(n)
    for f, a in ((note("G2"), 1.0), (note("D3"), 0.7), (note("G3"), 0.55), (note("D4"), 0.25)):
        for det in (-0.004, 0.004):
            body += a * np.sin(2 * np.pi * f * (1 + det) * t + rng.uniform(0, 6.28))
    body = np.tanh(body * 1.6)
    cut = 300 + 2600 * np.exp(-t / open_sec) * np.clip(t / 0.02, 0, 1)
    return svf_bp(body, cut, q=0.9) * env_ad(n, 0.008, decay)


def noise_band(sec, f0, f1, q, attack, decay, curve=1.5):
    nz = rng.standard_normal(int(SR * sec))
    return svf_bp(nz, sweep(f0, f1, sec, curve=curve, shape="pow"), q=q) * env_ad(len(nz), attack, decay)


# ================================================================== レーザーの熱
def heat_warning_a():
    """A「ピピッ」: 短い2音のチャイム。2音目が高い。画面を見ていなくても気づける合図。"""
    out = buf(0.75)
    for k, (at, nm) in enumerate(((0.0, "A6"), (0.11, "D7"))):
        place(out, glide(note(nm) * 0.94, note(nm), 0.06, 0.002, 0.05, curve=1.0), at, gain=0.5)
        place(out, bell(note(nm), 0.5, 0.09, bright=0.6), at, pan=(-0.2, 0.2)[k], gain=0.45)
    place(out, bell(note("G#7"), 0.3, 0.05, bright=0.2), 0.11, gain=0.08)  # 少しだけぶつかる高音で「注意」
    out = reverb(out, wet=0.18, size=0.7, damp=7000)
    return finish(out, peak_db=-5.0, fade=0.2)


def heat_warning_b():
    """B「シュワワッ↑」: やかんが鳴りだすような、震えながら上がる笛＋歯みがき粉が煮立つ泡。"""
    out = buf(0.9)
    n = int(SR * 0.55)
    t = t_of(n)
    fr = sweep(1100, 2500, 0.55, curve=1.4, shape="pow") * (1 + 0.025 * np.sin(2 * np.pi * 16 * t))
    whistle = osc(fr) * np.clip(t / 0.08, 0, 1) * np.exp(-np.maximum(t - 0.3, 0) / 0.12)
    place(out, whistle, 0.0, gain=0.4)
    place(out, osc(fr * 2.0) * np.clip(t / 0.15, 0, 1) * np.exp(-np.maximum(t - 0.25, 0) / 0.08), 0.0, gain=0.07)
    place(out, noise_band(0.5, 3500, 6500, 5.0, 0.1, 0.15), 0.05, gain=0.05)
    bubbles(out, 10, 0.05, 0.45, 0.10, lo=700, hi=1600, rising=True)
    out = reverb(out, wet=0.15, size=0.7, damp=7000)
    return finish(out, peak_db=-5.0, fade=0.25)


def square(f, sec, duty_soft=1.0):
    """電子音の四角い波（にじまないよう、聞こえる高さまでの奇数倍音だけ足す）。"""
    n = int(SR * sec)
    t = t_of(n)
    s = np.zeros(n)
    k = 1
    while f * k < SR / 2.4:
        s += np.sin(2 * np.pi * f * k * t) / k * (1.0 if k == 1 else duty_soft)
        k += 2
    return s * (4 / np.pi)


def beep(f, sec, gate=0.004):
    """「ピッ」1 つ。頭と終わりだけごく短く丸めて、プツッと鳴らないようにする。"""
    s = square(f, sec, duty_soft=0.8)
    n = len(s)
    g = int(SR * gate)
    env = np.ones(n)
    env[:g] = np.linspace(0, 1, g)
    env[-g:] = np.linspace(1, 0, g)
    return s * env


def heat_warning_c():
    """C「ピコピコピコッ」: 高い・低いを交互に速く 6 回。ゲームの電子音の警報。"""
    out = buf(0.75)
    hi, lo = note("B6"), note("F6")  # ぶつかる音程（増4度）で落ち着かない感じ
    for i in range(6):
        f = hi if i % 2 == 0 else lo
        place(out, beep(f, 0.055), i * 0.075, pan=(-0.15, 0.15)[i % 2], gain=0.32)
    out = reverb(out, wet=0.08, size=0.5, damp=9000)
    return finish(out, peak_db=-7.0, fade=0.12)


def heat_warning_d():
    """D「ピピピッ、ピピピッ」: 同じ高い音を 3 回ずつ 2 回。残り体力が少ない時の警報のような急かす音。"""
    out = buf(0.85)
    f = note("C7")
    for grp in range(2):
        for i in range(3):
            at = grp * 0.32 + i * 0.075
            place(out, beep(f, 0.05), at, gain=0.3)
            place(out, beep(f * 2, 0.05), at, gain=0.05)  # 上にうすく重ねて、耳に刺さる明るさ
    out = reverb(out, wet=0.08, size=0.5, damp=9000)
    return finish(out, peak_db=-7.0, fade=0.12)


def recovered():
    """「シュッ…ポロロン↑」: 熱が抜ける短い息のあと、明るい分散和音で「また撃てる！」。"""
    out = buf(1.2)
    place(out, noise_band(0.22, 5000, 1500, 3.0, 0.01, 0.08), 0.0, gain=0.10)
    place(out, glide(1600, 900, 0.12, 0.002, 0.05, curve=1.2), 0.0, gain=0.12)
    for i, nm in enumerate(("G5", "B5", "D6", "G6")):
        place(out, bell(note(nm), 0.9, 0.22, bright=0.9), 0.10 + i * 0.055, pan=-0.3 + i * 0.2, gain=0.30)
    place(out, bell(note("D7"), 0.6, 0.15, bright=0.3), 0.30, gain=0.12)
    out = reverb(out, wet=0.22, size=0.9, damp=6500)
    return finish(out, peak_db=-6.0, fade=0.3)


# ================================================================== ボスのフィナーレ
def finale_start_a():
    """A「ギュイイン…ジャーン！」: 上がっていく音で引っぱって、大きな和音を一発。"""
    out = buf(3.2)
    # 0〜0.6秒: 駆け上がる2本の音＋だんだん速くなる泡
    place(out, glide(180, 1200, 0.62, 0.3, 10.0, curve=2.2), 0.0, pan=-0.2, gain=0.18)
    place(out, glide(270, 1800, 0.62, 0.3, 10.0, curve=2.2), 0.0, pan=0.2, gain=0.12)
    for i in range(14):
        u = i / 13
        place(out, bubble(700 + 1300 * u), 0.62 * (1 - (1 - u) ** 1.7), pan=rng.uniform(-0.6, 0.6), gain=0.06 + 0.05 * u)
    # 0.62秒: ジャーン
    at = 0.62
    place(out, kick(160, 38, 0.7, 0.3), at, gain=0.9)
    place(out, click(), at, gain=0.3)
    body = power_body(1.6, 0.6, 0.18)
    place(out, body, at, pan=-0.15, gain=0.36)
    place(out, body, at + 0.012, pan=0.15, gain=0.36)
    bells(out, ["G4", "D5", "G5", "C6", "D6", "G6", "D7"], at, 0.28, 0.75, step=0.008, bright=0.9, sec=2.5,
          pans=[0, -0.4, 0.4, -0.6, 0.6, -0.2, 0.2])
    sparkle(out, ["G7", "D8", "A7", "E7", "B7", "G7"], at + 0.15, 0.06, 0.14)
    out = reverb(out, wet=0.32, size=1.25)
    return finish(out, peak_db=-2.0, fade=0.5)


def finale_start_b():
    """B「ドクン、ドクン、ドォン！キラーン」: 鼓動 2 回で溜めて、3 回目で開く。"""
    out = buf(3.0)
    for at, g in ((0.0, 0.55), (0.32, 0.65)):
        place(out, kick(95, 38, 0.35, 0.10, drive=1.6), at, gain=g)
        place(out, kick(80, 35, 0.3, 0.08, drive=1.4), at + 0.11, gain=g * 0.6)
    place(out, pad(["G3", "D4"], 0.75, 0.6, 0.05), 0.0, gain=0.25)  # 鼓動の後ろの低いうなり
    at = 0.78
    place(out, kick(170, 36, 0.8, 0.32), at, gain=1.0)
    place(out, click(1800, 400), at, gain=0.3)
    for i, nm in enumerate(("G4", "D5", "G5", "D6", "G6", "D7", "G7")):
        place(out, bell(note(nm), 2.2, 0.7, bright=0.8), at + i * 0.035, pan=-0.6 + i * 0.2, gain=0.3 * (1 - i * 0.07))
    sparkle(out, ["D8", "A7", "G7", "E7", "D7"], at + 0.28, 0.05, 0.12)
    out = reverb(out, wet=0.30, size=1.2)
    return finish(out, peak_db=-2.0, fade=0.5)


def gauge_full():
    """「キュイン☆」: 1 人のゲージ満タン。4 人ぶん重なってもうるさくないよう短く・軽く。"""
    out = buf(1.0)
    place(out, glide(600, 2400, 0.14, 0.004, 0.08, curve=1.6), 0.0, gain=0.30)
    bells(out, ["D6", "G6", "D7"], 0.12, 0.30, 0.28, step=0.02, bright=0.9, pans=[0, -0.3, 0.3])
    place(out, bell(note("G7"), 0.5, 0.12, bright=0.2), 0.18, gain=0.12)
    out = reverb(out, wet=0.2, size=0.9, damp=6500)
    return finish(out, peak_db=-6.0, fade=0.3)


MERGE_SEC = 1.85  # BossDefinition.MergeToHitSeconds: この長さのあとに合体ビームが当たる


def merge():
    """4 人ぶんのバラバラな音が、1.85 秒かけて 1 つの G に集まっていく（＝ビームが 1 点に集まる）。"""
    total = MERGE_SEC + 0.05
    out = buf(total)
    n = int(SR * MERGE_SEC)
    t = t_of(n)
    u = t / MERGE_SEC
    k = u ** 2.2  # 最後にぐっと寄る
    starts = [note("C4"), note("E4"), note("A4"), note("F5")]
    ends = [note("G4"), note("G4"), note("G5"), note("G5")]
    pans = [-0.8, -0.3, 0.3, 0.8]
    swell = (0.25 + 0.75 * u ** 1.5)
    trem_rate = 4 + 26 * u ** 2
    trem = 0.75 + 0.25 * np.sin(2 * np.pi * np.cumsum(trem_rate) / SR)
    for f0, f1, p in zip(starts, ends, pans):
        fr = f0 * (f1 / f0) ** k
        s = (np.sin(2 * np.pi * np.cumsum(fr) / SR) + 0.25 * np.sin(4 * np.pi * np.cumsum(fr) / SR)) * swell * trem
        place(out, s, 0.0, pan=p * (1 - k), gain=0.13)
    # 低い土台がだんだん出てくる
    place(out, np.sin(2 * np.pi * note("G2") * t) * u ** 2.5, 0.0, gain=0.25)
    # 上がっていく風（細い帯域だけ）
    place(out, noise_band(MERGE_SEC, 800, 7000, 4.0, MERGE_SEC * 0.9, 10.0, curve=2.0), 0.0, gain=0.05)
    # だんだん速くなるキラキラ
    tt, i = 0.15, 0
    pent = ["G6", "A6", "B6", "D7", "E7", "G7", "A7", "B7", "D8"]
    while tt < MERGE_SEC - 0.04:
        place(out, bell(note(pent[min(len(pent) - 1, int(tt / MERGE_SEC * len(pent)))]), 0.3, 0.06, bright=0.3),
              tt, pan=rng.uniform(-0.8, 0.8), gain=0.05 + 0.08 * tt / MERGE_SEC)
        tt += 0.16 * (1 - tt / MERGE_SEC) ** 1.3 + 0.025
        i += 1
    out = reverb(out, wet=0.2, size=1.0)
    return finish(out, peak_db=-4.0, fade=0.05)


def finale_hit_a():
    """A「ズドォォン！キラキラ…」: 一番大きい音。重い芯＋大きなベルの和音＋泡が一斉にはじける。"""
    out = buf(3.6)
    place(out, kick(150, 30, 1.0, 0.45, drive=2.6), 0.0, gain=1.0)
    place(out, click(2200, 300, 0.03), 0.0, gain=0.4)
    # 爆発の厚み（こもらせたノイズを少しだけ）
    place(out, onepole_lp(rng.standard_normal(int(SR * 0.8)), 900) * env_ad(int(SR * 0.8), 0.003, 0.18), 0.0, gain=0.9)
    body = power_body(1.8, 0.7, 0.25)
    place(out, body, 0.0, pan=-0.2, gain=0.38)
    place(out, body, 0.015, pan=0.2, gain=0.38)
    bells(out, ["G4", "D5", "G5", "C6", "D6", "G6", "C7", "D7", "G7"], 0.02, 0.26, 0.95, step=0.01, bright=0.9,
          sec=3.4, pans=[0, -0.5, 0.5, -0.7, 0.7, -0.3, 0.3, -0.6, 0.6])
    sparkle(out, ["G7", "A7", "D8", "B7", "E7", "G7", "D8", "A7", "E8", "B7", "G7"], 0.2, 0.05, 0.16)
    bubbles(out, 26, 0.08, 0.9, 0.06, lo=900, hi=2200)
    out = reverb(out, wet=0.36, size=1.35)
    return finish(out, peak_db=-1.0, fade=0.6)


def finale_hit_b():
    """B「バキィィン！」: ガラスが一斉に砕けるような高い音の雨＋重い芯。A より鋭い。"""
    out = buf(3.6)
    place(out, kick(140, 30, 1.0, 0.42, drive=2.6), 0.0, gain=1.0)
    place(out, click(3000, 500, 0.025), 0.0, gain=0.45)
    # 砕け散る: 少しずれた高音のベルを 0.4 秒にばらまく（だんだんまばらに）
    for i in range(46):
        u = (i / 45) ** 1.8
        f = rng.uniform(2600, 8200)
        part = bell(f, 0.5, rng.uniform(0.05, 0.14), bright=0.5)
        place(out, part, 0.005 + u * 0.45, pan=rng.uniform(-0.9, 0.9), gain=0.10 * (1 - 0.6 * u))
    bells(out, ["G4", "D5", "G5", "D6", "G6", "D7"], 0.03, 0.28, 1.0, step=0.006, bright=1.0, sec=3.4,
          pans=[0, -0.5, 0.5, -0.3, 0.3, 0])
    sparkle(out, ["D8", "G7", "A7", "E8", "D8", "B7"], 0.45, 0.07, 0.12)
    out = reverb(out, wet=0.38, size=1.35, damp=6500)
    return finish(out, peak_db=-1.0, fade=0.6)


def defeat_a():
    """A ファンファーレ: ベルが G の和音を駆け上がって、最後に大きく鳴る「やったー！」。"""
    out = buf(3.4)
    arp = ["G4", "B4", "D5", "G5", "B5", "D6"]
    for i, nm in enumerate(arp):
        place(out, bell(note(nm), 1.0, 0.25, bright=0.9), i * 0.075, pan=-0.5 + i * 0.2, gain=0.30)
    at = len(arp) * 0.075 + 0.05
    place(out, kick(170, 40, 0.5, 0.2), at, gain=0.7)
    bells(out, ["G4", "B4", "D5", "G5", "B5", "D6", "G6", "D7"], at, 0.26, 0.85, step=0.012, bright=0.9, sec=2.9,
          pans=[0, -0.5, 0.5, -0.3, 0.3, -0.7, 0.7, 0])
    place(out, pad(["G4", "B4", "D5", "G5"], 2.4, 0.15, 1.6, shimmer=6.0), at, gain=0.25)
    sparkle(out, ["G7", "B7", "D8", "G7", "A7", "E8", "D8"], at + 0.15, 0.07, 0.15)
    bubbles(out, 14, at, 0.8, 0.05)
    out = reverb(out, wet=0.32, size=1.25)
    return finish(out, peak_db=-2.0, fade=0.6)


def defeat_b():
    """B 泡の大噴出: ぷちぷちが一気に吹き上がり、やわらかい和音「ポワァーン」で包む。"""
    out = buf(3.4)
    n_b = 70
    for i in range(n_b):
        u = i / (n_b - 1)
        t = 0.9 * (u ** 1.4) + rng.uniform(0, 0.02)
        place(out, bubble(600 + 2200 * u + rng.uniform(-150, 150), 0.05 + 0.03 * rng.uniform()), t,
              pan=rng.uniform(-0.9, 0.9), gain=0.09 * (0.5 + u))
    place(out, glide(200, 1600, 0.9, 0.5, 10.0, curve=2.0), 0.0, gain=0.10)
    at = 0.9
    place(out, kick(150, 40, 0.5, 0.18, drive=1.6), at, gain=0.6)
    place(out, pad(["G3", "D4", "G4", "B4", "D5", "G5"], 2.5, 0.04, 1.9, shimmer=4.0, depth=0.1), at, gain=0.55)
    bells(out, ["G5", "B5", "D6", "G6"], at, 0.24, 0.8, step=0.03, bright=0.8, sec=2.4)
    sparkle(out, ["D8", "B7", "G7", "E7", "D7"], at + 0.1, 0.08, 0.13)
    out = reverb(out, wet=0.35, size=1.3)
    return finish(out, peak_db=-2.0, fade=0.6)


# ================================================================== ボスの大技（ピンチと逆転）
def tongue_grab():
    """「ベチャッ…ギュゥゥ」: 舌が張りつく湿った音＋下がっていく重い音＋ぶつかる低い和音で「まずい！」。"""
    out = buf(1.5)
    slap = noise_band(0.12, 1400, 500, 1.4, 0.001, 0.025)
    place(out, slap, 0.0, gain=0.55)
    place(out, kick(120, 45, 0.35, 0.10, drive=2.0), 0.0, gain=0.75)
    # ぐにゅっと引っぱる: 震えながら下がる音
    n = int(SR * 0.7)
    t = t_of(n)
    fr = sweep(340, 140, 0.7, curve=1.5, shape="pow") * (1 + 0.04 * np.sin(2 * np.pi * 22 * t))
    pull = np.tanh(osc(fr) * 1.8) * env_ad(n, 0.04, 0.3)
    place(out, svf_bp(pull, 700, q=0.8), 0.06, gain=0.5)
    # 不安な低い和音（E♭ と A のぶつかる音）
    place(out, pad(["D#3", "A3", "D#4"], 1.2, 0.08, 0.6, shimmer=7.0, depth=0.3), 0.05, gain=0.35)
    out = reverb(out, wet=0.2, size=0.9, damp=3500)
    return finish(out, peak_db=-3.0, fade=0.3)


def tug_win():
    """「プチンッ！シャララン」: 舌がちぎれる軽いはじけ＋明るく駆け上がる和音。"""
    out = buf(1.7)
    place(out, click(4000, 800, 0.015), 0.0, gain=0.5)
    place(out, glide(2200, 380, 0.09, 0.001, 0.05, curve=2.5, shape="exp"), 0.0, gain=0.4)
    place(out, kick(200, 60, 0.25, 0.07, drive=1.5), 0.01, gain=0.6)
    for i, nm in enumerate(("G5", "B5", "D6", "G6", "B6", "D7")):
        place(out, bell(note(nm), 1.3, 0.35, bright=0.9), 0.06 + i * 0.045, pan=-0.5 + i * 0.2, gain=0.28)
    sparkle(out, ["G7", "D8", "B7", "E8"], 0.3, 0.06, 0.12)
    bubbles(out, 10, 0.03, 0.4, 0.06)
    out = reverb(out, wet=0.26, size=1.1)
    return finish(out, peak_db=-3.0, fade=0.4)


def tug_lose():
    """「ズズーン…↓」: 重い芯＋がっかりと下がる音＋短調のベル（Cマイナー）。"""
    out = buf(1.9)
    place(out, kick(120, 32, 0.8, 0.32, drive=2.2), 0.0, gain=0.9)
    place(out, onepole_lp(rng.standard_normal(int(SR * 0.5)), 600) * env_ad(int(SR * 0.5), 0.003, 0.12), 0.0, gain=0.6)
    place(out, glide(620, 160, 0.75, 0.01, 0.35, curve=1.3), 0.05, gain=0.22)
    for i, nm in enumerate(("D#5", "C5", "G4")):
        place(out, bell(note(nm), 1.4, 0.45, bright=0.5), 0.12 + i * 0.16, pan=(0.3, -0.3, 0.0)[i], gain=0.24)
    place(out, pad(["C3", "G3", "D#4"], 1.5, 0.1, 1.0, shimmer=3.0, depth=0.2), 0.08, gain=0.22)
    out = reverb(out, wet=0.24, size=1.1, damp=3500)
    return finish(out, peak_db=-3.0, fade=0.45)


def _metal(f, sec, decay):
    """金属っぽい（倍音がずれた）ベル。"""
    n = int(SR * sec)
    t = t_of(n)
    s = np.zeros(n)
    for mul, amp, dk in ((1.0, 1.0, 1.0), (2.76, 0.5, 0.7), (5.40, 0.25, 0.45), (8.93, 0.12, 0.3)):
        if f * mul < SR / 2.2:
            s += amp * np.sin(2 * np.pi * f * mul * t + rng.uniform(0, 6.28)) * np.exp(-t / (decay * dk))
    return s * np.clip(t / 0.002, 0, 1)


def mirror_appear():
    """「シャキーン」: 下から鋭く上がる音＋鏡のきらめき（金属っぽいベルがふるえる）。"""
    out = buf(1.3)
    place(out, glide(700, 5200, 0.13, 0.004, 0.09, curve=1.7), 0.0, gain=0.28)
    place(out, noise_band(0.16, 2000, 9000, 6.0, 0.03, 0.05), 0.0, gain=0.08)
    n = int(SR * 1.1)
    t = t_of(n)
    trem = 0.7 + 0.3 * np.sin(2 * np.pi * 11 * t)
    for i, (nm, p) in enumerate((("E6", -0.3), ("B6", 0.3), ("E7", 0.0))):
        place(out, _metal(note(nm), 1.1, 0.35) * trem, 0.12 + i * 0.02, pan=p, gain=0.20)
    place(out, bell(note("B7"), 0.5, 0.1, bright=0.2), 0.16, gain=0.12)
    out = reverb(out, wet=0.25, size=1.0, damp=7500)
    return finish(out, peak_db=-4.0, fade=0.3)


def mirror_reflect_a():
    """A「キン」: 短い澄んだ金属音だけ。何度も鳴るので小さく・短く。"""
    out = buf(0.45)
    place(out, _metal(note("G7") * 0.5, 0.4, 0.07), 0.0, gain=0.5)
    place(out, bell(note("D7"), 0.4, 0.06, bright=0.3), 0.0, pan=0.2, gain=0.3)
    out = reverb(out, wet=0.15, size=0.6, damp=8000)
    return finish(out, peak_db=-8.0, fade=0.15)


def mirror_reflect_b():
    """B「ピュイン」: はね返って向きが変わる感じ（上がってすぐ下がる）＋小さな「キン」。"""
    out = buf(0.5)
    n = int(SR * 0.14)
    t = t_of(n)
    fr = 1900 + 1500 * np.sin(np.pi * t / 0.14)
    place(out, osc(fr) * env_ad(n, 0.002, 0.06), 0.0, gain=0.35)
    place(out, _metal(note("D7") * 0.5, 0.35, 0.06), 0.0, pan=-0.2, gain=0.3)
    out = reverb(out, wet=0.15, size=0.6, damp=8000)
    return finish(out, peak_db=-8.0, fade=0.15)


# ================================================================== 青スキルの渦
def vortex_burst_a():
    """A「ゴポッ…ヒュルルルン」: 泡が湧いて、ぐるっと回りながら渦が生まれる（音が左右を一周する）。"""
    out = buf(1.6)
    place(out, glide(140, 420, 0.09, 0.003, 0.05, curve=1.5), 0.0, gain=0.6)  # ゴポッ
    place(out, kick(110, 45, 0.25, 0.07, drive=1.3), 0.0, gain=0.45)
    n = int(SR * 0.9)
    t = t_of(n)
    center = sweep(1800, 700, 0.9, curve=2.0)
    fr = center * (1 + 0.18 * np.sin(2 * np.pi * np.cumsum(sweep(9, 3, 0.9, curve=1.5)) / SR))
    swirl = osc(fr) * env_ad(n, 0.03, 0.35)
    ang = 2 * np.pi * np.cumsum(sweep(3.0, 1.0, 0.9, curve=1.5)) / SR
    i0 = int(0.06 * SR)
    seg = min(n, len(out) - i0)
    out[i0:i0 + seg, 0] += swirl[:seg] * 0.22 * (0.5 + 0.5 * np.cos(ang[:seg]))
    out[i0:i0 + seg, 1] += swirl[:seg] * 0.22 * (0.5 - 0.5 * np.cos(ang[:seg]))
    bells(out, ["D5", "G5", "D6"], 0.10, 0.20, 0.55, step=0.03, bright=0.7, sec=1.4)
    bubbles(out, 16, 0.02, 0.6, 0.07, lo=600, hi=1500)
    out = reverb(out, wet=0.3, size=1.1, damp=5000)
    return finish(out, peak_db=-3.0, fade=0.35)


def vortex_burst_b():
    """B「ポロロロロン」: ハープを上から下へなでるように、澄んだベルが渦を描いて落ちていく。"""
    out = buf(1.7)
    place(out, kick(130, 45, 0.3, 0.09, drive=1.4), 0.0, gain=0.5)
    gl = ["G7", "D7", "B6", "G6", "D6", "B5", "G5", "D5", "B4", "G4"]
    for i, nm in enumerate(gl):
        ang = i * 0.8
        place(out, bell(note(nm), 1.2, 0.35, bright=0.7), 0.02 + i * 0.04, pan=0.8 * np.sin(ang), gain=0.22)
    place(out, pad(["G4", "D5", "G5"], 1.3, 0.25, 0.8, shimmer=3.0, depth=0.3), 0.2, gain=0.22)
    bubbles(out, 10, 0.1, 0.6, 0.05)
    out = reverb(out, wet=0.32, size=1.15)
    return finish(out, peak_db=-3.0, fade=0.4)


LOOP_SEC = 4.0  # 渦の間のループ 1 周の長さ（スキルは 5 秒続く）


def _loop_from(render):
    """3 周ぶん作ってリバーブをかけ、まん中の 1 周を切り出す → 継ぎ目なしでつながる。"""
    n = int(SR * LOOP_SEC)
    one = render(n)
    x = np.vstack([one, one, one])
    x = reverb(x, wet=0.3, size=1.1)
    y = x[n:2 * n]
    y = y - y.mean(0)
    return y


def vortex_loop_a():
    """A「ふわぁ…」: やわらかい G の和音が、左右をゆっくり回り続ける。目立たない背景の音。"""

    def render(n):
        t = t_of(n)
        x = np.zeros((n, 2))
        # ループの長さで割り切れる周波数だけ使う（継ぎ目でずれない）
        def f_of(nm):
            return round(note(nm) * LOOP_SEC) / LOOP_SEC
        voices = [("G4", 0.5, 0.0), ("D5", 0.35, 1.6), ("G5", 0.3, 3.1), ("B5", 0.12, 4.4), ("D6", 0.15, 5.0)]
        for nm, a, ph in voices:
            f = f_of(nm)
            s = np.sin(2 * np.pi * f * t + ph) + 0.4 * np.sin(2 * np.pi * (f + 1 / LOOP_SEC) * t + ph * 2)
            amp = 0.7 + 0.3 * np.sin(2 * np.pi * t / LOOP_SEC * 2 + ph)
            ang = 2 * np.pi * t / LOOP_SEC * 2 + ph  # 4 秒で 2 周
            x[:, 0] += a * s * amp * (0.5 + 0.5 * np.cos(ang))
            x[:, 1] += a * s * amp * (0.5 - 0.5 * np.cos(ang))
        # たまに高いきらめき（ループ内の決まった場所）
        for at, nm in ((0.4, "G7"), (1.5, "D7"), (2.3, "B7"), (3.4, "D8")):
            b = bell(note(nm), 0.8, 0.18, bright=0.3)
            i = int(at * SR)
            m = min(len(b), n - i)
            x[i:i + m, :] += (b[:m] * 0.08)[:, None]
            if m < len(b):
                x[:len(b) - m, :] += (b[m:] * 0.08)[:, None]
        return x * 0.18

    return _norm(_loop_from(render), -12.0)


def vortex_loop_b():
    """B「こぽこぽ…」: 小さな泡がまばらにはじけながら、ぐるぐる回る。低いうなりがほんの少し。"""

    def render(n):
        t = t_of(n)
        x = np.zeros((n, 2))
        hum_f = round(note("G3") * LOOP_SEC) / LOOP_SEC
        hum = np.sin(2 * np.pi * hum_f * t) * (0.6 + 0.4 * np.sin(2 * np.pi * t / LOOP_SEC * 4))
        x += (hum * 0.12)[:, None]
        r = np.random.default_rng(77)
        for k in range(26):
            at = (k + r.uniform(0, 0.8)) * LOOP_SEC / 26
            ang = 2 * np.pi * at / LOOP_SEC * 2
            b = bubble(r.uniform(700, 1700), 0.05 + 0.04 * r.uniform())
            i = int(at * SR)
            m = min(len(b), n - i)
            g = 0.25 * r.uniform(0.5, 1.0)
            for ch, pan in ((0, 0.5 + 0.5 * np.cos(ang)), (1, 0.5 - 0.5 * np.cos(ang))):
                x[i:i + m, ch] += b[:m] * g * pan
                if m < len(b):
                    x[:len(b) - m, ch] += b[m:] * g * pan
        return x

    return _norm(_loop_from(render), -12.0)


def _norm(x, peak_db):
    return x * (10 ** (peak_db / 20) / np.abs(x).max())


# ================================================================== 緑スキル
def pillar_a():
    """A「ファァァン」: 空から光が差すような、高いやわらかい和音がふくらむ＋上から降るキラキラ。"""
    out = buf(2.4)
    place(out, pad(["G5", "D6", "G6", "B6", "D7"], 2.2, 0.35, 1.2, detune=0.006, shimmer=6.5, depth=0.2), 0.0,
          gain=0.55)
    place(out, pad(["G4", "D5"], 2.0, 0.5, 1.0, shimmer=3.0, depth=0.1), 0.05, gain=0.3)
    sparkle(out, ["G8", "D8", "B7", "G7", "D7", "B6", "G6"], 0.1, 0.09, 0.14, decay=0.25)
    out = reverb(out, wet=0.38, size=1.3)
    return finish(out, peak_db=-4.0, fade=0.5)


def pillar_b():
    """B「シュイーン」: 光の柱が下から一気に立ち上がる（上がる音）→ 澄んだ和音が残る。"""
    out = buf(2.2)
    place(out, glide(300, 2000, 0.38, 0.01, 0.25, curve=1.6), 0.0, gain=0.26)
    place(out, glide(450, 3000, 0.38, 0.01, 0.25, curve=1.6), 0.0, pan=0.3, gain=0.12)
    place(out, noise_band(0.4, 1000, 8000, 5.0, 0.3, 0.08), 0.0, gain=0.06)
    bells(out, ["G5", "D6", "G6", "D7"], 0.34, 0.26, 0.7, step=0.02, bright=0.8, sec=1.8)
    place(out, pad(["G5", "D6", "G6"], 1.6, 0.1, 1.0, shimmer=6.0, depth=0.2), 0.34, gain=0.3)
    sparkle(out, ["D8", "G7", "B7"], 0.45, 0.08, 0.1)
    out = reverb(out, wet=0.32, size=1.2)
    return finish(out, peak_db=-4.0, fade=0.45)


def mint_land():
    """「ドンッ！シャララ」: ミントが降り立つ重い着地＋すっきりした（ミントらしい）高い和音。"""
    out = buf(2.0)
    place(out, kick(160, 36, 0.7, 0.28, drive=2.4), 0.0, gain=1.0)
    place(out, click(1800, 350), 0.0, gain=0.35)
    place(out, onepole_lp(rng.standard_normal(int(SR * 0.4)), 700) * env_ad(int(SR * 0.4), 0.002, 0.08), 0.0, gain=0.5)
    body = power_body(0.8, 0.25, 0.08)
    place(out, body, 0.0, pan=-0.12, gain=0.3)
    place(out, body, 0.01, pan=0.12, gain=0.3)
    bells(out, ["D6", "G6", "A6", "D7", "E7"], 0.03, 0.24, 0.5, step=0.015, bright=1.0, sec=1.8,
          pans=[0, -0.4, 0.4, -0.2, 0.2])
    sparkle(out, ["A7", "E8", "D8", "A7", "E7"], 0.18, 0.05, 0.12)
    out = reverb(out, wet=0.28, size=1.1)
    return finish(out, peak_db=-2.0, fade=0.45)


SOUNDS = [
    ("HeatWarning_A", heat_warning_a), ("HeatWarning_B", heat_warning_b),
    ("HeatWarning_C", heat_warning_c), ("HeatWarning_D", heat_warning_d), ("HeatRecovered", recovered),
    ("BossFinaleStart_A", finale_start_a), ("BossFinaleStart_B", finale_start_b),
    ("BossGaugeFull", gauge_full), ("BossMerge", merge),
    ("BossFinaleHit_A", finale_hit_a), ("BossFinaleHit_B", finale_hit_b),
    ("BossDefeat_A", defeat_a), ("BossDefeat_B", defeat_b),
    ("BossTongueGrab", tongue_grab), ("BossTugWin", tug_win), ("BossTugLose", tug_lose),
    ("BossMirrorAppear", mirror_appear), ("BossMirrorReflect_A", mirror_reflect_a),
    ("BossMirrorReflect_B", mirror_reflect_b),
    ("SkillBlueVortexBurst_A", vortex_burst_a), ("SkillBlueVortexBurst_B", vortex_burst_b),
    ("SkillBlueVortexLoop_A", vortex_loop_a), ("SkillBlueVortexLoop_B", vortex_loop_b),
    ("SkillGreenPillar_A", pillar_a), ("SkillGreenPillar_B", pillar_b), ("SkillGreenLand", mint_land),
]

if __name__ == "__main__":
    dst = sys.argv[1]
    only = sys.argv[2:]
    os.makedirs(dst, exist_ok=True)
    for name, fn in SOUNDS:
        if only and name not in only:
            continue
        write(os.path.join(dst, name + ".wav"), fn())
        print("ok", name)
