using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ウェーブを守り切った」の褒める演出（2026-12-04）。ウェーブの目標に届いた（WAVE CLEAR!）少し後に、
    /// そのウェーブでコアがどれだけ減ったかで言葉を変えて、帯の下に出す（全員の画面。チーム全体のこと）:
    /// 「ノーダメージ！」（金色・画面の縁が光る）→「ナイス防衛！」→「守りきった！」。音も段ごとに違う。
    /// 最後のウェーブ（試合のクリア）は専用の CLEAR の演出があるので出さない。
    /// コアの HP は毎フレーム見て、減った分だけ足していく（途中で回復しても、減った分は減った分）。
    /// 設定は Resources/Fortress/Feedback/WaveGuard。
    /// </summary>
    public sealed class WaveGuardFeedback : MonoBehaviour
    {
        private WaveGuardSettings _settings;
        private CoreCrystalController _core;
        private float _lastHealth = -1f;
        private float _damage;
        private float _showAt = -1f;
        private float _shownDamage01;
        private float _nextFind;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("[Feedback] WaveGuard");
            DontDestroyOnLoad(go);
            go.AddComponent<WaveGuardFeedback>();
        }

        private void Awake()
        {
            _settings = FeedbackSettingsLoader.Load<WaveGuardSettings>("WaveGuard");
        }

        private void OnEnable()
        {
            FortressWaves.WaveStarted += OnWaveStarted;
            FortressWaves.WaveCleared += OnWaveCleared;
        }

        private void OnDisable()
        {
            FortressWaves.WaveStarted -= OnWaveStarted;
            FortressWaves.WaveCleared -= OnWaveCleared;
        }

        private void OnWaveStarted(int index)
        {
            _damage = 0f;
            _lastHealth = -1f;
            _showAt = -1f;
        }

        private void OnWaveCleared(int index)
        {
            var s = _settings;
            if (s == null || !s.enabled || FortressWaves.Phase == WavePhase.Finished)
            {
                return;
            }

            var max = _core != null ? Mathf.Max(1f, _core.maxHealth) : 1f;
            _shownDamage01 = Mathf.Clamp01(_damage / max);
            _showAt = Time.unscaledTime + s.delay;
        }

        private void Update()
        {
            TrackCore();
            if (_showAt < 0f || Time.unscaledTime < _showAt)
            {
                return;
            }

            _showAt = -1f;
            Show(_settings, _shownDamage01);
        }

        private void TrackCore()
        {
            if (_core == null)
            {
                // コアの無い画面（タイトルなど）でも、探すのは1秒に1回だけ。
                if (Time.unscaledTime < _nextFind)
                {
                    return;
                }

                _nextFind = Time.unscaledTime + 1f;
                _core = FindAnyObjectByType<CoreCrystalController>();
                _lastHealth = -1f;
                if (_core == null)
                {
                    return;
                }
            }

            var health = _core.CurrentHealth;
            if (_lastHealth >= 0f && health < _lastHealth && FortressWaves.Phase == WavePhase.Combat)
            {
                _damage += _lastHealth - health;
            }

            _lastHealth = health;
        }

        private static void Show(WaveGuardSettings s, float damage01)
        {
            if (s == null || FortressWaves.Phase == WavePhase.Finished || FortressWaves.Phase == WavePhase.None)
            {
                return;
            }

            var rank = WaveGuardSettings.RankIndex(s.ranks, damage01);
            if (rank < 0)
            {
                return;
            }

            var r = s.ranks[rank];
            var look = s.text.Clone();
            look.size = r.size;
            look.color = r.color;
            var text = r.word;
            if (damage01 > 0.0001f && !string.IsNullOrEmpty(s.damageFormat))
            {
                var percent = Mathf.Max(1, Mathf.RoundToInt(damage01 * 100f));
                text += "\n<size=" + Mathf.RoundToInt(r.size * 0.42f) + ">" + string.Format(s.damageFormat, percent) + "</size>";
            }

            var overlay = FeedbackOverlay.Instance;
            overlay.Popup(text, look).AtScreen(s.position);
            if (r.edgeGlow > 0f)
            {
                overlay.EdgePulse(r.color, r.edgeGlow, 1.2f);
            }

            FeedbackSound.Play(r.sound);
        }
    }
}
