using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MS2026.Stage
{
    /// <summary>
    /// 貼ったシールを1つのメッシュにまとめる（1枚 = GridSide×GridSide 頂点の格子。頂点の並びは placement の順）。
    /// UV0 = (u, v, 配列の何枚目, 見え方)、UV1 = (光り, 焦げ, ばらつき, 白いふち)。
    /// 絵柄が見つからないシール（格子の数が合わない古いシールも）は全部の頂点を中心に集めて見えなくする（番号はずらさない）。
    /// </summary>
    public static class StickerMeshBuilder
    {
        public const int VerticesPerSticker = StickerPlacement.GridSide * StickerPlacement.GridSide;
        public const int TrianglesPerSticker = (StickerPlacement.GridSide - 1) * (StickerPlacement.GridSide - 1) * 2;

        public static void Build(Mesh mesh, IReadOnlyList<StickerPlacement> placements, StickerLibrary library)
        {
            if (mesh == null)
            {
                return;
            }

            mesh.Clear();
            var count = placements?.Count ?? 0;
            var vertexCount = count * VerticesPerSticker;
            var positions = new List<Vector3>(vertexCount);
            var normals = new List<Vector3>(vertexCount);
            var uv0 = new List<Vector4>(vertexCount);
            var uv1 = new List<Vector4>(vertexCount);
            var triangles = new List<int>(count * TrianglesPerSticker * 3);
            const int side = StickerPlacement.GridSide;
            const float step = 1f / (side - 1);

            for (var s = 0; s < count; s++)
            {
                var p = placements[s];
                var design = p != null && library != null ? library.Find(p.designId) : null;
                var usable = p != null && design != null && design.slice >= 0 && HasGrid(p);
                var center = p != null ? p.center : Vector3.zero;
                var normal = p != null && p.normal.sqrMagnitude > 1e-8f ? p.normal.normalized : Vector3.back;
                var slice = usable ? design.slice : 0;
                var style = usable ? (float)design.style : 0f;
                var border = usable && design.border ? 1f : 0f;
                var seed = p != null ? p.seed : 0f;
                var baseIndex = positions.Count;

                for (var j = 0; j < side; j++)
                {
                    for (var i = 0; i < side; i++)
                    {
                        var k = j * side + i;
                        if (usable)
                        {
                            positions.Add(p.gridPositions[k]);
                            var n = p.gridNormals != null && p.gridNormals.Length == VerticesPerSticker ? p.gridNormals[k] : normal;
                            normals.Add(n.sqrMagnitude > 1e-8f ? n.normalized : normal);
                        }
                        else
                        {
                            positions.Add(center);
                            normals.Add(normal);
                        }

                        uv0.Add(new Vector4(i * step, j * step, slice, style));
                        uv1.Add(new Vector4(0f, 0f, seed, border));
                    }
                }

                // 三角形の向き: 保存した法線の側が表になるように、格子ごとに巻き方を選ぶ。
                var flip = usable && ShouldFlip(p, normal);
                for (var j = 0; j < side - 1; j++)
                {
                    for (var i = 0; i < side - 1; i++)
                    {
                        var a = baseIndex + j * side + i;
                        var b = a + 1;
                        var c = a + side;
                        var d = c + 1;
                        if (flip)
                        {
                            triangles.Add(a); triangles.Add(b); triangles.Add(c);
                            triangles.Add(b); triangles.Add(d); triangles.Add(c);
                        }
                        else
                        {
                            triangles.Add(a); triangles.Add(c); triangles.Add(b);
                            triangles.Add(b); triangles.Add(c); triangles.Add(d);
                        }
                    }
                }
            }

            mesh.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(triangles, 0, true);
            mesh.RecalculateBounds();
        }

        /// <summary>光り・焦げを UV1 に書く（x=光り, y=焦げ, z=ばらつき, w=白いふち）。mesh.SetUVs(1, uv1) は呼び出し側が行う。</summary>
        public static void WriteHeat(List<Vector4> uv1, IReadOnlyList<StickerPlacement> placements, StickerLibrary library, StickerHeatState heat)
        {
            uv1.Clear();
            var count = placements?.Count ?? 0;
            for (var s = 0; s < count; s++)
            {
                var p = placements[s];
                var design = p != null && library != null ? library.Find(p.designId) : null;
                var border = design != null && design.border ? 1f : 0f;
                var glow = heat != null ? heat.GetGlow(s) : 0f;
                var burn = heat != null ? heat.GetBurn(s) : 0f;
                var value = new Vector4(glow, burn, p != null ? p.seed : 0f, border);
                for (var k = 0; k < VerticesPerSticker; k++)
                {
                    uv1.Add(value);
                }
            }
        }

        private static bool HasGrid(StickerPlacement p) => p.gridPositions != null && p.gridPositions.Length == VerticesPerSticker;

        // 「a→c→b」の巻き方（Unity の左手系で、格子の u・v から見た表）の向きが、保存した法線と逆なら裏返す。
        private static bool ShouldFlip(StickerPlacement p, Vector3 normal)
        {
            var g = p.gridPositions;
            const int side = StickerPlacement.GridSide;
            var a = g[0];
            var b = g[side - 1];
            var c = g[(side - 1) * side];
            var face = Vector3.Cross(c - a, b - a);
            return Vector3.Dot(face, normal) < 0f;
        }
    }
}
