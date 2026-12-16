using System.Collections.Generic;
using MS2026.Fortress;
using MS2026.Fortress.Billboards;
using MS2026.Fortress.Feedback;
using MS2026.CharacterSelect;
using MS2026.Fortress.Net;
using MS2026.Skills;
using UnityEngine;

namespace MS2026.HowToPlay
{
    /// <summary>
    /// 練習のシーン（PracticeTutorial.unity）の係（2026-11-13）。キャラ選択の上に重ねて読み込まれる。
    /// 中身は本物: 砲台（LaserTurret＋キャラのポッド）・レーザー・敵・スマッシュボール・スキル。背景や置物はステージと同じでなくてよい。
    /// ・1人ずつ別に練習する（2026-12-03、ユーザー依頼「各プレイヤーがそれぞれ一人でチュートリアル」）: 各PCがこのシーンを自分で読み込み、
    ///   通信中でも、この中の物は同期しない（同期の部品 [Fortress] NetSync は通信で出していないので動かない）。
    ///   自分の砲台・泡・敵・スキルはこのPCだけで動かし、結果もこのPCで決める。ほかの人と分け合うのは課題の進み（<see cref="PracticeBoard"/>）だけ。
    /// ・自分の砲台はこのPCのセンサー（番号0。キーボードなら Q）で動かす。ほかの席の砲台は隠す（ほかの人の砲台も、誰もいない席のダミーも出さない）
    /// ・説明の吹き出しを読んでいる間（<see cref="PracticeTrainer.Explaining"/>）は、自分の砲台は撃てない・止まる。
    ///   吹き出しを閉じたら、すぐ撃てる（閉じるために握った手をそのまま握り続ければ、続けて撃てる・2026-12-03）
    /// ・練習の敵: 自分だけの敵（<see cref="PracticeLocalEnemies"/>。自分の歯磨き粉でしか倒せない）。
    ///   調整の「敵を1人ずつ別にする」を OFF にすると、本物の群衆を決めた出現場所から出し続ける（結果を決められるPC＝Host・オフラインだけ）
    /// ・泡は自分の分だけ出す（<see cref="PracticeBallOwner"/> が自分の物。決めた課題に来たら出る）。割れたら少し後に直す
    /// ・カメラは自分の砲台が上に来る向き（本番と同じ）。練習の画面がこのカメラを左上の枠に映す
    /// ・練習の係（<see cref="PracticeTrainer.World"/>）に、自分の砲台・スキル・割ったことを渡す
    /// 練習用の調整（<see cref="HowToPlaySettings.sceneTuning"/>: オーバーヒートまでの秒数・冷める速さ・泡を動かさない・研修3まで泡を出さない など）は、
    /// このシーンの砲台・泡にだけ当てる（砲台の設定は複製して書き換えるので、本番の設定ファイルは変わらない）。
    /// </summary>
    public sealed class PracticeSceneDriver : MonoBehaviour, IPracticeWorld, ITurretGripSource
    {
        private const int Players = 4;

        [Tooltip("フィールドを映すカメラ（このシーンの物）。")]
        [SerializeField] private Camera viewCamera;

        [Tooltip("練習の敵を出す係。")]
        [SerializeField] private EnemySpawnDirector director;

        [Tooltip("練習の敵の出し方（出現場所・種類・数・間隔）。練習の間ずっと出す。")]
        [SerializeField] private List<EnemySpawnEntry> practiceEntries = new List<EnemySpawnEntry>();

        [Tooltip("カメラとフィールドの距離（メートル）。")]
        [SerializeField] private float cameraDistance = 16f;

        [Tooltip("カメラの縦の画角（度）。")]
        [SerializeField] private float cameraFieldOfView = 55f;

        [Tooltip("カメラの中心を、コアから自分の砲台の方へどれだけ寄せるか（0 = コア、1 = 砲台）。")]
        [Range(0f, 1f)]
        [SerializeField] private float centerTowardTurret = 0.15f;


