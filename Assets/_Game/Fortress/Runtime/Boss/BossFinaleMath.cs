using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>とどめの段階（<see cref="FortressBoss.FinaleStage"/>）。</summary>
    public enum BossFinaleStage
    {
        /// <summary>とどめの外。</summary>
        None = 0,

        /// <summary>「全員で握れ！」4色のゲージを溜めている。</summary>
        Gauges = 1,

        /// <summary>4本のレーザーが1点に集まり、太い1本がボスへ伸びている（カメラはゆっくりボスへ寄る）。</summary>
        Merge = 2,

        /// <summary>当たった瞬間の止め（ヒットストップ・光の点滅）。</summary>
        Stop = 3,

        /// <summary>スローでボスの体に小さな爆発が続き、大爆発して光る泡になる。その後しばらく泡を見せている間も、この段階のまま。</summary>
        Slow = 4,

        /// <summary>カメラが4人とコアを映す絵へ戻っている。</summary>
        Return = 5,

        /// <summary>4人とコアを映したまま見せている。</summary>
        Hold = 6,

        /// <summary>終わった（試合のクリアへ）。</summary>
        Done = 7
    }

    /// <summary>
    /// とどめの計算（Unity の物を使わない。テストあり。2026-11-25 見本 E → 2026-12-13 見本ページの ②B・③A）。
    /// ゲージ: 握った人だけ溜まり、いちばん強く握ると <see cref="BossDefinition.gaugeFullGripSeconds"/> で満タン（gaugeAutoFill がオンなら、握らなくても <see cref="BossDefinition.gaugeMaxSeconds"/> で満タン）。
    /// 流れ（集まり始めてからの実時間）: 細いビームが集まる → 光の玉が溜まる（暗くなり、カメラがゆっくり寄る）→ 一瞬すべて止まる →
    /// ドン（極太のビーム、カメラが一気にボスへ）→ 当たって止め → スローで小さな爆発が続く → 大爆発して光る泡 → 泡を見せる → 4人へ戻る → 見せる → 終わり。
    /// </summary>
    public static class BossFinaleMath
    {
        /// <summary>4人の細いビームが前の1点に集まり切る時刻。</summary>
        public const float ConvergeSeconds = 0.4f;

        /// <summary>光の玉が溜まり終わる時刻（ここから一瞬すべて止まる）。</summary>
        public const float ChargeEnd = 1.6f;

        /// <summary>止まっていたのが終わり、極太のビームを撃つ時刻（ドン）。</summary>
        public const float BangTime = 1.78f;

        /// <summary>当たってから大爆発するまでの実時間（止め＋スロー）。</summary>
        public static float BurstAfterHit(BossDefinition def) => Mathf.Max(0f, def.finaleHitStopSeconds) + Mathf.Max(0f, def.finaleSlowSeconds);

        /// <summary>当たってから k 番目（0 から）の小さな爆発の実時間。</summary>
        public static float ChainAfterHit(BossDefinition def, int k) => Mathf.Max(0f, def.finaleHitStopSeconds) + k * Mathf.Max(0.01f, def.finaleChainInterval);

        /// <summary>ゲージ（0〜1）を通信用の1バイトにする（2026-12-17: Host のゲージを全員の PC へ配る）。満タンは必ず 255。</summary>
        public static byte EncodeGauge(float gauge01) => (byte)Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(gauge01) * 255f + 0.0001f), 0, 255);

        /// <summary>通信の1バイトをゲージに戻す。255 は必ず 1（満タン）なので、届いた側でも「全員そろった」が同じに決まる。</summary>
        public static float DecodeGauge(byte value) => value >= 255 ? 1f : value / 255f;

        /// <summary>握りの強さ grip01（0〜1）のときに、1秒で溜まるゲージの量（満タン = 1）。</summary>
        public static float GaugeRate(float grip01, float maxSeconds, float fullGripSeconds, bool autoFill = true)
        {
            if (!autoFill)
            {
                // 握った人だけ溜まる（強く握るほど速い）。
                return Mathf.Clamp01(grip01) / Mathf.Max(0.05f, fullGripSeconds);
            }

            var slow = 1f / Mathf.Max(0.1f, maxSeconds);
            var fast = 1f / Mathf.Max(0.05f, Mathf.Min(fullGripSeconds, maxSeconds));
            return Mathf.Lerp(slow, fast, Mathf.Clamp01(grip01));
        }

        /// <summary>集まり始めてから t 秒の段階。</summary>
        public static BossFinaleStage StageAt(float t, BossDefinition def)
        {
            if (t < 0f)
            {
                return BossFinaleStage.Gauges;
            }

            var hit = BossDefinition.MergeToHitSeconds;
            if (t < hit)
            {
                return BossFinaleStage.Merge;
            }

            var stopEnd = hit + Mathf.Max(0f, def.finaleHitStopSeconds);
            if (t < stopEnd)
            {
                return BossFinaleStage.Stop;
            }

            var slowEnd = stopEnd + Mathf.Max(0f, def.finaleSlowSeconds) + Mathf.Max(0f, def.finaleAfterBurstSeconds);
            if (t < slowEnd)
            {
                return BossFinaleStage.Slow;
            }

            var returnEnd = slowEnd + Mathf.Max(0f, def.finaleReturnSeconds);
            if (t < returnEnd)
            {
                return BossFinaleStage.Return;
            }

            return t < returnEnd + Mathf.Max(0f, def.finaleHoldSeconds) ? BossFinaleStage.Hold : BossFinaleStage.Done;
        }

        /// <summary>集まり始めてから t 秒のゲームの速さ（溜め終わりの一瞬と当たった瞬間は 0、スローは決めた速さ、その後 0.3 秒でなめらかに 1 へ）。</summary>
        public static float TimeScaleAt(float t, BossDefinition def)
        {
            var hit = BossDefinition.MergeToHitSeconds;
            var stopEnd = hit + Mathf.Max(0f, def.finaleHitStopSeconds);
            var slowEnd = stopEnd + Mathf.Max(0f, def.finaleSlowSeconds);
            if (t >= ChargeEnd && t < BangTime)
            {
                return 0f;
            }

            if (t < hit)
            {
                return 1f;
            }

            if (t < stopEnd)
            {
                return 0f;
            }

            var slow = Mathf.Clamp(def.finaleSlowScale, 0.01f, 1f);
            if (t < slowEnd)
            {
                return slow;
            }

            return Mathf.Lerp(slow, 1f, Mathf.Clamp01((t - slowEnd) / 0.3f));
        }

        /// <summary>
        /// 当たってから t 秒の光（正 = 白、負 = 暗）。白→暗→白と短く点滅して消える（桜井さんの原則: 白一色でなく明暗を交互に、寄っているので弱め）。
        /// </summary>
        public static float FlashAt(float sinceHit, float strength)
        {
            if (sinceHit < 0f || sinceHit > 0.34f)
            {
                return 0f;
            }

            var v = sinceHit < 0.06f ? 1f : sinceHit < 0.12f ? -0.6f : sinceHit < 0.18f ? 0.7f : -0.4f * (1f - (sinceHit - 0.18f) / 0.16f);
            return v * Mathf.Clamp01(strength);
        }

        /// <summary>当たってから t 秒の、画面のまわりの暗さ（止めとスローの間だけ。戻り始めたら消える）。</summary>
        public static float DimAt(float sinceHit, BossDefinition def)
        {
            if (sinceHit < 0f)
            {
                return 0f;
            }

            var end = Mathf.Max(0f, def.finaleHitStopSeconds) + Mathf.Max(0f, def.finaleSlowSeconds);
            return sinceHit < end ? 0.45f : Mathf.Max(0f, 0.45f * (1f - (sinceHit - end) / 0.5f));
        }

        /// <summary>光の玉が溜まっている間の、画面のまわりの暗さ（溜め始めから濃くなり、撃ったら 0.3 秒で消える）。</summary>
        public static float ChargeDimAt(float t)
        {
            if (t < ConvergeSeconds)
            {
                return 0f;
            }

            if (t < BangTime)
            {
                return 0.45f * Mathf.Clamp01((t - ConvergeSeconds) / 0.6f);
            }

            return Mathf.Max(0f, 0.45f * (1f - (t - BangTime) / 0.3f));
        }

        /// <summary>カメラがボスへ一気に寄り始める時刻（集まり始めてから。撃った瞬間）。</summary>
        public static float ZoomInStart => BangTime;

        /// <summary>カメラがボスへ寄る秒数（当たる少し後まで）。</summary>
        public const float ZoomInSeconds = 0.15f;
    }
}
