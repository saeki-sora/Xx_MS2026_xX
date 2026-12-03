using System.Collections.Generic;
using MS2026.UI.Game;
using NUnit.Framework;

namespace MS2026.UI.Tests.EditMode
{
    /// <summary>新しいリザルトの、いつどの音を鳴らすかの時間表（サウンドスタジオ）。</summary>
    public sealed class ResultSoundTimelineTests
    {
        private static List<ResultCue> Intro(float from, float to)
        {
            var list = new List<ResultCue>();
            ResultSoundTimeline.ClearIntroCues(from, to, list);
            return list;
        }

        private static List<ResultCue> View(bool clear, int rows, float from, float to)
        {
            var list = new List<ResultCue>();
            ResultSoundTimeline.ViewCues(clear, rows, from, to, list);
            return list;
        }

        [Test]
        public void ClearIntro_FiresEachMomentOnce()
        {
            Assert.That(Intro(2.8f, 3.0f), Is.EqualTo(new[] { ResultCue.ClearFoamStart }));
            Assert.That(Intro(3.0f, 3.2f), Is.Empty);
            Assert.That(Intro(4.6f, 4.8f), Is.EqualTo(new[] { ResultCue.ClearCovered }));
            Assert.That(Intro(5.4f, 5.6f), Is.EqualTo(new[] { ResultCue.ClearTitle }));
            Assert.That(Intro(9.2f, 9.4f), Is.EqualTo(new[] { ResultCue.ClearNoise }));
        }

        [Test]
        public void ClearIntro_CoreSlideIsTheSharedCoreSlide()
        {
            Assert.That(Intro(9.6f, 9.7f), Is.EqualTo(new[] { ResultCue.CoreSlide }));
        }

        [Test]
        public void ClearIntro_BigJumpFiresAllInOrder()
        {
            Assert.That(Intro(-1f, 20f), Is.EqualTo(new[]
            {
                ResultCue.ClearFoamStart, ResultCue.ClearCovered, ResultCue.ClearTitle, ResultCue.ClearNoise, ResultCue.CoreSlide,
            }));
        }

        [Test]
        public void GameOverView_BannerGaugeSlideRanksNext()
        {
            var all = View(false, 4, -0.01f, 20f);
            Assert.That(all, Is.EqualTo(new[]
            {
                ResultCue.ResultBanner, ResultCue.GaugeDrain, ResultCue.CoreSlide,
                ResultCue.RankReveal, ResultCue.RankReveal, ResultCue.RankReveal, ResultCue.TopRankReveal,
                ResultCue.NextReady,
            }));
        }

        [Test]
        public void GameOverView_RanksOpenEvery065SecondsFrom58()
        {
            Assert.That(View(false, 4, 5.7f, 5.9f), Is.EqualTo(new[] { ResultCue.RankReveal }));
            Assert.That(View(false, 4, 7.7f, 7.8f), Is.EqualTo(new[] { ResultCue.TopRankReveal }));
        }

        [Test]
        public void ClearView_SkipsWhatTheIntroAlreadyShowed()
        {
            // クリアのリザルトは 5.1 秒の所から始まる（バナー・ゲージ・コアのすべりは無い）。
            var all = View(true, 2, -0.01f, 20f);
            Assert.That(all, Is.EqualTo(new[] { ResultCue.RankReveal, ResultCue.TopRankReveal, ResultCue.NextReady }));
        }

        [Test]
        public void SingleRow_IsTopRank()
        {
            Assert.That(View(false, 1, 5f, 6f), Is.EqualTo(new[] { ResultCue.TopRankReveal }));
        }

        [Test]
        public void NoRows_NoRankCues()
        {
            Assert.That(View(false, 0, 5f, 8f), Is.Empty);
        }
    }
}
