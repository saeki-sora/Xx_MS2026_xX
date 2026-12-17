using System;
using System.Collections.Generic;
using MS2026.Fortress.Cameras;
using MS2026.Fortress.Net;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボスウェーブの係（起動時に <see cref="FortressWaves"/> の係と一緒に自動で作られる。2026-11-15）。全員のPCで動き、ウェーブの段階に合わせて:
    /// ・並び替え（BossFormation）: 配置を計算し、カメラを全員同じ引きの画面へ、コアを左へ滑らせ、障害物を残す／端へ逃がし、
    ///   4人を席替えと同じ跳び方で縦一列へ移し（<see cref="FortressSeats.BeginFormationMove"/>）、砲台を扇形の往復にする
    /// ・WARNING（BossWarning）: ボスを画面の外に作り、WARNING の後に右から入れる
    /// ・戦い（BossCombat）: ボスを動かす（動き・攻撃・ダメージは Host だけ）
    /// ・最後の握り（BossFinale）／コアに届いた（BossReached）: ボスに知らせる
    /// ・通信: Host がボスの位置と部位の HP・壊れたか・壊した人を1秒10回配り、Client が写す（2026-11-27。それまでは配っておらず、Client の HP のバーが減らなかった）
    ///   大技の段階・段階の秒数・綱引きのゲージ・目玉の巡回の角度・口を開けたか・いちばん握った人も一緒に配る（2026-11-27 大技）
    /// 試合が新しくなったら全部片付ける。
    /// </summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(108)]
    internal sealed class BossWaveRunner : MonoBehaviour
    {
        private const float ViewSafeArea = 0.94f;
        private const float ViewPadding = 0.6f;

        /// <summary>ボスの様子の名前つきメッセージ。</summary>
        internal const string StateMessage = "MS2026.Fortress.Boss";

        /// <summary>Host が様子を配る間隔（秒）。</summary>
        private const float SendInterval = 0.1f;

        private const int MaxParts = 31;

        private struct Slide
        {
            public Transform Target;
            public Vector3 From;
            public Vector3 To;
            public float Delay;
            public float Seconds;
        }

        private readonly List<Slide> _slides = new List<Slide>();
        private readonly List<(Transform target, Vector3 position)> _originals = new List<(Transform, Vector3)>();
        private readonly List<Vector2> _fitPoints = new List<Vector2>();

        private SwarmSystem _swarm;
        private BossDefinition _def;
        private BossActor _actor;
        private BossFinaleController _finale;
        private bool _formed;
        private float _slideTime;
        private bool _sliding;
        private bool _navDirty;
        private float _turretZ;
        private int _layer;

        private NetworkManager _registered;
        private float _nextSend;
        private bool _remoteDirty;
        private Vector2 _remotePosition;
        private int _remoteCount;
        private int _remoteAlive;
        private readonly float[] _remoteHealth = new float[MaxParts];
        private readonly sbyte[] _remoteBreaker = new sbyte[MaxParts];
        private BossMovePhase _remotePhase;
        private float _remotePhaseTime;
        private float _remoteTug;
        private byte _remoteFlags;
        private float _remoteOrbit;
        private sbyte _remoteTugBest;
        private readonly byte[] _remoteGauges = new byte[4];

        private void OnEnable()
        {
            FortressWaves.PhaseChanged += OnPhaseChanged;
            FortressBoss.ObstacleReplanRequested += ReplanObstacles;
            FortressBoss.SweepRefreshRequested += RefreshSweep;
            FortressBoss.OriginalPositionOf = OriginalOf;
        }

        private void OnDisable()
        {
            FortressWaves.PhaseChanged -= OnPhaseChanged;
            FortressBoss.ObstacleReplanRequested -= ReplanObstacles;
            FortressBoss.SweepRefreshRequested -= RefreshSweep;
            if (FortressBoss.OriginalPositionOf == (Func<Transform, Vector3?>)OriginalOf)
            {
                FortressBoss.OriginalPositionOf = null;
            }
            Unregister();
            Cleanup(restoreLayout: false);
        }

        private void Update()
        {
            DetectMatch();
            if (_sliding)
            {
                TickSlides(Time.deltaTime);
            }

            if (_actor != null && FortressWaves.Phase == WavePhase.BossWarning && _actor.IsHidden && _def != null &&
                FortressWaves.PhaseElapsed >= _def.warningSeconds)
            {
                _actor.BeginEnter();
            }

            EnsureMessaging();
            if (FortressNet.HasSimulationAuthority)
            {
                SendStateIfNeeded();
            }
            else
            {
                ApplyRemoteState();
            }
        }

        // 新しい試合（群衆の計算が新しくなった）では全部片付ける（ステージが読み直され、コア・砲台は StageLayout が置き直す）。
        private void DetectMatch()
        {
            var swarm = SwarmSystem.Current;
            if (ReferenceEquals(swarm, _swarm))
            {
                return;
            }

            _swarm = swarm;
            Cleanup(restoreLayout: false);
        }

        private void OnPhaseChanged(WavePhase previous, WavePhase next)
        {
            switch (next)
            {
                case WavePhase.BossFormation:
                    BeginFormation(animate: true);
                    break;
                case WavePhase.BossWarning:
                    EnsureFormed();
                    EnsureActor();
                    Play(_def != null ? _def.onWarning : null);
                    if (_def != null && _def.bossBgm.IsValid)
                    {
                        FortressAudioMix.PlayBgm(_def.bossBgm);
                    }

                    break;
                case WavePhase.BossCombat:
                    EnsureFormed();
                    EnsureActor();
                    _actor?.BeginFight(FortressNet.HasSimulationAuthority);
                    break;
                case WavePhase.BossFinale:
                    EnsureFormed();
                    EnsureActor();
                    _actor?.BeginFinale(FortressNet.HasSimulationAuthority);
                    if (_finale == null && _def != null)
                    {
                        _finale = BossFinaleController.Create(_def, _actor, FortressBoss.Layout, FortressNet.HasSimulationAuthority);
                    }

                    break;
                case WavePhase.BossReached:
                    EnsureFormed();
                    EnsureActor();
                    _actor?.BeginReached(FortressNet.HasSimulationAuthority);
                    break;
                case WavePhase.Finished:
                case WavePhase.None:
                    // 試合の終わり（結果を見せる間）は、配置とカメラをそのままにする。
                    break;
                default:
                    if (_formed)
                    {
                        // テストで前のウェーブへ戻ったなど。元の配置へ戻す。
                        Cleanup(restoreLayout: true);
                    }

                    break;
            }
        }

        // 並び替えをしていない（途中から入った・テストで飛ばした）ときは、その場で並べる。
        private void EnsureFormed()
        {
            if (!_formed)
            {
                BeginFormation(animate: false);
            }
        }

        private void EnsureActor()
        {
            if (_actor != null || _def == null || !FortressBoss.HasLayout)
            {
                return;
            }

            _actor = BossActor.Create(_def, FortressBoss.Layout, _turretZ + 0.15f, _turretZ - 0.05f, _layer, ResolveMinionType(_def));
        }

        // ───────── 並び替え ─────────

        private void BeginFormation(bool animate)
        {
            var def = FortressWaves.CurrentBoss;
            if (def == null)
            {
                return;
            }

            if (_formed)
            {
                Cleanup(restoreLayout: true);
            }

            _def = def;
            FortressBoss.ResetState();
            FortressBoss.Definition = def;
            var turrets = FindTurrets();
            _turretZ = turrets.Count > 0 ? turrets[0].transform.position.z : 0f;
            _layer = ResolveLayer();

            var rig = FortressCameraRig.Active;
            var range = turrets.Count > 0 && turrets[0].tuning != null ? turrets[0].tuning.range : 20f;
            var layout = BossFormationScene.ComputeLayout(def, range, out var view, out var aspect);

            FortressBoss.Layout = layout;
            FortressBoss.HasLayout = true;
            FortressSeats.FormationLocked = true;
            _formed = true;

            // カメラ: 全員同じ、コア・4人・ボスが収まる引きの画面。
            if (rig != null)
            {
                var bossView = FitView(view, aspect, layout);
                FortressBoss.View = bossView;
                rig.SetViewOverride(bossView, animate ? def.cameraBlendSeconds : 0f);
            }

            _slides.Clear();
            _originals.Clear();
            var core = FindFirstObjectByType<CoreCrystalController>();
            if (core != null)
            {
                AddSlide(core.transform, layout.core, 0f, def.coreSlideSeconds);
            }

            PlanObstacles(layout, def, 0.15f, def.obstacleSlideSeconds);

            // 4人: 席替えと同じ跳び方で縦一列へ（各PCが自分で跳ばす）。向きはボスの方。
            var targets = new Vector3[FortressSeats.SeatCount];
            var angles = new float[FortressSeats.SeatCount];
            for (var i = 0; i < targets.Length; i++)
            {
                targets[i] = new Vector3(layout.turrets[i].x, layout.turrets[i].y, _turretZ);
                angles[i] = layout.turretAngle;
            }

            var coreTarget = new Vector3(layout.core.x, layout.core.y, core != null ? core.transform.position.z : 0f);
            var jumped = animate && FortressSeats.BeginFormationMove(targets, angles, coreTarget, def.formationBanner, def.formationSubText, def.showFormationBanner);
            if (!jumped)
            {
                foreach (var turret in turrets)
                {
                    var p = turret.playerIndex;
                    if (p >= 0 && p < targets.Length)
                    {
                        turret.transform.position = targets[p];
                        var e = turret.transform.eulerAngles;
                        turret.transform.rotation = Quaternion.Euler(e.x, e.y, angles[p]);
                    }
                }
            }

            foreach (var turret in turrets)
            {
                turret.Sweep = def.SweepFor(turret.playerIndex, layout);
            }

            _slideTime = 0f;
            _sliding = _slides.Count > 0;
            _navDirty = true;
            if (!animate)
            {
                TickSlides(1000f);
            }
        }

        private CameraViewSettings FitView(CameraViewSettings view, float aspect, BossFormationLayout layout)
        {
            _fitPoints.Clear();
            var r = layout.bossRadius;
            var back = _def != null ? _def.BackExtent : 1f;
            _fitPoints.Add(layout.core + new Vector2(-2f, 0f));
            _fitPoints.Add(layout.turrets[0] + new Vector2(0f, 2.2f));
            _fitPoints.Add(layout.turrets[3] + new Vector2(0f, -2.2f));
            _fitPoints.Add(layout.bossStop + new Vector2(r * (back + 0.35f), layout.bobAmplitude + r * 1.2f));
            _fitPoints.Add(layout.bossStop + new Vector2(r * (back + 0.35f), -layout.bobAmplitude - r * 1.2f));
            return CameraViewMath.FitToPoints(view, aspect, _fitPoints, ViewSafeArea, ViewPadding);
        }


        // 障害物: 残す物は行き先へ、残さない物は画面の上下の端へ。ステージのどれにも指定が無ければ自動で数個残す（計算は BossObstaclePlan）。
        // 選ぶのも行き先も元の場所で計算し、今の場所から動かす（Play 中に並べ直すときは、動かした後の場所から新しい行き先へ）。
        private void PlanObstacles(BossFormationLayout layout, BossDefinition def, float delay, float seconds)
        {
            var obstacles = BossFormationScene.CollectObstacles(layout.area, OriginalOf);
            var outcomes = BossObstaclePlan.Plan(BossFormationScene.Inputs(obstacles), layout.area, def.formation);
            for (var i = 0; i < obstacles.Count; i++)
            {
                var root = obstacles[i].root;
                var to = outcomes[i].to;
                if (((Vector2)root.position - to).sqrMagnitude > 1e-6f)
                {
                    AddSlide(root, to, delay, seconds);
                }
            }

            // 「ボス戦で逃がす飾り」を付けた飾りも、同じように画面の端へ逃がす（障害物として動かした物は除く）。
            foreach (var decoration in FindObjectsByType<BossEscapeDecoration>(FindObjectsSortMode.None))
            {
                if (decoration == null || !decoration.isActiveAndEnabled)
                {
                    continue;
                }

                var root = decoration.transform;
                if (obstacles.Exists(o => o.root == root || root.IsChildOf(o.root)))
                {
                    continue;
                }

                var from = (Vector2)(OriginalOf(root) ?? root.position);
                var to = BossFormationMath.EscapePosition(from, layout.area, decoration.VisualRadius(),
                    (def.formation != null ? def.formation.escapeMargin : 0f) + decoration.extraMargin);
                if (((Vector2)root.position - to).sqrMagnitude > 1e-6f)
                {
                    AddSlide(root, to, delay, seconds);
                }
            }
        }

        // ボス戦で動かす前の場所（動かしていなければ null）。
        private Vector3? OriginalOf(Transform target)
        {
            foreach (var (t, position) in _originals)
            {
                if (t == target)
                {
                    return position;
                }
            }

            return null;
        }

        // Play 中に置き場・指定が変わった（敵ウェーブ タブのボスのページ）。並び替えの後なら、障害物をすぐ新しい行き先へ動かす。
        private void ReplanObstacles()
        {
            if (!_formed || _def == null || !FortressBoss.HasLayout)
            {
                return;
            }

            if (_sliding)
            {
                // 動いている途中の物は、いったん行き先へ（並べ直しは今の場所から）。
                TickSlides(1000f);
            }

            _slides.Clear();
            PlanObstacles(FortressBoss.Layout, _def, 0f, Mathf.Min(_def.obstacleSlideSeconds, 0.4f));
            _slideTime = 0f;
            _sliding = true;
            _navDirty = true;
        }

        // Play 中に砲台の扇が変わった（敵ウェーブ タブのボスのページ）。並び替えの後なら、扇を往復している砲台をすぐ新しい扇へ。
        // 舌へ向けている（幅 0 で決まった速さ）・とどめ（扇なし）の砲台はそのまま（舌の後は、その時のボスの設定の扇へ戻る）。
        private void RefreshSweep()
        {
            if (!_formed || _def == null || !FortressBoss.HasLayout)
            {
                return;
            }

            foreach (var turret in FindTurrets())
            {
                var current = turret.Sweep;
                if (current.enabled && current.fixedDegreesPerSecond <= 0f)
                {
                    turret.Sweep = _def.SweepFor(turret.playerIndex, FortressBoss.Layout);
                }
            }
        }

        private void AddSlide(Transform target, Vector2 to, float delay, float seconds)
        {
            if (target == null)
            {
                return;
            }

            var from = target.position;
            if (OriginalOf(target) == null)
            {
                _originals.Add((target, from));
            }
            _slides.Add(new Slide
            {
                Target = target,
                From = from,
                To = new Vector3(to.x, to.y, from.z),
                Delay = delay,
                Seconds = Mathf.Max(0.05f, seconds)
            });
        }

        private void TickSlides(float dt)
        {
            _slideTime += dt;
            var done = true;
            foreach (var slide in _slides)
            {
                if (slide.Target == null)
                {
                    continue;
                }

                var t = Mathf.Clamp01((_slideTime - slide.Delay) / slide.Seconds);
                slide.Target.position = Vector3.Lerp(slide.From, slide.To, BossFormationMath.EaseInOut(t));
                done &= t >= 1f;
            }

            if (done)
            {
                _sliding = false;
            }

            if (_navDirty && done)
            {
                // コア・障害物が動き終わったら、敵の道案内を作り直す。
                _navDirty = false;
                NavigationObstacle.NotifyChanged();
                if (EnemyNavigation.Current is NavigationField field && field != null)
                {
                    field.MarkDirty();
                }
            }
        }

        // ───────── 片付け ─────────

        private void Cleanup(bool restoreLayout)
        {
            if (_finale != null)
            {
                Destroy(_finale.gameObject);
                _finale = null;
                Time.timeScale = 1f;
            }

            if (_actor != null)
            {
                Destroy(_actor.gameObject);
                _actor = null;
            }

            BossBullet.ClearAll();
            foreach (var turret in FindTurrets())
            {
                turret.Sweep = default;
            }

            var rig = FortressCameraRig.Active;
            if (rig != null)
            {
                rig.ClearViewOverride(restoreLayout ? 0.6f : 0f);
            }

            var wasLocked = FortressSeats.FormationLocked;
            FortressSeats.FormationLocked = false;
            if (restoreLayout)
            {
                if (wasLocked)
                {
                    FortressSeats.SnapToSeats();
                }

                foreach (var (target, position) in _originals)
                {
                    if (target != null)
                    {
                        target.position = position;
                    }
                }

                NavigationObstacle.NotifyChanged();
                if (EnemyNavigation.Current is NavigationField field && field != null)
                {
                    field.MarkDirty();
                }
            }

            _slides.Clear();
            _originals.Clear();
            _sliding = false;
            _formed = false;
            _def = null;
            _remoteDirty = false;
            FortressBoss.ResetState();
        }

        // ───────── 通信 ─────────

        private void EnsureMessaging()
        {
            var manager = NetworkManager.Singleton;
            var listening = manager != null && manager.IsListening && manager.CustomMessagingManager != null;
            if (!listening)
            {
                Unregister();
                return;
            }

            if (ReferenceEquals(_registered, manager))
            {
                return;
            }

            Unregister();
            manager.CustomMessagingManager.RegisterNamedMessageHandler(StateMessage, OnStateReceived);
            _registered = manager;
            _remoteDirty = false;
        }

        private void Unregister()
        {
            if (_registered == null)
            {
                return;
            }

            try
            {
                _registered.CustomMessagingManager?.UnregisterNamedMessageHandler(StateMessage);
            }
            catch (Exception)
            {
                // 通信を止めた後で、もう登録が消えている。
            }

            _registered = null;
        }

        // 送る中身: float x, float y, byte 部位の数, int 残っている部位（bit i）, 部位ごとに float HP + sbyte 壊した人、
        // そのあと大技: byte 段階, float 段階の秒数, float 綱引きのゲージ, byte 印（bit0 守っている・bit1 1回目・bit2 口を開けた）, float 目玉の角度, sbyte いちばん握った人。
        // 毎回ぜんぶの様子を送るので、1つ落ちても次で追いつく（届く順は保つ）。
        private void SendStateIfNeeded()
        {
            var manager = _registered;
            if (manager == null || !manager.IsServer || manager.ConnectedClientsIds.Count <= 1 || _actor == null || !_actor.SendsState)
            {
                return;
            }

            var now = Time.unscaledTime;
            if (now < _nextSend)
            {
                return;
            }

            _nextSend = now + SendInterval;
            var parts = _actor.Parts;
            var count = Mathf.Min(parts.Count, MaxParts);
            var alive = 0;
            for (var i = 0; i < count; i++)
            {
                if (parts[i] != null && parts[i].Alive)
                {
                    alive |= 1 << i;
                }
            }

            var size = sizeof(float) * 2 + 1 + sizeof(int) + (sizeof(float) + 1) * count + 1 + sizeof(float) * 3 + 1 + 1 + FortressBoss.Gauges.Length;
            using var writer = new FastBufferWriter(size, Allocator.Temp);
            var position = _actor.Position;
            writer.WriteValueSafe(position.x);
            writer.WriteValueSafe(position.y);
            writer.WriteValueSafe((byte)count);
            writer.WriteValueSafe(alive);
            for (var i = 0; i < count; i++)
            {
                var part = parts[i];
                writer.WriteValueSafe(part != null ? part.Health : 0f);
                writer.WriteValueSafe((sbyte)Mathf.Clamp(part != null ? part.BrokenBy : -1, -1, 127));
            }

            var moves = _actor.Moves;
            var flags = (byte)((moves.Guard ? 1 : 0) | (moves.IsFirstTime ? 2 : 0) | (_actor.MouthOpen ? 4 : 0));
            writer.WriteValueSafe((byte)moves.Phase);
            writer.WriteValueSafe(moves.PhaseTime);
            writer.WriteValueSafe(moves.TugGauge);
            writer.WriteValueSafe(flags);
            writer.WriteValueSafe(_actor.OrbitDegrees);
            writer.WriteValueSafe((sbyte)Mathf.Clamp(_actor.TugBest, -1, 3));

            // 「全員で握れ！」の4人のゲージ（Host だけが握りから溜める。2026-12-17: 送っていなかったので、Client ではゲージが動かず合体ビームも出なかった）。
            for (var i = 0; i < FortressBoss.Gauges.Length; i++)
            {
                writer.WriteValueSafe(BossFinaleMath.EncodeGauge(FortressBoss.Gauges[i]));
            }

            manager.CustomMessagingManager.SendNamedMessageToAll(StateMessage, writer, NetworkDelivery.UnreliableSequenced);
        }

        private void OnStateReceived(ulong sender, FastBufferReader reader)
        {
            if (FortressNet.HasSimulationAuthority)
            {
                return;
            }

            reader.ReadValueSafe(out float x);
            reader.ReadValueSafe(out float y);
            reader.ReadValueSafe(out byte count);
            reader.ReadValueSafe(out int alive);
            var n = Mathf.Min(count, MaxParts);
            for (var i = 0; i < count; i++)
            {
                reader.ReadValueSafe(out float health);
                reader.ReadValueSafe(out sbyte breaker);
                if (i < n)
                {
                    _remoteHealth[i] = health;
                    _remoteBreaker[i] = breaker;
                }
            }

            reader.ReadValueSafe(out byte phase);
            reader.ReadValueSafe(out float phaseTime);
            reader.ReadValueSafe(out float tug);
            reader.ReadValueSafe(out byte flags);
            reader.ReadValueSafe(out float orbit);
            reader.ReadValueSafe(out sbyte tugBest);
            for (var i = 0; i < _remoteGauges.Length; i++)
            {
                reader.ReadValueSafe(out _remoteGauges[i]);
            }
            _remotePhase = (BossMovePhase)phase;
            _remotePhaseTime = phaseTime;
            _remoteTug = tug;
            _remoteFlags = flags;
            _remoteOrbit = orbit;
            _remoteTugBest = tugBest;

            _remotePosition = new Vector2(x, y);
            _remoteCount = n;
            _remoteAlive = alive;
            _remoteDirty = true;
        }

        // ボスがまだ作られていない（段階の知らせより先に届いた）ときは、作られるまで取っておく。
        private void ApplyRemoteState()
        {
            if (!_remoteDirty || _actor == null)
            {
                return;
            }

            _remoteDirty = false;
            _actor.ApplyRemotePosition(_remotePosition);
            for (var i = 0; i < _remoteCount; i++)
            {
                _actor.ApplyRemotePart(i, _remoteHealth[i], (_remoteAlive & (1 << i)) != 0, _remoteBreaker[i]);
            }

            _actor.ApplyRemoteMoves(_remotePhase, _remotePhaseTime, _remoteTug, (_remoteFlags & 1) != 0, (_remoteFlags & 2) != 0,
                _remoteOrbit, (_remoteFlags & 4) != 0, _remoteTugBest);

            // 「全員で握れ！」の間だけ、Host のゲージを写す（とどめの係が、そろったら合体ビームを始める）。
            if (FortressBoss.FinaleStage == BossFinaleStage.Gauges)
            {
                for (var i = 0; i < _remoteGauges.Length && i < FortressBoss.Gauges.Length; i++)
                {
                    FortressBoss.Gauges[i] = Mathf.Max(FortressBoss.Gauges[i], BossFinaleMath.DecodeGauge(_remoteGauges[i]));
                }
            }
        }

        // ───────── そのほか ─────────

        private static List<LaserTurret> FindTurrets()
        {
            var result = new List<LaserTurret>();
            foreach (var turret in FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret != null && turret.playerIndex >= 0 && turret.playerIndex < FortressSeats.SeatCount)
                {
                    result.Add(turret);
                }
            }

            result.Sort((a, b) => a.playerIndex.CompareTo(b.playerIndex));
            return result;
        }

        // ボスの当たり判定の層: レーザーが当たる層のうち、障害物と同じ層（無ければ Default）。
        private static int ResolveLayer()
        {
            var beam = FindFirstObjectByType<LaserBeamVisual>();
            var mask = beam != null ? beam.targetLayerMask.value : ~0;
            foreach (var obstacle in NavigationObstacle.FindAll())
            {
                if (obstacle != null && obstacle.mode == NavigationObstacleMode.Block && (mask & (1 << obstacle.gameObject.layer)) != 0)
                {
                    return obstacle.gameObject.layer;
                }
            }

            return (mask & 1) != 0 ? 0 : FirstLayerIn(mask);
        }

        private static int FirstLayerIn(int mask)
        {
            for (var i = 0; i < 32; i++)
            {
                if ((mask & (1 << i)) != 0)
                {
                    return i;
                }
            }

            return 0;
        }

        private static EnemyTypeDefinition ResolveMinionType(BossDefinition def)
        {
            if (def.minionType != null)
            {
                return def.minionType;
            }

            var plan = FortressWaves.Plan;
            if (plan == null)
            {
                return null;
            }

            foreach (var entry in plan.AllEntries())
            {
                if (entry != null && entry.enemyType != null)
                {
                    return entry.enemyType;
                }
            }

            return null;
        }

        private static void Play(FortressEffect effect)
        {
            if (effect == null || effect.IsEmpty)
            {
                return;
            }

            var core = FindFirstObjectByType<CoreCrystalController>();
            FortressEffectPlayer.PlayOnce(effect, core != null ? core.transform.position : Vector3.zero, Quaternion.identity);
        }
    }
}
