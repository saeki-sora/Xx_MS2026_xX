using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    public static class StickerPackMath
    {
        /// <summary>
        /// 絵を縦横比のまま、余白を除いた正方形（tileSize - 2*padding）に収めて真ん中に置いた範囲。
        /// 幅か高さが 0 以下なら (0,0,0,0)。
        /// </summary>
        public static RectInt FitRect(int sourceWidth, int sourceHeight, int tileSize, int padding)
        {
            var available = tileSize - 2 * padding;
            if (sourceWidth <= 0 || sourceHeight <= 0 || available <= 0)
            {
                return new RectInt(0, 0, 0, 0);
            }

            var scale = Mathf.Min((float)available / sourceWidth, (float)available / sourceHeight);
            var w = Mathf.Clamp(Mathf.RoundToInt(sourceWidth * scale), 1, available);
            var h = Mathf.Clamp(Mathf.RoundToInt(sourceHeight * scale), 1, available);
            return new RectInt((tileSize - w) / 2, (tileSize - h) / 2, w, h);
        }
    }
}
