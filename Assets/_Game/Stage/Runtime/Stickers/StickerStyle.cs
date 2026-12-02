namespace MS2026.Stage
{
    /// <summary>シールの見え方（絵柄ごとに選ぶ）。数字はシェーダーへそのまま渡す（UV0.w）ので変えない。</summary>
    public enum StickerStyle
    {
        /// <summary>A 紙シール。マットな紙、ときどき1枚だけ光の帯が横切る。</summary>
        Paper = 0,

        /// <summary>B ホログラム。虹色が流れ、星がまたたく。</summary>
        Holo = 1,

        /// <summary>C ぷっくりシール。ふちが丸く盛り上がり、つやがきらっと光る。</summary>
        Puffy = 2
    }

    public static class StickerStyleNames
    {
        public static string Display(StickerStyle s) => s switch
        {
            StickerStyle.Paper => "紙",
            StickerStyle.Holo => "ホログラム",
            StickerStyle.Puffy => "ぷっくり",
            _ => s.ToString()
        };
    }
}