        private readonly LaserTurret[] _turrets = new LaserTurret[Players];
        // 説明を読んでいる間、止めている砲台（止めた物だけ、あとで動かし直す）。
        private readonly bool[] _frozen = new bool[Players];
        private readonly List<(DestructibleObstacle obstacle, float at)> _repairs = new List<(DestructibleObstacle, float)>();
        private PracticeBoard _board;
        private int _local;
        private bool _bound;
        private bool _brokeBall;
        private int _killBase;
        private float _time;
        private float _nextScan;
        private CoreCrystalController _core;
        private PracticeSceneTuning _tuning;
        private readonly Dictionary<LaserTuningConfig, LaserTuningConfig> _tuned = new Dictionary<LaserTuningConfig, LaserTuningConfig>();
        // 研修1の間の写し（熱がたまらない）。元の設定 → 写し。
        private readonly Dictionary<LaserTuningConfig, LaserTuningConfig> _noHeat = new Dictionary<LaserTuningConfig, LaserTuningConfig>();
        // 砲台ごとの元の設定（本番の設定ファイル。写しに替えたあとも覚えておく）。
        private readonly LaserTuningConfig[] _originalTuning = new LaserTuningConfig[Players];
        private bool _noOverheatInLesson1 = true;
        private readonly List<Ball> _balls = new List<Ball>();
        private PracticeLocalEnemies _localEnemies;
        private LaserTurret _beamOf;
        private LaserBeamVisual _beam;

        private sealed class Ball
        {
            public SmashBallModule Module;
            public DestructibleObstacle Obstacle;
            public int Owner = -1;
            public Vector3 Scale;
            public bool Shown = true;
        }

        /// <summary>読み込まれている練習のシーンの係（無ければ null）。</summary>
        public static PracticeSceneDriver Current { get; private set; }

        public Camera ViewCamera => viewCamera;

        /// <summary>自分の砲台（まだ見つかっていなければ null）。研修2の熱のゲージの場所に使う。</summary>
        public LaserTurret LocalTurret => _bound ? _turrets[_local] : null;

        /// <summary>泡の数（持ち主の付いていない古いシーンの泡も含む）。</summary>
        public int BallCount => _balls.Count;

        /// <summary>
        /// i 番目の泡の位置と持ち主（持ち主が無ければ -1）。隠している・割れている泡は false。
        /// </summary>
        public bool TryGetBall(int i, out Vector3 position, out int owner)
        {
            position = default;
            owner = -1;
            if (i < 0 || i >= _balls.Count)
            {
                return false;
            }

            var b = _balls[i];
            if (b.Module == null || !b.Shown || !b.Module.isActiveAndEnabled || (b.Obstacle != null && b.Obstacle.IsDestroyed))
            {
                return false;
            }

            position = b.Module.transform.position;
            owner = b.Owner;
            return true;
        }

        /// <summary>練習の様子（全員の課題の進み）と自分の席を渡す。これで動き出す。</summary>
        public void Bind(PracticeBoard board, int localSeat)
        {
            _board = board;
            _local = PracticeBoard.IsValid(localSeat) ? localSeat : 0;
            _bound = true;
            _brokeBall = false;
            _killBase = EnemyKillCounter.ByPlayer(_local);
            PracticeTrainer.World = this;

            // 褒める・知らせる演出（スキル満タンの虹色の炎など）に、ここでの「自分」と「映しているカメラ」を教える
            // （ここにはカメラのリグが無く、Main Camera はキャラ選択などの別の画面のもの。2026-12-16）。
            FeedbackOverlay.LocalPlayerOverride = _local;
            FeedbackOverlay.ViewCameraOverride = viewCamera;
        }

        private void Awake()
        {
            Current = this;

            // 歯（コア）を、このPCの練習のカメラの向きに合わせて回す係（本番はカメラのリグが合わせるが、ここにはリグが無い）。
            if (GetComponent<PracticeToothFacing>() == null)
            {
                gameObject.AddComponent<PracticeToothFacing>();
            }

            var settings = HowToPlaySettings.Load();
            _tuning = settings.sceneTuning ?? new PracticeSceneTuning();
            _noOverheatInLesson1 = settings.rules == null || settings.rules.noOverheatInLesson1;
        }

        private int _skillUses;

        private void OnEnable()
        {
            SmashBallModule.AnyBroken += OnBallBroken;
            PlayerSkillSlot.AnyStateChanged += OnSkillStateChanged;
        }

        private void OnDisable()
        {
            SmashBallModule.AnyBroken -= OnBallBroken;
            PlayerSkillSlot.AnyStateChanged -= OnSkillStateChanged;
            foreach (var b in _balls)
            {
                if (b.Obstacle != null)
                {
                    b.Obstacle.Damaged -= OnBallDamaged;
                }
            }
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }

