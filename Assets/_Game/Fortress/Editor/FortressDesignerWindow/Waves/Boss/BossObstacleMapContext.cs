using System.Collections.Generic;
using MS2026.Fortress;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// ボスのページの地図が使う、ボス戦の配置と障害物の行き先の写し（描くたびに作り直す。ゲームと同じ計算 <see cref="BossFormationScene"/>・<see cref="BossObstaclePlan"/>）。
    /// Play 中で並び替えの後なら、ゲームが決めた配置と、動かす前の場所を使う。
    /// </summary>
    public sealed class BossObstacleMapContext
    {
        public BossDefinition Boss { get; private set; }

        public BossFormationLayout Layout { get; private set; }

        public List<BossFormationScene.Obstacle> Obstacles { get; private set; }

        public BossObstacleOutcome[] Outcomes { get; private set; }

        /// <summary>このステージの障害物に1つでも指定が付いているか（付いていれば自動で残さない）。</summary>
        public bool AnyRule { get; private set; }

        /// <summary>自動の置き場の場所（自動のときだけ。残す数だけ）。</summary>
        public Vector2[] AutoSlots { get; private set; }

        /// <summary>ゲームが決めた配置を写しているか（Play 中・並び替えの後）。</summary>
        public bool Live { get; private set; }

        /// <summary>レーザーの届く長さ（扇の半径）。</summary>
        public float LaserRange { get; private set; }

        /// <summary>Play 中（並び替えの後）の、4台の今の向き（席の番号, 向きの単位ベクトル）。それ以外は空。</summary>
        public List<(int seat, Vector2 direction)> LiveAims { get; private set; }

        public static BossObstacleMapContext Build(BossDefinition boss)
        {
            var live = Application.isPlaying && FortressBoss.HasLayout;
            var stage = live ? null : Object.FindFirstObjectByType<MS2026.Stages.StageLayout>();
            var range = BossFormationScene.LaserRange();
            var layout = live
                ? FortressBoss.Layout
                : BossFormationScene.ComputeLayout(boss, range, out _, out _, stage != null ? stage.cameraPreset : null);
            var aims = new List<(int, Vector2)>();
            if (live)
            {
                foreach (var turret in Object.FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
                {
                    if (turret != null && turret.playerIndex >= 0 && turret.playerIndex < 4)
                    {
                        aims.Add((turret.playerIndex, turret.AimDirection));
                    }
                }
            }

            var obstacles = BossFormationScene.CollectObstacles(layout.area, Original);
            var inputs = BossFormationScene.Inputs(obstacles);
            var anyRule = BossObstaclePlan.AnyRule(inputs);
            var shape = boss.formation ?? new BossFormationShape();
            var slots = new Vector2[anyRule ? 0 : shape.autoKeepCount];
            for (var i = 0; i < slots.Length; i++)
            {
                slots[i] = BossFormationMath.KeepPosition(i, layout.area, shape);
            }

            return new BossObstacleMapContext
            {
                Boss = boss,
                Layout = layout,
                Obstacles = obstacles,
                Outcomes = BossObstaclePlan.Plan(inputs, layout.area, shape),
                AnyRule = anyRule,
                AutoSlots = slots,
                Live = live,
                LaserRange = range,
                LiveAims = aims
            };
        }

        /// <summary>自動の置き場 slot 番目に入る障害物（無ければ −1）。</summary>
        public int ObstacleInSlot(int slot)
        {
            for (var i = 0; i < Outcomes.Length; i++)
            {
                if (Outcomes[i].fate == BossObstacleFate.KeepAuto && Outcomes[i].autoSlot == slot)
                {
                    return i;
                }
            }

            return -1;
        }

        public int IndexOf(Transform root) => root == null ? -1 : Obstacles.FindIndex(o => o.root == root);

        /// <summary>行き先の短い説明（「残す（自動の置き場1）」など）。</summary>
        public string FateLabel(int index)
        {
            var o = Outcomes[index];
            switch (o.fate)
            {
                case BossObstacleFate.KeepAuto:
                    return $"残す（自動の置き場{o.autoSlot + 1}）";
                case BossObstacleFate.KeepAtTarget:
                    return "残す（行き先へ動く）";
                case BossObstacleFate.Stay:
                    return "残す（その場）";
                case BossObstacleFate.Ignore:
                    return "動かさない";
                default:
                    return "画面の端へ逃がす";
            }
        }

        private static Vector3? Original(Transform t) => FortressBoss.TryGetOriginalPosition(t, out var p) ? p : (Vector3?)null;
    }
}
