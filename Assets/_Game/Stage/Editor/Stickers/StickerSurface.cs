using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// シールを貼る面（障害物のモデルの三角形）。座標は子「Stickers」のローカル。
    /// 「上から下へ」の向き（<see cref="ProjectDirection"/> = ワールドの +Z）に投影して貼る。
    /// 三角形が多いモデルでも速いよう、投影した平面の格子で三角形をバケツ分けしてある。
    /// </summary>
    public sealed class StickerSurface
    {
        private const int MaxCellsPerSide = 96;

        private readonly Vector3[] _v;
        private readonly int[] _t;
        private readonly Vector3[] _n;
        private readonly Vector3 _axisS;
        private readonly Vector3 _axisT;
        private readonly float _minAlong;
        private readonly float _maxAlong;
        private readonly Bounds _bounds;
        private readonly Rect _planeBounds;
        private readonly float _facingArea;

        private readonly List<int>[] _cells;
        private readonly Vector2 _gridMin;
        private readonly float _cellSize;
        private readonly int _gridW;
        private readonly int _gridH;
        private readonly int[] _stamp;
        private int _stampId;

        public StickerSurface(List<Vector3> vertices, List<int> triangles, Vector3 projectDirection)
        {
            ProjectDirection = projectDirection.sqrMagnitude > 1e-12f ? projectDirection.normalized : Vector3.forward;
            PlaneAxes(out _axisS, out _axisT);

            _v = vertices != null ? vertices.ToArray() : new Vector3[0];
            var triCount = triangles != null ? triangles.Count / 3 : 0;
            _t = new int[triCount * 3];
            _n = new Vector3[triCount];
            var up = -ProjectDirection;
            var hasBounds = false;
            var planeMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var planeMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            var allMin = planeMin;
            var allMax = planeMax;
            _minAlong = float.PositiveInfinity;
            _maxAlong = float.NegativeInfinity;

            for (var i = 0; i < triCount; i++)
            {
                var a = triangles[i * 3];
                var b = triangles[i * 3 + 1];
                var c = triangles[i * 3 + 2];
                _t[i * 3] = a;
                _t[i * 3 + 1] = b;
                _t[i * 3 + 2] = c;
                if (!Valid(a) || !Valid(b) || !Valid(c))
                {
                    continue;
                }

                var cross = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
                var len = cross.magnitude;
                if (len < 1e-12f)
                {
                    continue;
                }

                _n[i] = cross / len;
                var facing = Vector3.Dot(_n[i], up);
                foreach (var k in new[] { a, b, c })
                {
                    var st = ToPlane(_v[k]);
                    allMin = Vector2.Min(allMin, st);
                    allMax = Vector2.Max(allMax, st);
                    var along = Vector3.Dot(_v[k], ProjectDirection);
                    _minAlong = Mathf.Min(_minAlong, along);
                    _maxAlong = Mathf.Max(_maxAlong, along);
                    if (!hasBounds)
                    {
                        _bounds = new Bounds(_v[k], Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        _bounds.Encapsulate(_v[k]);
                    }

                    if (facing >= 0.5f)
                    {
                        planeMin = Vector2.Min(planeMin, st);
                        planeMax = Vector2.Max(planeMax, st);
                    }
                }

                if (facing >= 0.5f)
                {
                    _facingArea += 0.5f * len * facing;
                }
            }

            _planeBounds = planeMin.x <= planeMax.x ? Rect.MinMaxRect(planeMin.x, planeMin.y, planeMax.x, planeMax.y) : new Rect(0, 0, 0, 0);
            _stamp = new int[triCount];
            if (!hasBounds)
            {
                _cells = new List<int>[0];
                return;
            }

            // 平面の格子でバケツ分け
            var extent = Mathf.Max(allMax.x - allMin.x, allMax.y - allMin.y);
            _cellSize = Mathf.Max(extent / MaxCellsPerSide, 1e-4f);
            _gridMin = allMin;
            _gridW = Mathf.Clamp(Mathf.CeilToInt((allMax.x - allMin.x) / _cellSize) + 1, 1, MaxCellsPerSide + 1);
            _gridH = Mathf.Clamp(Mathf.CeilToInt((allMax.y - allMin.y) / _cellSize) + 1, 1, MaxCellsPerSide + 1);
            _cells = new List<int>[_gridW * _gridH];
            for (var i = 0; i < triCount; i++)
            {
                if (_n[i] == Vector3.zero)
                {
                    continue;
                }

                var p0 = ToPlane(_v[_t[i * 3]]);
                var p1 = ToPlane(_v[_t[i * 3 + 1]]);
                var p2 = ToPlane(_v[_t[i * 3 + 2]]);
                CellRange(Vector2.Min(p0, Vector2.Min(p1, p2)), Vector2.Max(p0, Vector2.Max(p1, p2)), out var x0, out var y0, out var x1, out var y1);
                for (var y = y0; y <= y1; y++)
                {
                    for (var x = x0; x <= x1; x++)
                    {
                        var cell = y * _gridW + x;
                        (_cells[cell] ??= new List<int>()).Add(i);
                    }
                }
            }
        }

        /// <summary>「上から下へ」の向き（正規化済み）。</summary>
        public Vector3 ProjectDirection { get; }

        /// <summary>上を向いた三角形（傾き 60° まで）を平面に写した範囲。</summary>
        public Rect PlaneBounds => _planeBounds;

        /// <summary>上を向いた三角形を平面に写した面積の合計。</summary>
        public float FacingArea => _facingArea;

        /// <summary>障害物のモデルから作る。モデルが入っていなければ null（Visual に戻すと子の「Stickers」自身まで拾うため）。</summary>
        public static StickerSurface FromProp(StageProp prop, Transform layer)
        {
            if (prop == null || layer == null || prop.modelRoot == null)
            {
                return null;
            }

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Collect(prop.modelRoot, layer, vertices, triangles);
            return new StickerSurface(vertices, triangles, layer.InverseTransformDirection(Vector3.forward));
        }

        /// <summary>ProjectDirection に垂直な2軸（Vector3.up を基準に作る。平行なら Vector3.right）。</summary>
        public void PlaneAxes(out Vector3 axisS, out Vector3 axisT)
        {
            var reference = Mathf.Abs(Vector3.Dot(ProjectDirection, Vector3.up)) > 0.999f ? Vector3.right : Vector3.up;
            axisS = Vector3.Cross(reference, ProjectDirection).normalized;
            axisT = Vector3.Cross(ProjectDirection, axisS).normalized;
        }

        /// <summary>
        /// 一番近い三角形に当てる（裏表どちらでも当たり、法線は光線の来た側へ向ける。取り込んだモデルの面の向きが逆でも貼れるように）。
        /// </summary>
        public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out Vector3 point, out Vector3 normal)
        {
            point = default;
            normal = default;
            if (_cells.Length == 0 || direction.sqrMagnitude < 1e-12f || maxDistance <= 0f)
            {
                return false;
            }

            direction.Normalize();
            // 面の全体を囲む箱の中だけを調べる
            var expanded = _bounds;
            expanded.Expand(1e-3f);
            if (!ClipToBounds(expanded, origin, direction, maxDistance, out var tMin, out var tMax))
            {
                return false;
            }

            var a = ToPlane(origin + direction * tMin);
            var b = ToPlane(origin + direction * tMax);
            CellRange(Vector2.Min(a, b), Vector2.Max(a, b), out var x0, out var y0, out var x1, out var y1);
            _stampId++;
            if (_stampId == int.MaxValue)
            {
                System.Array.Clear(_stamp, 0, _stamp.Length);
                _stampId = 1;
            }

            var best = maxDistance;
            var found = -1;
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    var list = _cells[y * _gridW + x];
                    if (list == null)
                    {
                        continue;
                    }

                    foreach (var tri in list)
                    {
                        if (_stamp[tri] == _stampId)
                        {
                            continue;
                        }

                        _stamp[tri] = _stampId;
                        if (Intersect(origin, direction, tri, out var dist) && dist <= best)
                        {
                            best = dist;
                            found = tri;
                        }
                    }
                }
            }

            if (found < 0)
            {
                return false;
            }

            point = origin + direction * best;
            normal = _n[found];
            if (Vector3.Dot(normal, direction) > 0f)
            {
                normal = -normal;
            }

            return true;
        }

        /// <summary>
        /// p に一番近い表面の点（maxDistance 以内）。法線は p の側へ向ける。
        /// シールが物のふちからはみ出した所を、ふちの側面へ折り返して貼るのに使う。
        /// </summary>
        public bool ClosestPoint(Vector3 p, float maxDistance, out Vector3 point, out Vector3 normal)
        {
            point = default;
            normal = default;
            if (_cells.Length == 0 || maxDistance <= 0f)
            {
                return false;
            }

            var center = ToPlane(p);
            var reach = new Vector2(maxDistance, maxDistance);
            CellRange(center - reach, center + reach, out var x0, out var y0, out var x1, out var y1);
            _stampId++;
            if (_stampId == int.MaxValue)
            {
                System.Array.Clear(_stamp, 0, _stamp.Length);
                _stampId = 1;
            }

            var best = maxDistance * maxDistance;
            var found = -1;
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    var list = _cells[y * _gridW + x];
                    if (list == null)
                    {
                        continue;
                    }

                    foreach (var tri in list)
                    {
                        if (_stamp[tri] == _stampId)
                        {
                            continue;
                        }

                        _stamp[tri] = _stampId;
                        var q = ClosestOnTriangle(p, _v[_t[tri * 3]], _v[_t[tri * 3 + 1]], _v[_t[tri * 3 + 2]]);
                        var d = (q - p).sqrMagnitude;
                        if (d < best)
                        {
                            best = d;
                            found = tri;
                            point = q;
                        }
                    }
                }
            }

            if (found < 0)
            {
                return false;
            }

            normal = _n[found];
            if (Vector3.Dot(p - point, normal) < 0f)
            {
                normal = -normal;
            }

            return true;
        }

        // 三角形の上で p に一番近い点（Ericson『Real-Time Collision Detection』5.1.5）
        private static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var ap = p - a;
            var d1 = Vector3.Dot(ab, ap);
            var d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f)
            {
                return a;
            }

            var bp = p - b;
            var d3 = Vector3.Dot(ab, bp);
            var d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3)
            {
                return b;
            }

            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
            {
                return a + ab * (d1 / (d1 - d3));
            }

            var cp = p - c;
            var d5 = Vector3.Dot(ab, cp);
            var d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6)
            {
                return c;
            }

            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
            {
                return a + ac * (d2 / (d2 - d6));
            }

            var va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
            {
                return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            }

            var denom = 1f / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }

        /// <summary>平面の座標 (s,t) から、表面の一番上（上から見て最初に当たる所）に落とす。</summary>
        public bool ProjectDown(Vector2 planePoint, out Vector3 point, out Vector3 normal)
        {
            point = default;
            normal = default;
            if (_cells.Length == 0)
            {
                return false;
            }

            var origin = _axisS * planePoint.x + _axisT * planePoint.y + ProjectDirection * (_minAlong - 0.5f);
            return Raycast(origin, ProjectDirection, _maxAlong - _minAlong + 1f, out point, out normal);
        }

        /// <summary>点を平面の座標 (s,t) にする。</summary>
        public Vector2 ToPlane(Vector3 p) => new Vector2(Vector3.Dot(p, _axisS), Vector3.Dot(p, _axisT));

        // モデルの頂点・三角形を集める（FootprintMeshSampler.Collect と同じ。ただし裏返った置き方＝負の倍率では三角形の巻きを直す）。
        private static void Collect(Transform modelRoot, Transform reference, List<Vector3> vertices, List<int> triangles)
        {
            var toReference = reference.worldToLocalMatrix;
            var meshVertices = new List<Vector3>();
            var meshTriangles = new List<int>();
            foreach (var filter in modelRoot.GetComponentsInChildren<MeshFilter>(false))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (filter.sharedMesh == null || renderer == null || !renderer.enabled || filter.GetComponent<StageStickerLayer>() != null)
                {
                    continue;
                }

                Append(filter.sharedMesh, toReference * filter.transform.localToWorldMatrix, vertices, triangles, meshVertices, meshTriangles);
            }

            foreach (var skinned in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (skinned.sharedMesh == null || !skinned.enabled)
                {
                    continue;
                }

                var baked = new Mesh();
                skinned.BakeMesh(baked, true);
                Append(baked, toReference * skinned.transform.localToWorldMatrix, vertices, triangles, meshVertices, meshTriangles);
                Object.DestroyImmediate(baked);
            }
        }

        private static void Append(Mesh mesh, Matrix4x4 matrix, List<Vector3> vertices, List<int> triangles, List<Vector3> meshVertices, List<int> meshTriangles)
        {
            mesh.GetVertices(meshVertices);
            var offset = vertices.Count;
            foreach (var v in meshVertices)
            {
                vertices.Add(matrix.MultiplyPoint3x4(v));
            }

            var flip = matrix.determinant < 0f;
            for (var sub = 0; sub < mesh.subMeshCount; sub++)
            {
                if (mesh.GetTopology(sub) != MeshTopology.Triangles)
                {
                    continue;
                }

                mesh.GetTriangles(meshTriangles, sub);
                for (var i = 0; i + 2 < meshTriangles.Count; i += 3)
                {
                    triangles.Add(offset + meshTriangles[i]);
                    triangles.Add(offset + (flip ? meshTriangles[i + 2] : meshTriangles[i + 1]));
                    triangles.Add(offset + (flip ? meshTriangles[i + 1] : meshTriangles[i + 2]));
                }
            }
        }

        private bool Valid(int index) => index >= 0 && index < _v.Length;

        private void CellRange(Vector2 min, Vector2 max, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = Mathf.Clamp(Mathf.FloorToInt((min.x - _gridMin.x) / _cellSize), 0, _gridW - 1);
            y0 = Mathf.Clamp(Mathf.FloorToInt((min.y - _gridMin.y) / _cellSize), 0, _gridH - 1);
            x1 = Mathf.Clamp(Mathf.FloorToInt((max.x - _gridMin.x) / _cellSize), 0, _gridW - 1);
            y1 = Mathf.Clamp(Mathf.FloorToInt((max.y - _gridMin.y) / _cellSize), 0, _gridH - 1);
        }

        // Möller–Trumbore（裏表どちらも当たる）
        private bool Intersect(Vector3 origin, Vector3 direction, int tri, out float distance)
        {
            distance = 0f;
            if (_n[tri] == Vector3.zero)
            {
                return false;
            }

            var v0 = _v[_t[tri * 3]];
            var e1 = _v[_t[tri * 3 + 1]] - v0;
            var e2 = _v[_t[tri * 3 + 2]] - v0;
            var p = Vector3.Cross(direction, e2);
            var det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-12f)
            {
                return false;
            }

            var inv = 1f / det;
            var s = origin - v0;
            var u = Vector3.Dot(s, p) * inv;
            if (u < -1e-5f || u > 1f + 1e-5f)
            {
                return false;
            }

            var q = Vector3.Cross(s, e1);
            var v = Vector3.Dot(direction, q) * inv;
            if (v < -1e-5f || u + v > 1f + 1e-5f)
            {
                return false;
            }

            distance = Vector3.Dot(e2, q) * inv;
            return distance > 1e-6f;
        }

        private static bool ClipToBounds(Bounds b, Vector3 origin, Vector3 dir, float maxDistance, out float tMin, out float tMax)
        {
            tMin = 0f;
            tMax = maxDistance;
            for (var axis = 0; axis < 3; axis++)
            {
                var o = origin[axis];
                var d = dir[axis];
                var lo = b.min[axis];
                var hi = b.max[axis];
                if (Mathf.Abs(d) < 1e-12f)
                {
                    if (o < lo || o > hi)
                    {
                        return false;
                    }

                    continue;
                }

                var t0 = (lo - o) / d;
                var t1 = (hi - o) / d;
                if (t0 > t1)
                {
                    (t0, t1) = (t1, t0);
                }

                tMin = Mathf.Max(tMin, t0);
                tMax = Mathf.Min(tMax, t1);
                if (tMin > tMax)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