            if (ReferenceEquals(PracticeTrainer.World, this))
            {
                PracticeTrainer.World = null;
            }

            if (_bound && FeedbackOverlay.ViewCameraOverride == viewCamera)
            {
                FeedbackOverlay.ViewCameraOverride = null;
                FeedbackOverlay.LocalPlayerOverride = -1;
            }

            for (var p = 0; p < Players; p++)
            {
                if (_turrets[p] != null && _frozen[p])
                {
                    _turrets[p].enabled = true;
                }
            }

            foreach (var turret in _turrets)
            {
                if (turret != null && ReferenceEquals(turret.GripSourceOverride, this))
                {
                    turret.GripSourceOverride = null;
                }
            }

            foreach (var copy in _noHeat.Values)
            {
                if (copy != null)
                {
                    Destroy(copy);
                }
            }

            foreach (var copy in _tuned.Values)
            {
                if (copy != null)
                {
                    Destroy(copy);
                }
            }
        }

        private void Start()
        {
            if (director != null)
            {
                director.autoStartOnPlay = false;
                // 本物の群衆は、結果を決められるPC（Host・オフライン）でしか湧かない・減らないので、参加側のPCはいつも自分だけの敵にする。
                if (_tuning.enemiesEnabled && (_tuning.separateEnemies || !FortressNet.HasSimulationAuthority))
                {
                    // 敵は1人ずつ別: 本物の群衆は出さず、このPCの中だけで自分の敵を出す。
                    EnemyTypeDefinition type = null;
                    foreach (var entry in practiceEntries)
                    {
                        if (entry != null && entry.enemyType != null)
                        {
                            type = entry.enemyType;
                            break;
                        }
                    }

                    ScanTurrets();
                    _localEnemies = gameObject.AddComponent<PracticeLocalEnemies>();
                    _localEnemies.Setup(type, _tuning, _core != null ? _core.transform.position : Vector3.zero);
                }
                else if (_tuning.enemiesEnabled && practiceEntries.Count > 0)
                {
                    var entries = practiceEntries;
                    if (_tuning.enemySpawnIntervalSeconds > 0f)
                    {
                        entries = new List<EnemySpawnEntry>();
                        for (var i = 0; i < practiceEntries.Count; i++)
                        {
                            var copy = practiceEntries[i].Clone();
                            copy.intervalBetweenSpawns = _tuning.enemySpawnIntervalSeconds;
                            copy.triggerTime = 1f + (i * _tuning.enemySpawnIntervalSeconds / Mathf.Max(1, practiceEntries.Count));
                            entries.Add(copy);
                        }
                    }

                    director.PlayEntries(entries, false, 0f);
                }
            }

            // 泡（スマッシュボール）: 動かさない・持ち主が研修3に来るまで出さない・持ち主しか割れない。
            foreach (var module in FindObjectsByType<SmashBallModule>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (module == null || module.gameObject.scene != gameObject.scene)
                {
                    continue;
                }

                var owner = module.GetComponent<PracticeBallOwner>();
                var ball = new Ball
                {
                    Module = module,
                    Obstacle = module.GetComponent<DestructibleObstacle>(),
                    Owner = owner != null ? owner.playerIndex : -1,
                    Scale = module.transform.localScale
                };
                _balls.Add(ball);
                if (ball.Obstacle != null)
                {
                    ball.Obstacle.Damaged += OnBallDamaged;
                }

                var floater = module.GetComponent<SmashBallFloater>();
                if (floater != null && !_tuning.smashBallsMove)
                {
                    floater.enabled = false;
                }
            }

            UpdateBallVisibility();
        }

        /// <summary>自分が決めた課題に来たか（練習は1人ずつ別なので、自分の進みだけを見る）。</summary>
        private bool LocalReached(PracticeStep step)
        {
            if (step <= PracticeStep.Grip)
            {
                return true;
            }

            return _bound && _board != null && PracticeBoard.IsValid(_local) && _board.seats[_local].step >= step;
        }

