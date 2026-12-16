"""「全員で握れ！」B と撃破 C2 の余韻だけを直す（2026-12-16）。

ユーザーの声: 「余韻の部分が音割れしている感じがする。そこだけ直して」。
原因: 重さを出すために、低い和音（ノコギリ波）と低音にわざと歪み（tanh）をかけていた。
      余韻で長く鳴ると、スピーカーが割れたようなビリつきに聞こえる。デジタルの音割れ（はみ出し）は無い。
直し方: 同じ乱数で「元の音」と「歪みなしの音」を両方作り、頭（一撃まで）は元の音のまま、
        余韻だけ歪みなしの音へなめらかに切りかえる。余韻の大きさは元とそろえる。

使い方: python finale_v4_tailfix.py <出力フォルダ>
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from missing_se_synth import SR, buf, env_ad, kick, note, onepole_lp, bubble, place, reverb, t_of, write  # noqa: E402
import finale_heat_v2_synth as v2  # noqa: E402
import finale_v3_synth as v3  # noqa: E402
from finale_heat_v2_synth import blast, brown, glue, lp_var, power_chord, saw, slow_fade, sub_drop  # noqa: E402


def clean_chord(root, sec, attack, release, cut0, cut1, cut_curve=2.0):
    """歪ませないパワーコード（power_chord と同じ音の並び・同じフィルター。tanh だけ外す）。"""
    n = int(SR * sec)
    t = t_of(n)
    s = np.zeros(n)
    for mul, a in ((1.0, 1.0), (1.5, 0.8), (2.0, 0.6), (0.5, 0.7)):
        for det in (-0.006, 0.0, 0.006):
            f = root * mul * (1 + det)
            for k in range(1, 7):  # ノコギリ波ではなく、倍音の少ない丸い音（1/k² で弱くなる）
                s += a * np.sin(2 * np.pi * f * k * t + k) / (k * k)
    s = s / 6 * 0.9
    u = t / sec
    fc = cut0 + (cut1 - cut0) * (1 - np.exp(-u * 4 * cut_curve)) / (1 - np.exp(-4 * cut_curve))
    s = lp_var(s, fc)
    env = np.clip(t / attack, 0, 1) * np.clip((sec - t) / release, 0, 1) ** 1.5
    return s * env


def start_b(clean):
    """v3.start_b と同じ（乱数の使い方も同じ順）。clean=True で歪みを外す。"""
    rng = v3.rng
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
    sub = sub_drop(85, 28, 1.8, 0.7)
    place(out, sub * 0.9 if clean else np.tanh(sub * 2.4), at, gain=0.45)
    place(out, kick(140, 38, 0.5, 0.18, drive=2.6), at, gain=0.6)
    place(out, blast(0.6, 2500, 120, 0.12), at, gain=0.4)
    if clean:
        place(out, clean_chord(note("G2"), 2.1, 0.04, 1.6, 2200, 700, cut_curve=1.0), at, gain=0.85)
    else:
        place(out, power_chord(note("G2"), 2.1, 0.04, 1.6, 2200, 800, drive=2.2, cut_curve=1.0), at, gain=0.85)
    return reverb(out, wet=0.25, size=1.3, damp=2200)


def defeat_c2(clean):
    """v3.defeat_c2 と同じ（乱数の使い方も同じ順）。clean=True で歪みを外し、低いゴロゴロも弱める。"""
    rng = v3.rng
    out = buf(4.5)
    sub = sub_drop(70, 30, 0.9, 0.25)
    place(out, sub * 0.9 if clean else np.tanh(sub * 1.5), 0.0, gain=0.25)
    n = int(SR * 0.6)
    puff = lp_var(brown(n) + 0.3 * rng.standard_normal(n), 900) * env_ad(n, 0.015, 0.12)
    place(out, puff, 0.0, pan=-0.1, gain=0.3)
    place(out, puff, 0.008, pan=0.1, gain=0.3)
    # _foam と同じ
    at0 = 0.06
    for i in range(90):
        u = i / 89
        t = at0 + 1.6 * u ** 1.3 + rng.uniform(0, 0.03)
        b = bubble(rng.uniform(260, 700), 0.07 + 0.05 * rng.uniform())
        place(out, onepole_lp(b, 2500), t, pan=rng.uniform(-0.95, 0.95), gain=0.22 * (1 - 0.7 * u))
    if clean:
        place(out, clean_chord(note("G1"), 3.6, 0.3, 2.4, 200, 1000), at0 - 0.02, gain=0.45)
    else:
        place(out, power_chord(note("G1"), 3.6, 0.3, 2.4, 200, 1400, drive=1.4), at0 - 0.02, gain=0.3)
    n = int(SR * 3.5)
    rumble = lp_var(brown(n), 100) * env_ad(n, 0.2, 1.0)
    place(out, lp_var(rumble, 70) if clean else rumble, at0 - 0.02, gain=0.36 if clean else 0.4)
    return reverb(out, wet=0.35, size=1.4, damp=3000)


def rms(x, a, b):
    m = x.mean(1)[int(a * SR):int(b * SR)]
    return np.sqrt((m ** 2).mean()) + 1e-12


def limiter(x, thr=0.8, look_ms=10.0, release_ms=220.0):
    """波の形を曲げずに音量だけ下げるリミッター（先読みして、すばやく下げ・ゆっくり戻す）。"""
    look = int(SR * look_ms / 1000)
    a = np.abs(x).max(1)
    pad = np.concatenate([a, np.zeros(look)])
    env = np.lib.stride_tricks.sliding_window_view(pad, look + 1).max(1)[:len(a)]
    target = np.minimum(1.0, thr / np.maximum(env, 1e-9))
    g = np.empty_like(target)
    rel = np.exp(-1.0 / (SR * release_ms / 1000))
    att = np.exp(-1.0 / (SR * 0.006))
    cur = 1.0
    for i in range(len(target)):
        t = target[i]
        cur = att * cur + (1 - att) * t if t < cur else rel * cur + (1 - rel) * t
        g[i] = min(cur, t) if t < cur else cur
    return x * g[:, None]


def match_tail(head, tail, x1, minus_db=1.0):
    """余韻の大きさを、元の余韻（x1 から 1 秒）より minus_db だけ小さい所にそろえる。"""
    return tail * (rms(head, x1, x1 + 1.0) / rms(tail, x1, x1 + 1.0)) * 10 ** (-minus_db / 20)


def splice(head, tail, x0, x1):
    """x0 秒までは head、x1 秒からは tail。間はなめらかに切りかえる。"""
    n = len(head)
    w = np.zeros(n)
    i0, i1 = int(x0 * SR), int(x1 * SR)
    w[i1:] = 1.0
    w[i0:i1] = 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, i1 - i0))
    return head * (1 - w)[:, None] + tail * w[:, None]


def run(dst):
    rng = np.random.default_rng(20261217)
    v3.rng = rng
    v2.rng = rng
    v3.start_a()  # 乱数を v3 のときと同じ所まで進める

    st = rng.bit_generator.state
    out_o = start_b(False)
    rng.bit_generator.state = st
    out_c = start_b(True)
    rng.bit_generator.state = st
    ref = v3.start_b()  # v3 と同じ音になるかの確かめ用（ついでに乱数も進む）
    x_o = slow_fade(glue(out_o, 1.4), 0.6)
    g = 10 ** (-2.0 / 20) / np.abs(x_o).max()
    y_o = x_o * g
    same_b = np.abs(y_o - ref).max()
    # 元の音と同じだけ大きくする（glue の小さい音での倍率 × 最後の正規化の倍率）。歪みは足さない
    y_c = slow_fade(out_c * (1.4 / np.tanh(1.4)) * g, 0.6)
    y_b = splice(y_o, match_tail(y_o, y_c, 1.55), 1.25, 1.55)

    v3.start_c()
    v3.defeat_c1()
    st = rng.bit_generator.state
    out_o = defeat_c2(False)
    rng.bit_generator.state = st
    out_c = defeat_c2(True)
    rng.bit_generator.state = st
    ref2 = v3.defeat_c2()
    glued = slow_fade(glue(out_o, 1.3), 0.8)
    y_o = v3.match_foam(glued)
    same_c = np.abs(y_o - ref2).max()
    m = glued.mean(1)[int(0.3 * SR):int(1.5 * SR)]
    k = 10 ** ((-7.2 - 20 * np.log10(np.sqrt((m ** 2).mean()) + 1e-9)) / 20)  # match_foam と同じ倍率
    y_c = slow_fade(out_c * (1.3 / np.tanh(1.3)) * k * 0.94, 0.8)
    y_d = splice(y_o, limiter(y_c, 0.8), 0.45, 0.8)  # 元は音量合わせではみ出し→やわらかく割れていた。ここは形を曲げずに下げる

    for name, y, x0 in (("V4_FinaleStart_B", y_b, 1.25), ("V4_Defeat_C2", y_d, 0.45)):
        i0 = int(x0 * SR)
        pk = np.abs(y[i0:]).max()
        if pk > 0.84:  # 切りかえ以降がはみ出しそうなら、そこから先だけ下げる（頭はそのまま・歪みは足さない）
            r = 0.84 / pk
            w = np.ones(len(y))
            j = max(0, i0 - int(0.15 * SR))
            w[j:i0] = np.linspace(1, r, i0 - j)
            w[i0:] = r
            y = y * w[:, None]
        write(os.path.join(dst, name + ".wav"), y)
        print("ok", name, "peak %.1f dB" % (20 * np.log10(np.abs(y).max())))
    print("v3 と同じ頭になっているか（差の最大）: B %.6f / C2 %.6f" % (same_b, same_c))


if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    run(sys.argv[1])
