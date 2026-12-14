"""赤・黄色スキルの発射音を合成する。

手本はタイトルの「握ってスタート」(Title/S1.mp3):
  ・頭に短い「ポンッ」という低い芯
  ・G / C / D でできた澄んだベルの和音（ノイズや濁りはほぼ無し）
  ・0.4 秒あたりに高い「キラッ」
  ・高音がきれいに長く伸びて消える、少しだけ左右に広い
青の「投げた音」(S21) も混ぜ物のない音のピッチが滑る「ピュー」。
→ 両方とも「澄んだ音＋ピッチの滑り＋ベル＋キラキラ」で作り、濁ったノイズは極力使わない。
"""
import sys
import wave
import numpy as np

SR = 48000
rng = np.random.default_rng(20261214)


def note(name):
    names = {"C": 0, "C#": 1, "D": 2, "D#": 3, "E": 4, "F": 5, "F#": 6, "G": 7, "G#": 8, "A": 9, "A#": 10, "B": 11}
    n, o = name[:-1], int(name[-1])
    return 440.0 * 2 ** ((names[n] + 12 * (o + 1) - 69) / 12)


def buf(sec):
    return np.zeros((int(SR * sec), 2))


def t_of(n):
    return np.arange(n) / SR


def place(out, sig, at, pan=0.0, gain=1.0):
    """mono sig を at 秒から置く。pan -1..1（等パワー）。"""
    i = int(at * SR)
    n = min(len(sig), len(out) - i)
    if n <= 0:
        return
    a = (pan + 1) * np.pi / 4
    out[i:i + n, 0] += sig[:n] * np.cos(a) * gain
    out[i:i + n, 1] += sig[:n] * np.sin(a) * gain


def sweep(f0, f1, sec, curve=3.0, shape="exp"):
    """f0→f1 へ滑る周波数の配列。"""
    n = int(SR * sec)
    x = np.linspace(0, 1, n)
    if shape == "exp":
        k = 1 - np.exp(-curve * x)
        k /= k[-1]
    else:
        k = x ** curve
    return f0 * (f1 / f0) ** k


def osc(freq):
    return np.sin(2 * np.pi * np.cumsum(freq) / SR)


def env_ad(n, attack, decay):
    t = t_of(n)
    a = np.clip(t / max(attack, 1e-5), 0, 1)
    return a * np.exp(-np.maximum(t - attack, 0) / decay)


def bell(f, sec, decay, bright=1.0, attack=0.002):
    """ガラス・ベル風（少しずれた倍音を足す）。"""
    n = int(SR * sec)
    t = t_of(n)
    parts = [(1.0, 1.0, 1.0), (2.0, 0.35 * bright, 0.6), (3.01, 0.12 * bright, 0.4), (4.17, 0.06 * bright, 0.25)]
    s = np.zeros(n)
    for mul, amp, dk in parts:
        if f * mul < SR / 2.2:
            s += amp * np.sin(2 * np.pi * f * mul * t + rng.uniform(0, 6.28)) * np.exp(-t / (decay * dk))
    return s * np.clip(t / attack, 0, 1)


def onepole_lp(x, fc):
    a = np.exp(-2 * np.pi * fc / SR)
    y = np.zeros_like(x)
    z = 0.0
    for i in range(len(x)):
        z = (1 - a) * x[i] + a * z
        y[i] = z
    return y


def svf_bp(x, fc, q=2.0):
    """帯域通過（fc は配列でもよい）。"""
    fc = np.broadcast_to(np.asarray(fc, float), x.shape)
    y = np.zeros_like(x)
    lp = bp = 0.0
    for i in range(len(x)):
        f = 2 * np.sin(np.pi * min(fc[i], SR / 6) / SR)
        hp = x[i] - lp - bp / q
        bp += f * hp
        lp += f * bp
        y[i] = bp
    return y


