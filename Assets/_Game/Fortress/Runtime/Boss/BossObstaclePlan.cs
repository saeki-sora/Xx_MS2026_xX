using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>ボス戦で、障害物1つがどうなるか（<see cref="BossObstaclePlan"/> の答え）。</summary>
    public enum BossObstacleFate
    {
        /// <summary>画面の上下の端の外へ逃がす。</summary>
        Escape = 0,

        /// <summary>自動の置き場へ動かして残す（ステージに指定が1つも無いとき）。</summary>
        KeepAuto = 1,

        /// <summary>指定の行き先へ動かして残す。</summary>
        KeepAtTarget = 2,

        /// <summary>その場に残す（指定で「残す」、行き先なし）。</summary>
        Stay = 3,

        /// <summary>何もしない（指定で「何もしない」）。</summary>
        Ignore = 4
    }

    /// <summary>障害物1つの、計算に使う情報。</summary>
    public struct BossObstacleInput
    {
        /// <summary>元の場所（ボス戦で動かす前）。</summary>
        public Vector2 position;

        /// <summary>大きさ（逃がすとき、これだけ余分に外へ出す）。</summary>
        public float radius;

        /// <summary>「ボス戦での障害物の扱い」が付いているか。</summary>
        public bool hasRule;

        public BossObstacleMode mode;

        /// <summary>残すときの行き先があるか。</summary>
        public bool hasTarget;

        public Vector2 target;
    }

    /// <summary>障害物1つの行き先。</summary>
    public struct BossObstacleOutcome
    {
        public BossObstacleFate fate;

        /// <summary>行き先（その場に残す・何もしないときは元の場所）。</summary>
        public Vector2 to;

        /// <summary>自動の置き場の番号（<see cref="BossObstacleFate.KeepAuto"/> のときだけ。ほかは −1）。</summary>
        public int autoSlot;

        public bool Kept => fate == BossObstacleFate.KeepAuto || fate == BossObstacleFate.KeepAtTarget || fate == BossObstacleFate.Stay;
    }

    /// <summary>
    /// ボス戦の障害物の行き先の計算（Unity の物を使わない。テストあり。2026-12-01 ゲームと敵ウェーブ タブの地図で同じ計算を使うため切り出し）。
    /// ステージのどの障害物にも指定が無ければ、自動の置き場（<see cref="BossFormationMath.KeepPosition"/>）に近い物から
    /// <see cref="BossFormationShape.autoKeepCount"/> 個を残し、残りを端へ逃がす。1つでも指定があれば、指定の無い物は逃がす。
    /// </summary>
    public static class BossObstaclePlan
    {
        /// <summary>1つでも指定が付いているか（付いていれば自動で残すのをやめる）。</summary>
        public static bool AnyRule(IReadOnlyList<BossObstacleInput> obstacles)
        {
            for (var i = 0; i < obstacles.Count; i++)
            {
                if (obstacles[i].hasRule)
                {
                    return true;
                }
            }

            return false;
        }

        public static BossObstacleOutcome[] Plan(IReadOnlyList<BossObstacleInput> obstacles, Rect area, BossFormationShape shape)
        {
            shape ??= new BossFormationShape();
            var result = new BossObstacleOutcome[obstacles.Count];
            var kept = new bool[obstacles.Count];
            if (!AnyRule(obstacles))
            {
                // 自動: 置き場ごとに、まだ残していない物のうち一番近い物を残す。
                for (var slot = 0; slot < Mathf.Min(shape.autoKeepCount, obstacles.Count); slot++)
                {
                    var spot = BossFormationMath.KeepPosition(slot, area, shape);
                    var best = -1;
                    var bestDistance = float.MaxValue;
                    for (var i = 0; i < obstacles.Count; i++)
                    {
                        if (kept[i])
                        {
                            continue;
                        }

                        var d = Vector2.Distance(obstacles[i].position, spot);
                        if (d < bestDistance)
                        {
                            bestDistance = d;
                            best = i;
                        }
                    }

                    if (best >= 0)
                    {
                        kept[best] = true;
                        result[best] = new BossObstacleOutcome { fate = BossObstacleFate.KeepAuto, to = spot, autoSlot = slot };
                    }
                }
            }

            for (var i = 0; i < obstacles.Count; i++)
            {
                if (kept[i])
                {
                    continue;
                }

                var o = obstacles[i];
                if (o.hasRule && o.mode == BossObstacleMode.Ignore)
                {
                    result[i] = new BossObstacleOutcome { fate = BossObstacleFate.Ignore, to = o.position, autoSlot = -1 };
                }
                else if (o.hasRule && o.mode == BossObstacleMode.Keep)
                {
                    result[i] = o.hasTarget
                        ? new BossObstacleOutcome { fate = BossObstacleFate.KeepAtTarget, to = o.target, autoSlot = -1 }
                        : new BossObstacleOutcome { fate = BossObstacleFate.Stay, to = o.position, autoSlot = -1 };
                }
                else
                {
                    var to = BossFormationMath.EscapePosition(o.position, area, o.radius, shape.escapeMargin);
                    result[i] = new BossObstacleOutcome { fate = BossObstacleFate.Escape, to = to, autoSlot = -1 };
                }
            }

            return result;
        }
    }
}
