using System;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// スキルが溜まっている間の「自機の虹色の炎」と「床の流れる波紋」の設定（2026-12-13 見本ページの A＋1）。
    /// <see cref="SkillReadySettings.aura"/> に入っている。動かすのは <see cref="SkillReadyAura"/>。
    /// 長さ・太さはワールド単位（砲台の本体の半径がだいたい 0.6）。
    /// </summary>
    [Serializable]
    public sealed class SkillAuraSettings
    {
        [Tooltip("使うか。OFF で炎も波紋も出さない。")]
        public bool enabled = true;

        [Tooltip("ON: 今までの「溜まっている間、ときどき小さな輪を出す」（下の「溜まっている間」の輪）を出さず、流れる波紋に入れ替える（2026-12-13 ユーザー決定）。")]
        public bool replacePulse = true;

        [Header("ほかの人の砲台（控えめにする）")]
        [Tooltip("ほかの人の炎と波紋の強さ（自分の分に掛ける。1 = 自分と同じ）。")]
        [Range(0f, 1f)]
        public float othersStrength = 0.55f;

        [Tooltip("ほかの人の波紋の間隔を何倍にするか（大きいほどまばら）。")]
        [Range(1f, 3f)]
        public float othersIntervalScale = 1.6f;

        [Header("自機の炎（左下の札と同じ虹色の炎）")]
        [Tooltip("自機に炎を付けるか。")]
        public bool flame = true;

        [Tooltip("炎の強さ。")]
        [Range(0f, 2f)]
        public float flameIntensity = 1f;

        [Tooltip("炎の太さ（砲台の絵のふちからの距離）。")]
        [Range(0.02f, 1f)]
        public float flameRadius = 0.2f;

        [Tooltip("炎の伸び（画面の上へ）。")]
        [Range(0f, 1.5f)]
        public float flameRise = 0.35f;

        [Tooltip("炎のゆらぎ（横）。")]
        [Range(0f, 0.6f)]
        public float flameWobble = 0.15f;

        [Tooltip("炎の細かさ（1 あたりの模様の数。大きいほど細かい舌になる）。")]
        [Range(0.5f, 20f)]
        public float flameNoiseScale = 5f;

        [Tooltip("炎の縦長さ（小さいほど縦に長い舌）。")]
        [Range(0.1f, 1f)]
        public float flameStretch = 0.45f;

        [Tooltip("炎の速さ。")]
        [Range(0f, 5f)]
        public float flameSpeed = 1.6f;

        [Tooltip("虹色の回る速さ。")]
        [Range(0f, 2f)]
        public float hueSpeed = 0.45f;

        [Tooltip("虹色の幅（高さ 1 あたり何周するか）。")]
        [Range(0f, 4f)]
        public float hueSpread = 1.2f;

        [Tooltip("色の濃さ（0 で白い炎）。")]
        [Range(0f, 1f)]
        public float saturation = 0.9f;

        [Tooltip("芯の白さ（絵に近いほど白くなる量）。")]
        [Range(0f, 1f)]
        public float core = 0.4f;

        [Tooltip("溜まった瞬間に「ボッ」と大きくなるまでの秒数。")]
        [Range(0.01f, 0.5f)]
        public float igniteSeconds = 0.12f;

        [Tooltip("溜まった瞬間に、ふだんより何割大きく燃えるか（0.35 で 1.35 倍。すぐ落ち着く）。")]
        [Range(0f, 1f)]
        public float igniteOvershoot = 0.35f;

        [Tooltip("スキルを使ったとき、ぱっと燃え上がって消えるまでの秒数。")]
        [Range(0.05f, 1f)]
        public float useFlareSeconds = 0.35f;

        [Header("床の波紋（キャラの色で外へ流れる輪）")]
        [Tooltip("床に波紋を出すか。")]
        public bool ripple = true;

        [Tooltip("輪が生まれる間隔（秒）。小さいほど次々に流れる。")]
        [Range(0.15f, 3f)]
        public float rippleInterval = 0.55f;

        [Tooltip("1つの輪が広がりきって消えるまでの秒数。")]
        [Range(0.3f, 6f)]
        public float rippleLife = 2.6f;

        [Tooltip("輪が生まれる半径（砲台のすぐ外）。")]
        [Min(0f)]
        public float rippleInner = 0.7f;

        [Tooltip("輪が広がりきる半径。")]
        [Min(0.2f)]
        public float rippleOuter = 4f;

        [Tooltip("輪の線の太さ。")]
        [Range(0.01f, 0.5f)]
        public float rippleWidth = 0.06f;

        [Tooltip("輪のまわりのぼんやりした光の太さ。")]
        [Range(0f, 1f)]
        public float rippleGlowWidth = 0.2f;

        [Tooltip("ぼんやりした光の強さ。")]
        [Range(0f, 1f)]
        public float rippleGlowStrength = 0.22f;

        [Tooltip("輪のゆらぎ（手描きっぽさ）。0 できれいな円。")]
        [Range(0f, 0.6f)]
        public float rippleWobble = 0.18f;

        [Tooltip("波紋の明るさ（1 より大きいと光って見える）。")]
        [Range(0f, 3f)]
        public float rippleBrightness = 1.2f;
    }
}
