using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「スキルが溜まった」の褒める演出（2026-12-04）。スキルのゲージが溜まった（Ready になった）瞬間に:
    /// ・自分の砲台: 床に光の輪が3重に広がり、砲台の上に「SKILL READY!」がポンと出て、キュインという音（自分のPCだけ）。
    ///   溜まっている間は、ときどき小さな輪で「撃てるよ」と知らせ続ける。
    /// ・ほかの人の砲台: 小さな輪と小さな「READY!」だけ（自分の画面の邪魔をしない）。
    /// 設定は Resources/Fortress/Feedback/SkillReady。見るのは <see cref="PlayerSkillGauge"/>（ネット対戦では各PCに届く）。
    /// </summary>
    public sealed class SkillReadyFeedback : MonoBehaviour
    {
        private SkillReadySettings _settings;
        private readonly bool[] _ready = new bool[4];
        private readonly bool[] _known = new bool[4];
        private float _nextPulse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("[Feedback] SkillReady");
            DontDestroyOnLoad(go);
            go.AddComponent<SkillReadyFeedback>();
        }

        private void Awake()
        {
            _settings = FeedbackSettingsLoader.Load<SkillReadySettings>("SkillReady");
        }

        private void Update()
        {
            var s = _settings;
            if (s == null || !s.enabled)
            {
                return;
            }

            var local = FeedbackOverlay.LocalPlayer;
            for (var p = 0; p < 4; p++)
            {
                var turret = FeedbackTurrets.Find(p);
                if (turret == null)
                {
                    _known[p] = false;
                    continue;
                }

                var ready = PlayerSkillGauge.IsReady(p);
                if (!_known[p])
                {
                    // 見つけた瞬間（試合の始め・途中参加）は演出しない。
                    _known[p] = true;
                    _ready[p] = ready;
                    continue;
                }

                if (ready && !_ready[p])
                {
                    Celebrate(turret, p, p == local, s);
                }

                _ready[p] = ready;
            }

            // 自分のが溜まっている間は、ときどき小さな輪で知らせ続ける。
            if (local >= 0 && local < 4 && _ready[local] && s.pulseInterval > 0f && Time.time >= _nextPulse)
            {
                _nextPulse = Time.time + s.pulseInterval;
                var turret = FeedbackTurrets.Find(local);
                if (turret != null)
                {
                    var c = FortressColors.PlayerColor(local);
                    c.a = s.pulseBrightness;
                    FeedbackRings.Spawn(turret.transform.position, turret.transform, s.pulseRadius, 0.35f, s.ringWidth, c, s.pulseSeconds);
                }
            }
        }

        private void Celebrate(LaserTurret turret, int player, bool mine, SkillReadySettings s)
        {
            var color = FortressColors.PlayerColor(player);
            var t = turret.transform;
            if (mine)
            {
                for (var i = 0; i < s.ringCount; i++)
                {
                    var c = color;
                    c.a = s.ringBrightness;
                    FeedbackRings.Spawn(t.position, t, s.ringRadius * (1f + i * 0.25f), 0.25f, s.ringWidth, c, s.ringSeconds, i * s.ringGap);
                }

                var look = s.ownText.Clone();
                look.color = Color.Lerp(color, Color.white, 0.35f);
                FeedbackOverlay.Instance.Popup(s.ownLabel, look).FollowWorld(t.position, t, new Vector2(0f, s.textHeight));
                FeedbackSound.Play(s.sound, player);
                _nextPulse = Time.time + s.pulseInterval;
            }
            else
            {
                var c = color;
                c.a = s.ringBrightness * 0.6f;
                FeedbackRings.Spawn(t.position, t, s.ringRadius * 0.7f, 0.3f, s.ringWidth * 0.7f, c, s.ringSeconds);
                var look = s.otherText.Clone();
                look.color = Color.Lerp(color, Color.white, 0.35f);
                FeedbackOverlay.Instance.Popup(s.otherLabel, look).FollowWorld(t.position, t, new Vector2(0f, s.textHeight * 0.7f));
            }
        }
    }
}
