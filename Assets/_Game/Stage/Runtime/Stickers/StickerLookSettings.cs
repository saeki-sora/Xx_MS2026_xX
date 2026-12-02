using System;
using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>
    /// 障害物に貼るシールの光り方・焦げ方・見え方の共通の値（<see cref="StageLookProfile.stickers"/>）。
    /// 初期値は見本ページ（Docs/superpowers/specs/2026-11-26-obstacle-stickers-look-demo.html）に合わせてある。
    /// </summary>
    [Serializable]
    public sealed class StickerLookSettings
    {
        // ── 光る・焦げる ──
        [Tooltip("スキルが当たり続けたときに光る速さ（1秒あたり。1で1秒でいちばん明るく）。")]
        [Min(0f)] public float glowPerSecond = 3.2f;

        [Tooltip("スキルが当たらなくなってから冷める速さ（1秒あたり）。焦げは冷めても残る。")]
        [Min(0f)] public float coolPerSecond = 1.6f;

        [Tooltip("この光りを超えると焦げ始める（0〜1）。")]
        [Range(0f, 1f)] public float burnStartGlow = 0.55f;

        [Tooltip("焦げが進む速さ（1秒あたり。1で1秒で真っ黒）。")]
        [Min(0f)] public float burnPerSecond = 0.42f;

        [Tooltip("一回だけの当たり（黄色の矢がはね返った点）で光る量。")]
        [Range(0f, 1f)] public float pulseGlow = 1f;

        [Tooltip("一回だけの当たり（黄色の矢がはね返った点）で焦げる量。")]
        [Range(0f, 1f)] public float pulseBurn = 0.15f;

        [Tooltip("当たり続けるスキル（赤の極太レーザー）が届く半径（m）。シールの板の一番近い所までの距離で測る。")]
        [Min(0.01f)] public float sustainedRadius = 0.5f;

        [Tooltip("一回だけの当たり（黄色の矢）が届く半径（m）。シールの板の一番近い所までの距離で測る。")]
        [Min(0.01f)] public float pulseRadius = 0.6f;

        // ── 見え方（共通） ──
        [Tooltip("白いふちの太さ（絵柄 256px あたりの px）。")]
        [Range(0f, 24f)] public float borderWidthPx = 10f;

        [Tooltip("白いふちの色。")]
        public Color borderColor = new Color(0.984f, 0.973f, 0.949f, 1f);

        // ── 紙 ──
        [Tooltip("紙: 1枚が光の帯で光る平均の間隔（秒）。長いほど同時に光る枚数が減る。")]
        [Min(0.5f)] public float paperShineEverySeconds = 6f;

        [Tooltip("紙: 光の帯が横切る長さ（秒）。")]
        [Min(0.05f)] public float paperShineSeconds = 0.6f;

        // ── ホログラム ──
        [Tooltip("ホログラム: 虹色が流れる速さ（1秒あたりの周回）。")]
        [Min(0f)] public float holoCyclesPerSecond = 0.11f;

        [Tooltip("ホログラム: 小さな星がまたたく速さ（1秒あたりの回数）。")]
        [Min(0f)] public float holoTwinklePerSecond = 0.27f;

        // ── ぷっくり ──
        [Tooltip("ぷっくり: ふちの盛り上がりの幅（絵柄 256px あたりの px）。")]
        [Range(1f, 24f)] public float puffyBevelPx = 12f;

        [Tooltip("ぷっくり: 下に落ちる影のずれ（シールの大きさに対する割合。x=横, y=縦）。")]
        public Vector2 puffyShadowOffset = new Vector2(0.03f, -0.05f);

        [Tooltip("ぷっくり: つやがきらっと光る間隔（秒）。")]
        [Min(0.5f)] public float puffyGlintEverySeconds = 4.8f;

        // ── 色 ──
        [Tooltip("紙のシールが当たって光る色（ふちからオレンジに熱を帯びる）。")]
        [ColorUsage(false, true)] public Color paperGlowColor = new Color(1f, 150f / 255f, 64f / 255f);

        [Tooltip("ホログラムのシールが当たって光る色（白っぽく強く）。")]
        [ColorUsage(false, true)] public Color holoGlowColor = new Color(1f, 240f / 255f, 1f);

        [Tooltip("ぷっくりのシールが当たって光る色（中から明かりがともる）。")]
        [ColorUsage(false, true)] public Color puffyGlowColor = new Color(1f, 176f / 255f, 96f / 255f);

        [Tooltip("焦げの色。")]
        public Color scorchColor = new Color(46f / 255f, 34f / 255f, 28f / 255f);

        [Tooltip("紙のシールの白いふちが、焦げ始めに黄ばむ色。")]
        public Color paperTanColor = new Color(201f / 255f, 161f / 255f, 106f / 255f);

        [Tooltip("ぷっくりのシールの、熱いうちに走る赤いひびの色。")]
        [ColorUsage(false, true)] public Color emberColor = new Color(1f, 110f / 255f, 40f / 255f);

        // ── スタジオの目安 ──
        [Tooltip("ステージ全体でホログラムのシールがこの割合を超えたら、ステージ背景スタジオで知らせる（止めはしない）。多いと敵が見づらくなる。")]
        [Range(0f, 1f)] public float holoWarnShare = 0.3f;

        /// <summary>シェーダーの全体の値に入れる。</summary>
        public void ApplyGlobals()
        {
            Shader.SetGlobalFloat(StickerShaderIds.Border, borderWidthPx);
            Shader.SetGlobalColor(StickerShaderIds.BorderColor, borderColor);
            Shader.SetGlobalVector(StickerShaderIds.PaperShine, new Vector4(paperShineEverySeconds, paperShineSeconds, 0f, 0f));
            Shader.SetGlobalVector(StickerShaderIds.Holo, new Vector4(holoCyclesPerSecond, holoTwinklePerSecond, 0f, 0f));
            Shader.SetGlobalVector(StickerShaderIds.Puffy, new Vector4(puffyBevelPx, puffyShadowOffset.x, puffyShadowOffset.y, puffyGlintEverySeconds));
            Shader.SetGlobalColor(StickerShaderIds.PaperGlow, paperGlowColor);
            Shader.SetGlobalColor(StickerShaderIds.HoloGlow, holoGlowColor);
            Shader.SetGlobalColor(StickerShaderIds.PuffyGlow, puffyGlowColor);
            Shader.SetGlobalColor(StickerShaderIds.Scorch, scorchColor);
            Shader.SetGlobalColor(StickerShaderIds.PaperTan, paperTanColor);
            Shader.SetGlobalColor(StickerShaderIds.Ember, emberColor);
        }
    }
}
