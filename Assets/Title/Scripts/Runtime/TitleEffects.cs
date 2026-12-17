using DDrive.Foundation.Handle;
using DDrive.Runtime.Audio;
using DDrive.Runtime.Vfx;
using MS2026.Fortress;
using UnityEngine;

namespace MS2026.Title
{
    /// <summary>タイトル画面の演出欄（<see cref="FortressEffect"/>）を鳴らす。</summary>
    internal static class TitleEffects
    {
        /// <returns>鳴らした効果音（途中で止めたいときに使う。鳴らさなかったら無効な値）。</returns>
        public static Handle<SeMarker> Play(FortressEffect effect, Vector3 position)
        {
            if (effect == null || effect.IsEmpty) return Handle<SeMarker>.Invalid;
            // D-Drive の起動役（DDriveRuntimeBootstrap）がこのシーンに無いと鳴らせない。警告を出し続けないよう、そのときは何もしない。
            if (effect.HasVfx && Vfx.IsBound) FortressEffectPlayer.SpawnVfx(effect, position, Quaternion.identity);
            return effect.HasSe && Audio.IsBound ? FortressEffectPlayer.PlaySound(effect, position) : Handle<SeMarker>.Invalid;
        }
    }
}
