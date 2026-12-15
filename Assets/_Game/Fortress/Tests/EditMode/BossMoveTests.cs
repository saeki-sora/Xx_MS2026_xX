using NUnit.Framework;
using UnityEngine;

namespace MS2026.Fortress.Tests.EditMode
{
    /// <summary>ボスの大技の順番（<see cref="BossMoveScheduler"/>）・目玉の巡回・広い体の配置（2026-11-26/27 ユーザー決定）。</summary>
    public sealed class BossMoveTests
    {
        private static BossMoveSettings Settings() => new BossMoveSettings
        {
            firstIntro = false, // 初めての大技の見せ方は下のテストで別に見る
            restSeconds = 6f,
            newMoveDelaySeconds = 2f,
            mirror = new BossMirrorSettings { warnSeconds = 1f, activeSeconds = 5f, endSeconds = 1f },
            tug = new BossTugSettings { warnSeconds = 1f, shootSeconds = 0.5f, maxSeconds = 8f, endSeconds = 1f, pullPerSecond = 0.4f, pushPerSecond = 0.2f }
        };

        private static void Run(BossMoveScheduler s, float seconds, float step = 0.05f)
        {
            for (var t = 0f; t < seconds; t += step)
            {
                s.Tick(step);
            }
        }

        [Test]
        public void RestsForeverUntilAnEyeBreaks()
        {
            var s = new BossMoveScheduler(Settings());
            s.Begin(3, 0);
            Run(s, 60f);
            Assert.AreEqual(BossMovePhase.Rest, s.Phase, "目玉が壊れるまでは休み（弾と雑魚）だけ");
            Assert.IsFalse(s.Guard);
            Assert.IsTrue(s.PartsDamageable);
        }

        [Test]
        public void FirstBrokenEyeAddsMirrorAndGuardsTheRestUntilItAppears()
        {
            var s = new BossMoveScheduler(Settings());
            s.Begin(3, 0);
            Run(s, 3f);
            s.NotifyPartBroken(1);
            Assert.IsTrue(s.Guard, "新しい大技が出るまで残りの目玉を守る");
            Assert.IsFalse(s.PartsDamageable);
            Run(s, 2.1f);
            Assert.AreEqual(BossMovePhase.MirrorWarn, s.Phase, "壊してから少し後に鏡");
            Assert.IsTrue(s.IsFirstTime, "1回目は NEW の帯");
            Assert.IsFalse(s.Guard, "大技が出たら守りをやめる");
            Assert.IsTrue(s.PartsDamageable, "鏡のすきまからは目玉を削れる");
        }

        [Test]
        public void MirrorRunsWarnActiveEndThenRests()
        {
            var s = new BossMoveScheduler(Settings());
            s.Begin(3, 1);
            Run(s, 2.1f);
            Assert.AreEqual(BossMovePhase.MirrorWarn, s.Phase);
            Run(s, 1.05f);
            Assert.AreEqual(BossMovePhase.Mirror, s.Phase);
            Run(s, 5.05f);
            Assert.AreEqual(BossMovePhase.MirrorEnd, s.Phase);
            Run(s, 1.05f);
            Assert.AreEqual(BossMovePhase.Rest, s.Phase);
            Assert.AreEqual(6f, s.RestLength, 1e-4f, "大技の後はふつうの休み");
            Run(s, 6.1f);
            Assert.AreEqual(BossMovePhase.MirrorWarn, s.Phase, "目玉1つ壊しただけなら、また鏡");
            Assert.IsFalse(s.IsFirstTime, "2回目からは NEW を出さない");
        }

        [Test]
        public void SecondBrokenEyeAddsTugThenAlternates()
        {
            var s = new BossMoveScheduler(Settings());
            s.Begin(3, 1);
            Run(s, 2.1f + 7.2f); // 鏡を1回
            Assert.AreEqual(BossMovePhase.Rest, s.Phase);
            s.NotifyPartBroken(2);
            Run(s, 2.1f);
            Assert.AreEqual(BossMovePhase.TugWarn, s.Phase, "2つ目を壊したら綱引きが加わり、それが先に出る");
            Assert.IsTrue(s.IsFirstTime);
            Assert.IsFalse(s.PartsDamageable, "綱引きの前触れ・最中は目玉を削れない");
            Run(s, 1.05f + 0.55f + 8.1f); // 前触れ → 伸びる → 時間切れ
            Assert.AreEqual(BossMovePhase.TugTimeout, s.Phase, "引っぱり合いの量を渡さなければゲージは動かず、時間切れになる");
        }

