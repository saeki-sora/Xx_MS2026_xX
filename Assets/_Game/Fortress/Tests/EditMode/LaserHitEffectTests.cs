using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class HitEffectBudgetTests
    {
        [Test]
        public void StartsFullThenRefillsPerSecond()
        {
            var budget = new HitEffectBudget(256) { PerSecond = 60f };
            Assert.AreEqual(60, budget.Available);

            budget.Consume(60);
            Assert.AreEqual(0, budget.Available);

            budget.Refill(0.5f);
            Assert.AreEqual(30, budget.Available);

            budget.Refill(10f);
            Assert.AreEqual(60, budget.Available, "1秒分より多くは貯まらない");
        }

        [Test]
        public void HardCapLimitsEvenWhenTokensRemain()
        {
            var budget = new HitEffectBudget(10) { PerSecond = 60f };
            Assert.AreEqual(10, budget.Available);
        }

        [Test]
        public void ZeroMeansUnlimitedUpToHardCap()
        {
            var budget = new HitEffectBudget(256) { PerSecond = 0f };
            budget.Consume(1000);
            Assert.AreEqual(256, budget.Available);
        }

        [Test]
        public void ChangingTheLimitRestartsFull()
        {
            var budget = new HitEffectBudget(256) { PerSecond = 60f };
            budget.Consume(60);
            budget.PerSecond = 120f;
            Assert.AreEqual(120, budget.Available);
        }
    }

    public sealed class SwarmLaserJobHitReportTests
    {
        private const int Capacity = 8;

        private NativeArray<float2> _pos;
        private NativeArray<float> _hp;
        private NativeArray<float> _flash;
        private NativeArray<int> _lastHit;
        private NativeArray<int> _typeIdx;
        private NativeArray<SwarmTypeParams> _types;
        private NativeArray<SwarmBeam> _beams;
        private NativeArray<int> _cellStart;
        private NativeArray<int> _cellItems;
        private NativeArray<float> _hitT;
        private NativeArray<int> _hitIdx;
        private NativeArray<SwarmBeamHit> _newHits;
        private NativeArray<int> _newHitCount;
        private NativeArray<SwarmBlast> _blasts;

        [SetUp]
        public void SetUp()
        {
            _pos = new NativeArray<float2>(Capacity, Allocator.Persistent);
            _hp = new NativeArray<float>(Capacity, Allocator.Persistent);
            _flash = new NativeArray<float>(Capacity, Allocator.Persistent);
            _lastHit = new NativeArray<int>(Capacity, Allocator.Persistent);
            for (var i = 0; i < Capacity; i++)
            {
                _lastHit[i] = -1;
            }

            _typeIdx = new NativeArray<int>(Capacity, Allocator.Persistent);
            _types = new NativeArray<SwarmTypeParams>(1, Allocator.Persistent);
            _types[0] = new SwarmTypeParams { radius = 0.2f };
            _beams = new NativeArray<SwarmBeam>(4, Allocator.Persistent);
            _cellStart = new NativeArray<int>(2, Allocator.Persistent);
            _cellItems = new NativeArray<int>(Capacity, Allocator.Persistent);
            _hitT = new NativeArray<float>(16, Allocator.Persistent);
            _hitIdx = new NativeArray<int>(16, Allocator.Persistent);
            _newHits = new NativeArray<SwarmBeamHit>(16, Allocator.Persistent);
            _newHitCount = new NativeArray<int>(1, Allocator.Persistent);
            _blasts = new NativeArray<SwarmBlast>(4, Allocator.Persistent);
        }

        [TearDown]
        public void TearDown()
        {
            _pos.Dispose();
            _hp.Dispose();
            _flash.Dispose();
            _lastHit.Dispose();
            _typeIdx.Dispose();
            _types.Dispose();
            _beams.Dispose();
            _cellStart.Dispose();
            _cellItems.Dispose();
            _hitT.Dispose();
            _hitIdx.Dispose();
            _newHits.Dispose();
            _newHitCount.Dispose();
            _blasts.Dispose();
        }

        /// <summary>全員を1つのセルに入れ、x軸上(0〜10)に並べる。</summary>
        private void PlaceEnemies(params float[] xs)
        {
            for (var i = 0; i < xs.Length; i++)
            {
                _pos[i] = new float2(xs[i], 0f);
                _hp[i] = 10f;
                _cellItems[i] = i;
            }

            _cellStart[0] = 0;
            _cellStart[1] = xs.Length;
        }

        private void Run(int beamCount, int maxNewHits, int beamOffset = 0, int blastCount = 0)
        {
            new SwarmLaserJob
            {
                pos = _pos,
                hp = _hp,
                flash = _flash,
                lastHit = _lastHit,
                typeIdx = _typeIdx,
                types = _types,
                beams = _beams,
                beamCount = beamCount,
                blasts = _blasts,
                blastCount = blastCount,
                cellStart = _cellStart,
                cellItems = _cellItems,
                hashOrigin = new float2(-50f, -50f),
                hashInvCell = 0.01f,
                hashW = 1,
                hashH = 1,
                maxRadius = 0.2f,
                dt = 0.1f,
                hitT = _hitT,
                hitIdx = _hitIdx,
                newHits = _newHits,
                newHitCount = _newHitCount,
                maxNewHits = maxNewHits,
                beamOffset = beamOffset
            }.Run();
        }

        [Test]
        public void RemembersWhoDealtTheLastDamage()
        {
            PlaceEnemies(2f, 5f);
            _beams[0] = Beam(2);
            Run(1, 16);
            Assert.AreEqual(2, _lastHit[0], "撃破を数えるため、最後にダメージを与えたプレイヤーを覚える");
            Assert.AreEqual(2, _lastHit[1]);

            _beams[0] = Beam(-1);
            Run(1, 16);
            Assert.AreEqual(2, _lastHit[0], "だれのビームか分からないときは書き換えない");

            var zero = Beam(1);
            zero.damagePerSecond = 0f;
            _beams[0] = zero;
            Run(1, 16);
            Assert.AreEqual(2, _lastHit[0], "ダメージ0（参加側の見た目だけのビーム）では書き換えない");
        }

        // ボス戦の色つき菌（2026-11-26 ユーザー決定）: 持ち主の攻撃だけが効き、ほかの人の攻撃はすり抜ける。
        [Test]
        public void ColorGermTakesOnlyItsOwnersBeamAndLetsOthersPassThrough()
        {
            PlaceEnemies(2f, 5f);
            _types[0] = new SwarmTypeParams { radius = 0.2f, onlyOwnerPlusOne = 3 }; // P3 だけが倒せる
            _beams[0] = Beam(1, maxHits: 1);
            Run(1, 16);
            Assert.AreEqual(10f, _hp[0], 1e-4f, "ほかの人（P2）のレーザーは効かない");
            Assert.AreEqual(10f, _hp[1], 1e-4f, "すり抜けるので貫通の数にも数えない（奥の菌も同じ）");
            Assert.AreEqual(0, _newHitCount[0], "当たった瞬間の演出も出さない");

            _beams[0] = Beam(2, maxHits: 1);
            Run(1, 16);
            Assert.AreEqual(9f, _hp[0], 1e-4f, "持ち主（P3）のレーザーは効く");
            Assert.AreEqual(2, _lastHit[0]);

            _blasts[0] = new SwarmBlast { center = new float2(5f, 0f), radius = 1f, damage = 4f, owner = 0 };
            Run(0, 16, blastCount: 1);
            Assert.AreEqual(10f, _hp[1], 1e-4f, "ほかの人の爆発も効かない");
        }

        [Test]
        public void BlastDamagesEnemiesInsideTheCircleOnce()
        {
            PlaceEnemies(0f, 1f, 3f);
            _hp[1] = 0f;
            _lastHit[1] = 3;
            _blasts[0] = new SwarmBlast { center = new float2(0f, 0f), radius = 1f, damage = 4f, owner = 2 };

            Run(0, 16, blastCount: 1);

            Assert.AreEqual(6f, _hp[0], 1e-4f, "円の中の敵に1回だけダメージ（時間をかけない）");
            Assert.AreEqual(2, _lastHit[0], "巻き込んで倒した敵は爆弾を倒した人の撃破になる");
            Assert.AreEqual(1f, _flash[0]);
            Assert.AreEqual(0f, _hp[1], "もう倒れている敵には入れない");
            Assert.AreEqual(3, _lastHit[1], "もう倒れている敵の撃破者は書き換えない");
            Assert.AreEqual(10f, _hp[2], "円の外（半径＋体の大きさより遠い）には届かない");
            Assert.AreEqual(0, _newHitCount[0], "爆発はレーザーの「当たった瞬間」には数えない");
        }

        private static SwarmBeam Beam(int owner, int maxHits = 0)
        {
            return new SwarmBeam { origin = new float2(-1f, 0f), end = new float2(11f, 0f), halfWidth = 0.1f, damagePerSecond = 10f, maxHits = maxHits, owner = owner };
        }

        [Test]
        public void ReportsEnemiesWhoseFlashHadFaded()
        {
            PlaceEnemies(2f, 5f);
            _beams[0] = Beam(owner: 2);

            Run(1, 16);

            Assert.AreEqual(2, _newHitCount[0]);
            Assert.AreEqual(2, _newHits[0].owner);
            Assert.AreEqual(1f, _flash[0]);
            Assert.Less(_hp[0], 10f);
        }

        [Test]
        public void EnemiesStillFlashingAreDamagedButNotReported()
        {
            PlaceEnemies(2f, 5f);
            _flash[0] = 0.5f;
            _beams[0] = Beam(owner: 0);

            Run(1, 16);

            Assert.AreEqual(1, _newHitCount[0]);
            Assert.AreEqual(5f, _newHits[0].position.x);
            Assert.Less(_hp[0], 10f, "見た目の記録はしなくてもダメージは入る");
        }

        [Test]
        public void StopsReportingAtTheLimit()
        {
            PlaceEnemies(1f, 2f, 3f, 4f);
            _beams[0] = Beam(owner: 0);

            Run(1, 2);

            Assert.AreEqual(2, _newHitCount[0]);
            for (var i = 0; i < 4; i++)
            {
                Assert.AreEqual(1f, _flash[i], "上限を超えた分も当たり判定は普通に行う");
            }
        }

        [Test]
        public void TwoBeamsOnOneEnemyReportOnce()
        {
            PlaceEnemies(3f);
            _beams[0] = Beam(owner: 0);
            _beams[1] = Beam(owner: 1);

            Run(2, 16);

            Assert.AreEqual(1, _newHitCount[0]);
        }

        [Test]
        public void BeamOffsetChangesWhoGetsTheReport()
        {
            PlaceEnemies(3f);
            _beams[0] = Beam(owner: 0);
            _beams[1] = Beam(owner: 1);

            Run(2, 16, beamOffset: 1);

            Assert.AreEqual(1, _newHits[0].owner);
        }

        [Test]
        public void LimitedPierceReportsOnlyTheEnemiesItHits()
        {
            PlaceEnemies(6f, 2f, 4f);
            _beams[0] = Beam(owner: 3, maxHits: 1);

            Run(1, 16);

            Assert.AreEqual(1, _newHitCount[0]);
            Assert.AreEqual(2f, _newHits[0].position.x, "始点に一番近い敵だけ");
            Assert.AreEqual(0f, _flash[0]);
        }

        [Test]
        public void NoReportsWhenDisabled()
        {
            PlaceEnemies(3f);
            _beams[0] = Beam(owner: 0);

            Run(1, 0);

            Assert.AreEqual(0, _newHitCount[0]);
            Assert.AreEqual(1f, _flash[0]);
        }
    }
}
