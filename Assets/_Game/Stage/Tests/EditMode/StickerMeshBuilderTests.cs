using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MS2026.Stage.Tests.EditMode
{
    public sealed class StickerMeshBuilderTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
            {
                if (o != null)
                {
                    Object.DestroyImmediate(o);
                }
            }

            _created.Clear();
        }

        [Test]
        public void Build_TwoStickers_MakesTwoGridsOfVerticesAndTriangles()
        {
            var lib = Library(("a", StickerStyle.Holo, 2));
            var mesh = NewMesh();
            StickerMeshBuilder.Build(mesh, new[] { FlatPlacement("a", Vector3.zero), FlatPlacement("a", Vector3.right * 3) }, lib);
            Assert.AreEqual(2 * StickerMeshBuilder.VerticesPerSticker, mesh.vertexCount);
            Assert.AreEqual(2 * StickerMeshBuilder.TrianglesPerSticker * 3, mesh.triangles.Length);
            var uv0 = new List<Vector4>();
            mesh.GetUVs(0, uv0);
            Assert.AreEqual(2f, uv0[0].z);
            Assert.AreEqual((float)StickerStyle.Holo, uv0[0].w);
            Assert.AreEqual(new Vector4(1f, 1f, 2f, 1f), uv0[StickerMeshBuilder.VerticesPerSticker - 1]);
        }

        [Test]
        public void Build_TrianglesFaceTheStoredNormal()
        {
            var mesh = NewMesh();
            StickerMeshBuilder.Build(mesh, new[] { FlatPlacement("a", Vector3.zero) }, Library(("a", StickerStyle.Paper, 0)));
            var v = mesh.vertices;
            var t = mesh.triangles;
            for (var i = 0; i < t.Length; i += 3)
            {
                var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Assert.Greater(Vector3.Dot(n, new Vector3(0, 0, -1)), 0f);
            }
        }

        [Test]
        public void Build_MissingDesign_CollapsesToCenterAndKeepsIndices()
        {
            var mesh = NewMesh();
            var c = new Vector3(5, 0, 0);
            StickerMeshBuilder.Build(mesh, new[] { FlatPlacement("gone", c), FlatPlacement("a", Vector3.zero) }, Library(("a", StickerStyle.Paper, 0)));
            var v = mesh.vertices;
            const int n = StickerMeshBuilder.VerticesPerSticker;
            Assert.AreEqual(2 * n, v.Length);
            for (var i = 0; i < n; i++)
            {
                Assert.AreEqual(c, v[i]);
            }

            Assert.AreNotEqual(v[n], v[2 * n - 1]);
        }

        [Test]
        public void WriteHeat_PutsGlowBurnSeedBorder()
        {
            var p = FlatPlacement("a", Vector3.zero);
            p.seed = 0.7f;
            var lib = Library(("a", StickerStyle.Puffy, 0));
            lib.designs[0].border = false;
            var heat = new StickerHeatState(1);
            heat.Pulse(0, 1f, new StickerHeatRates(1, 1, 0.5f, 1, 0.8f, 0.2f));
            var uv1 = new List<Vector4>();
            StickerMeshBuilder.WriteHeat(uv1, new[] { p }, lib, heat);
            Assert.AreEqual(StickerMeshBuilder.VerticesPerSticker, uv1.Count);
            Assert.AreEqual(new Vector4(0.8f, 0.2f, 0.7f, 0f), uv1[0]);
        }

        private Mesh NewMesh()
        {
            var mesh = new Mesh();
            _created.Add(mesh);
            return mesh;
        }

        private StickerLibrary Library(params (string id, StickerStyle style, int slice)[] designs)
        {
            var lib = ScriptableObject.CreateInstance<StickerLibrary>();
            _created.Add(lib);
            foreach (var (id, style, slice) in designs)
            {
                lib.designs.Add(new StickerDesign { id = id, displayName = id, style = style, slice = slice, border = true, sizeMeters = 1f });
            }

            return lib;
        }

        // z = 0 の平面に貼った 1×1 のシール（法線 (0,0,-1) = カメラ側）。
        private static StickerPlacement FlatPlacement(string id, Vector3 center)
        {
            const int side = StickerPlacement.GridSide;
            var p = new StickerPlacement
            {
                designId = id,
                center = center,
                normal = new Vector3(0, 0, -1),
                size = 1f,
                gridPositions = new Vector3[side * side],
                gridNormals = new Vector3[side * side]
            };
            for (var j = 0; j < side; j++)
            {
                for (var i = 0; i < side; i++)
                {
                    p.gridPositions[j * side + i] = center + new Vector3(i / (side - 1f) - 0.5f, j / (side - 1f) - 0.5f, 0f);
                    p.gridNormals[j * side + i] = new Vector3(0, 0, -1);
                }
            }

            return p;
        }
    }
}
