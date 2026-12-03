using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// 絵柄の PNG を 256×256 の配列テクスチャに詰める。RGB = 絵の色（形の外も近い色で埋める）、A = 形からの距離（0.5 + 距離px/48）。
    /// PNG はインポート設定に頼らず、ファイルをそのまま読む。配列は絵柄の一覧のアセットの中に入れる。
    /// </summary>
    public static class StickerLibraryPacker
    {
        private const string AtlasName = "StickerAtlas";

        public static bool Pack(StickerLibrary library, out string message)
        {
            message = null;
            if (library == null)
            {
                return false;
            }

            const int tile = StickerLibrary.TileSize;
            var tiles = new List<Color32[]>();
            var missing = new List<string>();
            foreach (var design in library.designs)
            {
                if (design == null)
                {
                    continue;
                }

                var pixels = LoadTile(design.sourceGuid);
                if (pixels == null)
                {
                    design.slice = -1;
                    missing.Add(string.IsNullOrEmpty(design.displayName) ? "（名前なし）" : design.displayName);
                    continue;
                }

                design.slice = tiles.Count;
                tiles.Add(pixels);
            }

            var libraryPath = AssetDatabase.GetAssetPath(library);
            var old = library.atlas;
            library.atlas = null;
            if (old != null && !string.IsNullOrEmpty(libraryPath) && AssetDatabase.GetAssetPath(old) == libraryPath)
            {
                AssetDatabase.RemoveObjectFromAsset(old);
                Object.DestroyImmediate(old, true);
            }

            if (tiles.Count > 0)
            {
                var atlas = new Texture2DArray(tile, tile, tiles.Count, TextureFormat.RGBA32, true, false)
                {
                    name = AtlasName,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    anisoLevel = 4
                };
                for (var i = 0; i < tiles.Count; i++)
                {
                    atlas.SetPixels32(tiles[i], i, 0);
                }

                atlas.Apply(true, false);
                if (!string.IsNullOrEmpty(libraryPath))
                {
                    AssetDatabase.AddObjectToAsset(atlas, library);
                }

                library.atlas = atlas;
            }

            if (library.material != null)
            {
                library.material.SetTexture(StickerShaderIds.Atlas, library.atlas);
                EditorUtility.SetDirty(library.material);
            }

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            StickerMeshAssets.RebuildAllUsing(library);

            if (missing.Count > 0)
            {
                message = $"PNG が見つからない絵柄があります（そのシールは見えません）: {string.Join("、", missing)}";
            }

            return missing.Count == 0;
        }

        /// <summary>PNG を 1 枚ぶんの画素（256×256）にする。読めなければ null。</summary>
        public static Color32[] LoadTile(string sourceGuid)
        {
            if (string.IsNullOrEmpty(sourceGuid))
            {
                return null;
            }

            var path = AssetDatabase.GUIDToAssetPath(sourceGuid);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return null;
            }

            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(path), false))
                {
                    return null;
                }

                return BuildTile(source);
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        private static Color32[] BuildTile(Texture2D source)
        {
            const int tile = StickerLibrary.TileSize;
            const int count = tile * tile;
            var rect = StickerPackMath.FitRect(source.width, source.height, tile, StickerLibrary.PaddingPx);
            var colors = new Color[count];
            var inside = new bool[count];
            var known = new bool[count];
            // 大きな絵を縮めるときは、1 画素に入る元の画素をならして読む（1 点だけ読むと細い線・文字がぎざぎざになる）。
            var sx = rect.width > 0 ? Mathf.Clamp(Mathf.CeilToInt((float)source.width / rect.width), 1, 8) : 1;
            var sy = rect.height > 0 ? Mathf.Clamp(Mathf.CeilToInt((float)source.height / rect.height), 1, 8) : 1;
            for (var y = 0; y < tile; y++)
            {
                for (var x = 0; x < tile; x++)
                {
                    var i = y * tile + x;
                    if (rect.width <= 0 || x < rect.xMin || x >= rect.xMax || y < rect.yMin || y >= rect.yMax)
                    {
                        continue;
                    }

                    var premul = Vector3.zero;
                    var alpha = 0f;
                    for (var j = 0; j < sy; j++)
                    {
                        for (var k = 0; k < sx; k++)
                        {
                            var u = (x - rect.xMin + (k + 0.5f) / sx) / rect.width;
                            var v = (y - rect.yMin + (j + 0.5f) / sy) / rect.height;
                            var s = source.GetPixelBilinear(u, v);
                            premul += new Vector3(s.r, s.g, s.b) * s.a;
                            alpha += s.a;
                        }
                    }

                    var a = alpha / (sx * sy);
                    var rgb = alpha > 1e-5f ? premul / alpha : Vector3.zero;
                    var c = new Color(rgb.x, rgb.y, rgb.z, a);
                    colors[i] = c;
                    inside[i] = c.a >= 0.5f;
                    known[i] = inside[i];
                }
            }

            var distance = StickerSdf.Compute(inside, tile, tile, StickerLibrary.SdfRangePx);
            Bleed(colors, known, tile);

            var pixels = new Color32[count];
            for (var i = 0; i < count; i++)
            {
                var c = colors[i];
                var a = Mathf.Clamp01(0.5f + distance[i] / (2f * StickerLibrary.SdfRangePx));
                pixels[i] = new Color(c.r, c.g, c.b, a);
            }

            return pixels;
        }

        // 形の外の色を、内側の色で埋める（にじませる）。ふち・ミップでも黒っぽい色がにじみ出ないように。
        private static void Bleed(Color[] colors, bool[] known, int size)
        {
            var count = size * size;
            var next = new bool[count];
            var buffer = new Color[count];
            for (var pass = 0; pass < 8; pass++)
            {
                System.Array.Copy(known, next, count);
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var i = y * size + x;
                        if (known[i])
                        {
                            continue;
                        }

                        var sum = Color.clear;
                        var n = 0;
                        for (var dy = -1; dy <= 1; dy++)
                        {
                            for (var dx = -1; dx <= 1; dx++)
                            {
                                var nx = x + dx;
                                var ny = y + dy;
                                if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= size || ny >= size)
                                {
                                    continue;
                                }

                                var j = ny * size + nx;
                                if (known[j])
                                {
                                    sum += colors[j];
                                    n++;
                                }
                            }
                        }

                        if (n > 0)
                        {
                            buffer[i] = sum / n;
                            next[i] = true;
                        }
                    }
                }

                for (var i = 0; i < count; i++)
                {
                    if (next[i] && !known[i])
                    {
                        colors[i] = buffer[i];
                    }
                }

                System.Array.Copy(next, known, count);
            }

            // それでも届かない所は、内側の色の平均で埋める。
            var average = Color.clear;
            var total = 0;
            for (var i = 0; i < count; i++)
            {
                if (known[i])
                {
                    average += colors[i];
                    total++;
                }
            }

            average = total > 0 ? average / total : Color.white;
            for (var i = 0; i < count; i++)
            {
                if (!known[i])
                {
                    colors[i] = average;
                }
            }
        }
    }
}
