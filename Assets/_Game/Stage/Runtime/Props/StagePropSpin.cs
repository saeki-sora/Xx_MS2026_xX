using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>
    /// 背景オブジェクトの見た目（モデル）を、UFOのようにその場でくるくる回す。ふらつき（回る軸が少し傾いてゆっくり首を振る）も足せる。
    /// 回すのは「(Model)」だけ。見た目の中心のまわりに、床に垂直な軸（カメラ側が上）で回る。
    /// 敵が通れない範囲（Footprint）やレーザーの当たりは動かない（丸い物に付ける前提）。
    /// 群れに押されたときの揺れ（Visual を傾ける）とは別の所を動かすので、いっしょに使える。
    /// 見た目だけなので通信はしない（各PCが自分で回す）。動くのは Play 中だけ。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(StageProp))]
    public sealed class StagePropSpin : MonoBehaviour
    {
        [Header("回転")]
        [Tooltip("1秒に何度回るか。マイナスで逆回り。0で止まる。")]
        public float degreesPerSecond = 90f;

        [Tooltip("ONなら、始めの向きをランダムにする。")]
        public bool randomStart = true;

        [Header("ふらつき（UFOらしさ）")]
        [Tooltip("回る軸の傾き（度）。0でまっすぐ回るだけ。")]
        [Range(0f, 30f)]
        public float wobbleDegrees = 6f;

        [Tooltip("傾きが一周する（首を振る）のに何秒かかるか。")]
        [Min(0.1f)]
        public float wobbleSeconds = 2.5f;

        [Header("その他")]
        [Tooltip("ONなら、ゲームのスロー演出（試合の終わりなど）のとき、回転もゆっくりになる。")]
        public bool followSlowMotion = true;

        private static readonly Vector3 WorldUp = Vector3.back; // 床から上（カメラ側）は -Z

        private StageProp _prop;
        private Transform _model;
        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private Vector3 _pivot; // 親から見た、見た目の中心
        private Vector3 _axis;  // 親から見た、床に垂直な軸
        private Vector3 _side;  // 軸に垂直な向き（ふらつきの基準）
        private float _spin;
        private float _wobble;
        private bool _hasBase;

        /// <summary>今の回転の角度（度）。ツールの表示用。</summary>
        public float CurrentAngle => _spin;

        private void Awake()
        {
            _prop = GetComponent<StageProp>();
        }

        private void OnDisable()
        {
            ResetPose();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (!_hasBase && !CaptureBase())
            {
                return;
            }

            var deltaTime = followSlowMotion ? Time.deltaTime : Time.unscaledDeltaTime;
            _spin = Mathf.Repeat(_spin + degreesPerSecond * deltaTime, 360f);
            _wobble = Mathf.Repeat(_wobble + deltaTime / wobbleSeconds * 360f, 360f);

            var rotation = Quaternion.AngleAxis(_spin, _axis);
            if (wobbleDegrees > 0f)
            {
                var tiltAxis = Quaternion.AngleAxis(_wobble, _axis) * _side;
                rotation = Quaternion.AngleAxis(wobbleDegrees, tiltAxis) * rotation;
            }

            _model.localRotation = rotation * _baseRotation;
            _model.localPosition = _pivot + rotation * (_basePosition - _pivot);
        }

        private bool CaptureBase()
        {
            _model = _prop != null ? _prop.modelRoot : null;
            if (_model == null)
            {
                return false;
            }

            var parent = _model.parent;
            _basePosition = _model.localPosition;
            _baseRotation = _model.localRotation;

            var center = _model.position;
            var has = false;
            var bounds = default(Bounds);
            foreach (var r in _model.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer)
                {
                    continue;
                }

                if (!has)
                {
                    bounds = r.bounds;
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            if (has)
            {
                center = bounds.center;
            }

            _pivot = parent != null ? parent.InverseTransformPoint(center) : center;
            _axis = (parent != null ? parent.InverseTransformDirection(WorldUp) : WorldUp).normalized;
            _side = Vector3.Cross(_axis, Mathf.Abs(_axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            _spin = randomStart ? Random.value * 360f : 0f;
            _wobble = Random.value * 360f;
            _hasBase = true;
            return true;
        }

        private void ResetPose()
        {
            if (_hasBase && _model != null)
            {
                _model.localPosition = _basePosition;
                _model.localRotation = _baseRotation;
            }

            _hasBase = false;
        }
    }
}
