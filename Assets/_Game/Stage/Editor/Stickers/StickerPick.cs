using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    public static class StickerPick
    {
        /// <summary>画面の点のうち、マウスに一番近い番号。maxPixels より遠ければ -1。</summary>
        public static int Nearest(IReadOnlyList<Vector2> screenPoints, Vector2 mouse, float maxPixels)
        {
            var best = -1;
            var bestSq = maxPixels * maxPixels;
            if (screenPoints == null)
            {
                return -1;
            }

            for (var i = 0; i < screenPoints.Count; i++)
            {
                var sq = (screenPoints[i] - mouse).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = i;
                }
            }

            return best;
        }
    }
}
