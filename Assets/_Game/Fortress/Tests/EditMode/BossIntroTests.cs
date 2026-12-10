using MS2026.Fortress.Feedback;
using NUnit.Framework;
using UnityEngine;

namespace MS2026.Fortress.Tests.EditMode
{
    /// <summary>ボスウェーブ突入の演出（2026-12-10 見本ページの B）の時間割（<see cref="BossIntroTimeline"/>）。</summary>
    public sealed class BossIntroTests
    {
        [Test]
        public void ボスの秒数に合わせて伸び縮みする()
        {
            Assert.AreEqual(BossIntroTimeline.DesignSeconds, BossIntroTimeline.ToDesignTime(4f, 4f), 1e-4f);
            Assert.AreEqual(BossIntroTimeline.DesignSeconds * 0.5f, BossIntroTimeline.ToDesignTime(1f, 2f), 1e-4f);
        }

        [Test]
        public void 最初は全部見えていて_すぐに閉じきる()
        {
            Assert.AreEqual(1f, BossIntroTimeline.IrisOpen01(0f), 1e-4f);
            Assert.AreEqual(0f, BossIntroTimeline.IrisOpen01(0.35f), 1e-4f);
            Assert.AreEqual(0f, BossIntroTimeline.Bubble01(1.2f, 0), 1e-4f, "泡は閉じきった後から");
        }

        [TestCase(16f / 9f)]
        [TestCase(21f / 9f)]
        [TestCase(4f / 3f)]
        [TestCase(16f / 10f)]
        public void 泡が開ききると画面のどこにも幕が残らない(float aspect)
        {
            for (var gy = 0; gy <= 20; gy++)
            {
                for (var gx = 0; gx <= 40; gx++)
                {
                    var p = new Vector2(gx / 40f * aspect, gy / 20f);
                    var inside = false;
                    for (var i = 0; i < BossIntroTimeline.BubbleCount && !inside; i++)
                    {
                        var c = BossIntroTimeline.BubbleCircle(i, aspect);
                        inside = Vector2.Distance(p, new Vector2(c.x, c.y)) < c.z;
                    }

                    Assert.IsTrue(inside, $"横長さ {aspect:0.00} の ({p.x:0.00}, {p.y:0.00}) に幕が残る");
                }
            }
        }

        [Test]
        public void 泡は幕を消す前に全部ふくらみきる()
        {
            var end = BossIntroTimeline.BubblesAt + 1.2f;
            Assert.IsFalse(BossIntroTimeline.CurtainVisible(end));
            for (var i = 0; i < BossIntroTimeline.BubbleCount; i++)
            {
                var t = BossIntroTimeline.BubblesAt + 0.5f + BossIntroTimeline.BubbleDelay(i);
                Assert.IsTrue(BossIntroTimeline.CurtainVisible(t - 0.01f), $"泡 {i} がふくらみきる前に幕が消える");
            }
        }

        [Test]
        public void 目は閉じていて_パッと開く()
        {
            Assert.Less(BossIntroTimeline.EyesOpen(0.5f), 0.1f);
            Assert.AreEqual(1f, BossIntroTimeline.EyesOpen(1.2f), 1e-3f);
            Assert.AreEqual(0f, BossIntroTimeline.IconScale(0.3f), 1e-4f, "アイコンは幕が閉じてから");
            Assert.AreEqual(1f, BossIntroTimeline.IconScale(1.5f), 1e-3f);
        }

        [Test]
        public void 終わりはボスが入る前にアイコンが縮んで消え_テープと帯が抜けきる()
        {
            Assert.AreEqual(1f, BossIntroTimeline.IconScale(BossIntroTimeline.OutroAt), 1e-3f, "終わりまではそのまま");
            Assert.AreEqual(0f, BossIntroTimeline.IconScale(BossIntroTimeline.OutroAt + 0.2f), 1e-4f);
            Assert.IsFalse(BossIntroTimeline.IconVisible(BossIntroTimeline.DesignSeconds));
            Assert.AreEqual(1f, BossIntroTimeline.TapeExit01(BossIntroTimeline.DesignSeconds), 1e-4f);
            Assert.AreEqual(0f, BossIntroTimeline.TapeLength01(BossIntroTimeline.DesignSeconds), 1e-4f);
            Assert.IsNull(BossIntroTimeline.BandX(BossIntroTimeline.DesignSeconds, 1920f));
        }

        [Test]
        public void 音は順番に_ボスが入る前に鳴る()
        {
            var times = new[] { BossIntroTimeline.PopAt, BossIntroTimeline.EyesAt, BossIntroTimeline.TapeAt, BossIntroTimeline.BubblesAt, BossIntroTimeline.OutroAt };
            for (var i = 1; i < times.Length; i++)
            {
                Assert.Less(times[i - 1], times[i]);
            }

            Assert.Less(times[times.Length - 1], BossIntroTimeline.DesignSeconds);
        }

        [Test]
        public void 帯は泡のあとに入って_最後に抜ける()
        {
            Assert.IsNull(BossIntroTimeline.BandX(1.6f, 1920f));
            Assert.AreEqual(0f, BossIntroTimeline.BandX(2.4f, 1920f).Value, 1e-3f);
            Assert.IsNull(BossIntroTimeline.BandX(BossIntroTimeline.EndSeconds, 1920f));
        }
    }
}
