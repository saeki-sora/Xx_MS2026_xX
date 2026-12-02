using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>スキルの当たりを、この障害物のシールが受けるかどうか（細かい距離は1枚ずつ測る前の、大ざっぱなふるい）。</summary>
    public static class StickerHitFilter
    {
        /// <param name="isDestroyed">壊せる壁が壊れている間は受けない。</param>
        /// <param name="worldBoundsXY">シールの見た目を囲む範囲（ワールドの XY）。</param>
        /// <param name="point">当たった点（ワールドの XY）。</param>
        /// <param name="radius">届く半径。範囲をこの分だけ広げて調べる。</param>
        public static bool ShouldReceive(bool isDestroyed, Rect worldBoundsXY, Vector2 point, float radius)
        {
            if (isDestroyed)
            {
                return false;
            }

            var r = Mathf.Max(0f, radius);
            return point.x >= worldBoundsXY.xMin - r && point.x <= worldBoundsXY.xMax + r &&
                   point.y >= worldBoundsXY.yMin - r && point.y <= worldBoundsXY.yMax + r;
        }
    }
}
