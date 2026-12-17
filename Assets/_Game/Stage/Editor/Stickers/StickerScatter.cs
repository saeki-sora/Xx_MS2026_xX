using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>自動でばらまくときの設定。</summary>
    public struct StickerScatterSettings
    {
        public float Density;
        public float SizeScale;
        public float RotationJitterDegrees;
        public int Seed;

        /// <summary>中心どうしの間隔（2枚の大きさの平均 × この値より近ければ置かない）。1 未満なので少し重なってよい。</summary>
        public float Spacing;

        /// <summary>この傾きより急な面には貼らない（度）。</summary>
        public float MaxSlopeDegrees;

        /// <summary>貼る枚数の上限（0 なら壁の上限 <see cref="StageStickerLayer.MaxStickers"/>）。</summary>
        public int MaxCount;

        /// <summary>面から浮かせる量（m）。</summary>
        public float SurfaceOffset;

        /// <summary>重ね順 1 つぶんに足す浮かせる量（m）。後ろのシールほど上に来る。</summary>
        public float LayerStep;

        public static StickerScatterSettings From(StageStickerLayer layer) => new StickerScatterSettings
        {
            Density = layer != null ? layer.density : 1f,
            SizeScale = layer != null ? layer.sizeScale : 1f,
            RotationJitterDegrees = layer != null ? layer.rotationJitterDegrees : 35f,
            Seed = layer != null ? layer.seed : 1,
            MaxCount = StickerLayerOps.MaxStickers(layer),
            Spacing = 0.62f,
            MaxSlopeDegrees = 60f,
            SurfaceOffset = 0.004f,
            LayerStep = 0.0003f
        };

        /// <summary>list の i 番目のシールを面から浮かせる量。</summary>
        public float OffsetAt(int index) => SurfaceOffset + LayerStep * index;
    }

    /// <summary>
    /// 表面に沿わせてシールを自動でばらまく。結果は「keep をそのまま先頭に」＋新しいシール。
    /// list の順番がそのまま重ね順（後ろほど上）で、i 番目は面から SurfaceOffset + LayerStep × i だけ浮かせる。
    /// </summary>
    public static class StickerScatter
    {
        public static List<StickerPlacement> Scatter(StickerSurface surface, in StickerScatterSettings settings,
            IReadOnlyList<StickerDesign> designs, IReadOnlyList<StickerPlacement> keep)
        {
            var result = new List<StickerPlacement>();
            if (keep != null)
            {
                result.AddRange(keep);
            }

            if (surface == null || designs == null || designs.Count == 0)
            {
                return result;
            }

            var sizeSum = 0f;
            foreach (var d in designs)
            {
                sizeSum += Mathf.Max(0.05f, d.sizeMeters);
            }

            var averageSize = sizeSum / designs.Count * Mathf.Max(0.01f, settings.SizeScale);
            var target = Mathf.Min(settings.MaxCount > 0 ? settings.MaxCount : StageStickerLayer.MaxStickers, Mathf.RoundToInt(settings.Density * surface.FacingArea / (averageSize * averageSize)));
            var toMake = target - result.Count;
            if (toMake <= 0)
            {
                return result;
            }

            var random = new System.Random(settings.Seed);
            var bounds = surface.PlaneBounds;
            var minFacing = Mathf.Cos(settings.MaxSlopeDegrees * Mathf.Deg2Rad);
            var up = -surface.ProjectDirection;
            var attempts = target * 40;
            var made = 0;
            for (var attempt = 0; attempt < attempts && made < toMake; attempt++)
            {
                // 乱数は毎回同じ順番で引く（同じ種なら同じ結果）
                var rs = (float)random.NextDouble();
                var rt = (float)random.NextDouble();
                var rd = random.Next(designs.Count);
                var rsize = (float)random.NextDouble();
                var rrot = (float)random.NextDouble();
                var rseed = (float)random.NextDouble();

                var planePoint = new Vector2(Mathf.Lerp(bounds.xMin, bounds.xMax, rs), Mathf.Lerp(bounds.yMin, bounds.yMax, rt));
                if (!surface.ProjectDown(planePoint, out var point, out var normal) || Vector3.Dot(normal, up) < minFacing)
                {
                    continue;
                }

                var design = designs[rd];
                var size = Mathf.Max(0.05f, design.sizeMeters) * settings.SizeScale * Mathf.Lerp(0.85f, 1.15f, rsize);
                var rotation = (rrot * 2f - 1f) * settings.RotationJitterDegrees;
                if (!StickerConform.CornersOnSurface(surface, point, normal, rotation, size) || TooClose(result, point, size, settings.Spacing))
                {
                    continue;
                }

                result.Add(Place(surface, point, normal, design, size, rotation, rseed, settings.OffsetAt(result.Count)));
                made++;
            }

            return result;
        }

        /// <summary>シール1枚を作る（格子は表面に沿わせる。center = point + normal × surfaceOffset）。</summary>
        public static StickerPlacement Place(StickerSurface surface, Vector3 point, Vector3 normal, StickerDesign design,
            float size, float rotationDegrees, float seed, float surfaceOffset)
        {
            var n = normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.back;
            var placement = new StickerPlacement
            {
                designId = design != null ? design.id : null,
                center = point + n * surfaceOffset,
                normal = n,
                rotationDegrees = rotationDegrees,
                size = size,
                seed = seed,
                handEdited = false,
                gridPositions = new Vector3[StickerMeshBuilder.VerticesPerSticker],
                gridNormals = new Vector3[StickerMeshBuilder.VerticesPerSticker]
            };
            StickerConform.BuildGrid(surface, point, n, rotationDegrees, size, surfaceOffset, placement.gridPositions, placement.gridNormals);
            return placement;
        }

        /// <summary>
        /// すでにあるシールの格子を、別の浮かせる量（重ね順が変わったとき）で作り直す。絵柄・大きさ・回転・向きはそのまま。
        /// </summary>
        public static void Rebuild(StickerSurface surface, StickerPlacement placement, float surfaceOffset)
        {
            if (placement == null)
            {
                return;
            }

            var n = placement.normal.sqrMagnitude > 1e-12f ? placement.normal.normalized : Vector3.back;
            var point = placement.center - n * surfaceOffset;
            if (surface != null && surface.Raycast(placement.center + n * (placement.size * 0.5f), -n, placement.size, out var hit, out _))
            {
                point = hit;
            }

            placement.center = point + n * surfaceOffset;
            placement.normal = n;
            if (placement.gridPositions == null || placement.gridPositions.Length != StickerMeshBuilder.VerticesPerSticker)
            {
                placement.gridPositions = new Vector3[StickerMeshBuilder.VerticesPerSticker];
            }

            if (placement.gridNormals == null || placement.gridNormals.Length != StickerMeshBuilder.VerticesPerSticker)
            {
                placement.gridNormals = new Vector3[StickerMeshBuilder.VerticesPerSticker];
            }

            StickerConform.BuildGrid(surface, point, n, placement.rotationDegrees, placement.size, surfaceOffset, placement.gridPositions, placement.gridNormals);
        }

        private static bool TooClose(List<StickerPlacement> existing, Vector3 point, float size, float spacing)
        {
            foreach (var other in existing)
            {
                if (other == null)
                {
                    continue;
                }

                var limit = (other.size + size) * 0.5f * spacing;
                if ((other.center - point).sqrMagnitude < limit * limit)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
