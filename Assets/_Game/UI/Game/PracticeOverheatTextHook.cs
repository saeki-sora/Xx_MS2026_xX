using System;
using MS2026.HowToPlay;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI.Game
{
    /// <summary>
    /// 研修の画面（<see cref="PracticeScreen"/>）の「OVERHEAT」の文字を、ゲームの HUD と同じ灼けた文字（<see cref="HudOverheatText"/>）にする係（2026-12-16）。
    /// 研修の画面からは HUD の部品が見えない（参照の向きが逆）ので、ここから <see cref="PracticeScreen.OverheatTextDecorator"/> に入れておく。
    /// ・場所は研修の画面が自分の砲台の上に動かすので、HUD の「自分の砲台に付いていく」は使わない
    /// ・熱は HUD の値（local.heat）ではなく、研修の画面が渡す自分の砲台の熱を読む
    /// </summary>
    internal static class PracticeOverheatTextHook
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            PracticeScreen.OverheatTextDecorator = Decorate;
        }

        private static void Decorate(Text label, Func<float> heat01)
        {
            if (label == null)
            {
                return;
            }

            label.color = Color.white; // 色は HudOverheatText が付ける（透明度だけ使う）。
            var fx = label.gameObject.AddComponent<HudOverheatText>();
            fx.followLocalTurret = false;
            fx.heatSource = heat01;
        }
    }
}
