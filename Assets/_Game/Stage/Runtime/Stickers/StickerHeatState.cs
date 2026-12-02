using System;
using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>光り・焦げの進み方（<see cref="StickerLookSettings"/> から作る。テストでは直接作る）。</summary>
    public readonly struct StickerHeatRates
    {
        public readonly float GlowPerSecond;
        public readonly float CoolPerSecond;
        public readonly float BurnStartGlow;
        public readonly float BurnPerSecond;
        public readonly float PulseGlow;
        public readonly float PulseBurn;

        public StickerHeatRates(float glowPerSecond, float coolPerSecond, float burnStartGlow, float burnPerSecond, float pulseGlow, float pulseBurn)
        {
            GlowPerSecond = glowPerSecond;
            CoolPerSecond = coolPerSecond;
            BurnStartGlow = burnStartGlow;
            BurnPerSecond = burnPerSecond;
            PulseGlow = pulseGlow;
            PulseBurn = pulseBurn;
        }

        public static StickerHeatRates From(StickerLookSettings s)
        {
            if (s == null)
            {
                s = new StickerLookSettings();
            }

            return new StickerHeatRates(s.glowPerSecond, s.coolPerSecond, s.burnStartGlow, s.burnPerSecond, s.pulseGlow, s.pulseBurn);
        }
    }

    /// <summary>
    /// シール1枚ずつの光り（冷める）と焦げ（残る）。どちらも 0..1。メモリにだけ持つ（保存しない）。
    /// 当たり続けるスキルは <see cref="Sustain"/> でそのフレームの当たりを覚え、<see cref="Tick"/> でまとめて進める
    /// （赤レーザーの筋が何本同じシールに当たっても、一番強い当たり1つぶんしか進まない）。
    /// </summary>
    public sealed class StickerHeatState
    {
        private readonly float[] _glow;
        private readonly float[] _burn;
        private readonly float[] _sustain;
        private bool _anySustain;

        public StickerHeatState(int count)
        {
            Count = Mathf.Max(0, count);
            _glow = new float[Count];
            _burn = new float[Count];
            _sustain = new float[Count];
        }

        public int Count { get; }

        /// <summary>光っているシールか、このフレームの当たりを覚えているシールが1つでもあるか。</summary>
        public bool IsHot
        {
            get
            {
                if (_anySustain)
                {
                    return true;
                }

                for (var i = 0; i < Count; i++)
                {
                    if (_glow[i] > 0f)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public float GetGlow(int index) => Valid(index) ? _glow[index] : 0f;

        public float GetBurn(int index) => Valid(index) ? _burn[index] : 0f;

        /// <summary>このフレームの当たりを覚える（同じフレームに何度呼ばれても一番大きい値だけ残す）。</summary>
        public void Sustain(int index, float strength)
        {
            if (!Valid(index) || strength <= 0f)
            {
                return;
            }

            _sustain[index] = Mathf.Max(_sustain[index], Mathf.Min(1f, strength));
            _anySustain = true;
        }

        /// <summary>一回だけの当たり。すぐ光り、少し焦げる。</summary>
        public void Pulse(int index, float strength, in StickerHeatRates rates)
        {
            if (!Valid(index) || strength <= 0f)
            {
                return;
            }

            strength = Mathf.Min(1f, strength);
            _glow[index] = Mathf.Max(_glow[index], Mathf.Clamp01(rates.PulseGlow * strength));
            _burn[index] = Mathf.Min(1f, _burn[index] + rates.PulseBurn * strength);
        }

        /// <summary>覚えた当たりで光り・焦げを進め、当たっていないシールは冷ます。値が1つでも変われば true。</summary>
        public bool Tick(float deltaTime, in StickerHeatRates rates)
        {
            var changed = false;
            var dt = Mathf.Max(0f, deltaTime);
            for (var i = 0; i < Count; i++)
            {
                var s = _sustain[i];
                var glow = _glow[i];
                var burn = _burn[i];
                if (s > 0f)
                {
                    glow = Mathf.Min(1f, glow + rates.GlowPerSecond * dt * s);
                    if (glow >= rates.BurnStartGlow)
                    {
                        burn = Mathf.Min(1f, burn + rates.BurnPerSecond * dt * s);
                    }

                    _sustain[i] = 0f;
                }
                else
                {
                    glow = Mathf.Max(0f, glow - rates.CoolPerSecond * dt);
                }

                if (glow != _glow[i] || burn != _burn[i])
                {
                    changed = true;
                    _glow[i] = glow;
                    _burn[i] = burn;
                }
            }

            _anySustain = false;
            return changed;
        }

        public void Clear()
        {
            Array.Clear(_glow, 0, Count);
            Array.Clear(_burn, 0, Count);
            Array.Clear(_sustain, 0, Count);
            _anySustain = false;
        }

        private bool Valid(int index) => index >= 0 && index < Count;
    }

    public static class StickerHitMath
    {
        /// <summary>当たりの強さ（中心 1 → 半径で 0 の直線）。</summary>
        public static float Falloff(float distance, float radius)
        {
            if (radius <= 0f || distance >= radius)
            {
                return 0f;
            }

            return 1f - Mathf.Max(0f, distance) / radius;
        }
    }
}
