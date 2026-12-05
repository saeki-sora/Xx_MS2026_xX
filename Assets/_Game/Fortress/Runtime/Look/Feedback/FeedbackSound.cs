using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>演出の効果音を鳴らす（<see cref="FortressEffectPlayer"/> に、音の高さを変える機能を足しただけ）。</summary>
    public static class FeedbackSound
    {
        /// <summary>
        /// 効果音を鳴らす。<paramref name="player"/> は「誰の事か」（欄の「鳴らすPC」の判断に使う。分からなければ -1）。
        /// <paramref name="pitch"/> が 1 以外なら音の高さを変える。
        /// </summary>
        public static void Play(FortressEffect effect, int player = -1, float pitch = 1f)
        {
            if (effect == null || !effect.HasSe)
            {
                return;
            }

            var handle = FortressEffectPlayer.PlaySound(effect, Vector3.zero, player);
            if (Mathf.Abs(pitch - 1f) > 0.001f)
            {
                FortressAudioMix.SetSeLevel(handle, effect.se, effect.volumeScale, effect.isVoice, 1f, pitch);
            }
        }

        /// <summary>エフェクトと効果音の両方を出す（エフェクトはその場所に）。</summary>
        public static void PlayAt(FortressEffect effect, Vector3 position, int player = -1)
        {
            if (effect != null && !effect.IsEmpty)
            {
                FortressEffectPlayer.PlayOnce(effect, position, Quaternion.identity, player);
            }
        }
    }
}
