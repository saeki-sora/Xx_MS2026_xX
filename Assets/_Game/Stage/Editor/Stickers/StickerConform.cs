using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>シール1枚の 5×5 の格子を、障害物の表面に沿わせる。</summary>
    public static class StickerConform
    {
        /// <summary>
        /// normal に垂直な面に u・v の軸を作り（u = 平面の s 軸を normal 回りに回した向き、v = cross(u, normal)。
        /// カメラ側から見て u が右・v が上になり、絵が裏返らない）、格子点を表面へ落とす。
        /// 当たれば その点 + 法線×surfaceOffset、外れたら 平らな面の点 + normal×surfaceOffset。
        /// </summary>
        public static void BuildGrid(StickerSurface surface, Vector3 center, Vector3 normal, float rotationDegrees, float size,
            float surfaceOffset, Vector3[] positions, Vector3[] normals)
        {
            const int side = StickerPlacement.GridSide;
            Axes(surface, normal, rotationDegrees, out var n, out var u, out var v);
            for (var j = 0; j < side; j++)
            {
                for (var i = 0; i < side; i++)
                {
                    var k = j * side + i;
                    var p = center + u * ((i / (side - 1f) - 0.5f) * size) + v * ((j / (side - 1f) - 0.5f) * size);
                    if (surface != null && surface.Raycast(p + n * (size * 0.5f), -n, size, out var hit, out var hitNormal))
                    {
                        positions[k] = hit + hitNormal * surfaceOffset;
                        normals[k] = hitNormal;
                    }
                    else
                    {
                        positions[k] = p + n * surfaceOffset;
                        normals[k] = n;
                    }
                }
            }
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
