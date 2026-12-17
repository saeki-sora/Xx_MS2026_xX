using MS2026.Fortress.Cameras;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「舌でコアを引っぱられている間（綱引き）」の競り合いの演出（2026-12-17 見本ページで A〜D 全部入りにユーザー決定）。
    /// ・HUD: コアの体力バー以外を隠す（隠すのは UI 側の HudBossTugHide。ここは「どれだけ隠すか」<see cref="Hud01"/> を出すだけ）
    /// ・A 舌の上でぶつかり合う: 押し合いの境目に光の玉。玉から4色の火花がプレイヤー側へ、紫の火花がボス側へ。舌は4色と紫に染まって震え、コアも小きざみに揺れる
    /// ・B カメラで競り合う: 上下に黒い帯、カメラがゆっくり寄り、勝っている側へ少し寄って傾く。押すと左の端が光り、押されると右の端から紫のもや
    /// ・C ゲージを主役に: ゲージを大きくして、境目の火花・≫ の流れ・揺れ（描くのは <see cref="BossMoveOverlay"/>。ここは倍率 <see cref="GaugeScale"/> を出すだけ）
    /// ・D ピンチでドキドキ: 押されるほど画面のふちが赤く速く脈打ち、コアの体力バーが赤く光って震える（<see cref="CorePinch"/>）。
    ///   押し返すと画面のふちが4色に光る。残り3秒から大きな黄色い秒数
    /// 見るのは <see cref="FortressBoss"/> の段階・ゲージ・残り秒数だけ（全員のPCで同じ）。各PCが自分で描く（通信なし）。
    /// 設定は Resources/Fortress/Feedback/BossTugStruggle。
    /// </summary>
    public static class BossTugStruggleFeedback
    {
        private static BossTugStruggleSettings _settings;

        internal static BossTugStruggleSettings Settings => _settings != null ? _settings : _settings = FeedbackSettingsLoader.Load<BossTugStruggleSettings>("BossTugStruggle");

        /// <summary>演出の強さ 0〜1（綱引きが始まるとフェードで 1 へ、終わると 0 へ）。</summary>
        public static float Focus01 { get; internal set; }

        /// <summary>HUD をどれだけ隠すか 0〜1（1 = 消えきる。設定で切ってあれば常に 0）。</summary>
        public static float Hud01 { get; internal set; }

        /// <summary>HUD を隠している最中か（フェードの途中も含む）。</summary>
        public static bool HidingHud { get; internal set; }

        /// <summary>押されている強さ 0〜1（ゲージ 0 → −1）。</summary>
        public static float Lose01 { get; internal set; }

        /// <summary>HUD のコアの体力バーを赤く光らせて震わせる強さ 0〜1（脈に合わせて強まる）。</summary>
        public static float CorePinch { get; internal set; }

        /// <summary>綱引きのゲージの今の倍率（1 = 今まで）。</summary>
        public static float GaugeScale { get; internal set; } = 1f;

        /// <summary>ゲージの境目の火花・≫ の流れ・揺れを出すか。</summary>
        public static bool GaugeFx { get; internal set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install() => BossTugStruggleView.Ensure();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _settings = null;
            Focus01 = 0f;
            Hud01 = 0f;
            HidingHud = false;
            Lose01 = 0f;
            CorePinch = 0f;
            GaugeScale = 1f;
            GaugeFx = false;
            BossTongue.StruggleShake = 0f;
        }
    }

    /// <summary>綱引きの間のカメラ（B）: 寄る・勝っている側へ寄る・傾く。毎フレーム <see cref="BossTugStruggleView"/> の値を読む。</summary>
    internal sealed class TugStruggleCameraModifier : ICameraViewModifier
    {
        internal static TugStruggleCameraModifier Current;
        internal static float Zoom;
        internal static Vector2 Shift01;
        internal static float Roll;

        internal int LastFrame = -100;

        public bool Apply(ref CameraViewSettings view, float deltaTime)
        {
            if (Current != this)
            {
                return false;
            }

            LastFrame = Time.frameCount;
            var half = view.VisibleHalfHeight;
            if (Zoom > 0f)
            {
                view = view.WithVisibleHalfHeight(half * (1f - Zoom));
            }

            view.center += Shift01 * half;
            view.rollDegrees += Roll;
            return true;
        }
    }

    [AddComponentMenu("")]
    [DefaultExecutionOrder(131)]
    internal sealed class BossTugStruggleView : MonoBehaviour
    {
        private const int WorldOrder = 7;
        private const int TintOrder = 4;
        private const int BackOrder = 80; // HUD（100）と綱引きのゲージ（84）より奥。黒い帯の上にコアの体力バーとゲージが乗る
        private const int FrontOrder = 86; // 大きな秒数（ゲージより手前、HUD より奥）
        private static readonly Vector2 Reference = new Vector2(1920f, 1080f);
        private static readonly Color BossPurple = new Color(0.55f, 0.16f, 0.78f, 1f);
        private static readonly Color Warm = new Color(1f, 0.93f, 0.72f, 1f);
        private static readonly Color Yellow = new Color(1f, 0.88f, 0.22f, 1f);
        private static readonly Color DeepInk = new Color(0.07f, 0.03f, 0.17f, 1f);

        private static BossTugStruggleView _instance;
        private static Texture2D _ramp;

        // 時間
        private float _tugTime;
        private float _smoothGauge;
        private float _lastGauge;
        private float _minSinceFlash;

        // A（ワールド）
        private Transform _world;
        private SpriteRenderer _ballGlow;
        private SpriteRenderer _ballCore;
        private SpriteRenderer _ballRing;
        private readonly SpriteRenderer[] _playerTint = new SpriteRenderer[4];
        private SpriteRenderer _bossTint;
        private float _clashT = -1f;
        private float _sparkTimer;
        private BossActor _boss;

        // B・D（画面）
        private Canvas _back;
        private RectTransform _backRect;
        private RectTransform _barTop;
        private RectTransform _barBottom;
        private RawImage _winGlow;
        private readonly Image[] _winStripes = new Image[4];
        private RawImage _loseHaze;
        private readonly Image[] _comeback = new Image[4];
        private float _comebackAt = -10f;
        private Canvas _front;
        private Text _countdown;
        private int _lastCount = -1;
        private float _countAt = -10f;

        // D 鼓動
        private float _beatPhase;
        private float _beatAt = -10f;
        private bool _secondBeatDone = true;

        internal static void Ensure()
        {
            if (_instance != null)
            {
                return;
            }

            var go = new GameObject("[Feedback] BossTugStruggle");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BossTugStruggleView>();
        }

        private void LateUpdate()
        {
            var s = BossTugStruggleFeedback.Settings;
            var on = s != null && s.enabled && FortressWaves.Phase == WavePhase.BossCombat && FortressBoss.Definition != null;
            var phase = FortressBoss.MovePhase;
            var dt = Time.unscaledDeltaTime;

            // HUD は舌が伸び始めたら隠し、綱引きが終わったらすぐ戻す。演出は舌がコアをつかんで握れるようになってから。
            var hud = on && s.hideHud && (phase == BossMovePhase.TugShoot || phase == BossMovePhase.Tug);
            var fade = s != null ? Mathf.Max(0.05f, s.hudFadeSeconds) : 0.4f;
            BossTugStruggleFeedback.Hud01 = Mathf.MoveTowards(BossTugStruggleFeedback.Hud01, hud ? 1f : 0f, dt / fade);
            BossTugStruggleFeedback.HidingHud = hud || BossTugStruggleFeedback.Hud01 > 0f;

            var active = on && phase == BossMovePhase.Tug && FortressBoss.MovePhaseTime >= FortressBoss.MoveIntroHold;
            var focus = Mathf.MoveTowards(BossTugStruggleFeedback.Focus01, active ? 1f : 0f, dt / (active ? 0.4f : 0.3f));
            BossTugStruggleFeedback.Focus01 = focus;
            if (focus <= 0f)
            {
                Idle();
                return;
            }

            _tugTime = active ? _tugTime + dt : _tugTime;
            var g = Mathf.Clamp(FortressBoss.TugGauge, -1f, 1f);
            _smoothGauge = Mathf.Lerp(_smoothGauge, g, 1f - Mathf.Exp(-dt * 6f));
            var lose = Mathf.Clamp01(-g);
            BossTugStruggleFeedback.Lose01 = lose;
            BossTugStruggleFeedback.GaugeScale = Mathf.Lerp(1f, s.gaugeScale, Ease(focus));
            BossTugStruggleFeedback.GaugeFx = s.gaugeFx;
            TickClash(s, g, focus);
            TickCamera(s, focus);
            TickPinch(s, g, lose, focus, active);
            _lastGauge = g;
        }

        private void Idle()
        {
            _tugTime = 0f;
            _smoothGauge = 0f;
            _lastGauge = 0f;
            _minSinceFlash = 0f;
            _clashT = -1f;
            _lastCount = -1;
            _beatPhase = 0f;
            BossTugStruggleFeedback.Lose01 = 0f;
            BossTugStruggleFeedback.CorePinch = 0f;
            BossTugStruggleFeedback.GaugeScale = 1f;
            ShowWorld(false);
            BossTongue.StruggleShake = 0f;
            TugStruggleCameraModifier.Current = null;
            if (_back != null && _back.gameObject.activeSelf)
            {
                _back.gameObject.SetActive(false);
            }

            if (_front != null && _front.gameObject.activeSelf)
            {
                _front.gameObject.SetActive(false);
            }
        }

        // ───────── A 舌の上でぶつかり合う ─────────

        private void TickClash(BossTugStruggleSettings s, float g, float focus)
        {
            BossTongue.StruggleShake = s.tongueShake * focus;
            if (_boss == null)
            {
                _boss = FindAnyObjectByType<BossActor>();
            }

            var tongue = _boss != null ? _boss.Tongue : null;
            if (!s.clash || tongue == null || !tongue.Visible)
            {
                ShowWorld(false);
                return;
            }

            EnsureWorld();
            ShowWorld(true);
            var r = Mathf.Max(0.3f, _boss.Radius);
            var mouth = tongue.Mouth;
            var tip = tongue.Tip;
            var z = tongue.transform.position.z - 0.05f;

            // 境目（口 0 → 先 1）: ゲージ +1（勝ちそう）ほど口の近く、−1 ほどコアの近く。
            var fill = (g + 1f) * 0.5f;
            var target = 1f - (0.12f + 0.76f * fill);
            _clashT = _clashT < 0f ? target : Mathf.Lerp(_clashT, target, 1f - Mathf.Exp(-Time.deltaTime * 8f));
            var clash = Vector2.Lerp(mouth, tip, _clashT);
            var t = Time.time;
            var jitter = Random.insideUnitCircle * r * 0.025f * focus;
            var ball = new Vector3(clash.x + jitter.x, clash.y + jitter.y, z - 0.02f);

            var size = s.clashSize * r * (1f + 0.12f * Mathf.Sin(t * 22f)) * Ease(focus);
            Place(_ballGlow, ball, size * 2.4f);
            _ballGlow.color = new Color(1f, 0.86f, 0.97f, 0.85f);
            Place(_ballCore, ball + new Vector3(0f, 0f, -0.01f), size * 0.9f);
            _ballCore.color = Color.white;
            var ring = Mathf.Repeat(t * 2.2f, 1f);
            Place(_ballRing, ball, size * (1f + ring * 1.6f));
            var ringColor = FortressColors.PlayerColor(Mathf.FloorToInt(t * 2.2f) % 4);
            ringColor.a = (1f - ring) * 0.9f;
            _ballRing.color = ringColor;

            // 舌を染める: 先（コア）から境目までを4色に4等分、境目から口までを紫。
            var thickness = tongue.Thickness * 1.25f;
            var tint = s.tongueTint * focus;
            for (var i = 0; i < 4; i++)
            {
                var a = Vector2.Lerp(tip, clash, i / 4f);
                var b = Vector2.Lerp(tip, clash, (i + 1) / 4f);
                var c = FortressColors.PlayerColor(i);
                c.a = tint * (0.85f + 0.15f * Mathf.Sin(t * 9f + i));
                Segment(_playerTint[i], a, b, thickness, z, c);
            }

            var purple = BossPurple;
            purple.a = tint * (0.8f + 0.2f * Mathf.Sin(t * 7f));
            Segment(_bossTint, clash, mouth, thickness, z, purple);

            // 火花: 4色はプレイヤー側（舌の先の向き）へ、紫はボス側（口の向き）へ。押し合いが動くほど多い。
            var toPlayers = (tip - mouth).normalized;
            var move = Mathf.Abs(g - _lastGauge) / Mathf.Max(1e-4f, Time.unscaledDeltaTime);
            var interval = s.sparkInterval / (1f + Mathf.Clamp01(move * 2f));
            _sparkTimer -= Time.deltaTime;
            while (_sparkTimer <= 0f)
            {
                _sparkTimer += interval;
                var p = new Vector3(ball.x, ball.y, z - 0.03f);
                var speed = s.sparkSpeed * r;
                BossBreakBurst.SparksToward(p, 1, FortressColors.PlayerColor(Random.Range(0, 4)), speed, r * 0.16f, toPlayers, 55f);
                BossBreakBurst.SparksToward(p, 1, FortressColors.PlayerColor(Random.Range(0, 4)), speed * 0.8f, r * 0.12f, toPlayers, 70f);
                BossBreakBurst.SparksToward(p, 1, new Color(0.75f, 0.35f, 1f, 1f), speed, r * 0.15f, -toPlayers, 55f);
            }
        }

        private void EnsureWorld()
        {
            if (_world != null)
            {
                return;
            }

            _world = new GameObject("Clash").transform;
            _world.SetParent(transform, false);
            _ballGlow = NewSprite("Glow", FeedbackTextures.GlowSprite, WorldOrder);
            _ballCore = NewSprite("Core", BossArt.SoftDisc, WorldOrder + 1);
            _ballRing = NewSprite("Ring", BossArt.Ring, WorldOrder);
            for (var i = 0; i < 4; i++)
            {
                _playerTint[i] = NewSprite("Tint" + i, BossArt.BeamSoft, TintOrder);
            }

            _bossTint = NewSprite("TintBoss", BossArt.BeamSoft, TintOrder);
        }

        private SpriteRenderer NewSprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_world, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static void Place(SpriteRenderer renderer, Vector3 position, float worldSize)
        {
            var size = renderer.sprite.bounds.size.x;
            renderer.transform.position = position;
            renderer.transform.localScale = Vector3.one * (worldSize / Mathf.Max(1e-4f, size));
        }

        private static void Segment(SpriteRenderer renderer, Vector2 from, Vector2 to, float thickness, float z, Color color)
        {
            var delta = to - from;
            var length = delta.magnitude;
            renderer.enabled = length > 0.01f;
            if (!renderer.enabled)
            {
                return;
            }

            var center = (from + to) * 0.5f;
            renderer.transform.position = new Vector3(center.x, center.y, z);
            renderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            var size = renderer.sprite.bounds.size;
            renderer.transform.localScale = new Vector3(length / Mathf.Max(1e-4f, size.x), thickness / Mathf.Max(1e-4f, size.y), 1f);
            renderer.color = color;
        }

        internal void ShowWorld(bool show)
        {
            if (_world != null && _world.gameObject.activeSelf != show)
            {
                _world.gameObject.SetActive(show);
            }
        }

        // ───────── B カメラで競り合う ─────────

        private void TickCamera(BossTugStruggleSettings s, float focus)
        {
            // カメラ（ボスへの向きに沿って勝っている側へ寄る。席でカメラが回っていても合うように、舌の向きで決める）
            var tongue = _boss != null ? _boss.Tongue : null;
            var toBoss = tongue != null && (tongue.Mouth - tongue.Tip).sqrMagnitude > 1e-4f ? (tongue.Mouth - tongue.Tip).normalized : Vector2.right;
            var lean = _smoothGauge * focus;
            TugStruggleCameraModifier.Zoom = s.zoomIn * Ease(Mathf.Clamp01(_tugTime / Mathf.Max(0.1f, s.zoomSeconds))) * focus;
            TugStruggleCameraModifier.Shift01 = toBoss * (s.lean * lean);
            TugStruggleCameraModifier.Roll = -s.roll * lean;
            var rig = FortressCameraRig.Active;
            if (rig != null)
            {
                var current = TugStruggleCameraModifier.Current;
                if (current == null || Time.frameCount - current.LastFrame > 2)
                {
                    // まだ無い、または積みすぎで捨てられた: 新しく足す（前の物は Apply で自分から外れる）。
                    var modifier = new TugStruggleCameraModifier { LastFrame = Time.frameCount };
                    TugStruggleCameraModifier.Current = modifier;
                    rig.AddModifier(modifier);
                }
            }

            EnsureCanvases();
            _back.gameObject.SetActive(true);
            _front.gameObject.SetActive(true);

            // 黒い帯
            var bar = s.letterbox * Ease(focus);
            _barTop.sizeDelta = new Vector2(0f, bar);
            _barBottom.sizeDelta = new Vector2(0f, bar);

            // 端の光: プレイヤーの砲台がある側（画面で舌の先の側）が押すと光り、ボスの側から押されると紫のもや。
            var playersOnLeft = PlayersOnLeft(tongue);
            var win = Mathf.Clamp01(_smoothGauge) * focus * s.edgeGlow;
            var lose = Mathf.Clamp01(-_smoothGauge) * focus * s.edgeGlow;
            var t = Time.unscaledTime;
            PlaceEdge(_winGlow.rectTransform, playersOnLeft, 0.16f + 0.1f * win);
            _winGlow.uvRect = playersOnLeft ? new Rect(0f, 0f, 1f, 1f) : new Rect(1f, 0f, -1f, 1f);
            var warm = Warm;
            warm.a = win * (0.75f + 0.25f * Mathf.Sin(t * 8f));
            _winGlow.color = warm;
            for (var i = 0; i < 4; i++)
            {
                var stripe = _winStripes[i].rectTransform;
                stripe.anchorMin = new Vector2(playersOnLeft ? 0f : 1f, 1f - (i + 1) / 4f);
                stripe.anchorMax = new Vector2(playersOnLeft ? 0f : 1f, 1f - i / 4f);
                stripe.pivot = new Vector2(playersOnLeft ? 0f : 1f, 0.5f);
                stripe.sizeDelta = new Vector2(14f + 10f * win, 0f);
                stripe.anchoredPosition = Vector2.zero;
                var c = FortressColors.PlayerColor(i);
                c.a = Mathf.Clamp01(win * 1.4f);
                _winStripes[i].color = c;
            }

            PlaceEdge(_loseHaze.rectTransform, !playersOnLeft, 0.12f + 0.22f * lose);
            _loseHaze.uvRect = !playersOnLeft ? new Rect(0f, 0f, 1f, 1f) : new Rect(1f, 0f, -1f, 1f);
            var purple = BossPurple;
            purple.a = lose * (0.8f + 0.2f * Mathf.Sin(t * 5.3f));
            _loseHaze.color = purple;
        }

        private static bool PlayersOnLeft(BossTongue tongue)
        {
            var cam = FeedbackOverlay.ViewCamera;
            if (tongue == null || cam == null)
            {
                return true;
            }

            var tip = cam.WorldToScreenPoint(tongue.Tip);
            var mouth = cam.WorldToScreenPoint(tongue.Mouth);
            return tip.x <= mouth.x;
        }

        // 画面の左（または右）の端に、幅 width01（画面の幅の割合）で置く。
        private static void PlaceEdge(RectTransform rt, bool left, float width01)
        {
            rt.anchorMin = new Vector2(left ? 0f : 1f - width01, 0f);
            rt.anchorMax = new Vector2(left ? width01 : 1f, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // ───────── D ピンチでドキドキ ─────────

        private void TickPinch(BossTugStruggleSettings s, float g, float lose, float focus, bool active)
        {
            var now = Time.unscaledTime;
            var dt = Time.unscaledDeltaTime;

            // 鼓動: 押されるほど速く強く。1回の鼓動は「ドクン（強）・ドクン（弱）」の2回。
            var pinch = Mathf.Clamp01(Mathf.InverseLerp(s.heartbeatFrom, 1f, lose)) * focus;
            if (s.heartbeat > 0f && active && pinch > 0f)
            {
                var period = Mathf.Lerp(s.heartbeatPeriod.x, s.heartbeatPeriod.y, pinch);
                _beatPhase += dt / Mathf.Max(0.2f, period);
                if (_beatPhase >= 1f)
                {
                    _beatPhase -= 1f;
                    _beatAt = now;
                    _secondBeatDone = false;
                    FeedbackOverlay.Instance.EdgePulse(s.heartbeatColor, s.heartbeat * (0.45f + 0.55f * pinch), period * 0.55f);
                    if (s.heartbeatSound != null && !s.heartbeatSound.IsEmpty)
                    {
                        FeedbackSound.Play(s.heartbeatSound);
                    }
                }

                if (!_secondBeatDone && now - _beatAt >= 0.17f)
                {
                    _secondBeatDone = true;
                    FeedbackOverlay.Instance.EdgePulse(s.heartbeatColor, s.heartbeat * (0.3f + 0.4f * pinch), period * 0.4f);
                }
            }
            else
            {
                // 押され始めたらすぐ1回目が来るように。
                _beatPhase = 0.85f;
            }

            var since = now - _beatAt;
            var envelope = Mathf.Exp(-since * 7f) + (since >= 0.17f ? 0.6f * Mathf.Exp(-(since - 0.17f) * 8f) : 0f);
            BossTugStruggleFeedback.CorePinch = s.coreBarPinch ? Mathf.Clamp01(pinch * (0.35f + 0.65f * Mathf.Clamp01(envelope))) : 0f;

            // 押し返した: しばらく押されていた（−0.35 より下）のを 0 より上まで戻したら、画面のふちを4色に光らせる。
            _minSinceFlash = Mathf.Min(_minSinceFlash, g);
            if (s.comebackFlash && active && _lastGauge < 0f && g >= 0f && _minSinceFlash <= -0.35f)
            {
                _minSinceFlash = 0f;
                _comebackAt = now;
                var tongue = _boss != null ? _boss.Tongue : null;
                if (tongue != null && _boss != null)
                {
                    var r = Mathf.Max(0.3f, _boss.Radius);
                    var p = Vector2.Lerp(tongue.Mouth, tongue.Tip, Mathf.Max(0f, _clashT));
                    BossBreakBurst.Star(new Vector3(p.x, p.y, tongue.transform.position.z - 0.1f), r * 0.6f, Color.white, 0.3f);
                }
            }

            var flash = Mathf.Clamp01(1f - (now - _comebackAt) / 0.6f);
            for (var i = 0; i < 4; i++)
            {
                var c = FortressColors.PlayerColor(i);
                c.a = flash * 0.85f;
                _comeback[i].color = c;
                _comeback[i].enabled = flash > 0f;
            }

            // 大きな秒数（残り3秒から）
            var left = FortressBoss.TugSecondsLeft;
            var count = active ? Mathf.CeilToInt(Mathf.Max(0f, left)) : 0;
            var showCount = s.bigCountdownFrom > 0 && count >= 1 && count <= s.bigCountdownFrom;
            _countdown.gameObject.SetActive(showCount);
            if (showCount)
            {
                if (count != _lastCount)
                {
                    _lastCount = count;
                    _countAt = now;
                }

                var u = now - _countAt;
                var pop = u < 0.12f ? Mathf.Lerp(1.7f, 0.92f, u / 0.12f) : Mathf.Lerp(0.92f, 1f, Mathf.Clamp01((u - 0.12f) / 0.1f));
                _countdown.text = count.ToString();
                _countdown.rectTransform.localScale = Vector3.one * pop;
                _countdown.color = new Color(Yellow.r, Yellow.g, Yellow.b, Mathf.Clamp01(1.25f - u) * focus);
            }
        }

        // ───────── 画面の部品 ─────────

        private void EnsureCanvases()
        {
            if (_back != null)
            {
                return;
            }

            _back = NewCanvas("[Feedback] TugStruggleBack", BackOrder, out _backRect);
            _barTop = NewBar("LetterboxTop", true);
            _barBottom = NewBar("LetterboxBottom", false);
            _winGlow = NewRaw("WinGlow", _backRect, Ramp);
            _loseHaze = NewRaw("LoseHaze", _backRect, Ramp);
            for (var i = 0; i < 4; i++)
            {
                _winStripes[i] = BossOverlay.NewImage("WinStripe" + i, _backRect, BossArt.White, Color.clear);
            }

            // 押し返したときの4色のふち（上・右・下・左）。
            for (var i = 0; i < 4; i++)
            {
                var image = BossOverlay.NewImage("Comeback" + i, _backRect, BossArt.White, Color.clear);
                var rt = image.rectTransform;
                var horizontal = i % 2 == 0;
                rt.anchorMin = i switch { 0 => new Vector2(0f, 1f), 1 => new Vector2(1f, 0f), 2 => Vector2.zero, _ => Vector2.zero };
                rt.anchorMax = i switch { 0 => Vector2.one, 1 => Vector2.one, 2 => new Vector2(1f, 0f), _ => new Vector2(0f, 1f) };
                rt.pivot = i switch { 0 => new Vector2(0.5f, 1f), 1 => new Vector2(1f, 0.5f), 2 => new Vector2(0.5f, 0f), _ => new Vector2(0f, 0.5f) };
                rt.sizeDelta = horizontal ? new Vector2(0f, 26f) : new Vector2(26f, 0f);
                rt.anchoredPosition = Vector2.zero;
                image.enabled = false;
                _comeback[i] = image;
            }

            _front = NewCanvas("[Feedback] TugStruggleFront", FrontOrder, out var frontRect);
            var look = FeedbackSettingsLoader.Load<BossMoveLookSettings>("BossMoveLook");
            var rtText = BossOverlay.NewRect("Countdown", frontRect);
            rtText.anchorMin = rtText.anchorMax = new Vector2(0.5f, 1f);
            rtText.sizeDelta = new Vector2(400f, 240f);
            rtText.anchoredPosition = new Vector2(20f, -590f); // 大きくなったゲージのすぐ下
            _countdown = rtText.gameObject.AddComponent<Text>();
            _countdown.font = look != null && look.font != null ? look.font : BossOverlay.DefaultFont;
            _countdown.fontSize = 170;
            _countdown.alignment = TextAnchor.MiddleCenter;
            _countdown.horizontalOverflow = HorizontalWrapMode.Overflow;
            _countdown.verticalOverflow = VerticalWrapMode.Overflow;
            _countdown.raycastTarget = false;
            var fx = rtText.gameObject.AddComponent<FeedbackTextFx>();
            fx.outlineColor = DeepInk;
            fx.outlineWidth = 0.12f;
            fx.shadowColor = new Color(DeepInk.r, DeepInk.g, DeepInk.b, 0.6f);
            fx.shadowDrop = 0.06f;
            fx.topWhite = 0.35f;
            _countdown.gameObject.SetActive(false);
        }

        private Canvas NewCanvas(string name, int order, out RectTransform rect)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.matchWidthOrHeight = 0.5f;
            rect = (RectTransform)go.transform;
            go.SetActive(false);
            return canvas;
        }

        private RectTransform NewBar(string name, bool top)
        {
            var image = BossOverlay.NewImage(name, _backRect, BossArt.White, new Color(0f, 0f, 0f, 0.92f));
            var rt = image.rectTransform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        private static RawImage NewRaw(string name, Transform parent, Texture texture)
        {
            var image = BossOverlay.NewRect(name, parent).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.color = Color.clear;
            image.raycastTarget = false;
            return image;
        }

        // 左が濃く、右へ消えていく横のグラデーション（端の光ともやに使う）。
        private static Texture2D Ramp
        {
            get
            {
                if (_ramp != null)
                {
                    return _ramp;
                }

                const int size = 64;
                _ramp = new Texture2D(size, 1, TextureFormat.RGBA32, false) { name = "TugStruggleRamp", wrapMode = TextureWrapMode.Clamp };
                for (var x = 0; x < size; x++)
                {
                    var u = 1f - (x + 0.5f) / size;
                    _ramp.SetPixel(x, 0, new Color(1f, 1f, 1f, u * u * (3f - 2f * u)));
                }

                _ramp.Apply(false, true);
                return _ramp;
            }
        }

        private static float Ease(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        private void OnDestroy()
        {
            BossTongue.StruggleShake = 0f;
            TugStruggleCameraModifier.Current = null;
            if (_instance == this)
            {
                _instance = null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _ramp = null;
            TugStruggleCameraModifier.Current = null;
            TugStruggleCameraModifier.Zoom = 0f;
            TugStruggleCameraModifier.Shift01 = Vector2.zero;
            TugStruggleCameraModifier.Roll = 0f;
        }
    }
}
