using System.Collections.Generic;
using MS2026.Stage.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace MS2026.Stage.Tests.EditMode
{
    public sealed class StickerScatterTests
    {
        private static readonly StickerScatterSettings Settings = new StickerScatterSettings
        {
            Density = 1f,
            SizeScale = 1f,
            RotationJitterDegrees = 35f,
            Seed = 3,
            Spacing = 0.62f,
            MaxSlopeDegrees = 60f,
            SurfaceOffset = 0.004f,
            LayerStep = 0.0003f
        };

        [Test]
        public void Raycast_HitsCubeTopFromAbove()
        {
            var s = new StickerSurface(CubeVerts(), CubeTris(), Vector3.forward);
            Assert.IsTrue(s.Raycast(new Vector3(0.1f, 0.2f, -3f), Vector3.forward, 10f, out var p, out var n));
            Assert.AreEqual(-0.5f, p.z, 1e-4f);
            Assert.AreEqual(-1f, n.z, 1e-4f);
        }

        [Test]
        public void Cube_FacingAreaIsTopFaceOnly()
        {
            var s = Surface();
            Assert.AreEqual(1f, s.FacingArea, 1e-4f);
            Assert.AreEqual(-0.5f, s.PlaneBounds.xMin, 1e-4f);
            Assert.AreEqual(0.5f, s.PlaneBounds.yMax, 1e-4f);
        }

        [Test]
        public void BuildGrid_OnFlatTop_AllPointsOnSurfacePlusOffset()
        {
            var s = Surface();
            var pos = new Vector3[25];
            var nrm = new Vector3[25];
            StickerConform.BuildGrid(s, new Vector3(0, 0, -0.5f), new Vector3(0, 0, -1), 30f, 0.3f, 0.004f, pos, nrm);
            foreach (var p in pos)
            {
                Assert.AreEqual(-0.504f, p.z, 1e-4f);
            }

            foreach (var n in nrm)
            {
                Assert.AreEqual(-1f, n.z, 1e-4f);
            }
        }

        [Test]
        public void BuildGrid_SeenFromCamera_UIsRightAndVIsUp()
        {
            // カメラ（−Z 側）から見て、絵が裏返らない（u が +X、v が +Y）。
            var pos = new Vector3[25];
            var nrm = new Vector3[25];
            StickerConform.BuildGrid(Surface(), new Vector3(0, 0, -0.5f), new Vector3(0, 0, -1), 0f, 0.4f, 0.004f, pos, nrm);
            Assert.Greater(pos[4].x, pos[0].x);
            Assert.Greater(pos[20].y, pos[0].y);
        }

        [Test]
        public void Scatter_CubeTop_CornersStayOnTopFace()
        {
            var designs = new List<StickerDesign> { new StickerDesign { id = "a", sizeMeters = 0.2f } };
            var list = StickerScatter.Scatter(Surface(), Settings, designs, new List<StickerPlacement>());
            Assert.Greater(list.Count, 0);
            Assert.LessOrEqual(list.Count, 25);
            for (var k = 0; k < list.Count; k++)
            {
                var p = list[k];
                Assert.AreEqual(-1f, p.normal.z, 1e-3f);
                Assert.AreEqual(-0.5f - (0.004f + 0.0003f * k), p.center.z, 1e-4f); // 後ろほど上（重ね順）
                foreach (var i in new[] { 0, 4, 20, 24 })
                {
                    Assert.LessOrEqual(Mathf.Abs(p.gridPositions[i].x), 0.5001f);
                    Assert.LessOrEqual(Mathf.Abs(p.gridPositions[i].y), 0.5001f);
                }
            }
        }

        [Test]
        public void Scatter_SameSeed_SameResult()
        {
            var designs = new List<StickerDesign>
            {
                new StickerDesign { id = "a", sizeMeters = 0.2f },
                new StickerDesign { id = "b", sizeMeters = 0.15f }
            };
            var a = StickerScatter.Scatter(Surface(), Settings, designs, new List<StickerPlacement>());
            var b = StickerScatter.Scatter(Surface(), Settings, designs, new List<StickerPlacement>());
            Assert.AreEqual(a.Count, b.Count);
            for (var i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].center, b[i].center);
                Assert.AreEqual(a[i].designId, b[i].designId);
                Assert.AreEqual(a[i].rotationDegrees, b[i].rotationDegrees);
            }
        }

        [Test]
        public void Scatter_KeepsHandEditedFirstAndUnchanged()
        {
            var surface = Surface();
            var design = new StickerDesign { id = "a", sizeMeters = 0.2f };
            var hand = StickerScatter.Place(surface, new Vector3(0.1f, -0.1f, -0.5f), new Vector3(0, 0, -1), design, 0.3f, 10f, 0.5f, 0.004f);
            hand.handEdited = true;
            var center = hand.center;
            var keep = new List<StickerPlacement> { hand };

            var list = StickerScatter.Scatter(surface, Settings, new List<StickerDesign> { design }, keep);

            Assert.AreSame(hand, list[0]);
            Assert.AreEqual(center, list[0].center);
            Assert.IsTrue(list[0].handEdited);
            for (var i = 1; i < list.Count; i++)
            {
                var limit = (hand.size + list[i].size) * 0.5f * Settings.Spacing;
                Assert.GreaterOrEqual(Vector3.Distance(list[i].center, hand.center) + 0.01f, limit);
            }
        }

        [Test]
        public void Scatter_NoDesigns_ReturnsOnlyKeep()
        {
            var surface = Surface();
            var one = StickerScatter.Place(surface, new Vector3(0, 0, -0.5f), new Vector3(0, 0, -1), new StickerDesign { id = "a" }, 0.2f, 0f, 0f, 0.004f);
            var keep = new List<StickerPlacement> { one };
            var list = StickerScatter.Scatter(surface, Settings, new List<StickerDesign>(), keep);
            CollectionAssert.AreEqual(keep, list);
        }

        [Test]
        public void Signature_ChangesWhenModelMoves()
        {
            var root = new GameObject("layer");
            var model = new GameObject("model");
            model.transform.SetParent(root.transform);
            try
            {
                var a = StickerSurfaceSignature.Compute(model.transform, root.transform);
                model.transform.localPosition = new Vector3(0.1f, 0, 0);
                Assert.AreNotEqual(a, StickerSurfaceSignature.Compute(model.transform, root.transform));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static StickerSurface Surface() => new StickerSurface(CubeVerts(), CubeTris(), Vector3.forward);

        // 中心が原点・1 辺 1 の立方体。面ごとに 4 頂点、外向きの法線（Unity の巻き: cross(b-a, c-a) が外向き）。上の面は z = −0.5。
        private static List<Vector3> CubeVerts()
        {
            var v = new List<Vector3>();
            void Face(Vector3 n, Vector3 a, Vector3 b)
            {
                // n = 外向き、a・b = 面の2軸。三角形 (0,1,2) の cross(1-0, 2-0) = −cross(a, b) なので、cross(a, b) = −n になるよう並べる
                var c = n * 0.5f;
                v.Add(c - a * 0.5f - b * 0.5f);
                v.Add(c - a * 0.5f + b * 0.5f);
                v.Add(c + a * 0.5f + b * 0.5f);
                v.Add(c + a * 0.5f - b * 0.5f);
            }

            Face(Vector3.back, Vector3.right, Vector3.up);     // 上（−Z）
            Face(Vector3.forward, Vector3.up, Vector3.right);  // 下（+Z）
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.up, Vector3.forward);
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.forward, Vector3.right);
            return v;
        }

        private static List<int> CubeTris()
        {
            var t = new List<int>();
            for (var f = 0; f < 6; f++)
            {
                var o = f * 4;
                t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }

            return t;
        }
    }
}
