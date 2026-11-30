using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>砲台の席（要塞デザイナーの地図・席ごとの負担で使う）。</summary>
    public readonly struct WaveSeat
    {
        public readonly int PlayerIndex;
        public readonly Vector2 Position;
        public readonly string Name;

        public WaveSeat(int playerIndex, Vector2 position, string name)
        {
            PlayerIndex = playerIndex;
            Position = position;
            Name = name;
        }
    }

    /// <summary>
    /// 要塞デザイナーの「敵ウェーブ」の地図の計算（Unity の画面に頼らない。テストあり）。
    /// 遊ぶ面はワールドの XY。角度は +X を 0° とした反時計回り。地図の画面は下向きが +y。
    /// </summary>
    public static class WaveMapLayout
    {
        private static readonly string[] Names = { "右", "右上", "上", "左上", "左", "左下", "下", "右下" };
        private static readonly string[] Arrows = { "→", "↗", "↑", "↖", "←", "↙", "↓", "↘" };

        /// <summary>コアから見た角度（0〜360°、+X が 0、反時計回り）。</summary>
        public static float AngleDeg(Vector2 fromCore)
        {
            var angle = Mathf.Atan2(fromCore.y, fromCore.x) * Mathf.Rad2Deg;
            return angle < 0f ? angle + 360f : angle;
        }

        /// <summary>8方向の名前（「右」「右上」…）。長さがほぼ 0 なら「中央」。</summary>
        public static string DirectionName(Vector2 fromCore) => fromCore.sqrMagnitude < 1e-6f ? "中央" : Names[Octant(fromCore)];

        /// <summary>8方向の矢印（→ ↗ ↑ …）。長さがほぼ 0 なら「・」。</summary>
        public static string DirectionArrow(Vector2 fromCore) => fromCore.sqrMagnitude < 1e-6f ? "・" : Arrows[Octant(fromCore)];

        private static int Octant(Vector2 fromCore) => Mathf.RoundToInt(AngleDeg(fromCore) / 45f) % 8;

        /// <summary>一番遠い点 × margin が radiusPixels に収まる倍率。点が無い・全部コアと同じなら radiusPixels / 10。</summary>
        public static float FitScale(Vector2 core, IEnumerable<Vector2> points, float radiusPixels, float margin = 1.12f)
        {
            var farthest = 0f;
            if (points != null)
            {
                foreach (var point in points)
                {
                    farthest = Mathf.Max(farthest, (point - core).magnitude);
                }
            }

            return farthest < 1e-3f ? radiusPixels / 10f : radiusPixels / (farthest * margin);
        }

        /// <summary>ワールドの XY → 地図の画面の位置。</summary>
        public static Vector2 ToMap(Vector2 world, Vector2 core, float scale, Vector2 mapCenter) =>
            new Vector2(mapCenter.x + (world.x - core.x) * scale, mapCenter.y - (world.y - core.y) * scale);

        /// <summary>地図の画面の位置 → ワールドの XY（<see cref="ToMap"/> の逆）。</summary>
        public static Vector2 ToWorld(Vector2 map, Vector2 core, float scale, Vector2 mapCenter) =>
            new Vector2(core.x + (map.x - mapCenter.x) / scale, core.y - (map.y - mapCenter.y) / scale);

        /// <summary>
        /// 砲台から席を作る（playerIndex の順）。4席で全部が上下左右（±20°以内）なら「上の席」…、それ以外は「P1の席」…。
        /// </summary>
        public static List<WaveSeat> Seats(Vector2 core, IReadOnlyList<(int playerIndex, Vector2 position)> turrets)
        {
            var sorted = new List<(int playerIndex, Vector2 position)>();
            if (turrets != null)
            {
                sorted.AddRange(turrets);
            }

            sorted.Sort((a, b) => a.playerIndex.CompareTo(b.playerIndex));
            var sideNames = sorted.Count == 4 ? new string[4] : null;
            if (sideNames != null)
            {
                var used = new bool[4];
                for (var i = 0; i < 4 && sideNames != null; i++)
                {
                    var angle = AngleDeg(sorted[i].position - core);
                    var side = Mathf.RoundToInt(angle / 90f) % 4; // 0 右, 1 上, 2 左, 3 下
                    var off = Mathf.Abs(Mathf.DeltaAngle(angle, side * 90f));
                    if (off > 20f || used[side] || (sorted[i].position - core).sqrMagnitude < 1e-6f)
                    {
                        sideNames = null;
                        break;
                    }

                    used[side] = true;
                    sideNames[i] = side == 0 ? "右の席" : side == 1 ? "上の席" : side == 2 ? "左の席" : "下の席";
                }
            }

            var seats = new List<WaveSeat>(sorted.Count);
            for (var i = 0; i < sorted.Count; i++)
            {
                var name = sideNames != null ? sideNames[i] : $"P{sorted[i].playerIndex + 1}の席";
                seats.Add(new WaveSeat(sorted[i].playerIndex, sorted[i].position, name));
            }

            return seats;
        }
    }
}
