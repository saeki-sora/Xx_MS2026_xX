using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「スキルが溜まった」の褒める演出（2026-12-04）。スキルのゲージが溜まった（Ready になった）瞬間に:
    /// ・自分の砲台: 床に光の輪が3重に広がり、砲台の上に「SKILL READY!」がポンと出て、キュインという音（自分のPCだけ）。
    ///   溜まっている間は、ときどき小さな輪で「撃てるよ」と知らせ続ける。
    /// ・ほかの人の砲台: 小さな輪と小さな「READY!」だけ（自分の画面の邪魔をしない）。
    /// 泡（スマッシュボール）を自分が割ったとき（2026-12-07 見本ページ ④ の B）:
    /// ・割れた所でかけらが光の玉に集まり、左下のスキルゲージの先端へ飛ぶ（<see cref="SkillBallOrb"/>。2026-12-08 行き先を砲台→ゲージに）。
    ///   ゲージは玉が着くまで割る前の量のまま止め、着いたら満タンまで伸ばし（<see cref="SkillGaugeShow"/>）、砲台の上に「SKILL READY!」。
    ///   設定で砲台へ飛ばすこともできる（そのときは着くと砲台がぽんとふくらむ: <see cref="TurretPop"/>）。
    ///   本当にスキルが撃てるようになる時は変えない（見た目だけ遅らせる）。
    /// 溜まっている間は、4人それぞれの砲台が虹色の炎をまとい、床にキャラの色の波紋が流れる（2026-12-13 見本 A＋1: <see cref="SkillReadyAura"/>）。
    /// 設定は Resources/Fortress/Feedback/SkillReady。見るのは <see cref="PlayerSkillGauge"/>（ネット対戦では各PCに届く）。
    /// </summary>
    public sealed class SkillReadyFeedback : MonoBehaviour
    {
        private const float ReadyAfterArrive = 0.05f;
        private const float FillSoundAfterArrive = 0.12f;

        private SkillReadySettings _settings;
        private readonly bool[] _ready = new bool[4];
        private readonly bool[] _known = new bool[4];
        private readonly float[] _lastFill = new float[4];
        private float _nextPulse;

        private readonly SkillBallOrb _orb = new SkillBallOrb();
        private readonly TurretPop _pop = new TurretPop();
        private readonly SkillReadyAura _aura = new SkillReadyAura();
        private int _orbPlayer = -1;
        private bool _pendingCelebrate;
        private float _celebrateAt = -1f;
        private float _fillSoundAt = -1f;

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

        private void OnEnable()
        {
            SmashBallModule.AnyBroken += HandleBallBroken;
        }

        private void OnDisable()
        {
            SmashBallModule.AnyBroken -= HandleBallBroken;
            _orb.Stop();
            _pop.Finish();
            _aura.HideAll();
        }

        private void OnDestroy()
        {
            _aura.DestroyAll();
        }

        private void Update()
        {
            var s = _settings;
            if (s == null || !s.enabled)
            {
                _aura.HideAll();
                return;
            }

            var local = FeedbackOverlay.LocalPlayer;
            var orbBusy = _orb.Flying || _pendingCelebrate;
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
                    _lastFill[p] = PlayerSkillGauge.Fill01(p);
                    continue;
                }

                if (ready && !_ready[p])
                {
                    if (p == local && p == _orbPlayer && _orb.Flying)
                    {
                        // 泡の光の玉が飛んでいる。着いてから褒める。
                        _pendingCelebrate = true;
                    }
                    else
                    {
                        Celebrate(turret, p, p == local, s);
                    }
                }

                _ready[p] = ready;
                _lastFill[p] = PlayerSkillGauge.Fill01(p);
            }

            TickBallOrb(local, s);
            _aura.Tick(s.aura, local);

            // 自分のが溜まっている間は、ときどき小さな輪で知らせ続ける（光の玉が着くまでは出さない）。
            // 流れる波紋に入れ替えたとき（2026-12-13 ユーザー決定）は出さない。
            var pulseReplaced = s.aura != null && s.aura.enabled && s.aura.ripple && s.aura.replacePulse;
            if (!pulseReplaced && !orbBusy && local >= 0 && local < 4 && _ready[local] && s.pulseInterval > 0f && Time.time >= _nextPulse)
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

        // ───────── 泡（スマッシュボール）の光の玉 ─────────

        private void HandleBallBroken(SmashBallBreakInfo info)
        {
            var s = _settings;
            if (s == null || !s.enabled || !s.ballOrb)
            {
                return;
            }

            var local = FeedbackOverlay.LocalPlayer;
            var attacker = info.Attacker;
            var who = attacker.HasPlayer ? attacker.PlayerIndex : (attacker.Turret != null ? attacker.Turret.playerIndex : -1);
            if (who != local || local < 0 || local >= 4 || !PlayerSkillGauge.HasSkill(local))
            {
                return;
            }

            var turret = FeedbackTurrets.Find(local);
            if (turret == null)
            {
                return;
            }

            _orbPlayer = local;
            _pendingCelebrate = false;
            _celebrateAt = -1f;
            _fillSoundAt = -1f;
            _orb.Begin(info.WorldPosition, turret.transform, FortressColors.PlayerColor(local), s.orbToGauge);
            FeedbackSound.Play(s.orbFlySound, local);

            // 割る前の量で止める（この時点でもう満タンになっていても、前のフレームの量を見せる）。
            SkillGaugeShow.Hold(local, _lastFill[local], s.orbGatherSeconds + s.orbHoldSeconds + s.orbFlySeconds + 0.6f);
        }

        private void TickBallOrb(int local, SkillReadySettings s)
        {
            var dt = Time.unscaledDeltaTime;
            _pop.Tick(dt);

            if (_orb.Active && _orb.Tick(dt, s))
            {
                Arrive(s);
            }

            var now = Time.unscaledTime;
            if (_celebrateAt >= 0f && now >= _celebrateAt)
            {
                _celebrateAt = -1f;
                var turret = FeedbackTurrets.Find(_orbPlayer);
                if (turret != null)
                {
                    Celebrate(turret, _orbPlayer, _orbPlayer == local, s);
                }
            }

            if (_fillSoundAt >= 0f && now >= _fillSoundAt)
            {
                _fillSoundAt = -1f;
                FeedbackSound.Play(s.gaugeFillSound, _orbPlayer);
            }

            // 玉が途中で消えた（砲台が無くなった・シーンが変わった）ときは、すぐに褒めてゲージも戻す。
            if (!_orb.Flying && _pendingCelebrate)
            {
                _pendingCelebrate = false;
                SkillGaugeShow.Release(_orbPlayer, 0f);
                var turret = FeedbackTurrets.Find(_orbPlayer);
                if (turret != null)
                {
                    Celebrate(turret, _orbPlayer, _orbPlayer == local, s);
                }
            }
        }

        private void Arrive(SkillReadySettings s)
        {
            var player = _orbPlayer;
            var turret = FeedbackTurrets.Find(player);
            var celebrate = _pendingCelebrate;
            _pendingCelebrate = false;
            SkillGaugeShow.Release(player, s.gaugeFillSeconds);
            FeedbackSound.Play(s.orbArriveSound, player);
            if (turret == null)
            {
                return;
            }

            if (!_orb.AtGauge)
            {
                // 砲台へ飛んだとき: 砲台がぽんとふくらみ、床に輪。
                var t = turret.transform;
                _pop.Begin(t, s.turretPop, s.turretPopSeconds);
                var color = FortressColors.PlayerColor(player);
                color.a = s.ringBrightness;
                FeedbackRings.Spawn(t.position, t, s.arriveRingRadius, 0.25f, s.ringWidth, color, 0.35f);
            }

            var now = Time.unscaledTime;
            if (celebrate)
            {
                _celebrateAt = now + ReadyAfterArrive;
                _fillSoundAt = now + FillSoundAfterArrive;
            }
        }

        // ───────── 褒める ─────────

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