        /// <summary>
        /// 泡を出す・隠す。自分の泡（持ち主が自分・持ち主の付いていない古いシーンの泡）だけを、自分が決めた課題に来たら出す。
        /// ほかの人の泡は出さない（練習は1人ずつ別）。隠す間は小さくして当たらなくする。
        /// </summary>
        private void UpdateBallVisibility()
        {
            var from = _tuning.showSmashBallsFrom;
            foreach (var b in _balls)
            {
                if (b.Module == null)
                {
                    continue;
                }

                var mine = b.Owner < 0 || (_bound && b.Owner == _local);
                var show = mine && LocalReached(from);
                if (b.Shown == show)
                {
                    continue;
                }

                b.Shown = show;
                b.Module.transform.localScale = show ? b.Scale : Vector3.zero;
                if (b.Obstacle != null)
                {
                    b.Obstacle.SetInvulnerable(!show);
                }
            }
        }

        /// <summary>持ち主以外のビームで減ったら、すぐ戻す（念のため。ほかの人の砲台は撃たない）。</summary>
        private void OnBallDamaged(DestructibleObstacle obstacle, float amount, DamageSource source)
        {
            if (obstacle == null || obstacle.IsReplica)
            {
                return;
            }

            var owner = -1;
            foreach (var b in _balls)
            {
                if (b.Obstacle == obstacle)
                {
                    owner = b.Owner;
                    break;
                }
            }

            if (owner < 0 || obstacle.LastAttacker.PlayerIndex == owner)
            {
                return;
            }

            // ここで耐久を戻すと、この後の「0 になったら壊れる」も起きない。
            obstacle.ApplyReplicatedHealth(Mathf.Min(obstacle.MaxHealth, obstacle.CurrentHealth + amount));
        }

        /// <summary>練習用に、砲台の設定を複製して熱・冷め方・回る速さを変える（本番の設定ファイルは変えない）。</summary>
        private void ApplyTuning(int seat, LaserTurret turret)
        {
            var current = turret.tuning;
            if (current == null)
            {
                return;
            }

            // 元の設定を覚える（すでにこちらの写しなら、覚えている元のまま）。
            if (!_tuned.ContainsValue(current) && !_noHeat.ContainsValue(current))
            {
                _originalTuning[seat] = current;
            }

            var original = _originalTuning[seat];
            if (original == null)
            {
                return;
            }

            var practice = PracticeCopy(original);

            // 研修1の間は熱がたまらない写し（オーバーヒートしない）。
            var target = InLesson1(seat) ? NoHeatCopy(original, practice) : practice;
            if (turret.tuning != target)
            {
                turret.tuning = target;
            }
        }

        /// <summary>
        /// 説明の吹き出しを読んでいる人の砲台を、まるごと止める（2026-12-03「説明中はフィールドを止める」）。
        /// 回らない・熱が上がりも下がりもしない・オーバーヒートの残り時間も減らない。研修2でオーバーヒートしたあと、
        /// 「手を離して冷まそう」を読んでいる間に冷め切ってしまい、冷ますところを見られなかったため（2026-12-03）。
        /// 砲台はこのPCだけで動いているので、ここで砲台の部品（LaserTurret）を止める。読み終えたら続きから動く。
        /// </summary>
        private void FreezeWhileListening(int seat, LaserTurret turret)
        {
            // 撃っている途中（握っている途中）では止めない。止めるとビームが出たまま固まり、画面が止まったように見える
            // （「離す」の説明は必ず握りっぱなしで出るので、研修1→2の間でラグのように見えていた・2026-12-03）。
            // 説明中は握っていない扱いになるので、砲台がふつうに撃つのをやめた次のフレームで止める。
            var firing = turret.State == TurretState.Charging || turret.State == TurretState.Firing;
            var freeze = Listening(seat) && !(firing && !_frozen[seat]);

            // 変わったときだけ触る（ほかの理由で止まっている砲台を勝手に動かさない）。
            if (freeze == _frozen[seat])
            {
                return;
            }

            _frozen[seat] = freeze;
            turret.enabled = !freeze;
        }

        /// <summary>真ん中の歯（コア）の場所（説明のスポットライトに使う）。</summary>
        public bool TryGetCorePosition(out Vector3 position)
        {
            position = _core != null ? _core.transform.position : Vector3.zero;
            return _core != null;
        }

        /// <summary>
        /// ほかの席の砲台を、まるごと隠す（2026-12-03、ユーザー依頼「ダミーの砲台（ほかキャラ）も消して」）。
        /// 練習は1人ずつ別なので、フィールドには自分の砲台だけを置く（前は、ほかの人の砲台・誰もいない席のダミーのキャラを出していた）。
        /// 砲台の物ごと止めるので、絵・キャラのポッド・レーザー・当たり判定も一緒に消える。
        /// </summary>
        private void HideOtherTurret(int seat, LaserTurret turret)
        {
            if (seat != _local && turret.gameObject.activeSelf)
            {
                turret.gameObject.SetActive(false);
            }
        }

