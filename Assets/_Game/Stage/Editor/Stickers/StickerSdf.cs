using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>形からの符号付き距離（px。+ が内側）を画素ごとに求める（2 パスのチャンファー。縦横 1、斜め √2）。</summary>
    public static class StickerSdf
    {
        private const float Diagonal = 1.41421356f;

        /// <summary>
        /// 内側の画素は「一番近い外側の画素の中心までの距離 − 0.5」、外側の画素は「−(一番近い内側の画素の中心までの距離 − 0.5)」。
        /// ±maxDistance で止める。内側が無ければ全部 −maxDistance、外側が無ければ全部 +maxDistance。
        /// </summary>
        public static float[] Compute(bool[] inside, int width, int height, float maxDistance)
        {
            var count = width * height;
            var result = new float[count];
            if (inside == null || count <= 0 || inside.Length < count)
            {
                return result;
            }

            var toOutside = DistanceTo(inside, width, height, false); // 内側の画素から外側の画素まで
            var toInside = DistanceTo(inside, width, height, true);   // 外側の画素から内側の画素まで
            for (var i = 0; i < count; i++)
            {
                var d = inside[i] ? toOutside[i] - 0.5f : -(toInside[i] - 0.5f);
                result[i] = Mathf.Clamp(d, -maxDistance, maxDistance);
            }

            return result;
        }

        // target と同じ値の画素を 0 にして、そこからの距離を広げる。
        private static float[] DistanceTo(bool[] inside, int width, int height, bool target)
        {
            var count = width * height;
            var d = new float[count];
            for (var i = 0; i < count; i++)
            {
                d[i] = inside[i] == target ? 0f : float.PositiveInfinity;
            }

            // 前向き（左上 → 右下）
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = y * width + x;
                    var v = d[i];
                    if (x > 0) v = Mathf.Min(v, d[i - 1] + 1f);
                    if (y > 0)
                    {
                        v = Mathf.Min(v, d[i - width] + 1f);
                        if (x > 0) v = Mathf.Min(v, d[i - width - 1] + Diagonal);
                        if (x < width - 1) v = Mathf.Min(v, d[i - width + 1] + Diagonal);
                    }

                    d[i] = v;
                }
            }

            // 後ろ向き（右下 → 左上）
            for (var y = height - 1; y >= 0; y--)
            {
                for (var x = width - 1; x >= 0; x--)
                {
                    var i = y * width + x;
                    var v = d[i];
                    if (x < width - 1) v = Mathf.Min(v, d[i + 1] + 1f);
                    if (y < height - 1)
                    {
                        v = Mathf.Min(v, d[i + width] + 1f);
                        if (x < width - 1) v = Mathf.Min(v, d[i + width + 1] + Diagonal);
                        if (x > 0) v = Mathf.Min(v, d[i + width - 1] + Diagonal);
                    }

                    d[i] = v;
                }
            }

            return d;
        }
    }
}
