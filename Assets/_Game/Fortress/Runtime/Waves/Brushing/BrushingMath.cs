using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 「にぎにぎ」（小刻みに握る）を1回ずつ数える（Unity に頼らない計算。テストあり）。
    /// 決まった高さではなく「山と谷」で数える（2026-12-16 ユーザー決定）:
    /// 直前の一番低い所（谷）から <see cref="riseAmount"/> 上がったら1回。次を数えるには、
    /// その後の一番高い所（山）から <see cref="fallAmount"/> 下がればよい。
    /// 強く握ったままの小さなにぎにぎも、軽い握りも同じように数えられる（決まった高さまで緩めなくてよい）。
    /// 小さくしすぎると、手のふるえやセンサーの値のゆれまで数えてしまう。
    /// </summary>
    public sealed class GripPulseCounter
    {
        /// <summary>谷からこれだけ上がったら「1回」。</summary>
        public float riseAmount = 0.15f;

        /// <summary>山からこれだけ下がったら、次の1回を数えられる。</summary>
        public float fallAmount = 0.1f;

        /// <summary>これより短い間隔の「1回」は数えない（センサーの跳ね返り対策）。</summary>
        public float minIntervalSeconds = 0.06f;

        // true = 上がるのを待っている（谷を覚える）。false = 1回数えた後、下がるのを待っている（山を覚える）。
        private bool _waitingForRise = true;
        private float _valley;
        private float _peak;
        private float _lastPulse = float.NegativeInfinity;

        public int Count { get; private set; }

        public void Reset()
        {
            _waitingForRise = true;
            _valley = 0f;
            _peak = 0f;
            _lastPulse = float.NegativeInfinity;
            Count = 0;
        }

        /// <summary>今の握りの値（0〜1）と時刻を入れる。新しく1回数えたら true。</summary>
        public bool Feed(float grip, float time)
        {
            if (!_waitingForRise)
            {
                if (grip > _peak)
                {
                    _peak = grip;
                }
                else if (_peak - grip >= fallAmount)
                {
                    _waitingForRise = true;
                    _valley = grip;
                }

                return false;
            }

            if (grip < _valley)
            {
                _valley = grip;
                return false;
            }

            if (grip - _valley < riseAmount)
            {
                return false;
            }

            _waitingForRise = false;
            _peak = grip;
            if (time - _lastPulse < minIntervalSeconds)
            {
                return false;
            }

            _lastPulse = time;
            Count++;
            return true;
        }
    }

    /// <summary>歯みがきタイムの計算（Unity に頼らない計算。テストあり）。</summary>
    public static class BrushingMath
    {
        /// <summary>きれい度（0〜1）。</summary>
        public static float Clean01(int pulses, int required) => required <= 0 ? 1f : Mathf.Clamp01((float)pulses / required);

        /// <summary>
        /// ごほうび: きれい度 × healFraction × 最大HP をまず回復に使い、満タンからあふれた分をコーティング（最大 coatingFraction × 最大HP）にする。
        /// </summary>
        public static void Reward(float clean01, float maxHealth, float currentHealth, float healFraction, float coatingFraction,
            out float heal, out float coating)
        {
            var total = Mathf.Clamp01(clean01) * Mathf.Max(0f, healFraction) * Mathf.Max(0f, maxHealth);
            heal = Mathf.Clamp(total, 0f, Mathf.Max(0f, maxHealth - currentHealth));
            coating = Mathf.Min(total - heal, Mathf.Max(0f, coatingFraction) * Mathf.Max(0f, maxHealth));
        }

        /// <summary>
        /// 「シンクロ」: mask のプレイヤー（2人以上）が全員、now から window 秒以内に1回ずつ握ったか。
        /// lastPulseTime[p] は p が最後に1回数えられた時刻（まだなら −∞）。
        /// </summary>
        public static bool IsSync(float[] lastPulseTime, int mask, float now, float window)
        {
            var members = 0;
            for (var p = 0; p < lastPulseTime.Length; p++)
            {
                if ((mask & (1 << p)) == 0)
                {
                    continue;
                }

                members++;
                if (now - lastPulseTime[p] > window)
                {
                    return false;
                }
            }

            return members >= 2;
        }
    }
}
