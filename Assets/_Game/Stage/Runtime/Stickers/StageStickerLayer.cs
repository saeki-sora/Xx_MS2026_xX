using System.Collections.Generic;
using MS2026.Fortress;
using UnityEngine;
using UnityEngine.Rendering;

namespace MS2026.Stage
{
    /// <summary>
    /// 障害物（壁・壊せる壁）と床に貼ったシールの持ち主。障害物の Visual の下の子「Stickers」に付く。
    /// ・配置（<see cref="placements"/>）と設定だけをシーン・Prefab に保存する。メッシュはエディタが作ってアセットとして保存し、MeshFilter が指す。
    /// ・Play 中は配置から作り直した自分用のメッシュを使い、スキル（<see cref="SkillSurfaceHits"/>）が当たると光り・焦げを UV1 に書く。
    ///   焦げはメモリにだけ持つ（保存しない。次の試合でシーンを読み直すと新品に戻る）。壊せる壁が再生したら新品に戻す。
    /// ・透け・溶け・暗さ・被弾の光り・壊れて消えるのは、Renderer が Visual の下にあるので StagePropRenderer がそのまま面倒を見る。
    /// ・ふだんの砲台のレーザーには反応しない。通信もしない（各 PC が自分の画面で計算する）。
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class StageStickerLayer : MonoBehaviour
    {
        public const string ChildName = "Stickers";

        /// <summary>1つの障害物（壁・壊せる壁）に貼れるシールの上限。</summary>
        public const int MaxStickers = 120;

        /// <summary>1つの床に貼れるシールの上限（床は広いので多め。重ね順で少しずつ浮かせるので、増やしすぎると上のシールが床から浮く）。</summary>
        public const int MaxFloorStickers = 200;

        private static readonly List<StageStickerLayer> Registry = new List<StageStickerLayer>();

        [Tooltip("使う絵柄の一覧。")]
        public StickerLibrary library;

        [Tooltip("自動でばらまくときに使う絵柄（絵柄の一覧の番号）。")]
        public List<string> designIds = new List<string>();

        [Tooltip("オンなら自動でばらまかず、手で1枚ずつ貼ったシールだけにする（「ばらまき直す」でも増えない）。")]
        public bool handOnly;

        [Tooltip("シールの量（1 = ふつう）。")]
        [Range(0.2f, 2f)] public float density = 1f;

        [Tooltip("シールの大きさの倍率（絵柄ごとの大きさのめやす × この値）。")]
        [Range(0.5f, 2f)] public float sizeScale = 1f;

        [Tooltip("自動でばらまくときの回転のばらつき（度）。")]
        [Range(0f, 180f)] public float rotationJitterDegrees = 35f;

        [Tooltip("ばらまき方の種（「ばらまき直す」で変わる）。")]
        public int seed = 1;

        [Tooltip("貼ったシール（list の順番が重ね順。後ろほど上）。")]
        public List<StickerPlacement> placements = new List<StickerPlacement>();

        [Tooltip("ばらまいたときのモデルの形・置き方（変わったらスタジオが知らせる）。")]
        [HideInInspector] public int surfaceSignature;

        private readonly List<Vector4> _uv1 = new List<Vector4>();
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private Mesh _runtimeMesh;
        private Mesh _sourceMesh;
        private DestructibleObstacle _obstacle;
        private bool _listening;
        private bool _uvDirty;
        private Vector2[] _gridXY;
        private Rect[] _stickerRects;

        /// <summary>シーン内の有効なシールの持ち主（編集中も入る。スタジオがシーンのシールを数えるため）。</summary>
        public static IReadOnlyList<StageStickerLayer> All => Registry;

        /// <summary>1枚ずつの光り・焦げ（Play 中だけ動く）。</summary>
        public StickerHeatState Heat { get; private set; } = new StickerHeatState(0);

        private void OnEnable()
        {
            if (!Registry.Contains(this))
            {
                Registry.Add(this);
            }

            EnsureHeat();
            if (!Application.isPlaying)
            {
                return;
            }

            BuildRuntimeMesh();
            CacheGrid();
            SkillSurfaceHits.Hit += OnHit;
            _obstacle = GetComponentInParent<DestructibleObstacle>();
            if (_obstacle != null)
            {
                _obstacle.Regenerated += OnRegenerated;
            }

            _listening = true;
        }

        private void OnDisable()
        {
            Registry.Remove(this);
            if (!_listening)
            {
                return;
            }

            SkillSurfaceHits.Hit -= OnHit;
            if (_obstacle != null)
            {
                _obstacle.Regenerated -= OnRegenerated;
            }

            _listening = false;
        }

        private void OnDestroy()
        {
            if (_runtimeMesh == null)
            {
                return;
            }

            if (_filter != null && _filter.sharedMesh == _runtimeMesh)
            {
                _filter.sharedMesh = _sourceMesh;
            }

            if (Application.isPlaying)
            {
                Destroy(_runtimeMesh);
            }
            else
            {
                DestroyImmediate(_runtimeMesh);
            }

            _runtimeMesh = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            Registry.Clear();
        }

        /// <summary>スキルが当たった（ワールドの XY）。届く所のシールを光らせ・焦がす。</summary>
        public void ReceiveHit(Vector2 worldPoint, SkillSurfaceHitKind kind)
        {
            if (!Application.isPlaying || placements == null || placements.Count == 0)
            {
                return;
            }

            if (_gridXY == null)
            {
                CacheGrid();
            }

            EnsureHeat();
            var settings = StageLookProfile.Current.stickers ?? new StickerLookSettings();
            var radius = kind == SkillSurfaceHitKind.Sustained ? settings.sustainedRadius : settings.pulseRadius;
            if (_renderer == null)
            {
                _renderer = GetComponent<MeshRenderer>();
            }

            var bounds = _renderer != null ? _renderer.bounds : new Bounds(transform.position, Vector3.zero);
            var rect = Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
            if (!StickerHitFilter.ShouldReceive(IsDestroyed(), rect, worldPoint, radius))
            {
                return;
            }

            var rates = StickerHeatRates.From(settings);
            const int n = StickerMeshBuilder.VerticesPerSticker;
            for (var i = 0; i < placements.Count; i++)
            {
                // 大ざっぱなふるい（シールの範囲 + 半径の外なら測らない）
                var sr = _stickerRects[i];
                if (worldPoint.x < sr.xMin - radius || worldPoint.x > sr.xMax + radius ||
                    worldPoint.y < sr.yMin - radius || worldPoint.y > sr.yMax + radius)
                {
                    continue;
                }

                // シールの板の一番近い点までの距離で測る（壁のふちに当たった攻撃が内側のシールにも届くように）
                var best = float.PositiveInfinity;
                for (var k = 0; k < n; k++)
                {
                    var dsq = (_gridXY[i * n + k] - worldPoint).sqrMagnitude;
                    if (dsq < best)
                    {
                        best = dsq;
                    }
                }

                var f = StickerHitMath.Falloff(Mathf.Sqrt(best), radius);
                if (f <= 0f)
                {
                    continue;
                }

                if (kind == SkillSurfaceHitKind.Sustained)
                {
                    Heat.Sustain(i, f);
                }
                else
                {
                    Heat.Pulse(i, f, rates);
                    _uvDirty = true;
                }
            }
        }

        /// <summary>光り・焦げを全部消す（壊せる壁が再生したとき・スタジオの「焦げを消す」）。</summary>
        public void ClearMarks()
        {
            EnsureHeat();
            Heat.Clear();
            WriteHeat();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || _runtimeMesh == null)
            {
                return;
            }

            if (!Heat.IsHot && !_uvDirty)
            {
                return;
            }

            var settings = StageLookProfile.Current.stickers ?? new StickerLookSettings();
            var changed = Heat.Tick(Time.deltaTime, StickerHeatRates.From(settings));
            if (changed || _uvDirty)
            {
                WriteHeat();
            }
        }