        private bool InLesson1(int seat)
        {
            if (!_noOverheatInLesson1 || _board == null || !PracticeBoard.IsValid(seat))
            {
                return false;
            }

            var s = _board.seats[seat];
            return s.present && PracticeSteps.Lesson(s.step) == 0;
        }

        private LaserTuningConfig NoHeatCopy(LaserTuningConfig original, LaserTuningConfig practice)
        {
            if (!_noHeat.TryGetValue(original, out var copy))
            {
                copy = Instantiate(practice);
                copy.name = original.name + " (練習・研修1)";
                copy.heatGainPerSecond = 0f;
                _noHeat[original] = copy;
            }

            return copy;
        }

        /// <summary>練習用の写し（熱・冷め方・回る速さを変えた物）。</summary>
        private LaserTuningConfig PracticeCopy(LaserTuningConfig original)
        {
            if (!_tuned.TryGetValue(original, out var copy))
            {
                copy = Instantiate(original);
                copy.name = original.name + " (練習)";
                var threshold = Mathf.Max(0.01f, copy.overheatThreshold);
                if (_tuning.secondsToOverheat > 0f)
                {
                    copy.heatGainPerSecond = threshold / _tuning.secondsToOverheat;
                }

                if (_tuning.secondsToCoolDown > 0f)
                {
                    copy.heatCoolingPerSecond = threshold / _tuning.secondsToCoolDown;
                }

                if (_tuning.overheatSilenceSeconds > 0f)
                {
                    copy.overheatSilenceDuration = _tuning.overheatSilenceSeconds;
                }

                copy.rotationSpeedDegPerSec *= _tuning.turnSpeedMultiplier;
                _tuned[original] = copy;
            }

            return copy;
        }

        private void Update()
        {
            _time += Time.deltaTime;
            ScanTurrets();
            if (!_bound)
            {
                return;
            }

            for (var p = 0; p < Players; p++)
            {
                var turret = _turrets[p];
                if (turret == null)
                {
                    continue;
                }

                if (p != _local)
                {
                    HideOtherTurret(p, turret);
                    continue;
                }

                ApplyTuning(p, turret);
                FreezeWhileListening(p, turret);
                UpdateSkillLock(turret);
                if (_localEnemies != null)
                {
                    // 説明の吹き出しを読んでいる間は、自分のばい菌を止める（ばい菌は自分のPCの中だけなので止められる）。
                    _localEnemies.Tick(turret, viewCamera, PracticeTrainer.Explaining ? 0f : Time.deltaTime);
                }

                // 握力はいつもこの係から（このPCのセンサー）。
                turret.GripSourceOverride = this;
                ApplyLocalBeamDamage(turret);
            }

            // 泡は、自分が決めた課題に来たら出す。
            UpdateBallVisibility();

            for (var i = _repairs.Count - 1; i >= 0; i--)
            {
                var (obstacle, at) = _repairs[i];
                if (_time < at)
                {
                    continue;
                }

                if (obstacle != null && obstacle.IsDestroyed)
                {
                    obstacle.Regenerate();
                }

                _repairs.RemoveAt(i);
            }
        }

        private void LateUpdate()
        {
            PlaceCamera();
        }

        // ───────── 砲台 ─────────