def reverb(x, wet=0.25, size=1.0, damp=4500):
    """小さな Schroeder リバーブ（左右で少し違う遅れ）。"""
    out = np.zeros_like(x)
    for ch, off in ((0, 0), (1, 23)):
        src = onepole_lp(x[:, ch], damp)
        acc = np.zeros(len(src))
        for d, g in ((1557, 0.84), (1617, 0.83), (1491, 0.85), (1422, 0.86), (1277, 0.87), (1356, 0.86)):
            d = int((d + off) * size)
            y = src.copy()
            for i in range(d, len(y)):
                y[i] += g * y[i - d]
            acc += y
        acc /= 6
        for d, g in ((225, 0.5), (556, 0.5), (441, 0.5)):
            d = d + off
            y = np.zeros_like(acc)
            for i in range(len(acc)):
                xd = acc[i - d] if i >= d else 0.0
                yd = y[i - d] if i >= d else 0.0
                y[i] = -g * acc[i] + xd + g * yd
            acc = y
        out[:, ch] = acc
    return x + wet * out


def finish(x, peak_db=-1.0, fade=0.2):
    x = x - x.mean(0)
    n = int(fade * SR)
    x[-n:] *= np.linspace(1, 0, n)[:, None] ** 3
    x = np.tanh(x * 1.2) / np.tanh(1.2)  # ほんの少しだけ丸める
    x *= 10 ** (peak_db / 20) / np.abs(x).max()
    return x


def write(path, x):
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    w = wave.open(path, "wb")
    w.setnchannels(2)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes(pcm.tobytes())
    w.close()


def bubble(f, sec=0.06):
    """歯みがき粉の泡がはじける「ぷちっ」（上へ滑る短い音）。"""
    fr = sweep(f, f * 1.9, sec, curve=2.0, shape="pow")
    return osc(fr) * env_ad(len(fr), 0.002, sec * 0.35)


# ------------------------------------------------------------------ 赤
def red():
    """赤の極太レーザー: 「ズドォン！」＋澄んだ G の和音が広がって「キラーン」と伸びる。"""
    out = buf(2.4)

    # 1) 頭の「シュッ」: 低→高へ一気に駆け上がる澄んだ音（撃ち出す勢い）
    fr = sweep(220, 1900, 0.10, curve=1.6, shape="pow")
    place(out, osc(fr) * env_ad(len(fr), 0.004, 0.05), 0.0, gain=0.22)

    # 2) 芯の「ドン」: 160→40Hz へ落ちるサイン（S1 の頭の低い芯をもっと太く）
    fr = sweep(170, 40, 0.55, curve=7.0)
    s = osc(fr) * env_ad(len(fr), 0.002, 0.22)
    place(out, np.tanh(s * 2.2) * 0.8, 0.035, gain=0.95)
    # 打った瞬間の短いアタック（高めのクリック）
    fr = sweep(1400, 300, 0.02, curve=4.0)
    place(out, osc(fr) * env_ad(len(fr), 0.0005, 0.006), 0.035, gain=0.35)

    # 3) 太さ: G のパワー和音（G2/D3/G3）を軽く歪ませ、こもった所から明るく開いて閉じる
    n = int(SR * 0.9)
    t = t_of(n)
    body = np.zeros(n)
    for f, a in ((note("G2"), 1.0), (note("D3"), 0.7), (note("G3"), 0.55), (note("D4"), 0.25)):
        for det in (-0.004, 0.004):
            body += a * np.sin(2 * np.pi * f * (1 + det) * t + rng.uniform(0, 6.28))
    body = np.tanh(body * 1.6)
    cut = 300 + 2600 * np.exp(-t / 0.10) * np.clip(t / 0.02, 0, 1)
    body = svf_bp(body, cut, q=0.9) * env_ad(n, 0.008, 0.28)
    place(out, body, 0.035, pan=-0.12, gain=0.32)
    place(out, body, 0.047, pan=0.12, gain=0.32)

    # 4) 澄んだベルの和音（タイトルと同じ G・C・D の開いた響き）を高めに重ねる
    for i, (nm, g, p) in enumerate((("G5", 0.30, -0.3), ("D6", 0.24, 0.3), ("G6", 0.20, -0.1),
                                     ("C7", 0.10, 0.4), ("D7", 0.12, -0.4))):
        place(out, bell(note(nm), 2.3, 0.40, bright=0.8), 0.05 + i * 0.012, pan=p, gain=g)

    # 5) 0.3 秒ごろの「キラキラ」: ペンタトニックの小さな高音を左右に散らす
    pent = ["G7", "A7", "D8", "B7", "E7", "G7", "D8", "A7"]
    for i, nm in enumerate(pent):
        at = 0.22 + i * 0.045 + rng.uniform(-0.01, 0.01)
        place(out, bell(note(nm), 0.6, 0.18, bright=0.3), at, pan=rng.uniform(-0.8, 0.8), gain=0.16 * (1 - i / 12))

    # 6) 歯みがき粉の泡が「ぷちぷちっ」（ごく小さく。テーマの味つけ）
    for i in range(9):
        at = 0.12 + i * 0.05 + rng.uniform(0, 0.03)
        place(out, bubble(rng.uniform(900, 1800)), at, pan=rng.uniform(-0.7, 0.7), gain=0.05)

    out = reverb(out, wet=0.30, size=1.15)
    return finish(out, peak_db=-3.0, fade=0.35)


