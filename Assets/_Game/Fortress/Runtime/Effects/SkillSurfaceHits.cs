using System;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>スキルの当たり方。</summary>
    public enum SkillSurfaceHitKind
    {
        /// <summary>毎フレーム当たり続ける（赤の極太レーザー）。</summary>
        Sustained,

        /// <summary>一回だけ当たる（黄色のリコシェアローがはね返った点）。</summary>
        Pulse
    }

    /// <summary>スキルが壁・障害物に当たった1点（ワールドの XY）。</summary>
    public readonly struct SkillSurfaceHit
    {
        public readonly Vector2 Point;
        public readonly SkillSurfaceHitKind Kind;
        public readonly int PlayerIndex;

        public SkillSurfaceHit(Vector2 point, SkillSurfaceHitKind kind, int playerIndex)
        {
            Point = point;
            Kind = kind;
            PlayerIndex = playerIndex;
        }
    }

    /// <summary>
    /// スキルが壁・障害物に当たった点を流すだけの知らせ口（障害物のシールが聞いて、光る・焦げる）。
    /// 通信しない（各 PC の中だけで流れる。どの PC でもスキルの見た目の処理から報告する）。
    /// ふだんの砲台のレーザーは報告しない（シールが反応するのはスキルだけ）。
    /// スキル（RedSkill のアセンブリ・Fortress）と聞く側（Stage のアセンブリ）がお互いを参照しなくて済むよう、両方が参照する Fortress に置く。
    /// </summary>
    public static class SkillSurfaceHits
    {
        /// <summary>当たった点が報告されたとき。</summary>
        public static event Action<SkillSurfaceHit> Hit;

        public static void Report(Vector2 point, SkillSurfaceHitKind kind, int playerIndex)
        {
            Hit?.Invoke(new SkillSurfaceHit(point, kind, playerIndex));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Hit = null;
        }
    }
}
