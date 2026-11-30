using NUnit.Framework;

namespace MS2026.Stage.Tests.EditMode
{
    public sealed class StickerHeatStateTests
    {
        private static readonly StickerHeatRates Rates = new StickerHeatRates(3.2f, 1.6f, 0.55f, 0.42f, 1f, 0.15f);

        [Test]
        public void Sustain_GlowRisesThenBurnStarts()
        {
            var s = new StickerHeatState(1);
            s.Sustain(0, 1f);
            s.Tick(0.1f, Rates); // 光り 0.32 → まだ焦げない
            Assert.AreEqual(0.32f, s.GetGlow(0), 1e-4f);
            Assert.AreEqual(0f, s.GetBurn(0), 1e-6f);
            s.Sustain(0, 1f);
            s.Tick(0.1f, Rates); // 光り 0.64 → 焦げ 0.042
            Assert.AreEqual(0.64f, s.GetGlow(0), 1e-4f);
            Assert.AreEqual(0.042f, s.GetBurn(0), 1e-4f);
        }

        [Test]
        public void Sustain_TakesMaxNotSum()
        {
            var s = new StickerHeatState(1);
            s.Sustain(0, 0.5f);
            s.Sustain(0, 1f);
            s.Sustain(0, 0.25f);
            s.Tick(0.1f, Rates);
            Assert.AreEqual(0.32f, s.GetGlow(0), 1e-4f);
        }

        [Test]
        public void Cooling_LowersGlowButKeepsBurn()
        {
            var s = new StickerHeatState(1);
            for (var i = 0; i < 10; i++)
            {
                s.Sustain(0, 1f);
                s.Tick(0.1f, Rates);
            }

            var burn = s.GetBurn(0);
            Assert.Greater(burn, 0f);
            for (var i = 0; i < 20; i++)
            {
                s.Tick(0.1f, Rates);
            }

            Assert.AreEqual(0f, s.GetGlow(0), 1e-6f);
            Assert.AreEqual(burn, s.GetBurn(0), 1e-6f);
            Assert.IsFalse(s.IsHot);
        }

        [Test]
        public void Pulse_SetsGlowAndAddsBurnOnce()
        {
            var s = new StickerHeatState(2);
            s.Pulse(1, 0.5f, Rates);
            Assert.AreEqual(0.5f, s.GetGlow(1), 1e-6f);
            Assert.AreEqual(0.075f, s.GetBurn(1), 1e-6f);
            Assert.AreEqual(0f, s.GetGlow(0), 1e-6f);
        }

        [Test]
        public void Clear_ResetsEverything()
        {
            var s = new StickerHeatState(1);
            s.Pulse(0, 1f, Rates);
            s.Clear();
            Assert.AreEqual(0f, s.GetGlow(0));
            Assert.AreEqual(0f, s.GetBurn(0));
            Assert.IsFalse(s.IsHot);
        }

        [Test]
        public void Falloff_IsLinearAndZeroOutside()
        {
            Assert.AreEqual(1f, StickerHitMath.Falloff(0f, 0.5f), 1e-6f);
            Assert.AreEqual(0.5f, StickerHitMath.Falloff(0.25f, 0.5f), 1e-6f);
            Assert.AreEqual(0f, StickerHitMath.Falloff(0.5f, 0.5f), 1e-6f);
            Assert.AreEqual(0f, StickerHitMath.Falloff(0.1f, 0f), 1e-6f);
        }
    }
}
