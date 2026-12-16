"""作り直し（2026-12-16）: 合体ビーム命中・ボス撃破・熱の音（ループ）。

ユーザーの声:
  ・命中と撃破は「明るすぎる・気持ちよさがない・とどめの大技感がない」→ ベルの明るい和音をやめ、
    重い低音・爆発の厚み・余韻のうなりで「決まった！」を作る。和音は 3 度を抜いた G の 5 度（パワーコード）だけ。
  ・熱は 1 回鳴らす警告ではなく、熱 6 割あたりから「だんだん熱くなっていく」続く音。
    ゲームは熱いほど再生の高さ（ピッチ）と音量を上げるので、ここではループの素材を作る。

ゲームでの時間（むしば大王）: 命中 → 0.3 秒止め → 0.16 秒ごとに小爆発 7 回 → 命中から 1.68 秒で大爆発（撃破の音）。

使い方: python finale_heat_v2_synth.py <出力フォルダ>
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from missing_se_synth import (SR, bell, buf, env_ad, finish, glide, kick, note, onepole_lp, osc, place,  # noqa: E402
                              reverb, sweep, t_of, write, beep, square, bubble)

rng = np.random.default_rng(20261216)

HIT_TO_BURST = 0.3 + 1.38  # 止め + スロー = 命中から大爆発まで
HITSTOP = 0.3


# ------------------------------------------------------------------ 部品
def lp_var(x, fc):
    """時間で変わるローパス（fc は配列）。"""
    fc = np.broadcast_to(np.asarray(fc, float), x.shape)
    a = np.exp(-2 * np.pi * np.minimum(fc, SR / 2.5) / SR)
    y = np.zeros_like(x)
    z = 0.0
    for i in range(len(x)):
        z = (1 - a[i]) * x[i] + a[i] * z
        y[i] = z
    return y


def brown(n):
    """低い所の多いノイズ（爆発・地鳴りの素）。"""
    w = rng.standard_normal(n)
    b = np.cumsum(w)
    b -= onepole_lp(b, 8.0)  # ゆっくりしたずれを取る
    return b / (np.abs(b).max() + 1e-9)


def saw(f, sec, detune=0.0):
    n = int(SR * sec)
    t = t_of(n)
    s = np.zeros(n)
    k = 1
    while f * k < SR / 2.4 and k < 60:
        s += np.sin(2 * np.pi * f * (1 + detune) * k * t) / k
        k += 1
    return s * 0.6


def sub_drop(f0, f1, sec, decay):
    fr = sweep(f0, f1, sec, curve=3.0)
    return osc(fr) * env_ad(len(fr), 0.003, decay)


def blast(sec, f_hi, f_lo, decay, attack=0.002, curve=4.0):
    """爆風: 明るい所から一気にこもっていくノイズ。"""
    n = int(SR * sec)
    nz = rng.standard_normal(n) * 0.6 + brown(n) * 1.4
    fc = f_lo + (f_hi - f_lo) * np.exp(-t_of(n) * curve)
    return lp_var(nz, fc) * env_ad(n, attack, decay)


def crackle(sec, rate, gain_env=None, lo=1500, hi=5000):
    """パチパチ（破片・火花）。短い粒をばらまく。"""
    out = np.zeros(int(SR * sec))
    t = 0.0
    while t < sec:
        g = 1.0 if gain_env is None else gain_env(t / sec)
        m = int(SR * rng.uniform(0.002, 0.008))
        grain = rng.standard_normal(m) * np.exp(-np.arange(m) / (m * 0.3))
        grain = onepole_lp(grain, rng.uniform(lo, hi))
        i = int(t * SR)
        out[i:i + m] += grain[:len(out) - i] * g * rng.uniform(0.3, 1.0)
        t += rng.exponential(1.0 / rate)
    return out


def power_chord(root, sec, attack, release, cut0, cut1, drive=1.8, cut_curve=2.0):
    """重いパワーコード（root・5 度・オクターブのノコギリ波。こもった所から開く）。"""
    n = int(SR * sec)
    t = t_of(n)
    s = np.zeros(n)
    for mul, a in ((1.0, 1.0), (1.5, 0.8), (2.0, 0.6), (0.5, 0.7)):
        for det in (-0.006, 0.0, 0.006):
            s += a * saw(root * mul, sec, det)
    s = np.tanh(s * drive / 6)
    u = t / sec
    fc = cut0 + (cut1 - cut0) * (1 - np.exp(-u * 4 * cut_curve)) / (1 - np.exp(-4 * cut_curve))
    s = lp_var(s, fc)
    env = np.clip(t / attack, 0, 1) * np.clip((sec - t) / release, 0, 1) ** 1.5
    return s * env


def glue(x, drive=1.6):
    """全体をまとめて押し出す（やわらかいコンプ＋飽和）。"""
    return np.tanh(x * drive) / np.tanh(drive)


def slow_fade(x, sec):
    n = int(SR * sec)
    x[-n:] *= np.linspace(1, 0, n)[:, None] ** 2
    return x


# ================================================================== 合体ビーム命中（3 案）
def hit_a():
    """A「ドゴォン…ゴゴゴゴ↑」: 重い一撃のあと、地鳴りがだんだん高く・強くなって大爆発（撃破）へつなぐ。"""
    total = HIT_TO_BURST + 0.15
    out = buf(total)
    place(out, np.tanh(sub_drop(95, 28, 1.6, 0.55) * 2.4), 0.0, gain=0.9)
    place(out, kick(160, 40, 0.5, 0.15, drive=3.0), 0.0, gain=0.8)
    place(out, blast(1.0, 6000, 180, 0.22), 0.0, gain=0.9)
    # 地鳴り: 低いノイズ＋G1 のうなり。スローの間ずっと、少しずつ上がって大きくなる
    n = int(SR * (total - 0.05))
    t = t_of(n)
    u = np.clip((t - 0.15) / (HIT_TO_BURST - 0.15), 0, 1)
    rumble = lp_var(brown(n), 120 + 900 * u ** 2) * (0.25 + 0.75 * u ** 1.5)
    place(out, rumble, 0.05, pan=-0.1, gain=0.55)
    place(out, lp_var(brown(n), 140 + 900 * u ** 2) * (0.25 + 0.75 * u ** 1.5), 0.05, pan=0.1, gain=0.55)
    fr = note("G1") * (1 + 1.0 * u ** 2.2)
    drone = np.tanh(np.sin(2 * np.pi * np.cumsum(fr) / SR) * 2.0 + 0.5 * np.sin(4 * np.pi * np.cumsum(fr) / SR))
    place(out, drone * (0.15 + 0.85 * u ** 1.6) * (0.8 + 0.2 * np.sin(2 * np.pi * (6 + 18 * u) * t)), 0.05, gain=0.35)
    place(out, crackle(total - 0.1, 25, lambda v: 0.3 + 0.7 * v), 0.05, gain=0.12)
    out = reverb(out, wet=0.22, size=1.3, damp=2500)
    x = glue(out, 1.4)
    x = slow_fade(x, 0.08)
    return x * (10 ** (-3.0 / 20) / np.abs(x).max())


def hit_b():
    """B「ギュバァン！ズドン…ジジジジ↑」: ビームが突き刺さる焼ける音＋一撃。スローの間、電気がバチバチ溜まっていく。"""
    total = HIT_TO_BURST + 0.15
    out = buf(total)
    # 突き刺さる: G と D のノコギリ波がうなる（短く）
    for f, p in ((note("G2"), -0.3), (note("D3"), 0.3), (note("G3"), 0.0)):
        s = saw(f, 0.5, 0.01) + saw(f, 0.5, -0.01)
        fm = 1 + 0.03 * np.sin(2 * np.pi * 37 * t_of(len(s)))
        s = np.tanh(s * fm * 2.5) * env_ad(len(s), 0.004, 0.16)
        place(out, lp_var(s, sweep(7000, 600, 0.5, curve=3.0)), 0.0, pan=p, gain=0.28)
    place(out, np.tanh(sub_drop(110, 30, 1.4, 0.5) * 2.5), 0.02, gain=0.9)
    place(out, kick(180, 45, 0.4, 0.12, drive=3.0), 0.02, gain=0.75)
    place(out, blast(0.8, 8000, 250, 0.15), 0.02, gain=0.7)
    # 溜まっていく電気: パチパチが密になり、低いうなりが上がる
    n = int(SR * (total - 0.1))
    t = t_of(n)
    u = np.clip((t - HITSTOP) / (HIT_TO_BURST - HITSTOP), 0, 1)
    place(out, crackle(total - 0.1, 30, lambda v: (np.clip((v * (total - 0.1) - HITSTOP) / (HIT_TO_BURST - HITSTOP), 0, 1) ** 1.3) + 0.05,
                       lo=2500, hi=8000), 0.1, gain=0.35)
    fr = note("G2") * (1 + 0.5 * u ** 2)
    buzz = np.tanh(np.sin(2 * np.pi * np.cumsum(fr) / SR) * 3.0) * u ** 1.4
    place(out, lp_var(buzz, 400 + 2500 * u), 0.1, gain=0.25)
    place(out, lp_var(brown(n), 150 + 500 * u) * (0.2 + 0.8 * u), 0.1, gain=0.4)
    out = reverb(out, wet=0.2, size=1.2, damp=3500)
    x = glue(out, 1.5)
    x = slow_fade(x, 0.08)
    return x * (10 ** (-3.0 / 20) / np.abs(x).max())


def hit_c():
    """C「ズドンッ！（シーン）…ゴォォォ↑」: 一撃のあと止めの 0.3 秒だけ音も止まり、逆回しのように吸い込む音がふくらんで大爆発へ。"""
    total = HIT_TO_BURST + 0.15
    out = buf(total)
    place(out, np.tanh(sub_drop(120, 32, 0.45, 0.14) * 3.0), 0.0, gain=1.0)
    place(out, kick(220, 50, 0.25, 0.06, drive=3.5), 0.0, gain=0.8)
    place(out, blast(0.25, 9000, 400, 0.05, curve=10.0), 0.0, gain=0.9)
    # 止めのあと: 吸い込む（逆回しの爆発のように、だんだん大きく・明るく）
    sec = HIT_TO_BURST - HITSTOP + 0.05
    n = int(SR * sec)
    t = t_of(n)
    u = t / sec
    suck = lp_var(rng.standard_normal(n) * 0.5 + brown(n), 200 + 5000 * u ** 3) * u ** 2.5
    place(out, suck, HITSTOP, pan=-0.15, gain=0.5)
    place(out, lp_var(rng.standard_normal(n) * 0.5 + brown(n), 200 + 5000 * u ** 3) * u ** 2.5, HITSTOP, pan=0.15, gain=0.5)
    fr = note("D2") * (1 + 1.0 * u ** 3)
    place(out, np.tanh(np.sin(2 * np.pi * np.cumsum(fr) / SR) * 2) * u ** 2, HITSTOP, gain=0.3)
    place(out, power_chord(note("G1"), sec, sec * 0.9, 0.02, 150, 1800), HITSTOP, gain=0.25)
    x = reverb(out, wet=0.15, size=1.0, damp=3000)
    # 止めの間は残響も切る（時間が止まった感じ）
    i0, i1 = int(0.12 * SR), int(HITSTOP * SR)
    x[i0:i1] *= np.linspace(1, 0.0, i1 - i0)[:, None] ** 4
    x = glue(x, 1.5)
    x = slow_fade(x, 0.05)
    return x * (10 ** (-3.0 / 20) / np.abs(x).max())


# ================================================================== 小爆発（7 回くり返す・空いている欄の提案）
def chain_pop():
    """「ボンッ」: 体のあちこちで続く小さな爆発。同じ音が 7 回鳴るので短く、少しこもらせる。"""
    out = buf(0.6)
    place(out, np.tanh(sub_drop(140, 45, 0.3, 0.08) * 2.5), 0.0, gain=0.8)
    place(out, blast(0.35, 4000, 250, 0.06), 0.0, gain=0.8)
    place(out, crackle(0.3, 60, lambda v: 1 - v), 0.01, gain=0.15)
    out = reverb(out, wet=0.15, size=0.8, damp=3000)
    x = glue(out, 1.5)
    return finish(x, peak_db=-6.0, fade=0.15)


# ================================================================== 撃破（3 案）
def defeat_a():
    """A「ズドォォォン…ゴロゴロ」: とても重い大爆発。腹に来る低音と、長い地鳴りと破片の余韻。"""
    out = buf(4.5)
    place(out, np.tanh(sub_drop(80, 24, 3.0, 1.1) * 2.6), 0.0, gain=1.0)
    place(out, kick(150, 35, 0.7, 0.25, drive=3.2), 0.0, gain=0.8)
    place(out, blast(3.0, 7000, 90, 0.65, curve=3.0), 0.0, pan=-0.2, gain=1.0)
    place(out, blast(3.0, 7000, 90, 0.65, curve=3.0), 0.01, pan=0.2, gain=1.0)
    place(out, crackle(3.5, 40, lambda v: (1 - v) ** 2), 0.05, gain=0.18)
    n = int(SR * 4.2)
    place(out, lp_var(brown(n), 90) * env_ad(n, 0.3, 1.4), 0.1, gain=0.5)
    place(out, power_chord(note("G1"), 3.2, 0.08, 2.4, 2500, 200, cut_curve=1.0), 0.0, gain=0.3)
    out = reverb(out, wet=0.3, size=1.4, damp=2500)
    x = glue(out, 1.6)
    x = slow_fade(x, 0.8)
    return x * (10 ** (-1.0 / 20) / np.abs(x).max())


def defeat_b():
    """B「ドォンッ！ジャーーン」: 大爆発のすぐあと、重く太い和音（パワーコード）が鳴り響く「決まった！」。"""
    out = buf(4.5)
    place(out, np.tanh(sub_drop(90, 28, 2.0, 0.7) * 2.6), 0.0, gain=0.9)
    place(out, kick(160, 38, 0.6, 0.22, drive=3.0), 0.0, gain=0.8)
    place(out, blast(2.0, 7000, 120, 0.35, curve=4.0), 0.0, pan=-0.2, gain=0.8)
    place(out, blast(2.0, 7000, 120, 0.35, curve=4.0), 0.01, pan=0.2, gain=0.8)
    # 決めの和音: G（G1・D2・G2・D3・G3）が、こもった所から開いて鳴り響く
    ch = power_chord(note("G1"), 3.9, 0.05, 2.6, 300, 3200, drive=2.2, cut_curve=1.5)
    place(out, ch, 0.08, pan=-0.15, gain=0.45)
    place(out, power_chord(note("G2"), 3.9, 0.06, 2.6, 300, 4000, drive=2.0, cut_curve=1.5), 0.09, pan=0.15, gain=0.35)
    # 上に、低めのベルを 1 つだけ（明るくしすぎない）
    place(out, bell(note("G4"), 3.0, 1.0, bright=0.5), 0.1, gain=0.12)
    place(out, crackle(2.5, 30, lambda v: (1 - v) ** 2), 0.05, gain=0.12)
    out = reverb(out, wet=0.35, size=1.4, damp=3500)
    x = glue(out, 1.5)
    x = slow_fade(x, 0.9)
    return x * (10 ** (-1.0 / 20) / np.abs(x).max())


def defeat_c():
    """C「バゴォォン！ブワァァ…」: 大爆発が、そのまま光る泡になってあふれ出す（画面の泡に合わせる）。泡は低めでこもらせる。"""
    out = buf(4.5)
    place(out, np.tanh(sub_drop(85, 26, 2.2, 0.8) * 2.6), 0.0, gain=1.0)
    place(out, kick(150, 36, 0.6, 0.22, drive=3.0), 0.0, gain=0.8)
    place(out, blast(2.2, 6000, 110, 0.45, curve=3.5), 0.0, pan=-0.2, gain=0.9)
    place(out, blast(2.2, 6000, 110, 0.45, curve=3.5), 0.01, pan=0.2, gain=0.9)
    # 泡があふれる: 低めの泡がたくさん、だんだん広がって消える
    for i in range(90):
        u = i / 89
        t = 0.12 + 1.6 * u ** 1.3 + rng.uniform(0, 0.03)
        b = bubble(rng.uniform(260, 700), 0.07 + 0.05 * rng.uniform())
        place(out, onepole_lp(b, 2500), t, pan=rng.uniform(-0.95, 0.95), gain=0.22 * (1 - 0.7 * u))
    # 泡の下で鳴る、太くやわらかい和音（G の 5 度）
    place(out, power_chord(note("G1"), 3.6, 0.3, 2.4, 200, 1400, drive=1.4), 0.1, gain=0.3)
    n = int(SR * 3.5)
    place(out, lp_var(brown(n), 100) * env_ad(n, 0.2, 1.0), 0.1, gain=0.4)
    out = reverb(out, wet=0.35, size=1.4, damp=3000)
    x = glue(out, 1.5)
    x = slow_fade(x, 0.8)
    return x * (10 ** (-1.0 / 20) / np.abs(x).max())


# ================================================================== 熱の音（ループ・3 案）
HEAT_LOOP_SEC = 2.0


def _loop(render, sec, peak_db, wet=0.12):
    n = int(SR * sec)
    one = render(n)
    x = np.vstack([one, one, one])
    if wet > 0:
        x = reverb(x, wet=wet, size=0.6, damp=7000)
    y = x[n:2 * n]
    y = y - y.mean(0)
    return y * (10 ** (peak_db / 20) / np.abs(y).max())


def lp_loop(x, fc):
    """ループ用のローパス（3 周ぶん通してまん中を使う → 頭と終わりがつながる）。"""
    n = len(x)
    return onepole_lp(np.tile(x, 3), fc)[n:2 * n]


def _wrap_add(x, sig, at, gains):
    n = len(x)
    i = int(at * SR) % n
    m = min(len(sig), n - i)
    for ch, g in enumerate(gains):
        x[i:i + m, ch] += sig[:m] * g
        if m < len(sig):
            x[:len(sig) - m, ch] += sig[m:] * g


def heat_loop_a():
    """A「ピコッ ピコッ ピコッ…」: 決めた警告 C と同じ電子音が、熱いほど速く・高くなる（ゲームの高さで速さも上がる）。"""

    def render(n):
        x = np.zeros((n, 2))
        hi, lo = note("B5"), note("F5")
        steps = 8  # 2 秒で 8 回 = 1 秒に 4 回（熱いときはゲームが 1.6 倍速にする）
        for k in range(steps):
            f = hi if k % 2 == 0 else lo
            _wrap_add(x, beep(f, 0.06), k * HEAT_LOOP_SEC / steps, (0.5, 0.5))
        return x

    return _loop(render, HEAT_LOOP_SEC, -8.0, wet=0.06)


def heat_loop_b():
    """B「ジリジリ…ピィィィ」: やかんの笛と、焼けるパチパチ。熱いほど笛が高くなる。"""

    def render(n):
        t = t_of(n)
        x = np.zeros((n, 2))
        f = round(note("E6") * HEAT_LOOP_SEC) / HEAT_LOOP_SEC
        vib = 6 / HEAT_LOOP_SEC * 6  # ループで割り切れる揺れ（18 Hz）
        whistle = np.sin(2 * np.pi * f * t + 0.8 * np.sin(2 * np.pi * vib * t)) * (0.85 + 0.15 * np.sin(2 * np.pi * 3 / HEAT_LOOP_SEC * t))
        x += (whistle * 0.35)[:, None]
        r = np.random.default_rng(5)
        noise = r.standard_normal(n)
        sizz = lp_loop(noise, 6000) - lp_loop(noise, 2500)
        x[:, 0] += sizz * 0.25
        x[:, 1] += np.roll(sizz, n // 3) * 0.25
        t0 = 0.0
        while t0 < HEAT_LOOP_SEC:
            m = int(SR * r.uniform(0.002, 0.006))
            g = r.standard_normal(m) * np.exp(-np.arange(m) / (m * 0.3))
            p = r.uniform(0, 1)
            _wrap_add(x, onepole_lp(g, r.uniform(2000, 6000)), t0, (0.6 * (1 - p), 0.6 * p))
            t0 += r.exponential(1 / 22)
        return x

    return _loop(render, HEAT_LOOP_SEC, -9.0, wet=0.0)


def heat_loop_c():
    """C「ウィウィウィウィ…」: 電子のうなりが細かく震える警報。熱いほど高く・速く震える。"""

    def render(n):
        t = t_of(n)
        x = np.zeros((n, 2))
        f = round(note("A4") * HEAT_LOOP_SEC) / HEAT_LOOP_SEC
        s = np.zeros(n)
        k = 1
        while f * k < SR / 2.4:
            s += np.sin(2 * np.pi * f * k * t) / k
            k += 2
        s2 = np.zeros(n)
        f2 = f + 3 / HEAT_LOOP_SEC  # 少しずらしてうなりを作る（ループで割り切れる差）
        k = 1
        while f2 * k < SR / 2.4:
            s2 += np.sin(2 * np.pi * f2 * k * t) / k
            k += 2
        trem = 0.55 + 0.45 * np.sign(np.sin(2 * np.pi * (14 / HEAT_LOOP_SEC * 2) * t))  # 14 回/秒で震える
        trem = lp_loop(trem, 120)
        body = lp_loop((s + s2) * 0.5, 3500) * trem
        x[:, 0] += body
        x[:, 1] += body
        return x

    return _loop(render, HEAT_LOOP_SEC, -9.0, wet=0.05)


SOUNDS = [
    ("V2_FinaleHit_A", hit_a), ("V2_FinaleHit_B", hit_b), ("V2_FinaleHit_C", hit_c),
    ("V2_FinaleChain", chain_pop),
    ("V2_Defeat_A", defeat_a), ("V2_Defeat_B", defeat_b), ("V2_Defeat_C", defeat_c),
    ("V2_HeatLoop_A", heat_loop_a), ("V2_HeatLoop_B", heat_loop_b), ("V2_HeatLoop_C", heat_loop_c),
]

if __name__ == "__main__":
    dst = sys.argv[1]
    os.makedirs(dst, exist_ok=True)
    for name, fn in SOUNDS:
        write(os.path.join(dst, name + ".wav"), fn())
        print("ok", name, flush=True)