        private void ScanTurrets()
        {
            if (Time.unscaledTime < _nextScan)
            {
                return;
            }

            _nextScan = Time.unscaledTime + 0.5f;
            foreach (var t in FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (t != null && t.gameObject.scene == gameObject.scene && t.playerIndex >= 0 && t.playerIndex < Players)
                {
                    _turrets[t.playerIndex] = t;
                }
            }

            if (_core == null)
            {
                foreach (var c in FindObjectsByType<CoreCrystalController>(FindObjectsSortMode.None))
                {
                    if (c != null && c.gameObject.scene == gameObject.scene)
                    {
                        _core = c;
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// 砲台の握力: 自分の席はこのPCのセンサー（番号0）。ほかの人の砲台は握らない（練習は1人ずつ別）。
        /// 説明の吹き出しを読んでいる間は握っていない扱い（閉じたらすぐ、握っていればそのまま撃てる）。
        /// </summary>
        public void GetGrip(int playerIndex, out bool isGripping, out float grip01)
        {
            ReadGrip(playerIndex, out isGripping, out grip01);
            if (playerIndex < 0 || playerIndex >= Players)
            {
                return;
            }

            if (Listening(playerIndex) || HoldingFire(playerIndex) || SkillBlocksGrip(playerIndex))
            {
                isGripping = false;
                grip01 = 0f;
            }
        }

        // ───────── スキル中は、ふだんのレーザーを撃てない（2026-12-10 ユーザー依頼「スキル中も緑以外打てないように」） ─────────
        // スキルが始まってから、スキルが終わって手を離すまで:
        //  ・赤・黄: 握っていない扱い（ふだんのレーザーが出ない。黄の矢は出した瞬間にスキルが終わるので、握ったままだとすぐ普段のレーザーに戻っていた）
        //  ・青: 握りはボトルの狙い（強さ・離して投げる）に使うので止めない。ふだんのレーザーはスキル側が隠している
        //  ・どれも: 熱がたまらない（隠れたレーザーで熱だけたまり、スキル中にオーバーヒートしていた）
        //  ・緑: 握るとスキルが強くなるので、今までどおり
        private bool _skillLock;
        private float _skillLockHeat;

        private string LocalCharacterId()
        {
            var def = CharacterSelectionResult.Get(_local);
            return def != null ? def.id : null;
        }

        private void UpdateSkillLock(LaserTurret turret)
        {
            var slot = PlayerSkillSlot.Find(_local);
            var active = slot != null && slot.IsActive;
            var id = LocalCharacterId();
            if (id == "gamma")
            {
                _skillLock = false;
                return;
            }

            if (active && !_skillLock)
            {
                _skillLock = true;
                _skillLockHeat = turret.HeatRatio01;
            }
            else if (_skillLock && !active)
            {
                ReadGrip(_local, out var gripping, out _);
                if (!gripping)
                {
                    _skillLock = false; // スキルが終わって、手を離した
                }
            }

            if (_skillLock && turret.State != TurretState.Overheated && turret.HeatRatio01 > _skillLockHeat)
            {
                turret.DebugSetHeat01(_skillLockHeat); // 熱を上げない（下がるのはそのまま）
            }
            else if (_skillLock)
            {
                _skillLockHeat = Mathf.Min(_skillLockHeat, turret.HeatRatio01);
            }
        }

        /// <summary>スキル中（赤・黄）に、握っていない扱いにするか。</summary>
        private bool SkillBlocksGrip(int seat)
        {
            if (!_bound || seat != _local || !_skillLock)
            {
                return false;
            }

            var id = LocalCharacterId();
            return id != "beta" && id != "gamma";
        }

        /// <summary>ふだんのレーザーがスキルに隠されているか（隠れている間は、研修の敵・泡にも当てない）。</summary>
        public bool LocalNormalBeamHidden => _skillLock;

        /// <summary>自分が、撃つのだけ止める間か（スキルの説明を閉じた手を離すまで。砲台は止めない）。</summary>
        private bool HoldingFire(int seat) => _bound && seat == _local && PracticeTrainer.HoldFire;

        /// <summary>自分が、説明の吹き出しを読んでいる（撃てない）間か。</summary>
        private bool Listening(int seat) => _bound && seat == _local && PracticeTrainer.Explaining;

        private void ReadGrip(int playerIndex, out bool isGripping, out float grip01)
        {
            isGripping = false;
            grip01 = 0f;
            if (!_bound || playerIndex != _local)
            {
                return;
            }

            var provider = MS2026.GripInputBridge.GripInputBridge.Provider;
            if (provider != null)
            {
                isGripping = provider.IsGripping(0);
                grip01 = provider.GetGripValue(0);
            }
        }

        /// <summary>
        /// 参加側のPCで、自分のレーザーのダメージを泡などに当てる。
        /// レーザーの線（LaserBeamVisual）は、結果を決めるPC（Host・オフライン）でしかダメージを当てない決まりなので、
        /// 1人ずつ別の練習では、参加側のPCも自分で当てる（同じ計算: 1秒あたりの最大ダメージ × 太さ × 時間。共通のコードは変えない）。
        /// </summary>
        private void ApplyLocalBeamDamage(LaserTurret turret)
        {
            if (FortressNet.HasSimulationAuthority || turret == null || !turret.IsFiring || turret.tuning == null || _skillLock)
            {
                return;
            }

            if (_beam == null || _beamOf != turret)
            {
                _beamOf = turret;
                _beam = turret.GetComponentInChildren<LaserBeamVisual>(true);
            }

            var hit = _beam != null && _beam.HasImpact ? _beam.ImpactCollider : null;
            if (hit == null || hit.gameObject.scene != gameObject.scene)
            {
                return;
            }

            var target = hit.GetComponentInParent<ILaserTarget>();
            if (target == null)
            {
                return;
            }

            var damage = turret.tuning.maxDamagePerSecond * turret.CurrentThickness01 * Time.deltaTime;
            if (target is IAttributedLaserTarget attributed)
            {
                attributed.ApplyLaserDamage(damage, turret.tuning, turret);
            }
            else
            {
                target.ApplyLaserDamage(damage, turret.tuning);
            }
        }

        private void OnBallBroken(SmashBallBreakInfo info)
        {
            if (info.Obstacle == null || info.Obstacle.gameObject.scene != gameObject.scene)
            {
                return;
            }

            if (_bound && info.Attacker.PlayerIndex == _local)
            {
                _brokeBall = true;
            }

            _repairs.Add((info.Obstacle, _time + _tuning.smashBallRepairSeconds));
        }

        // ───────── カメラ ─────────

        private void PlaceCamera()
        {
            if (viewCamera == null)
            {
                return;
            }

            var core = _core != null ? _core.transform.position : Vector3.zero;
            var turret = _bound ? _turrets[_local] : null;
            var dir = Vector2.up;
            var reach = 0f;
            if (turret != null)
            {
                var d = (Vector2)(turret.transform.position - core);
                if (d.sqrMagnitude > 0.01f)
                {
                    dir = d.normalized;
                    reach = d.magnitude;
                }
            }

            var center = (Vector2)core + (dir * reach * centerTowardTurret);
            viewCamera.orthographic = false;
            viewCamera.fieldOfView = cameraFieldOfView;
            viewCamera.transform.SetPositionAndRotation(
                new Vector3(center.x, center.y, core.z - cameraDistance),
                Quaternion.LookRotation(Vector3.forward, new Vector3(dir.x, dir.y, 0f)));
            EnemyScreenAlign.Apply(true, viewCamera);
        }

        // ───────── 練習の係へ（自分の様子） ─────────

        public bool IsReady => _bound && _turrets[_local] != null;

        public TurretState LocalTurretState => _turrets[_local] != null ? _turrets[_local].State : TurretState.Idle;

        public float LocalHeat01 => _turrets[_local] != null ? _turrets[_local].HeatRatio01 : 0f;

        public bool LocalHasSkill
        {
            get
            {
                var slot = PlayerSkillSlot.Find(_local);
                return slot != null && slot.State != PlayerSkillState.NoSkill;
            }
        }

        public bool LocalSkillReady
        {
            get
            {
                var slot = PlayerSkillSlot.Find(_local);
                return slot != null && slot.IsReady;
            }
        }

        public bool LocalSkillActive
        {
            get
            {
                var slot = PlayerSkillSlot.Find(_local);
                return slot != null && slot.IsActive;
            }
        }

        public bool LocalBrokeBall => _brokeBall;

        public int LocalSkillUses => _skillUses;

        /// <summary>自分のスキルが「発動中」になった瞬間を数える（黄の矢のように、同じフレームで終わるスキルも取りこぼさない）。</summary>
        private void OnSkillStateChanged(PlayerSkillSlot slot)
        {
            if (_bound && slot != null && slot.PlayerIndex == _local && slot.State == PlayerSkillState.Active && slot.gameObject.scene == gameObject.scene)
            {
                _skillUses++;
            }
        }

        /// <summary>練習が始まってから自分が倒した数（撃破数は Host が数えて全員に配る。練習のシーンを読み込んだときに 0 から数え直される）。</summary>
        public int LocalKills
        {
            get
            {
                if (_localEnemies != null)
                {
                    return _localEnemies.Kills;
                }

                var kills = EnemyKillCounter.ByPlayer(_local);
                if (kills < _killBase)
                {
                    // 数え直された（新しい群衆になった）。ここから数える。
                    _killBase = 0;
                }

                return Mathf.Max(0, kills - _killBase);
            }
        }
    }
}