        [Test]
        public void TugWinsWhenFourPlayersGripAndLosesWhenNobodyDoes()
        {
            var win = new BossMoveScheduler(Settings());
            win.Begin(3, 2);
            Run(win, 2.1f + 1.05f + 0.55f);
            Assert.AreEqual(BossMovePhase.Tug, win.Phase);
            for (var i = 0; i < 400 && win.Phase == BossMovePhase.Tug; i++)
            {
                win.AddTug(4f * 0.8f * 0.05f, 0.05f); // 4人が 8 割の太さで当て続ける
                win.Tick(0.05f);
            }

            Assert.AreEqual(BossMovePhase.TugWin, win.Phase);

            var lose = new BossMoveScheduler(Settings());
            lose.Begin(3, 2);
            Run(lose, 2.1f + 1.05f + 0.55f);
            for (var i = 0; i < 400 && lose.Phase == BossMovePhase.Tug; i++)
            {
                lose.AddTug(0f, 0.05f);
                lose.Tick(0.05f);
            }

            Assert.AreEqual(BossMovePhase.TugLose, lose.Phase, "握らなければ 2.5 秒で引きずられる");
        }

        private static BossMoveSettings IntroSettings()
        {
            var s = Settings();
            s.firstIntro = true;
            s.introBannerDelaySeconds = 0.8f;
            s.introBannerSeconds = 2f;
            s.mirror.windupSeconds = 0.3f;
            s.mirror.flySeconds = 0.4f;
            return s;
        }

        [Test]
        public void FirstMirrorWaitsForTheBannerBeforeItsTimeStarts()
        {
            var settings = IntroSettings();
            var s = new BossMoveScheduler(settings);
            s.Begin(3, 1);
            Run(s, 2.1f);
            Assert.AreEqual(BossMovePhase.MirrorWarn, s.Phase);
            Assert.IsTrue(s.IsFirstTime);
            Assert.AreEqual(2.8f, s.IntroHold, 1e-4f, "帯を出すまで 0.8 秒＋帯 2 秒");
            Assert.IsTrue(s.IntroLocked, "ためている間から操作できない");
            Assert.IsTrue(BossMoveIntro.Charging(settings, s.Phase, s.PhaseTime, true), "ためている間はカメラが寄る");

            Assert.AreEqual(-1f, BossMoveIntro.BannerTime(settings, BossMovePhase.MirrorWarn, 1.4f, true), "鏡が並んで 0.8 秒たつまで帯は出ない");
            Assert.AreEqual(0.1f, BossMoveIntro.BannerTime(settings, BossMovePhase.MirrorWarn, 1.6f, true), 1e-4f);
            Assert.IsTrue(BossMoveIntro.Locked(settings, BossMovePhase.MirrorWarn, 3.4f, true), "帯が消えるまで操作できない");
            Assert.IsFalse(BossMoveIntro.Locked(settings, BossMovePhase.MirrorWarn, 3.6f, true), "帯が消えたら操作できる");

            Run(s, 3.5f);
            Assert.AreEqual(BossMovePhase.MirrorWarn, s.Phase, "帯の間は鏡の時間が始まらない");
            Run(s, 0.4f);
            Assert.AreEqual(BossMovePhase.Mirror, s.Phase, "前触れ 1 秒＋止めた 2.8 秒のあとに鏡が働く");
            Assert.IsFalse(s.IntroLocked);
            Run(s, 4.4f);
            Assert.AreEqual(BossMovePhase.Mirror, s.Phase, "鏡の持続時間はそのまま 5 秒");
            Run(s, 0.6f);
            Assert.AreEqual(BossMovePhase.MirrorEnd, s.Phase);
        }

        [Test]
        public void SecondTimeHasNoIntro()
        {
            var settings = IntroSettings();
            Assert.AreEqual(0f, BossMoveIntro.HoldSeconds(settings, false));
            Assert.IsFalse(BossMoveIntro.Locked(settings, BossMovePhase.MirrorWarn, 0.1f, false));
            Assert.IsFalse(BossMoveIntro.Charging(settings, BossMovePhase.TugWarn, 0.1f, false));
            Assert.AreEqual(-1f, BossMoveIntro.BannerTime(settings, BossMovePhase.Tug, 1f, false));
            settings.firstIntro = false;
            Assert.AreEqual(0f, BossMoveIntro.HoldSeconds(settings, true), "見せ方 OFF なら1回目でも止めない");
        }

