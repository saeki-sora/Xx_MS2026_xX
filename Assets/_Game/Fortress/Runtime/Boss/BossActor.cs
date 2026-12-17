using System.Collections.Generic;
using MS2026.Fortress.Cameras;
using DDrive.Foundation.Handle;
using DDrive.Runtime.Audio;
using MS2026.Fortress.Net;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボス本体（<see cref="BossWaveRunner"/> がボスウェーブで作る。2026-11-15）。
    /// 右から入ってきて止まり、少しずつ左（コア）へ近づく。上下にゆれる。部位（<see cref="BossPart"/>）を壊すと少し押し戻される。
    /// 本体は無敵（レーザーは体で止まる）。
    /// 2026-11-26/27 ユーザー決定の大技:
    /// ・絵はデザイナーの素材（<see cref="BossArtSettings"/>・<see cref="BossBodyView"/>）。部位は目玉3つで、顔の前の円をくるくる巡回する
    /// ・休み: 目玉がコアへ弾を撃ち、口が雑魚を吐く（5匹に1匹は色つき菌 = その色の人しか倒せない。<see cref="BossColorGermMarkers"/>）
    /// ・目玉を壊すたびに大技が増える（鏡のすきま <see cref="BossMirror"/> → 舌で綱引き <see cref="BossTongue"/>）。順番は <see cref="BossMoveScheduler"/>
    /// 動き・攻撃・ダメージ・大技の順番を決めるのは Host（オフラインでは自分）。Host は位置・部位・大技の段階を <see cref="BossWaveRunner"/> から配り、
    /// Client はそれを写す（<see cref="ApplyRemotePosition"/>・<see cref="ApplyRemotePart"/>・<see cref="ApplyRemoteMoves"/>）。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossActor : MonoBehaviour
    {
        private enum Mode
        {
            Hidden,
            Entering,
            Ready,
            Fighting,
            Finale,
            Reached,
            Dying,
            Gone
        }

        /// <summary>Client が Host の位置へ寄せる速さ（大きいほどすぐ追いつく）。</summary>
        private const float RemoteFollowRate = 12f;

        private readonly List<BossPart> _parts = new List<BossPart>();

        private BossDefinition _def;
        private BossFormationLayout _layout;
        private Transform _visual;
        private SpriteRenderer _body;
        private BossBodyView _bodyView;
        private BossMirror _mirror;
        private BossTongue _tongue;
        private BossEyeOrbitRing _orbitRing;
        private BossColorGermMarkers _markers;
        private BossMoveScheduler _moves;
        private CoreCrystalController _core;
        private float _coreRadius;
        private float _z;
        private float _bulletZ;
        private int _layer;
        private Mode _mode;
        private float _modeTime;
        private float _x;
        private float _y;
        private float _push;
        private float _bobTime;
        private float _speed;
        private float _scale = 1f;
        private float _deathStart;
        private int _deathChains;
        private float _deathShake;
        private Vector2 _deathJitter;
        private float _alpha = 1f;
        private float _orbitDegrees;
        private float _mouthCooldown;
        private float _mouthOpen;
        private BossMoveWindup _windup;
        private bool _introLock;
        private int _spitCount;
        private int _colorNext;
        private float _stun;
        private int _tugBest = -1;
        private bool _authority;
        private bool _reachDamageDone;
        private float _partGuardUntil;
        private float _nextEyeHitSound;
        private int _enterStepsDone;
        private bool _roared;
        private EnemyTypeDefinition _minionType;
        private bool _hasRemotePosition;
        private Vector2 _remotePosition;
        private bool _hasRemoteOrbit;
        private float _remoteOrbit;

        public float LaserDamageMultiplier => _def != null ? _def.laserDamageMultiplier : 1f;

        public float SkillDamageMultiplier => _def != null ? _def.skillDamageMultiplier : 1f;

        /// <summary>部位の HP のバーを出すか（戦っている間だけ）。</summary>
        public bool ShowsHealthBars => _mode == Mode.Fighting || _mode == Mode.Ready;

        /// <summary>残りの目玉を守っているか（新しい大技が出るまでの白い輪）。</summary>
        public bool PartsGuarded => _mode == Mode.Fighting && _moves != null && _moves.Guard;

        /// <summary>
        /// 目玉をレーザーが通り抜けるか（綱引きの前触れ・最中。どうせ削れない間で、舌の手前を回る目玉が引っぱり返すレーザーをさえぎらないように。
        /// 2026-11-30 Unity で確かめた）。
        /// </summary>
        public bool PartsIntangible => _mode == Mode.Fighting && _moves != null &&
                                       (_moves.Phase == BossMovePhase.TugWarn || _moves.Phase == BossMovePhase.TugShoot || _moves.Phase == BossMovePhase.Tug);

        /// <summary>ボスの絵の透明度（消えていく途中は 1 より小さい）。</summary>
        public float Alpha => _alpha;

        public IReadOnlyList<BossPart> Parts => _parts;

        /// <summary>大技の順番の係（段階・綱引きのゲージ。通信で配る）。</summary>
        public BossMoveScheduler Moves => _moves;

        /// <summary>口を開けた絵を見せているか（Client へ配る）。</summary>
        public bool MouthOpen => _mouthOpen > 0f || (_moves != null && IsTugOpen(_moves.Phase));

        /// <summary>目玉の巡回の角度（度。Client へ配る）。</summary>
        public float OrbitDegrees => _orbitDegrees;

        /// <summary>今の綱引きでいちばん握った人（勝ったときの名前。Client へ配る）。</summary>
        public int TugBest => _tugBest;

        /// <summary>まだ画面の外で待っている（WARNING の間）。</summary>
        public bool IsHidden => _mode == Mode.Hidden;

        /// <summary>戦っている最中（Host が位置を決めている間）。</summary>
        public bool IsFighting => _mode == Mode.Fighting;

        // とどめの間に、ボスが真ん中の高さへ戻る速さ（SmoothDamp の秒数。ゆっくり、目立たないように）。
        private const float CenterSmoothSeconds = 0.6f;
        private float _centerVelocity;

        /// <summary>Host が様子を配る間（画面に出てから、爆発・退場するまで）。</summary>
        public bool SendsState => _mode == Mode.Ready || _mode == Mode.Fighting || _mode == Mode.Finale || _mode == Mode.Reached;

        public Vector2 Position => new Vector2(_x, _y);

        /// <summary>デザイナーの絵の体（無ければ null）。演出の係が体を光らせるのに使う。</summary>
        internal BossBodyView BodyView => _bodyView;

        /// <summary>舌（綱引き。演出の係が、ちぎれた場所を見るのに使う）。</summary>
        internal BossTongue Tongue => _tongue;

        /// <summary>演出の係用: 口を <paramref name="seconds"/> 秒だけ開けておく（見た目だけ。のけぞる・吠える時）。</summary>
        internal void HoldMouthOpen(float seconds)
        {
            _mouthOpen = Mathf.Max(_mouthOpen, seconds);
        }

        public float Radius => _layout.bossRadius;

        public static BossActor Create(BossDefinition def, BossFormationLayout layout, float z, float bulletZ, int layer, EnemyTypeDefinition minionType)
        {
            var go = new GameObject($"[Boss] {def.displayName}") { layer = layer };
            var actor = go.AddComponent<BossActor>();
            actor.Setup(def, layout, z, bulletZ, layer, minionType);
            return actor;
        }

        private void Setup(BossDefinition def, BossFormationLayout layout, float z, float bulletZ, int layer, EnemyTypeDefinition minionType)
        {
            _def = def;
            _layout = layout;
            _z = z;
            _bulletZ = bulletZ;
            _layer = layer;
            _minionType = minionType;
            _x = layout.bossEntry.x;
            _y = layout.bossEntry.y;
            _speed = BossFormationMath.ApproachSpeed(layout, def.approachSeconds);
            _core = FindFirstObjectByType<CoreCrystalController>();
            _coreRadius = EstimateCoreRadius(_core);
            _moves = new BossMoveScheduler(def.moves);
            _mouthCooldown = def.mouth != null ? def.mouth.firstDelaySeconds : 2f;

            var radius = layout.bossRadius;
            var rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var art = def.art;
            if (def.UsesArt)
            {
                // デザイナーの絵: 横長の体（カプセルの当たり判定）＋足＋まわりのエフェクト。
                var capsule = gameObject.AddComponent<CapsuleCollider2D>();
                capsule.direction = CapsuleDirection2D.Horizontal;
                capsule.offset = art.hitCenter * radius;
                capsule.size = art.hitSize * radius;
                _bodyView = BossBodyView.Create(transform, art, radius);
                _visual = _bodyView.transform;
            }
            else
            {
                var circle = gameObject.AddComponent<CircleCollider2D>();
                circle.radius = radius * 0.93f;
                _visual = new GameObject("Body").transform;
                _visual.SetParent(transform, false);
                _visual.localPosition = new Vector3(0f, 0f, 0.02f);
                _body = _visual.gameObject.AddComponent<SpriteRenderer>();
                _body.sprite = def.bodySprite != null ? def.bodySprite : BossArt.Body;
                _body.sortingOrder = 1;
                _visual.localScale = Vector3.one * radius * def.bodySpriteScale;
            }

            var parts = def.parts ?? new List<BossPartDefinition>();
            for (var i = 0; i < parts.Count; i++)
            {
                var partDef = parts[i];
                if (partDef == null)
                {
                    continue;
                }

                var go = new GameObject($"Part{i} {partDef.label}");
                go.transform.SetParent(transform, false);
                var part = go.AddComponent<BossPart>();
                part.Setup(this, _parts.Count, partDef, radius, PartSprite(partDef), layer, art);
                _parts.Add(part);
            }

            PlaceEyes();
            if (def.UsesArt)
            {
                _orbitRing = BossEyeOrbitRing.Create(transform, art, radius);
            }

            _mirror = BossMirror.Create(transform, def, radius, layer, _core);
            _tongue = BossTongue.Create(transform, def, radius, _coreRadius, layer, layout);
            _windup = BossMoveWindup.Create(this, def, radius);
            if (def.mouth != null && def.mouth.colorGermEvery > 0)
            {
                _markers = BossColorGermMarkers.Create(transform, def.mouth, z - 0.1f);
            }

            FortressBoss.PartCount = _parts.Count;
            FortressBoss.PartsLeft = _parts.Count;
            FortressBoss.AliveMask = _parts.Count >= 31 ? ~0 : (1 << _parts.Count) - 1;
            SetMode(Mode.Hidden);
            ApplyTransform();
        }

        private Sprite PartSprite(BossPartDefinition partDef)
        {
            switch (partDef.kind)
            {
                case BossPartKind.Cannon:
                    return _def.cannonSprite != null ? _def.cannonSprite : BossArt.Cannon;
                case BossPartKind.Eye:
                    return _def.art != null && _def.art.eye != null ? _def.art.eye : BossArt.Vent;
                default:
                    return _def.ventSprite != null ? _def.ventSprite : BossArt.Vent;
            }
        }

        private Sprite BrokenSprite(BossPart part)
        {
            if (part.IsEye && _def.art != null && _def.art.eyeClosed != null)
            {
                return _def.art.eyeClosed;
            }

            return _def.brokenPartSprite != null ? _def.brokenPartSprite : BossArt.Broken;
        }

        private static float EstimateCoreRadius(CoreCrystalController core)
        {
            if (core == null)
            {
                return 1.5f;
            }

            var collider = core.GetComponentInChildren<Collider2D>();
            if (collider != null)
            {
                var e = collider.bounds.extents;
                return Mathf.Max(0.6f, Mathf.Min(e.x, e.y));
            }

            return 1.5f;
        }

        private void OnDestroy()
        {
            SetIntroLock(false);
            var swarm = SwarmSystem.Current;
            if (swarm != null && _authority)
            {
                swarm.ClearTypeLanes();
            }
        }

        // ───────── 段階（ボスの係から呼ぶ） ─────────

        public void BeginEnter()
        {
            _enterStepsDone = 0;
            _roared = false;
            SetMode(Mode.Entering);
        }

        public void BeginFight(bool authority)
        {
            _authority = authority;
            if (_mode == Mode.Hidden || _mode == Mode.Entering)
            {
                _x = _layout.bossStop.x;
                _y = _layout.bossStop.y;
            }

            _moves.Begin(_parts.Count, CountBroken());
            _partGuardUntil = 0f;
            SetupColorGermLanes();
            SetMode(Mode.Fighting);
        }

        public void BeginFinale(bool authority)
        {
            _authority = authority;
            _centerVelocity = 0f;
            BossBullet.PopAll();
            EndMoves();
            SetMode(Mode.Finale);
        }

        public void BeginReached(bool authority)
        {
            _authority = authority;
            _reachDamageDone = false;
            BossBullet.PopAll();
            EndMoves();
            SetMode(Mode.Reached);
        }

        private void SetMode(Mode mode)
        {
            _mode = mode;
            _modeTime = 0f;
            FortressBoss.IsVisible = mode != Mode.Hidden && mode != Mode.Gone;
        }

        // 大技を片付ける（とどめ・コアに届いた）。鏡・舌を隠し、砲台を扇の往復に戻す。
        private void EndMoves()
        {
            _mirror?.Hide();
            _tongue?.Hide();
            _mouthOpen = 0f;
            FortressBoss.MovePhase = BossMovePhase.Rest;
            FortressBoss.TugGauge = 0f;
        }

        // 色つき菌は持ち主の砲台の高さを通ってからコアへ（動かすのは Host・オフラインの群衆の計算）。
        private void SetupColorGermLanes()
        {
            var swarm = SwarmSystem.Current;
            var mouth = _def.mouth;
            if (!_authority || swarm == null || mouth == null || mouth.laneUntil01 <= 0f || _layout.turrets == null)
            {
                return;
            }

            var turretX = _layout.turrets[0].x;
            var untilX = Mathf.Lerp(turretX, _layout.bossStop.x, mouth.laneUntil01);
            for (var p = 0; p < 4 && p < _layout.turrets.Length; p++)
            {
                swarm.SetTypeLane(mouth.ColorGermType(p), _layout.turrets[p].y, untilX);
            }
        }

        // ───────── 毎フレーム ─────────

        private void Update()
        {
            var dt = Time.deltaTime;
            _modeTime += dt;
            _stun = Mathf.Max(0f, _stun - dt);
            _mouthOpen = Mathf.Max(0f, _mouthOpen - dt);
            if (_mode != Mode.Hidden && _mode != Mode.Gone)
            {
                TickOrbit(dt);
            }

            switch (_mode)
            {
                case Mode.Entering:
                    TickEnter();
                    break;
                case Mode.Ready:
                    TickReady();
                    break;
                case Mode.Fighting:
                    TickFight(dt);
                    break;
                case Mode.Finale:
                    TickFinale();
                    break;
                case Mode.Reached:
                    TickReached(dt);
                    break;
                case Mode.Dying:
                    TickDying();
                    break;
            }

            FortressBoss.Approach01 = BossFormationMath.Approach01(_layout, _x);
            ApplyTransform();
            if (_mode == Mode.Fighting)
            {
                TickMoveVisuals();
            }
            else
            {
                _windup?.Idle();
                FortressBoss.CoreYank = 0f;
                SetIntroLock(false);
            }
        }

        // 目玉を顔の前の円の上で巡回させる（全員のPC。Client は Host の角度へなめらかに寄せる）。
        private void TickOrbit(float dt)
        {
            var art = _def.art;
            if (art == null)
            {
                return;
            }

            var speed = _mode == Mode.Finale || _mode == Mode.Dying ? art.eyeOrbitDegreesPerSecond * 3f : art.eyeOrbitDegreesPerSecond;
            _orbitDegrees += speed * dt;
            if (!_authority && _hasRemoteOrbit)
            {
                var gap = Mathf.DeltaAngle(_orbitDegrees, _remoteOrbit);
                _orbitDegrees += gap * (1f - Mathf.Exp(-RemoteFollowRate * dt));
                _remoteOrbit += speed * dt;
            }

            _orbitDegrees = Mathf.Repeat(_orbitDegrees, 360f);
            PlaceEyes();
        }

        private void PlaceEyes()
        {
            var art = _def.art;
            if (art == null)
            {
                return;
            }

            foreach (var part in _parts)
            {
                if (part != null && part.IsEye)
                {
                    part.SetLocalOffset(art.EyeOffset(part.Definition.orbitStartDegrees, _orbitDegrees));
                }
            }
        }

        private void TickEnter()
        {
            var seconds = Mathf.Max(0.2f, _def.enterSeconds);
            var p = Mathf.Clamp01(_modeTime / seconds);
            var steps = Mathf.Max(0, _def.enterSteps);
            _x = Mathf.Lerp(_layout.bossEntry.x, _layout.bossStop.x, steps > 0 ? StepEase(p, steps) : BossFormationMath.EaseOut(p));
            _y = _layout.bossStop.y;

            // ズシン（最後の1歩は着地のドンなので数えない。2026-12-09 見本ページの D）。
            while (_enterStepsDone < steps - 1 && p >= (_enterStepsDone + StepMoveShare) / steps)
            {
                FortressBoss.RaiseEnterStepped(_enterStepsDone);
                _enterStepsDone++;
            }

            if (p >= 1f)
            {
                Shake(_def.enterShake, 1f);
                Play(_def.onEnter, transform.position);
                BossPuff.Spawn(new Vector3(_x - Radius * 0.6f, _y, _z), Radius * 0.5f, Radius * 2.2f, 0.5f, new Color(0.85f, 0.6f, 1f, 0.6f));
                SetMode(Mode.Ready);
                FortressBoss.RaiseLanded();
            }
        }

        // 1歩の間のうち、動いている割合（残りは止まって踏みしめる）。最後の1歩は止まらずに着地まで動く。
        private const float StepMoveShare = 0.8f;

        // 歩いて入ってくる動き（p: 0〜1 → 位置 0〜1）。1歩ごとに速く出て、ゆっくり止まる。
        private static float StepEase(float p, int steps)
        {
            var scaled = Mathf.Clamp01(p) * steps;
            var index = Mathf.Min(steps - 1, Mathf.FloorToInt(scaled));
            var within = scaled - index;
            var share = index == steps - 1 ? 1f : StepMoveShare;
            return (index + BossFormationMath.EaseOut(Mathf.Clamp01(within / share))) / steps;
        }

        // 着地の後、戦いが始まるまで（咆哮。口を開けて震える）。
        private void TickReady()
        {
            if (_def.roarSeconds <= 0f)
            {
                return;
            }

            if (!_roared && _modeTime >= _def.roarDelaySeconds)
            {
                _roared = true;
                FortressBoss.RaiseRoared();
            }

            if (IsRoaring)
            {
                _mouthOpen = Mathf.Max(_mouthOpen, 0.05f);
            }
        }

        private bool IsRoaring => _mode == Mode.Ready && _def.roarSeconds > 0f && _modeTime >= _def.roarDelaySeconds &&
                                  _modeTime < _def.roarDelaySeconds + _def.roarSeconds;

        private void TickFight(float dt)
        {
            if (!_authority)
            {
                // Client: 動きは Host が配る位置へなめらかに寄せる（1秒10回届く）。まだ届いていなければ、ゆれだけ見せる。
                _moves.AdvanceLocal(dt);
                if (_hasRemotePosition)
                {
                    var k = 1f - Mathf.Exp(-RemoteFollowRate * dt);
                    _x = Mathf.Lerp(_x, _remotePosition.x, k);
                    _y = Mathf.Lerp(_y, _remotePosition.y, k);
                    return;
                }

                _bobTime += dt;
                _y = _layout.bossStop.y + Mathf.Sin(_bobTime * Mathf.PI * 2f / Mathf.Max(1f, _def.bobPeriodSeconds)) * _layout.bobAmplitude;
                return;
            }

            var before = _moves.Phase;
            if (_moves.Tick(dt))
            {
                OnMovePhaseChanged(before, _moves.Phase);
            }

            if (_moves.Phase == BossMovePhase.Tug && _tongue != null)
            {
                _moves.AddTug(_tongue.ConsumeGripSeconds(), dt);
            }
            else
            {
                _tongue?.ConsumeGripSeconds();
            }

            if (!_def.approachCore)
            {
                // 近づかない（2026-12-11 ユーザー決定）: 登場して止まった場所から横には動かない。押し戻しも捨てる。
                _push = 0f;
                _x = _layout.bossStop.x;
            }
            else if (_moves.Approaches && _stun <= 0f)
            {
                _x -= _speed * dt;
            }

            if (_push > 0f)
            {
                var step = Mathf.Min(_push, Radius * 3f * dt);
                _x += step;
                _push -= step;
            }

            _x = Mathf.Min(_x, _layout.bossStop.x + Radius * 0.5f);
            if (_moves.CurrentMove != BossMove.Tug)
            {
                var bob = _moves.CurrentMove == BossMove.Mirror && _def.moves != null ? _def.moves.mirror.bossBobScale : 1f;
                _bobTime += dt * Mathf.Lerp(1f, bob, 0.5f);
                var target = _layout.bossStop.y + Mathf.Sin(_bobTime * Mathf.PI * 2f / Mathf.Max(1f, _def.bobPeriodSeconds)) * _layout.bobAmplitude * bob;
                _y = Mathf.Lerp(_y, target, 1f - Mathf.Exp(-4f * dt));
            }
            else
            {
                // 綱引きの間は、まっすぐの高さに落ち着いて動かない。
                _y = Mathf.Lerp(_y, _layout.bossStop.y, 1f - Mathf.Exp(-4f * dt));
            }

            ApplyTransform();
            if (_moves.IsResting)
            {
                TickParts(dt);
                TickMouth(dt);
            }
            else if (_moves.Phase == BossMovePhase.Mirror && _def.mouth != null && _def.mouth.spitDuringMirror)
            {
                // 鏡が働いている間も、口は雑魚と色つき菌を吐く（目玉は弾を撃たない）。
                TickMouth(dt);
            }

            if (_x <= _layout.reachCenterX && !FortressBoss.ReachedCore)
            {
                FortressBoss.ReachedCore = true;
            }
        }

        // 鏡・舌・口の見た目と HUD の値（全員のPC）。
        private void TickMoveVisuals()
        {
            var phase = _moves.Phase;
            var time = _moves.PhaseTime;
            FortressBoss.MoveFirstTime = _moves.IsFirstTime;
            FortressBoss.MoveIntroHold = _moves.IntroHold;
            SetIntroLock(_moves.IntroLocked);
            _mirror?.Tick(phase, time, Position, _z - 0.05f);
            var mouth = MouthWorld();
            _windup?.Tick(phase, time, mouth, _z - 0.05f);
            var core = _core != null ? (Vector2)_core.transform.position : _layout.core;
            _tongue?.Tick(phase, time, mouth, core, _moves.TugGauge, _z - 0.04f, _alpha);
            FortressBoss.MovePhase = phase;
            FortressBoss.MovePhaseTime = time;
            FortressBoss.TugGauge = _moves.TugGauge;
            FortressBoss.TugSecondsLeft = _moves.TugSecondsLeft;
            FortressBoss.PartsGuarded = PartsGuarded;
        }

        // 初めての大技の見せ方の間（ためから帯が消えるまで）は、全員の砲台を止める（全員のPCで同じ計算。2026-12-16）。
        private void SetIntroLock(bool on)
        {
            if (on == _introLock)
            {
                return;
            }

            _introLock = on;
            if (on)
            {
                LaserTurret.InputLocked = true;
            }
            else if (FortressBoss.FinaleStage == BossFinaleStage.None && FortressWaves.Phase == WavePhase.BossCombat)
            {
                LaserTurret.InputLocked = false;
            }
        }

        private Vector2 MouthWorld()
        {
            var mouth = _def.art != null ? _def.art.mouth : new Vector2(-0.9f, -0.3f);
            return new Vector2(_x + mouth.x * Radius * _scale, _y + mouth.y * Radius * _scale);
        }

        private static bool IsTugOpen(BossMovePhase phase) =>
            phase == BossMovePhase.TugWarn || phase == BossMovePhase.TugShoot || phase == BossMovePhase.Tug;

        // 大技の段階が変わった（Host は自分で、Client は届いた段階で呼ぶ）。見た目は全員、結果（ダメージ・押し戻し）は Host だけ。
        private void OnMovePhaseChanged(BossMovePhase previous, BossMovePhase next)
        {
            var move = BossMoveScheduler.MoveOf(next);
            switch (next)
            {
                case BossMovePhase.MirrorWarn:
                    BossBullet.PopAll();
                    // 「鏡が飛び出したとき」の音は、ためのあとのドンで鳴らす（BossMoveWindup）。
                    // 鏡は口から飛び出す（2026-12-11 見本ページの B）。2026-12-14 からは「ため」のあと、ドンの瞬間に口を開ける（BossMoveWindup）。
                    FortressBoss.RaiseMoveStarted(BossMove.Mirror, _moves.IsFirstTime);
                    // 鏡の間も吐くとき: 鏡が働き出してから少し待ってから吐く（大技の帯と色つき菌の表示が重ならないように）。
                    if (_def.mouth != null && _def.mouth.spitDuringMirror)
                    {
                        _mouthCooldown = Mathf.Max(_mouthCooldown, _def.mouth.mirrorFirstDelaySeconds + _moves.IntroHold);
                    }

                    break;
                case BossMovePhase.MirrorEnd:
                    // 鏡は口に吸い込まれて戻る。
                    _mouthOpen = Mathf.Max(_mouthOpen, (_def.moves?.mirror?.endSeconds ?? 0.8f) + 0.1f);
                    break;
                case BossMovePhase.TugWarn:
                    BossBullet.PopAll();
                    _tugBest = -1;
                    _tongue?.ResetContribution();
                    if (_authority && _def.moves != null && _def.moves.tug.heatAtStart01 < 1f)
                    {
                        _tongue?.CoolTurrets(_def.moves.tug.heatAtStart01);
                    }

                    FortressBoss.RaiseMoveStarted(BossMove.Tug, _moves.IsFirstTime);
                    break;
                case BossMovePhase.Tug:
                    Shake(_def.partBreakShake, 0.8f);
                    Play(_def.onTongueGrab, _core != null ? _core.transform.position : transform.position);
                    break;
                case BossMovePhase.TugWin:
                    if (_authority && _tongue != null)
                    {
                        _tugBest = _tongue.BestPlayer;
                    }

                    var color = _tugBest >= 0 ? FortressColors.PlayerColor(_tugBest) : Color.white;
                    _tongue?.Snap(color);
                    Shake(_def.partBreakShake, 1.3f);
                    if (_def.onTugWin != null && !_def.onTugWin.IsEmpty)
                    {
                        FortressEffectPlayer.PlayOnce(_def.onTugWin, MouthWorld(), Quaternion.identity, Mathf.Max(0, _tugBest));
                    }

                    var tug = _def.moves.tug;
                    _stun = tug.winStunSeconds;
                    if (_authority)
                    {
                        _push += _speed * tug.winPushBackSeconds;
                        RewardParts(tug.winPartDamage01);
                    }

                    FortressBoss.RaiseTugEnded(BossTugResult.Win, _tugBest);
                    break;
                case BossMovePhase.TugLose:
                    Shake(_def.reachShake, 0.6f);
                    _windup?.Chomp(); // ガブッ（体が縮んで、少し後ろへ引く）
                    Play(_def.onTugLose, _core != null ? _core.transform.position : transform.position);
                    if (_authority && _core != null)
                    {
                        _core.TakeDamage(_core.maxHealth * _def.moves.tug.loseCoreDamage01 / Mathf.Max(0.01f, _core.damageMultiplier));
                    }

                    FortressBoss.RaiseTugEnded(BossTugResult.Lose, -1);
                    break;
                case BossMovePhase.TugTimeout:
                    FortressBoss.RaiseTugEnded(BossTugResult.Timeout, -1);
                    break;
            }

            if (move == BossMove.None && previous != BossMovePhase.Rest)
            {
                _tongue?.Hide();
            }
        }

        // 大技のごほうび: 残っている目玉を削る（とどめは刺さない。Host だけ。Client へは HP として届く）。
        private void RewardParts(float damage01)
        {
            var floor = _def.moves != null ? _def.moves.rewardFloor01 : 0.2f;
            foreach (var part in _parts)
            {
                if (part == null || !part.Alive || part.Definition == null)
                {
                    continue;
                }

                var max = part.Definition.maxHealth;
                part.Health = Mathf.Max(max * floor, part.Health - max * damage01);
                part.FlashHit();
            }
        }

        private void TickParts(float dt)
        {
            var target = _core != null ? (Vector2)_core.transform.position : _layout.core;
            foreach (var part in _parts)
            {
                if (part == null || !part.Alive)
                {
                    continue;
                }

                part.Aim(target);
                part.Cooldown -= dt;
                if (part.Cooldown > 0f)
                {
                    continue;
                }

                part.Cooldown = part.Definition.RandomInterval();
                if (part.Definition.kind == BossPartKind.Vent)
                {
                    SpawnMinions(part);
                }
                else
                {
                    FireBullet(part, target);
                }
            }
        }

        // 口から雑魚を吐く。何匹かに1匹は色つき菌（P1→P2→P3→P4 の順）。
        private void TickMouth(float dt)
        {
            var mouth = _def.mouth;
            if (mouth == null || !mouth.enabled)
            {
                return;
            }

            _mouthCooldown -= dt;
            if (_mouthCooldown > 0f)
            {
                return;
            }

            _mouthCooldown = mouth.RandomInterval();
            _mouthOpen = mouth.openSeconds;
            var swarm = SwarmSystem.Current;
            if (swarm == null)
            {
                return;
            }

            var origin = MouthWorld() + Vector2.left * Radius * 0.25f;
            for (var i = 0; i < mouth.spawnCount; i++)
            {
                _spitCount++;
                var type = _minionType;
                if (mouth.colorGermEvery > 0 && _spitCount % mouth.colorGermEvery == 0)
                {
                    var color = mouth.ColorGermType(_colorNext);
                    _colorNext = (_colorNext + 1) % 4;
                    if (color != null)
                    {
                        type = color;
                    }
                }

                if (type != null)
                {
                    swarm.Spawn(type, origin + Random.insideUnitCircle * mouth.spawnSpread);
                }
            }

            var at = new Vector3(origin.x, origin.y, _z);
            Play(_def.onMouthSpit, at);
            BossPuff.Spawn(at, Radius * 0.12f, Radius * 0.45f, 0.3f, new Color(0.92f, 0.45f, 0.7f, 0.7f));
        }

        private void FireBullet(BossPart part, Vector2 target)
        {
            var muzzle = part.Muzzle(target);
            var toCore = target - muzzle;
            var distance = toCore.magnitude;
            if (distance < 1e-3f)
            {
                return;
            }

            var velocity = toCore / distance * (distance / Mathf.Max(0.5f, part.Definition.bulletTravelSeconds));
            BossBullet.Spawn(_def, part.Definition, muzzle, velocity, _bulletZ, _layer, _core, _coreRadius);
            Play(_def.onCannonFire, new Vector3(muzzle.x, muzzle.y, _bulletZ));
            BossPuff.Spawn(new Vector3(muzzle.x, muzzle.y, _bulletZ), part.WorldRadius * 0.3f, part.WorldRadius * 1.1f, 0.2f, new Color(1f, 0.55f, 0.75f, 0.8f));
        }

        private void SpawnMinions(BossPart part)
        {
            var swarm = SwarmSystem.Current;
            if (swarm == null || _minionType == null)
            {
                return;
            }

            var origin = (Vector2)part.transform.position + Vector2.left * part.WorldRadius;
            for (var i = 0; i < part.Definition.spawnCount; i++)
            {
                swarm.Spawn(_minionType, origin + Random.insideUnitCircle * part.Definition.spawnSpread);
            }

            Play(_def.onVentSpawn, part.transform.position);
            BossPuff.Spawn(part.transform.position, part.WorldRadius * 0.6f, part.WorldRadius * 1.8f, 0.3f, new Color(0.92f, 0.45f, 0.7f, 0.7f));
        }

        // 「全員で握れ！」の間: 目を回して、ふるえて待つ（爆発はとどめの係が呼ぶ）。
        // 2026-12-13 ユーザー決定: 上下のゆれで真ん中からずれていたら、ゆっくり真ん中（ゆれの中心）の高さへ戻る（しれっと。全員のPCで同じ計算）。
        private void TickFinale()
        {
            _y = Mathf.SmoothDamp(_y, _layout.bossStop.y, ref _centerVelocity, CenterSmoothSeconds, Mathf.Infinity, Time.deltaTime);

            if (_bodyView == null)
            {
                _visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_modeTime * 40f) * 3f * Mathf.Clamp01(_modeTime / 0.4f));
            }
        }

        /// <summary>
        /// 合体ビームが当たった瞬間から、ボスが消えるまで（とどめの係が全員のPCで呼ぶ。2026-12-13 見本ページの ③ A「連鎖爆発 → 光る泡になって消える」）。
        /// 止め: 体が真っ白に光って止まる → スロー: 体のあちこちで小さな爆発が続き、震えながらふくらむ → 最後に一気にふくらんで真っ白 →
        /// 大爆発: 閃光・衝撃の輪・4人の色まじりの光る泡（<see cref="BossFoamBurst"/>）になって消える（桜井さんの原則: 爆発は段階を踏む）。
        /// 時間は実時間で数える（止めの間はゲームの時間が止まるので）。いつ何が起きるかは <see cref="BossFinaleMath"/> と同じ。
        /// </summary>
        public void Explode(float shakeStrength)
        {
            if (_mode == Mode.Dying || _mode == Mode.Gone)
            {
                return;
            }

            _deathStart = Time.unscaledTime;
            _deathChains = 0;
            _deathShake = shakeStrength;
            if (shakeStrength > 0f)
            {
                Shake(_def.defeatShake, 0.5f * shakeStrength);
            }

            BossHurtView.For(this)?.Hold(Color.white, 0.85f);
            SetMode(Mode.Dying);
        }

        private void TickDying()
        {
            var u = Time.unscaledTime - _deathStart;
            var stop = Mathf.Max(0f, _def.finaleHitStopSeconds);
            var burst = BossFinaleMath.BurstAfterHit(_def);
            var r = Radius;
            var hurt = BossHurtView.For(this);

            // 小さな爆発（体のあちこちで、順番に）
            while (_deathChains < _def.finaleChainCount && u >= BossFinaleMath.ChainAfterHit(_def, _deathChains) && BossFinaleMath.ChainAfterHit(_def, _deathChains) < burst - 0.05f)
            {
                var spot = Random.insideUnitCircle * r * 0.75f;
                var at = new Vector3(_x + spot.x, _y + spot.y, _z - 0.05f);
                BossPuff.Spawn(at, r * 0.08f, r * 0.55f, 0.35f, new Color(1f, 1f, 1f, 0.95f));
                for (var i = 0; i < 4; i++)
                {
                    var o = Random.insideUnitCircle * r * 0.18f;
                    var color = i % 2 == 0 ? new Color(1f, 0.85f, 0.45f, 0.95f) : FortressColors.PlayerColor((_deathChains + i) % 4);
                    BossPuff.Spawn(at + (Vector3)o, r * 0.06f, r * Random.Range(0.25f, 0.45f), Random.Range(0.25f, 0.45f), color, o * 3f);
                }

                Play(_def.onFinaleChain, at);
                Shake(_def.partBreakShake, 0.45f);
                hurt?.Blink(Color.white, 1f, 0.06f);
                _deathChains++;
            }

            // 体: 止めの間は真っ白、スローの間は震えながら少しずつふくらみ、最後の 0.18 秒で一気にふくらんで真っ白
            var swell = Mathf.Clamp01((u - (burst - 0.18f)) / 0.18f);
            var shakeK = Mathf.Clamp01((u - stop) / Mathf.Max(0.1f, burst - stop));
            _scale = 1f + 0.55f * _def.finaleInflate * shakeK + 0.45f * _def.finaleInflate * swell;
            var jitter = r * (0.015f + 0.035f * shakeK + 0.04f * swell);
            _deathJitter = new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * jitter;
            hurt?.Hold(Color.white, u < stop ? 0.85f : Mathf.Max(0.15f * shakeK, swell));

            if (u < burst)
            {
                return;
            }

            // 大爆発 → 光る泡
            var center = new Vector3(_x, _y, _z);
            if (_deathShake > 0f)
            {
                Shake(_def.defeatShake, _deathShake);
            }

            // 音は Handle を取っておき、カメラが4人へ戻り始める所で消す（BossFinaleController。2026-12-16 ユーザー決定）。
            FortressEffectPlayer.SpawnVfx(_def.onDefeat, center, Quaternion.identity);
            DefeatSound = FortressEffectPlayer.PlaySound(_def.onDefeat, center);
            for (var i = 0; i < 12; i++)
            {
                var offset = Random.insideUnitCircle * r * 0.8f;
                var color = i % 3 == 0 ? new Color(1f, 0.9f, 0.6f, 0.9f) : FortressColors.PlayerColor(i % 4);
                BossPuff.Spawn(new Vector3(_x + offset.x, _y + offset.y, _z), r * 0.2f, r * Random.Range(0.6f, 1.2f), Random.Range(0.3f, 0.55f), color, offset * 2f);
            }

            // 煙は少なく、うすい紫（泡が主役）
            for (var i = 0; i < 8; i++)
            {
                var offset = Random.insideUnitCircle * r * 0.7f;
                var drift = offset.normalized * r * 0.3f + Vector2.up * r * 0.15f;
                BossPuff.Smoke(new Vector3(_x + offset.x, _y + offset.y, _z), r * 0.25f, r * Random.Range(0.5f, 0.8f), Random.Range(1f, 1.5f), new Color(0.55f, 0.48f, 0.7f, 0.4f), drift, 0.1f);
            }

            BossFoamBurst.Spawn(center, r, 48);
            hurt?.Hold(Color.white, 0f);
            _deathJitter = Vector2.zero;
            _scale = 1f;
            // クリアの始まりのカメラが、最後に倒した雑魚ではなくボスのいた所へ寄るように。
            FortressMatch.RecordDefeatedPosition(center);
            FortressBoss.RaiseDefeated();
            SetMode(Mode.Gone);
            gameObject.SetActive(false);
        }

        private void TickReached(float dt)
        {
            if (!_reachDamageDone)
            {
                _reachDamageDone = true;
                if (_authority && _core != null)
                {
                    _core.TakeDamage(_core.maxHealth * _def.reachCoreDamage01 / Mathf.Max(0.01f, _core.damageMultiplier));
                }

                Shake(_def.reachShake, 1f);
                Play(_def.onReachCore, _core != null ? _core.transform.position : transform.position);
                if (_core != null)
                {
                    BossPuff.Spawn(_core.transform.position, _coreRadius, _coreRadius * 4f, 0.6f, new Color(1f, 0.25f, 0.2f, 0.9f));
                }

                FortressBoss.RaiseReached();
            }

            // かみつく（前へ突き出して戻る）→ 少し待って右へ去る。
            var bite = Mathf.Clamp01(_modeTime / 0.45f);
            var lunge = Mathf.Sin(bite * Mathf.PI) * Radius * 0.35f;
            var leave = Mathf.Clamp01((_modeTime - 1.1f) / 1.4f);
            _x = _layout.reachCenterX - lunge + leave * leave * (_layout.bossEntry.x - _layout.reachCenterX);
            _alpha = 1f - leave;
            if (leave >= 1f)
            {
                SetMode(Mode.Gone);
                gameObject.SetActive(false);
            }
        }

        // ───────── 部位 ─────────

        internal void DamagePart(BossPart part, float amount, int player)
        {
            if (!FortressNet.HasSimulationAuthority || part == null || !part.Alive || _mode != Mode.Fighting || amount <= 0f || !_moves.PartsDamageable)
            {
                return;
            }

            // 目玉が1つ壊れた直後は、残りの目玉はしばらくダメージを受けない（Host だけで判定。Client へは HP として届く）。
            if (Time.time < _partGuardUntil)
            {
                return;
            }

            part.Health -= amount;
            part.FlashHit();
            PlayEyeHit(part, player);
            if (part.Health <= 0f)
            {
                BreakPart(part, player);
            }
        }

        // レーザーが目玉に当たった音（各PCで。Host はダメージを入れたとき、Client は HP が減ったのを見て）。
        private void PlayEyeHit(BossPart part, int player)
        {
            if (_def == null || part == null || !part.IsEye || _def.onEyeHit == null || _def.onEyeHit.IsEmpty || Time.time < _nextEyeHitSound)
            {
                return;
            }

            _nextEyeHitSound = Time.time + _def.eyeHitInterval;
            FortressEffectPlayer.PlayOnce(_def.onEyeHit, part.transform.position, Quaternion.identity, player);
        }

        private int CountBroken()
        {
            var broken = 0;
            foreach (var part in _parts)
            {
                if (part != null && !part.Alive)
                {
                    broken++;
                }
            }

            return broken;
        }

        // ───────── Client: Host が配った様子を写す ─────────

        /// <summary>Host の位置（戦っている間だけ使う）。最初の1回はその場へ置く。</summary>
        internal void ApplyRemotePosition(Vector2 position)
        {
            if (FortressNet.HasSimulationAuthority)
            {
                return;
            }

            if (!_hasRemotePosition && _mode == Mode.Fighting)
            {
                _x = position.x;
                _y = position.y;
            }

            _remotePosition = position;
            _hasRemotePosition = true;
        }

        /// <summary>Host の部位の HP・壊れたか。Host で壊れていれば、こちらでも同じ演出で壊す（壊した人の色で）。</summary>
        internal void ApplyRemotePart(int index, float health, bool alive, int breaker)
        {
            if (FortressNet.HasSimulationAuthority || index < 0 || index >= _parts.Count || _mode == Mode.Dying || _mode == Mode.Gone)
            {
                return;
            }

            var part = _parts[index];
            if (part == null || !part.Alive)
            {
                return;
            }

            if (!alive)
            {
                BreakPart(part, breaker);
                return;
            }

            if (health < part.Health - 0.001f)
            {
                part.FlashHit();
                PlayEyeHit(part, -1);
            }

            part.Health = health;
        }

        /// <summary>Host の大技の段階・秒数・綱引きのゲージ・目玉の角度・口・いちばん握った人。段階が変わればこちらでも同じ演出を出す。</summary>
        internal void ApplyRemoteMoves(BossMovePhase phase, float phaseTime, float tugGauge, bool guard, bool firstTime, float orbitDegrees, bool mouthOpen, int tugBest)
        {
            if (FortressNet.HasSimulationAuthority || _mode != Mode.Fighting)
            {
                return;
            }

            _tugBest = tugBest;
            var before = _moves.Phase;
            if (_moves.ApplyRemote(phase, phaseTime, tugGauge, guard, firstTime))
            {
                OnMovePhaseChanged(before, phase);
            }

            if (mouthOpen && _mouthOpen <= 0f)
            {
                _mouthOpen = 0.15f;
            }

            _remoteOrbit = orbitDegrees;
            if (!_hasRemoteOrbit)
            {
                _orbitDegrees = orbitDegrees;
            }

            _hasRemoteOrbit = true;
        }

        private void BreakPart(BossPart part, int player)
        {
            part.BrokenBy = player;
            part.Break(BrokenSprite(part));
            _partGuardUntil = Time.time + Mathf.Max(0f, _def.partBreakGuardSeconds);
            FortressBoss.AliveMask &= ~(1 << part.Index);
            FortressBoss.PartsLeft = Mathf.Max(0, FortressBoss.PartsLeft - 1);
            _push += _speed * _def.pushBackSeconds;
            if (_authority || FortressNet.HasSimulationAuthority)
            {
                _moves.NotifyPartBroken(CountBroken());
            }

            if (_def.clearEnemiesOnPartBreak && FortressBoss.PartsLeft > 0)
            {
                ClearField();
            }

            Shake(_def.partBreakShake, 1f);
            if (_def.onPartBreak != null && !_def.onPartBreak.IsEmpty)
            {
                FortressEffectPlayer.PlayOnce(_def.onPartBreak, part.transform.position, Quaternion.identity, player);
            }
            var color = player >= 0 ? FortressColors.PlayerColor(player) : new Color(1f, 0.85f, 0.5f, 1f);
            for (var i = 0; i < 5; i++)
            {
                var offset = Random.insideUnitCircle * part.WorldRadius;
                BossPuff.Spawn(part.transform.position + (Vector3)offset, part.WorldRadius * 0.3f, part.WorldRadius * Random.Range(1.4f, 2.6f), Random.Range(0.35f, 0.6f), i % 2 == 0 ? color : new Color(1f, 0.85f, 0.5f, 0.9f), offset * 2f);
            }

            FortressBoss.RaisePartBroken(part.Index, player);
        }

        // 目玉が壊れた瞬間に場を片付ける（次の大技の帯と、色つき菌を撃った時の表示が重ならないように）。
        // 弾は全員のPCではじけて消える。敵は Host が消し（撃破数には入らない）、Client へは群衆の写真で届く。
        private void ClearField()
        {
            BossBullet.PopAll();
            if (!FortressNet.HasSimulationAuthority)
            {
                return;
            }

            SwarmSystem.Current?.ClearAll();
            for (var i = EnemyController.Active.Count - 1; i >= 0; i--)
            {
                var enemy = EnemyController.Active[i];
                if (enemy != null && !enemy.IsReplica)
                {
                    Destroy(enemy.gameObject);
                }
            }

            // 次の大技が始まるまで、口は雑魚と色つき菌を吐かない。
            var delay = _def.moves != null ? _def.moves.newMoveDelaySeconds : 2.4f;
            _mouthCooldown = Mathf.Max(_mouthCooldown, delay + 0.5f);
        }

        // ───────── そのほか ─────────

        private void ApplyTransform()
        {
            transform.position = new Vector3(_x + _deathJitter.x, _y + _deathJitter.y, _z);
            transform.localScale = Vector3.one * Mathf.Max(0.001f, _scale);
            if (_bodyView != null)
            {
                var wobble = 0f;
                if (_stun > 0f)
                {
                    wobble = Mathf.Sin(Time.time * 9f * Mathf.PI * 2f / 6f) * 2f;
                }
                else if (_mode == Mode.Finale)
                {
                    wobble = Mathf.Sin(_modeTime * 40f) * 2f * Mathf.Clamp01(_modeTime / 0.4f);
                }
                else if (_mode == Mode.Dying)
                {
                    wobble = Mathf.Sin(Time.unscaledTime * 70f) * 3f;
                }
                else if (IsRoaring)
                {
                    wobble = Mathf.Sin(_modeTime * 55f) * 2.5f;
                }

                _bodyView.Tick(MouthOpen, _alpha, wobble);
                _orbitRing?.Tick(_orbitDegrees, _alpha, _mode != Mode.Hidden && _mode != Mode.Gone);
                return;
            }

            if (_body != null)
            {
                // ぷるぷる（ゆっくり息をするように少しふくらむ）。
                var breathe = 1f + 0.025f * Mathf.Sin(Time.time * 2.4f);
                _visual.localScale = new Vector3(breathe, 2f - breathe, 1f) * (_layout.bossRadius * _def.bodySpriteScale);
                _body.color = new Color(1f, 1f, 1f, _alpha);
            }
        }

        private static void Shake(SimpleShakeSettings settings, float strength)
        {
            var rig = FortressCameraRig.Active;
            if (settings != null && rig != null)
            {
                rig.AddModifier(new SimpleShakeModifier(settings, strength));
            }
        }

        /// <summary>大爆発の音（とどめの側が、カメラが戻り始める所で消す）。鳴らしていなければ Invalid。</summary>
        internal Handle<SeMarker> DefeatSound { get; private set; } = Handle<SeMarker>.Invalid;

        private static void Play(FortressEffect effect, Vector3 position)
        {
            if (effect != null && !effect.IsEmpty)
            {
                FortressEffectPlayer.PlayOnce(effect, position, Quaternion.identity);
            }
        }
    }
}