# ------------------------------------------------------------------ 黄
def yellow():
    """黄色のリコシェアロー: 「ヒュンッ」と鋭く上がって「キィン」、跳ね返りのこだまが 2 回。"""
    out = buf(1.1)

    # 1) 「ヒュンッ」: 青の投げた音（下がる）とは逆に、一気に駆け上がる
    fr = sweep(520, 3300, 0.085, curve=1.8, shape="pow")
    place(out, osc(fr) * env_ad(len(fr), 0.003, 0.06), 0.0, gain=0.35)
    # 少しだけ空気（明るい帯域の短い息。濁らないよう細い帯で）
    nz = rng.standard_normal(int(SR * 0.09))
    nz = svf_bp(nz, sweep(1500, 6000, 0.09, curve=1.5, shape="pow"), q=4.0) * env_ad(len(nz), 0.01, 0.03)
    place(out, nz, 0.0, gain=0.12)

    # 2) 軽い芯「トッ」（赤より軽く、高め）
    fr = sweep(330, 110, 0.18, curve=6.0)
    place(out, np.tanh(osc(fr) * env_ad(len(fr), 0.001, 0.06) * 1.8), 0.075, gain=0.55)

    # 3) 「キィン」: D・G・A の明るい高音ベル（黄色らしく赤より一段高く、短く）
    for i, (nm, g, p) in enumerate((("D6", 0.30, 0.0), ("G6", 0.24, -0.25), ("A6", 0.16, 0.25), ("D7", 0.14, 0.0))):
        place(out, bell(note(nm), 1.1, 0.24, bright=1.0), 0.078 + i * 0.006, pan=p, gain=g)
    # 金属の「チン」っぽい一瞬の高い倍音
    place(out, bell(note("G7"), 0.5, 0.08, bright=0.2), 0.078, gain=0.12)

    # 4) 跳ね返りのこだま 2 回（右→左、だんだん小さく・少し高く）= リコシェの予告
    for k, (at, pan, g) in enumerate(((0.19, 0.55, 0.45), (0.29, -0.55, 0.25))):
        fr = sweep(note("D7") * (1 + 0.06 * k), note("D7") * 1.5, 0.03, curve=2.0, shape="pow")
        ping = osc(fr) * env_ad(len(fr), 0.001, 0.02)
        place(out, ping, at, pan=pan, gain=g * 0.45)
        place(out, bell(note("A7") if k == 0 else note("D8"), 0.6, 0.15, bright=0.3), at, pan=pan, gain=g * 0.4)

    out = reverb(out, wet=0.22, size=0.9, damp=6000)
    return finish(out, peak_db=-4.0, fade=0.25)


if __name__ == "__main__":
    dst = sys.argv[1]
    write(dst + "/SkillRedFire.wav", red())
    write(dst + "/SkillYellowFire.wav", yellow())
    print("ok")