        [Test]
        public void FirstTugFreezesGaugeAndClockDuringTheBanner()
        {
            var s = new BossMoveScheduler(IntroSettings());
            s.Begin(3, 2);
            Run(s, 2.1f + 1.05f + 0.55f);
            Assert.AreEqual(BossMovePhase.Tug, s.Phase);
            Assert.IsTrue(s.IntroLocked);
            for (var i = 0; i < 50; i++)
            {
                s.AddTug(0f, 0.05f);
                s.Tick(0.05f);
            }

            Assert.AreEqual(BossMovePhase.Tug, s.Phase);
            Assert.AreEqual(0f, s.TugGauge, 1e-4f, "帯が消えるまでボスも引かない");
            Assert.AreEqual(8f, s.TugSecondsLeft, 1e-3f, "残り時間も減らない");
            for (var i = 0; i < 400 && s.Phase == BossMovePhase.Tug; i++)
            {
                s.AddTug(0f, 0.05f);
                s.Tick(0.05f);
            }

            Assert.AreEqual(BossMovePhase.TugLose, s.Phase, "帯のあとは今まで通り、握らなければ引きずられる");
        }

        [Test]
        public void NoMoreMovesOnceEveryEyeIsBroken()
        {
            var s = new BossMoveScheduler(Settings());
            s.Begin(3, 2);
            s.NotifyPartBroken(3);
            Assert.IsTrue(s.AllBroken);
            Assert.IsFalse(s.Guard);
            Run(s, 30f);
            Assert.AreEqual(BossMovePhase.Rest, s.Phase, "全部壊したら大技は出さない（とどめはウェーブの係）");
        }

        [Test]
        public void RemoteCopiesThePhase()
        {
            var s = new BossMoveScheduler(Settings());
            s.Begin(3, 0);
            Assert.IsTrue(s.ApplyRemote(BossMovePhase.Tug, 1.5f, -0.25f, false, true));
            Assert.AreEqual(BossMove.Tug, s.LastMove);
            Assert.AreEqual(-0.25f, s.TugGauge, 1e-4f);
            Assert.IsFalse(s.ApplyRemote(BossMovePhase.Tug, 1.6f, -0.2f, false, true), "同じ段階なら変わっていない");
        }

        [Test]
        public void EyesSitOnTheOrbitAndKeepTheirSpacing()
        {
            var art = BossArtSettings.CreateDefault();
            var a = art.EyeOffset(94f, 0f);
            var b = art.EyeOffset(-26f, 0f);
            Assert.AreEqual(art.eyeOrbitRadius, Vector2.Distance(a, art.eyeOrbitCenter), 1e-4f);
            var before = Vector2.Distance(a, b);
            var a2 = art.EyeOffset(94f, 137f);
            var b2 = art.EyeOffset(-26f, 137f);
            Assert.AreEqual(before, Vector2.Distance(a2, b2), 1e-4f, "回っても目玉どうしの間は変わらない");
            Assert.Less(art.eyeOrbitCenter.x - art.eyeOrbitRadius, -art.bodyWidth * 0.5f + 0.01f, "目玉は顔の前（左）を回る");
        }

        [Test]
        public void WideBossStopsWithItsFrontInsideLaserRange()
        {
            var area = new Rect(-30f, -10f, 60f, 20f);
            const float front = 2.78f;
            var layout = BossFormationMath.Compute(area, new BossFormationShape(), 0.17f, 0.45f, 14f, front, 1.8f);
            var tip = layout.bossStop.x - layout.bossRadius * front * 0.9f;
            Assert.LessOrEqual(tip - layout.turrets[0].x, 14f + 1e-3f, "目玉の前の端はレーザーが届く距離の中");
            Assert.Greater(layout.reachCenterX, layout.turrets[0].x + layout.bossRadius * front - 1e-3f, "前が長い体ほど早く「届いた」になる");
            Assert.Greater(layout.bossEntry.x - layout.bossRadius * 1.8f, area.xMax, "後ろの端まで画面の外から入ってくる");
        }
    }
}
