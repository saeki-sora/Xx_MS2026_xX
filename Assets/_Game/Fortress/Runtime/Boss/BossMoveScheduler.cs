using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>ボスの大技。</summary>
    public enum BossMove : byte
    {
        None = 0,
        Mirror = 1,
        Tug = 2
    }

    /// <summary>ボス戦の今の段階（休み・大技の前触れ・大技・終わり）。通信でも送るので番号を変えないこと。</summary>
    public enum BossMovePhase : byte
    {
        Rest = 0,
        MirrorWarn = 1,
        Mirror = 2,
        MirrorEnd = 3,
        TugWarn = 4,
        TugShoot = 5,
        Tug = 6,
        TugWin = 7,
        TugLose = 8,
        TugTimeout = 9
    }

    /// <summary>
    /// 初めての大技の見せ方（2026-12-16 ユーザー決定）の時刻の計算（Unity の物を使わない。テストあり）。
    /// 段階・段階の秒数・1回目か、だけで決まるので、Host と Client で同じになる（通信は増やさない）。
    /// ・鏡: 前触れの「ため」→ 鏡が飛んで並ぶ（ここまで <see cref="MirrorOutSeconds"/>）→ 待って帯 → 帯が消えたら残りの前触れ（白く3回光る）→ 鏡が働く。
    /// ・綱引き: ため → 舌が飛ぶ → コアをつかんだ（綱引きの段階の始まり）→ 待って帯 → 帯が消えたらゲージと残り時間が進み出す。
    /// </summary>
    public static class BossMoveIntro
    {
        /// <summary>止める秒数（帯を出すまでの待ち＋帯）。1回目でない・見せ方 OFF なら 0。</summary>
        public static float HoldSeconds(BossMoveSettings s, bool firstTime) =>
            s != null && firstTime && s.firstIntro ? Mathf.Max(0f, s.introBannerDelaySeconds) + Mathf.Max(0.5f, s.introBannerSeconds) : 0f;

        /// <summary>鏡の前触れの始まりから、鏡が飛んで並び終わるまでの秒数（<see cref="BossMirror"/> と同じ計算）。</summary>
        public static float MirrorOutSeconds(BossMirrorSettings m)
        {
            var windup = Mathf.Clamp(m.windupSeconds, 0f, Mathf.Max(0f, m.warnSeconds - 0.1f));
            var fly = Mathf.Clamp(m.flySeconds, 0.1f, m.warnSeconds - windup);
            return windup + fly;
        }

        /// <summary>プレイヤーが操作できない間か（ためから帯が消えるまで。1回目だけ）。</summary>
        public static bool Locked(BossMoveSettings s, BossMovePhase phase, float phaseTime, bool firstTime)
        {
            var hold = HoldSeconds(s, firstTime);
            if (hold <= 0f)
            {
                return false;
            }

            switch (phase)
            {
                case BossMovePhase.MirrorWarn:
                    return phaseTime < MirrorOutSeconds(s.mirror) + hold;
                case BossMovePhase.TugWarn:
                case BossMovePhase.TugShoot:
                    return true;
                case BossMovePhase.Tug:
                    return phaseTime < hold;
                default:
                    return false;
            }
        }

        /// <summary>帯を出してからの秒数（出していない間は −1）。</summary>
        public static float BannerTime(BossMoveSettings s, BossMovePhase phase, float phaseTime, bool firstTime)
        {
            if (HoldSeconds(s, firstTime) <= 0f)
            {
                return -1f;
            }

            float start;
            switch (phase)
            {
                case BossMovePhase.MirrorWarn:
                    start = MirrorOutSeconds(s.mirror) + Mathf.Max(0f, s.introBannerDelaySeconds);
                    break;
                case BossMovePhase.Tug:
                    start = Mathf.Max(0f, s.introBannerDelaySeconds);
                    break;
                default:
                    return -1f;
            }

            var u = phaseTime - start;
            return u >= 0f && u < Mathf.Max(0.5f, s.introBannerSeconds) ? u : -1f;
        }

        /// <summary>「ため」の間か（カメラを寄せる。1回目だけ）。</summary>
        public static bool Charging(BossMoveSettings s, BossMovePhase phase, float phaseTime, bool firstTime)
        {
            if (HoldSeconds(s, firstTime) <= 0f)
            {
                return false;
            }

            return phase == BossMovePhase.MirrorWarn
                ? phaseTime < Mathf.Clamp(s.mirror.windupSeconds, 0f, Mathf.Max(0f, s.mirror.warnSeconds - 0.1f))
                : phase == BossMovePhase.TugWarn;
        }
    }

    /// <summary>
    /// 大技の順番の係（Unity の物を使わない。テストあり。2026-11-26 ユーザー決定の流れ）。
    /// ・最初は休みだけ（目玉が弾を撃ち、口が雑魚と色つき菌を吐く）。目玉を1つ壊すたびに大技が増える（鏡 → 綱引き）
    /// ・休みと大技を交互に出す。新しい大技は目玉を壊した少し後に初めて出て、その1回目だけ <see cref="IsFirstTime"/>（「NEW」の帯）
    /// ・新しい大技が出るまでは残りの目玉を守る（<see cref="Guard"/>）。2つ同時に壊れて大技を飛ばさないため
    /// 決めるのは Host（オフラインでは自分）。Client は <see cref="ApplyRemote"/> で写す。
    /// </summary>
    public sealed class BossMoveScheduler
    {
        /// <summary>増える順番（目玉を1つ壊したら鏡、2つ壊したら綱引き）。</summary>
        public static readonly BossMove[] UnlockOrder = { BossMove.Mirror, BossMove.Tug };

        private readonly BossMoveSettings _settings;
        private bool _newPending;
        private bool _seenMirror;
        private bool _seenTug;

        public BossMoveScheduler(BossMoveSettings settings)
        {
            _settings = settings ?? new BossMoveSettings();
            Reset();
        }

        public BossMovePhase Phase { get; private set; }

        /// <summary>今の段階に入ってからの秒数。</summary>
        public float PhaseTime { get; private set; }

        /// <summary>今の休みの長さ（壊れた目玉が無い間は終わらない）。</summary>
        public float RestLength { get; private set; }

        /// <summary>残りの目玉を守っているか（新しい大技が出るまで）。</summary>
        public bool Guard { get; private set; }

        /// <summary>壊れた目玉の数。</summary>
        public int BrokenCount { get; private set; }

        /// <summary>目玉の数。</summary>
        public int PartCount { get; private set; }

        /// <summary>最後に出した（今出している）大技。</summary>
        public BossMove LastMove { get; private set; }

        /// <summary>今の大技が、その大技の1回目か（「NEW」の帯）。</summary>
        public bool IsFirstTime { get; private set; }

        /// <summary>今の大技で止めている秒数（初めての大技の見せ方。<see cref="BossMoveIntro"/>）。</summary>
        public float IntroHold => MoveOf(Phase) != BossMove.None ? BossMoveIntro.HoldSeconds(_settings, IsFirstTime) : 0f;

        /// <summary>今、プレイヤーが操作できない間か（初めての大技の見せ方）。</summary>
        public bool IntroLocked => BossMoveIntro.Locked(_settings, Phase, PhaseTime, IsFirstTime);

        /// <summary>綱引きのゲージ（−1 負け 〜 +1 勝ち）。</summary>
        public float TugGauge { get; private set; }

        public BossMove CurrentMove => MoveOf(Phase);

        /// <summary>休み（弾・雑魚を出す）か。</summary>
        public bool IsResting => Phase == BossMovePhase.Rest;

        /// <summary>ボスが近づいてくる段階か（綱引きの間は止まる）。</summary>
        public bool Approaches => MoveOf(Phase) != BossMove.Tug;

        /// <summary>目玉にダメージが入るか（守っている間・綱引きの最中は入らない）。</summary>
        public bool PartsDamageable => !Guard && Phase != BossMovePhase.TugWarn && Phase != BossMovePhase.TugShoot && Phase != BossMovePhase.Tug;

        /// <summary>目玉が全部壊れた（この後は大技を出さない。とどめはウェーブの係が始める）。</summary>
        public bool AllBroken => PartCount > 0 && BrokenCount >= PartCount;

        public static BossMove MoveOf(BossMovePhase phase)
        {
            switch (phase)
            {
                case BossMovePhase.MirrorWarn:
                case BossMovePhase.Mirror:
                case BossMovePhase.MirrorEnd:
                    return BossMove.Mirror;
                case BossMovePhase.TugWarn:
                case BossMovePhase.TugShoot:
                case BossMovePhase.Tug:
                case BossMovePhase.TugWin:
                case BossMovePhase.TugLose:
                case BossMovePhase.TugTimeout:
                    return BossMove.Tug;
                default:
                    return BossMove.None;
            }
        }

        public void Reset()
        {
            Phase = BossMovePhase.Rest;
            PhaseTime = 0f;
            RestLength = float.PositiveInfinity;
            Guard = false;
            BrokenCount = 0;
            LastMove = BossMove.None;
            IsFirstTime = false;
            TugGauge = 0f;
            _newPending = false;
            _seenMirror = false;
            _seenTug = false;
        }

        /// <summary>戦いを始める（目玉の数と、もう壊れている数）。</summary>
        public void Begin(int partCount, int brokenCount)
        {
            Reset();
            PartCount = Mathf.Max(0, partCount);
            BrokenCount = Mathf.Clamp(brokenCount, 0, PartCount);
            RestLength = BrokenCount > 0 ? _settings.newMoveDelaySeconds : float.PositiveInfinity;
            _newPending = BrokenCount > 0;
        }

        /// <summary>目玉が壊れた（壊れた数）。新しい大技を少し後に出し、それまで残りの目玉を守る。</summary>
        public void NotifyPartBroken(int brokenCount)
        {
            if (brokenCount <= BrokenCount)
            {
                return;
            }

            BrokenCount = Mathf.Min(brokenCount, PartCount > 0 ? PartCount : brokenCount);
            if (AllBroken)
            {
                Guard = false;
                return;
            }

            _newPending = true;
            Guard = true;
            if (Phase == BossMovePhase.Rest)
            {
                RestLength = Mathf.Min(RestLength, PhaseTime + _settings.newMoveDelaySeconds);
            }
        }

        /// <summary>時間を進める。段階が変わったら true。</summary>
        public bool Tick(float dt)
        {
            PhaseTime += Mathf.Max(0f, dt);
            var mirror = _settings.mirror;
            var tug = _settings.tug;
            switch (Phase)
            {
                case BossMovePhase.Rest:
                    if (BrokenCount > 0 && !AllBroken && PhaseTime >= RestLength)
                    {
                        return Start(ChooseNext());
                    }

                    return false;
                case BossMovePhase.MirrorWarn:
                    // 1回目は帯が消えるまで前触れを延ばす（鏡の持続時間は帯の後から数える）。
                    return PhaseTime >= mirror.warnSeconds + IntroHold && Enter(BossMovePhase.Mirror);
                case BossMovePhase.Mirror:
                    return PhaseTime >= mirror.activeSeconds && Enter(BossMovePhase.MirrorEnd);
                case BossMovePhase.MirrorEnd:
                    return PhaseTime >= mirror.endSeconds && EnterRest();
                case BossMovePhase.TugWarn:
                    return PhaseTime >= tug.warnSeconds && Enter(BossMovePhase.TugShoot);
                case BossMovePhase.TugShoot:
                    return PhaseTime >= tug.shootSeconds && Enter(BossMovePhase.Tug);
                case BossMovePhase.Tug:
                    // 1回目は帯が消えるまで、勝ち負けも残り時間も進めない。
                    if (PhaseTime < IntroHold)
                    {
                        return false;
                    }

                    if (TugGauge >= 1f)
                    {
                        return Enter(BossMovePhase.TugWin);
                    }

                    if (TugGauge <= -1f)
                    {
                        return Enter(BossMovePhase.TugLose);
                    }

                    return PhaseTime >= tug.maxSeconds + IntroHold && Enter(BossMovePhase.TugTimeout);
                case BossMovePhase.TugWin:
                case BossMovePhase.TugLose:
                case BossMovePhase.TugTimeout:
                    return PhaseTime >= tug.endSeconds && EnterRest();
            }

            return false;
        }

        /// <summary>
        /// 綱引きのゲージを動かす（綱引きの最中だけ）。gripSeconds は「4人それぞれの太さ(0〜1) × 当てた秒数」の合計。
        /// 1人が一番太いレーザーを1秒当て続けると pushPerSecond だけ押し返し、ボスは毎秒 pullPerSecond だけ引く。
        /// </summary>
        public void AddTug(float gripSeconds, float dt)
        {
            if (Phase != BossMovePhase.Tug || PhaseTime < IntroHold)
            {
                return;
            }

            var tug = _settings.tug;
            TugGauge = Mathf.Clamp(TugGauge + gripSeconds * tug.pushPerSecond - tug.pullPerSecond * Mathf.Max(0f, dt), -1f, 1f);
        }

        /// <summary>綱引きの残り秒数（綱引きの最中だけ意味がある）。</summary>
        public float TugSecondsLeft => Phase == BossMovePhase.Tug ? Mathf.Clamp(_settings.tug.maxSeconds - (PhaseTime - IntroHold), 0f, _settings.tug.maxSeconds) : 0f;

        /// <summary>Client: 次の様子が届くまで、段階の秒数だけ自分で進める（鏡の動きがカクつかないように）。</summary>
        public void AdvanceLocal(float dt) => PhaseTime += Mathf.Max(0f, dt);

        /// <summary>Client: Host の段階・段階の秒数・綱引きのゲージを写す。段階が変わったら true。</summary>
        public bool ApplyRemote(BossMovePhase phase, float phaseTime, float tugGauge, bool guard, bool firstTime)
        {
            var changed = phase != Phase;
            if (changed)
            {
                var move = MoveOf(phase);
                if (move != BossMove.None)
                {
                    LastMove = move;
                }
            }

            Phase = phase;
            PhaseTime = phaseTime;
            TugGauge = tugGauge;
            Guard = guard;
            IsFirstTime = firstTime;
            return changed;
        }

        private BossMove ChooseNext()
        {
            var unlocked = Mathf.Clamp(BrokenCount, 0, UnlockOrder.Length);
            if (_newPending)
            {
                _newPending = false;
                Guard = false;
                return UnlockOrder[Mathf.Max(0, unlocked - 1)];
            }

            var last = System.Array.IndexOf(UnlockOrder, LastMove);
            return UnlockOrder[(last + 1 + unlocked) % unlocked];
        }

        private bool Start(BossMove move)
        {
            LastMove = move;
            if (move == BossMove.Mirror)
            {
                IsFirstTime = !_seenMirror;
                _seenMirror = true;
                return Enter(BossMovePhase.MirrorWarn);
            }

            IsFirstTime = !_seenTug;
            _seenTug = true;
            TugGauge = 0f;
            return Enter(BossMovePhase.TugWarn);
        }

        private bool EnterRest()
        {
            RestLength = _newPending ? _settings.newMoveDelaySeconds : _settings.restSeconds;
            return Enter(BossMovePhase.Rest);
        }

        private bool Enter(BossMovePhase phase)
        {
            Phase = phase;
            PhaseTime = 0f;
            return true;
        }
    }
}
