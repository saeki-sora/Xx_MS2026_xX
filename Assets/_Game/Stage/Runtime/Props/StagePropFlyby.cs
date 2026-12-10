using MS2026.Fortress;
using MS2026.Fortress.Cameras;
using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>モデルの中で「前」（進む向きに向ける側）がどの軸か。</summary>
    public enum StagePropFrontAxis
    {
        [InspectorName("+Z（Unity の前）")] PlusZ,
        [InspectorName("−Z")] MinusZ,
        [InspectorName("+X")] PlusX,
        [InspectorName("−X")] MinusX,
        [InspectorName("+Y（モデルの上）")] PlusY,
        [InspectorName("−Y")] MinusY
    }

    /// <summary>
    /// 飾りの背景オブジェクト（アヒル・クラゲなど）を、ウェーブ中のランダムなときに、カメラの外からゆっくり横切らせて、また外へ消えさせる。
    /// 飛んでいない間は見えない（Renderer を消す）。置いた場所は Play 中は使わない（エディタで見た目を調整するための場所）。
    /// 道は毎回ランダム（画面の内側のどこかを通る直線に、ゆるい横ゆれ）。
    /// 「床の奥を飛ぶ」が ON なら床（z = 0）より奥を通る（半透明の床の下に透けて見える。空気遠近法の足もとの霞も強く掛かる）。OFF なら置いた高さのまま。
    /// 「進む向きを向く」が ON なら、モデルの「前」を進む向きへ回す（横ゆれの向きも含めて、ゆっくり向き直る）。
    /// 「回転の速さ」を入れると、その上にくるくる回る（画面の中での回転。見た目の中心のまわり）。
    /// 見た目だけなので通信はしない（各PCが自分のタイミングで飛ばす。PCごとに出るときは違ってよい）。
    /// 役割は「飾り」にしておくこと（壁などにすると、動いても敵の通路は元の場所のまま）。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(StageProp))]
    public sealed class StagePropFlyby : MonoBehaviour
    {
        [Header("数")]
        [Tooltip("同じ物を何体用意するか。Play が始まったときに、この物を複製して数をそろえる（それぞれが別々のタイミングで飛ぶ）。")]
        [Range(1, 8)]
        public int copies = 1;

        [Tooltip("画面に同時に出る数の上限（飛ぶ飾り全部の合計。アヒルとクラゲなら両方を合わせた数）。上限に達している間は、出る番が来ても少し待つ。")]
        [Min(1)]
        public int maxOnScreen = 4;

        [Header("出てくる間隔")]
        [Tooltip("ウェーブが始まってから最初に出るまで、また前に消えてから次に出るまでの秒数（最小〜最大の間でランダム）。ウェーブの外（合間など）は数えない。")]
        public Vector2 intervalRange = new Vector2(8f, 25f);

        [Tooltip("ONなら、ボス戦の間も飛ぶ。")]
        public bool duringBossWave = true;

        [Tooltip("ONなら、ウェーブの計画が動いていないとき（ステージのシーンだけで試すときなど）も飛ぶ。")]
        public bool flyWithoutWaves;

        [Header("奥行き")]
        [Tooltip("ONなら、床（z = 0 の面）より奥を飛ぶ。半透明の床の下に透けて見え、空気遠近法の足もとの霞が強く掛かる。OFFなら置いた高さのまま飛ぶ。")]
        public bool belowFloor = true;

        [Tooltip("「床の奥を飛ぶ」のときの、床の面から見た目のいちばん上（カメラ側）までの深さ（m）。大きいほど奥に沈んで霞む。")]
        [Min(0f)]
        public float floorDepth = 1f;

        [Header("見た目")]
        [Tooltip("飛んでいる間の不透明度。1で透けない、0.5で半分透ける、0で見えない。画素を網目状に間引いて透かす（ステージ用シェーダーの「全体を薄く」と同じ仕組み）。")]
        [Range(0f, 1f)]
        public float opacity = 1f;

        [Header("飛び方")]
        [Tooltip("進む速さ（m/秒）。小さいほどゆっくり。")]
        [Min(0.1f)]
        public float speed = 2.5f;

        [Tooltip("速さのばらつき（毎回 ±この割合で変える）。")]
        [Range(0f, 0.9f)]
        public float speedJitter = 0.2f;

        [Tooltip("画面のどのあたりを通るか。0なら必ず画面の真ん中を通り、1なら画面の端のほうも通る。")]
        [Range(0f, 1f)]
        public float crossArea = 0.6f;

        [Tooltip("道の横ゆれの大きさ（m）。0でまっすぐ。")]
        [Min(0f)]
        public float sway = 1.2f;

        [Tooltip("横ゆれの速さ（1秒に何往復）。")]
        [Min(0f)]
        public float swayFrequency = 0.12f;

        [Tooltip("画面のどれだけ外から出入りするか（m。物の大きさに足す）。物が画面の端で急に現れたり消えたりして見えるなら大きくする。")]
        [Min(0f)]
        public float offscreenMargin = 2f;

        [Header("向き")]
        [Tooltip("ONなら、モデルの「前」を進む向きへ向ける。")]
        public bool faceTravel = true;

        [Tooltip("モデルの中で「前」になる軸。シーンでこの物を選ぶと、前の向きが水色の矢印で出る（矢印が頭の向きになるように選ぶ）。")]
        public StagePropFrontAxis frontAxis = StagePropFrontAxis.PlusZ;

        [Tooltip("前の向きの微調整（度。画面の中で回す向き）。矢印が頭から少しずれているときに使う。")]
        [Range(-180f, 180f)]
        public float frontAngleOffset;

        [Tooltip("向き直る速さ（度/秒）。小さいほど、横ゆれのときにゆったり向きを変える。")]
        [Min(1f)]
        public float turnSpeed = 90f;

        [Header("回転")]
        [Tooltip("飛んでいる間の回転の速さ（度/秒）。0なら回らない。回る向きは毎回ランダム。「進む向きを向く」と一緒に使うと、向きは回転に負ける。")]
        [Min(0f)]
        public float spinSpeed;

        [Tooltip("回転の速さのばらつき（毎回 ±この割合で変える）。")]
        [Range(0f, 0.9f)]
        public float spinJitter = 0.3f;

        private static int s_flyingCount; // 今飛んでいる数（飛ぶ飾り全部の合計）

        private StagePropRenderer _renderer;
        private Quaternion _baseRotation;
        private bool _isCopy; // Play 中に作った複製（さらに複製はしない）
        private Vector3 _centerOffsetLocal; // 根元から見た目の中心まで（根元の向きで見た値）
        private float _flyZ; // 飛ぶときの根元の z
        private float _centerZOffset; // 根元から見た目の中心までの z
        private float _radius; // 床の上で見た目が収まる半径（回っても収まる）
        private float _baseFrontAngle; // 置いた向きで、モデルの前が画面のどちらを向いているか（度）
        private bool _hasFront;

        private bool _flying;
        private float _wait;
        private Vector2 _from;
        private Vector2 _direction;
        private float _length;
        private float _traveled;
        private float _speedNow;
        private float _swayPhase;
        private float _swayTime;
        private float _spinNow;
        private float _spinAngle;
        private float _yaw; // 進む向きに向けるための回転（度）
        private Vector2 _lastPoint;

        /// <summary>今飛んでいるか（ツールの表示用）。</summary>
        public bool IsFlying => _flying;

        /// <summary>Play 中に、待たずに今すぐ1回飛ばす（試し用）。飛んでいる間は何もしない。</summary>
        [ContextMenu("今すぐ飛ばす（Play 中の試し）")]
        public void FlyNow()
        {
            if (Application.isPlaying && !_flying)
            {
                TryBeginFlight();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_flyingCount = 0;
        }

        private void Start()
        {
            // 置いた向き・見た目のまま複製する（隠す前に）。複製はそれぞれ自分の Start で測り直して隠れる。
            if (!_isCopy)
            {
                for (var i = 1; i < copies; i++)
                {
                    var copy = Instantiate(gameObject, transform.parent);
                    copy.name = $"{name} ({i + 1})";
                    copy.GetComponent<StagePropFlyby>()._isCopy = true;
                }
            }

            _renderer = GetComponent<StagePropRenderer>();
            _baseRotation = transform.rotation;

            var prop = GetComponent<StageProp>();
            var bounds = prop.VisualBounds;
            _centerOffsetLocal = Quaternion.Inverse(_baseRotation) * (bounds.center - transform.position);
            _radius = new Vector2(bounds.extents.x, bounds.extents.y).magnitude;
            _centerZOffset = bounds.center.z - transform.position.z;

            // 上は −Z。見た目のいちばん上（bounds.min.z）が床から floorDepth だけ奥に来る高さ。z 軸まわりに回すだけなので、回っても変わらない。
            _flyZ = belowFloor ? floorDepth - (bounds.min.z - transform.position.z) : transform.position.z;

            _hasFront = TryGetFrontWorld(out var front);
            _baseFrontAngle = _hasFront ? Mathf.Atan2(front.y, front.x) * Mathf.Rad2Deg : 0f;

            SetVisible(false);
            _wait = NextInterval();
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (_flying)
            {
                Fly(dt);
                return;
            }

            if (!CanStartFlying())
            {
                return;
            }

            _wait -= dt;
            if (_wait <= 0f)
            {
                if (s_flyingCount >= maxOnScreen)
                {
                    _wait = Random.Range(1f, 4f); // 画面がいっぱい。少し待ってから試し直す
                    return;
                }

                TryBeginFlight();
            }
        }

        private void OnDisable()
        {
            EndFlight();
        }

        private void EndFlight()
        {
            if (!_flying)
            {
                return;
            }

            _flying = false;
            s_flyingCount = Mathf.Max(0, s_flyingCount - 1);
        }

        private bool CanStartFlying()
        {
            if (!FortressWaves.IsActive)
            {
                return flyWithoutWaves;
            }

            var phase = FortressWaves.Phase;
            return phase == WavePhase.Combat || (duringBossWave && phase == WavePhase.BossCombat);
        }

        private float NextInterval()
        {
            var min = Mathf.Max(0f, Mathf.Min(intervalRange.x, intervalRange.y));
            var max = Mathf.Max(min, Mathf.Max(intervalRange.x, intervalRange.y));
            return Random.Range(min, max);
        }

        private void TryBeginFlight()
        {
            var camera = ResolveCamera();
            if (camera == null || !TryGetViewRect(camera, _flyZ + _centerZOffset, out var view))
            {
                _wait = 1f; // カメラがまだ無い。少し待って試し直す
                return;
            }

            // 画面の内側のどこかを通る、ランダムな向きの直線。両端は画面の外（物の大きさ＋横ゆれ＋余白ぶん外）。
            var margin = _radius + sway + offscreenMargin;
            var outer = new Rect(view.xMin - margin, view.yMin - margin, view.width + margin * 2f, view.height + margin * 2f);
            var half = view.size * (0.5f * crossArea);
            var through = view.center + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));
            var angle = Random.Range(0f, Mathf.PI * 2f);
            _direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            var back = DistanceToEdge(through, -_direction, outer);
            var ahead = DistanceToEdge(through, _direction, outer);
            _from = through - _direction * back;
            _length = back + ahead;
            _traveled = 0f;
            _speedNow = speed * (1f + Random.Range(-speedJitter, speedJitter));
            _swayPhase = Random.Range(0f, Mathf.PI * 2f);
            _swayTime = 0f;

            var sign = Random.value < 0.5f ? -1f : 1f;
            _spinNow = spinSpeed * (1f + Random.Range(-spinJitter, spinJitter)) * sign;
            _spinAngle = spinSpeed > 0f ? Random.Range(0f, 360f) : 0f;

            // 出てきた時点で、もう進む向き（横ゆれ込み）を向いている。
            _lastPoint = PathPoint(-0.1f);
            var first = PathPoint(0f);
            _yaw = TargetYaw(first - _lastPoint);

            _flying = true;
            s_flyingCount++;
            Place(first);
            ApplyOpacity();
            SetVisible(true);
        }

        private void Fly(float dt)
        {
            _traveled += _speedNow * dt;
            _swayTime += dt;
            _spinAngle += _spinNow * dt;

            if (_traveled >= _length)
            {
                EndFlight();
                SetVisible(false);
                _wait = NextInterval();
                return;
            }

            var point = PathPoint(0f);
            _yaw = Mathf.MoveTowardsAngle(_yaw, TargetYaw(point - _lastPoint), turnSpeed * dt);
            Place(point);
            ApplyOpacity();
        }

        /// <summary>不透明度を見た目に渡す（変わったときだけ）。透け（隠したとき穴をあける）の部品は「全体を薄く」でなければ Fade を書き換えない。</summary>
        private void ApplyOpacity()
        {
            if (_renderer == null)
            {
                return;
            }

            var fade = 1f - Mathf.Clamp01(opacity);
            if (!Mathf.Approximately(_renderer.Look.Fade, fade))
            {
                _renderer.Look.Fade = fade;
                _renderer.MarkDirty();
            }
        }

        /// <summary>道の上の点（見た目の中心の位置）。aheadSeconds 秒先（負なら前）の点。</summary>
        private Vector2 PathPoint(float aheadSeconds)
        {
            var traveled = _traveled + _speedNow * aheadSeconds;
            var time = _swayTime + aheadSeconds;
            var side = new Vector2(-_direction.y, _direction.x);
            var swayOffset = sway * Mathf.Sin(_swayPhase + time * swayFrequency * Mathf.PI * 2f);
            return _from + _direction * traveled + side * swayOffset;
        }

        /// <summary>動いた分 delta の向きに前を向けるための回転（度）。向きを使わないとき・動いていないときは今のまま。</summary>
        private float TargetYaw(Vector2 delta)
        {
            if (!faceTravel || !_hasFront || delta.sqrMagnitude < 1e-8f)
            {
                return faceTravel && _hasFront ? _yaw : 0f;
            }

            return Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - _baseFrontAngle;
        }

        /// <summary>見た目の中心が point に来るように、今の向きで置く。</summary>
        private void Place(Vector2 point)
        {
            _lastPoint = point;
            var rotation = Quaternion.AngleAxis(_yaw + _spinAngle, Vector3.forward) * _baseRotation;
            var offset = rotation * _centerOffsetLocal;
            transform.SetPositionAndRotation(new Vector3(point.x - offset.x, point.y - offset.y, _flyZ), rotation);
        }

        /// <summary>今のモデルの「前」の向き（床の上の XY、ワールド）。前の軸がほぼカメラの方を向いていて画面の中の向きが無いときは false。</summary>
        private bool TryGetFrontWorld(out Vector2 front)
        {
            front = default;
            var prop = GetComponent<StageProp>();
            var model = prop != null && prop.modelRoot != null ? prop.modelRoot : prop != null && prop.visualRoot != null ? prop.visualRoot : transform;
            var world = model.TransformDirection(AxisVector(frontAxis));
            var flat = new Vector2(world.x, world.y);
            if (flat.sqrMagnitude < 0.04f)
            {
                return false;
            }

            front = Quaternion.AngleAxis(frontAngleOffset, Vector3.forward) * flat.normalized;
            return true;
        }

        private static Vector3 AxisVector(StagePropFrontAxis axis) => axis switch
        {
            StagePropFrontAxis.MinusZ => Vector3.back,
            StagePropFrontAxis.PlusX => Vector3.right,
            StagePropFrontAxis.MinusX => Vector3.left,
            StagePropFrontAxis.PlusY => Vector3.up,
            StagePropFrontAxis.MinusY => Vector3.down,
            _ => Vector3.forward
        };

        private void SetVisible(bool visible)
        {
            if (_renderer != null)
            {
                _renderer.SetVisible(visible);
                return;
            }

            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = visible;
            }
        }

        private static Camera ResolveCamera()
        {
            var rig = FortressCameraRig.Active;
            return rig != null && rig.targetCamera != null ? rig.targetCamera : Camera.main;
        }

        /// <summary>カメラに映る範囲を、高さ z の平面（床と平行）の上で囲んだ四角（ワールドの XY）。</summary>
        private static bool TryGetViewRect(Camera camera, float z, out Rect rect)
        {
            rect = default;
            var plane = new Plane(Vector3.forward, new Vector3(0f, 0f, z));
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (var i = 0; i < 4; i++)
            {
                var ray = camera.ViewportPointToRay(new Vector3(i & 1, i >> 1, 0f));
                if (!plane.Raycast(ray, out var distance))
                {
                    return false;
                }

                var p = ray.GetPoint(distance);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }

            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return rect.width > 0.01f && rect.height > 0.01f;
        }

        /// <summary>四角の内側の点から、向き direction に進んで四角の縁に着くまでの距離。</summary>
        private static float DistanceToEdge(Vector2 from, Vector2 direction, Rect rect)
        {
            var t = float.MaxValue;
            if (direction.x > 1e-4f)
            {
                t = Mathf.Min(t, (rect.xMax - from.x) / direction.x);
            }
            else if (direction.x < -1e-4f)
            {
                t = Mathf.Min(t, (rect.xMin - from.x) / direction.x);
            }

            if (direction.y > 1e-4f)
            {
                t = Mathf.Min(t, (rect.yMax - from.y) / direction.y);
            }
            else if (direction.y < -1e-4f)
            {
                t = Mathf.Min(t, (rect.yMin - from.y) / direction.y);
            }

            return Mathf.Max(0f, t);
        }

#if UNITY_EDITOR
        // 選んだとき、モデルの「前」を水色の矢印で見せる（前の軸・微調整を合わせるため）。
        private void OnDrawGizmosSelected()
        {
            if (!faceTravel || !TryGetFrontWorld(out var front))
            {
                return;
            }

            var prop = GetComponent<StageProp>();
            var bounds = prop.VisualBounds;
            var length = Mathf.Max(1f, new Vector2(bounds.extents.x, bounds.extents.y).magnitude * 1.5f);
            var start = new Vector3(bounds.center.x, bounds.center.y, bounds.min.z);
            var dir = new Vector3(front.x, front.y, 0f);
            var end = start + dir * length;
            var side = new Vector3(-dir.y, dir.x, 0f);
            Gizmos.color = new Color(0.3f, 0.9f, 1f);
            Gizmos.DrawLine(start, end);
            Gizmos.DrawLine(end, end - dir * (length * 0.2f) + side * (length * 0.12f));
            Gizmos.DrawLine(end, end - dir * (length * 0.2f) - side * (length * 0.12f));
        }
#endif
    }
}
