using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>シールのシェーダー（MS2026/Stage/Sticker）が使う値の名前。幅はすべて px（絵柄 256px あたり）のまま渡す。</summary>
    public static class StickerShaderIds
    {
        public const string ShaderName = "MS2026/Stage/Sticker";

        // マテリアルの項目
        public static readonly int Atlas = Shader.PropertyToID("_Atlas");

        // 全体（Shader.SetGlobal。StageLookProfile.ApplyGlobals が入れる）
        /// <summary>白いふちの太さ（px）。</summary>
        public static readonly int Border = Shader.PropertyToID("_StickerBorder");
        public static readonly int BorderColor = Shader.PropertyToID("_StickerBorderColor");
        /// <summary>x=光の帯の間隔（秒）, y=横切る長さ（秒）。</summary>
        public static readonly int PaperShine = Shader.PropertyToID("_StickerPaperShine");
        /// <summary>x=虹の速さ, y=星の速さ。</summary>
        public static readonly int Holo = Shader.PropertyToID("_StickerHolo");
        /// <summary>x=盛り上がりの幅（px）, y,z=影のずれ, w=つやの間隔（秒）。</summary>
        public static readonly int Puffy = Shader.PropertyToID("_StickerPuffy");
        public static readonly int PaperGlow = Shader.PropertyToID("_StickerPaperGlow");
        public static readonly int HoloGlow = Shader.PropertyToID("_StickerHoloGlow");
        public static readonly int PuffyGlow = Shader.PropertyToID("_StickerPuffyGlow");
        public static readonly int Scorch = Shader.PropertyToID("_StickerScorch");
        public static readonly int PaperTan = Shader.PropertyToID("_StickerPaperTan");
        public static readonly int Ember = Shader.PropertyToID("_StickerEmber");
        /// <summary>キラキラ（光の帯・星のまたたき・つやのきらっ・虹の流れ）を動かすか。1=Play 中、0=編集中（止まる）。<see cref="StickerSparkleSwitch"/> が入れる。</summary>
        public static readonly int Animate = Shader.PropertyToID("_StickerAnimate");
    }
}
