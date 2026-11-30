using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 要塞デザイナーの時間の帯で、棒をドラッグしたときの値の計算（テストあり）。
    /// 押しただけの小さなぶれでは値を変えない。動かした量を 0.5 秒ごとに丸めて足す（元の値は丸めない＝1.3 は 1.8・2.3… と動く）。
    /// </summary>
    public static class WaveTimeDrag
    {
        /// <summary>これより小さい動きは「押しただけ」。</summary>
        public const float DeadZonePixels = 6f;

        public const float Step = 0.5f;

        public static bool Moved(float dxPixels) => Mathf.Abs(dxPixels) >= DeadZonePixels;

        /// <param name="startValue">つかんだときの値（秒）。</param>
        /// <param name="dxPixels">つかんだ所からの横の動き（px）。</param>
        /// <param name="secondsPerPixel">つかんだときの目盛り（ドラッグ中は変えない）。</param>
        public static float Value(float startValue, float dxPixels, float secondsPerPixel)
        {
            if (!Moved(dxPixels))
            {
                return startValue;
            }

            var delta = Mathf.Round(dxPixels * secondsPerPixel / Step) * Step;
            return Mathf.Max(0f, startValue + delta);
        }
    }
}
