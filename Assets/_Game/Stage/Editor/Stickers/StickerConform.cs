using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>シール1枚の格子（GridSide×GridSide）を、障害物の表面に沿わせる。</summary>
    public static class StickerConform
    {
        /// <summary>
        /// normal に垂直な面に u・v の軸を作り（u = 平面の s 軸を normal 回りに回した向き、v = cross(u, normal)。
        /// カメラ側から見て u が右・v が上になり、絵が裏返らない）、格子点を表面へ落とす。
        /// 当たれば その点 + 法線×surfaceOffset。外れたら（物のふちからはみ出した所）一番近い面の点 + その法線×surfaceOffset、
        /// それも無ければ 平らな面の点 + normal×surfaceOffset。
        /// </summary>
        public static void BuildGrid(StickerSurface surface, Vector3 center, Vector3 normal, float rotationDegrees, float size,
            float surfaceOffset, Vector3[] positions, Vector3[] normals)
        {
            // 格子の細かさは配列の長さから決める（ふつうは GridSide。比べるときに別の細かさも作れるように）
            var side = Mathf.Max(2, Mathf.RoundToInt(Mathf.Sqrt(positions.Length)));
            Axes(surface, normal, rotationDegrees, out var n, out var u, out var v);
            for (var j = 0; j < side; j++)
            {
                for (var i = 0; i < side; i++)
                {
                    var k = j * side + i;
                    var p = center + u * ((i / (side - 1f) - 0.5f) * size) + v * ((j / (side - 1f) - 0.5f) * size);
                    if (surface != null && TopSurface(surface, p, n, u, v, size, size / (side - 1f), out var hit, out var hitNormal))
                    {
                        positions[k] = hit + hitNormal * surfaceOffset;
                        normals[k] = hitNormal;
                    }
                    else if (surface != null && surface.ClosestPoint(p, size, out var near, out var nearNormal))
                    {
                        // 物のふちからはみ出した所は、宙に浮かせず、一番近い面（ふちの側面など）へ折り返して貼る
                        positions[k] = near + nearNormal * surfaceOffset;
                        normals[k] = nearNormal;
                    }
                    else
                    {
                        positions[k] = p + n * surfaceOffset;
                        normals[k] = n;
                    }
                }
            }
        }

        /// <summary>
        /// 格子点 p の下（−n 向き）の、シールが乗る面を探す。
        /// ふつうは p の上 size/2 から落とす。それより高い所に「広い」面があれば（鏡の太いふちなど）、その上に乗せる。
        /// 高い所の面でもまわり（spacing だけずらした4点）に同じ高さの面が無ければ、ブラシの毛のような細い物とみなして乗せない。
        /// </summary>
        private static bool TopSurface(StickerSurface surface, Vector3 p, Vector3 n, Vector3 u, Vector3 v, float size, float spacing,
            out Vector3 hit, out Vector3 hitNormal)
        {
            var low = size * 0.5f;
            var high = size;
            if (surface.Raycast(p + n * high, -n, high + low, out hit, out hitNormal))
            {
                var height = Vector3.Dot(hit - p, n);
                if (height <= low)
                {
                    return true; // いつもの範囲の中で一番上の面
                }

                // いつもの範囲より高い面。まわりにも同じくらいの高さの面が続いているか（広い出っぱりか）を見る
                var tolerance = spacing * 2f;
                var wide = 0;
                foreach (var offset in new[] { u * spacing, -u * spacing, v * spacing, -v * spacing })
                {
                    var q = p + offset;
                    if (surface.Raycast(q + n * high, -n, high + low, out var other, out _) &&
                        Mathf.Abs(Vector3.Dot(other - q, n) - height) <= tolerance)
                    {
                        wide++;
                    }
                }

                if (wide >= 3)
                {
                    return true;
                }
            }

            return surface.Raycast(p + n * low, -n, size, out hit, out hitNormal);
        }

        /// <summary>4 隅が全部 表面に当たるか（角からはみ出して宙に浮くシールを捨てるため）。</summary>
        public static bool CornersOnSurface(StickerSurface surface, Vector3 center, Vector3 normal, float rotationDegrees, float size)
        {
            if (surface == null)
            {
                return false;
            }

            Axes(surface, normal, rotationDegrees, out var n, out var u, out var v);
            for (var c = 0; c < 4; c++)
            {
                var su = (c & 1) == 0 ? -0.5f : 0.5f;
                var sv = (c & 2) == 0 ? -0.5f : 0.5f;
                var p = center + u * (su * size) + v * (sv * size);
                if (!surface.Raycast(p + n * (size * 0.5f), -n, size, out _, out _))
                {
                    return false;
                }
            }

            return true;
        }

        private static void Axes(StickerSurface surface, Vector3 normal, float rotationDegrees, out Vector3 n, out Vector3 u, out Vector3 v)
        {
            n = normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.back;
            Vector3 s, t;
            if (surface != null)
            {
                surface.PlaneAxes(out s, out t);
            }
            else
            {
                s = Vector3.right;
                t = Vector3.up;
            }

            var u0 = s - n * Vector3.Dot(s, n);
            if (u0.sqrMagnitude < 1e-6f)
            {
                u0 = t - n * Vector3.Dot(t, n);
            }

            u = Quaternion.AngleAxis(rotationDegrees, n) * u0.normalized;
            v = Vector3.Cross(u, n).normalized;
        }
    }
}