        private void OnHit(SkillSurfaceHit hit)
        {
            ReceiveHit(hit.Point, hit.Kind);
        }

        private void OnRegenerated(DestructibleObstacle obstacle)
        {
            ClearMarks();
        }

        private bool IsDestroyed() => _obstacle != null && _obstacle.IsDestroyed;

        private void EnsureHeat()
        {
            var count = placements != null ? placements.Count : 0;
            if (Heat == null || Heat.Count != count)
            {
                Heat = new StickerHeatState(count);
            }
        }

        // Play 中は、保存した配置から自分用のメッシュを作り直す（アセットのメッシュは書き換えない。頂点の並びが配置と必ずそろう）。
        private void BuildRuntimeMesh()
        {
            _filter = GetComponent<MeshFilter>();
            if (_runtimeMesh == null)
            {
                _sourceMesh = _filter.sharedMesh;
                _runtimeMesh = new Mesh { name = "Stickers (Play)" };
                _runtimeMesh.MarkDynamic();
            }

            StickerMeshBuilder.Build(_runtimeMesh, placements, library);
            _filter.sharedMesh = _runtimeMesh;
            _renderer = GetComponent<MeshRenderer>();
            if (_renderer != null)
            {
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (_renderer.sharedMaterial == null && library != null)
                {
                    _renderer.sharedMaterial = library.material;
                }
            }

            WriteHeat();
        }

        // 格子のワールド XY を Play 開始時に1度だけ計算して持つ（揺れのずれは無視する）。
        private void CacheGrid()
        {
            var count = placements != null ? placements.Count : 0;
            const int n = StickerMeshBuilder.VerticesPerSticker;
            _gridXY = new Vector2[count * n];
            _stickerRects = new Rect[count];
            for (var i = 0; i < count; i++)
            {
                var p = placements[i];
                var hasGrid = p != null && p.gridPositions != null && p.gridPositions.Length == n;
                var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                for (var k = 0; k < n; k++)
                {
                    var local = hasGrid ? p.gridPositions[k] : (p != null ? p.center : Vector3.zero);
                    var w = (Vector2)transform.TransformPoint(local);
                    _gridXY[i * n + k] = w;
                    min = Vector2.Min(min, w);
                    max = Vector2.Max(max, w);
                }

                _stickerRects[i] = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
        }

        private void WriteHeat()
        {
            _uvDirty = false;
            if (_runtimeMesh == null)
            {
                return;
            }

            StickerMeshBuilder.WriteHeat(_uv1, placements, library, Heat);
            if (_uv1.Count == _runtimeMesh.vertexCount)
            {
                _runtimeMesh.SetUVs(1, _uv1);
            }
        }
    }
}
