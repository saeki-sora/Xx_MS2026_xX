using System;
using System.Collections.Generic;
using MS2026.Fortress.Cameras;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボス戦の配置を、開いているシーンから作る（ゲームの <see cref="BossWaveRunner"/> と、敵ウェーブ タブのボスのページの地図が同じ物を使う。2026-12-01）。
    /// Play 中でなくても動く（カメラの係・道案内は Play 中は今の物、そうでなければシーンから探す）。
    /// </summary>
    public static class BossFormationScene
    {
        /// <summary>ボス戦で動かす候補の障害物1つ。</summary>
        public struct Obstacle
        {
            /// <summary>動かす物（壊せる障害物ならその親）。</summary>
            public Transform root;

            /// <summary>付いている「ボス戦での障害物の扱い」（無ければ null）。</summary>
            public BossObstacleRule rule;

            public BossObstacleInput input;

            /// <summary>当たり判定の箱の大きさ（幅・高さ。地図に形を描くのに使う）。</summary>
            public Vector2 size;
        }

        /// <summary>
        /// 配置を作る。view・aspect は計算に使ったカメラの視点（全員同じ引きの画面を作るのに使う）。
        /// ステージに目印（<see cref="BossFormationMarkers"/>）があればそちらが優先。
        /// presetWhenNoRig はカメラの係が無いとき（エディタでステージのシーンだけ開いているとき）に使う視点（ステージの「配置の目印」の視点など）。
        /// </summary>
        public static BossFormationLayout ComputeLayout(BossDefinition def, float laserRange, out CameraViewSettings view, out float aspect,
            CameraViewPreset presetWhenNoRig = null)
        {
            var rig = FortressCameraRig.Active != null ? FortressCameraRig.Active : UnityEngine.Object.FindFirstObjectByType<FortressCameraRig>();
            view = rig != null ? rig.PresetView(ViewerIndex.Overview)
                : presetWhenNoRig != null ? presetWhenNoRig.GetView(ViewerIndex.Overview)
                : CameraViewSettings.Default;
            view.rollDegrees = 0f; // ボスは画面の右から来る（ワールドの +X が画面の右）
            aspect = rig != null ? rig.Aspect : 16f / 9f;
            var area = BossFormationMath.IntersectOr(CameraViewArea.VisibleRect(view, aspect), NavigationArea());
            var layout = BossFormationMath.Compute(area, def.formation, def.bodyRadius01, def.bobAmount01, laserRange, def.FrontExtent, def.BackExtent);
            var markers = BossFormationMarkers.Find();
            return markers != null ? markers.Apply(layout) : layout;
        }

        /// <summary>レーザーの届く距離（砲台が無ければ 20 m）。</summary>
        public static float LaserRange()
        {
            foreach (var turret in UnityEngine.Object.FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret != null && turret.tuning != null)
                {
                    return turret.tuning.range;
                }
            }

            return 20f;
        }

        /// <summary>
        /// ボス戦で動かす候補の障害物（道をふさぐ物のうち、遊べる範囲の中にある物。ステージのふちの壁などは入れない）。
        /// originalOf はボス戦で動かす前の場所（動かしていなければ null を返す）。選ぶのも計算も元の場所で行う。
        /// </summary>
        public static List<Obstacle> CollectObstacles(Rect area, Func<Transform, Vector3?> originalOf = null)
        {
            var result = new List<Obstacle>();
            var grown = new Rect(area.xMin - 2f, area.yMin - 2f, area.width + 4f, area.height + 4f);
            foreach (var obstacle in NavigationObstacle.FindAll())
            {
                if (obstacle == null || !obstacle.isActiveAndEnabled || obstacle.mode != NavigationObstacleMode.Block)
                {
                    continue;
                }

                var destructible = obstacle.GetComponentInParent<DestructibleObstacle>();
                var root = destructible != null ? destructible.transform : obstacle.transform;
                if (result.Exists(o => o.root == root))
                {
                    continue;
                }

                var p = (Vector2)(originalOf?.Invoke(root) ?? root.position);
                var radius = ObjectRadius(root);
                if (!grown.Contains(p) || radius > area.height * 0.3f)
                {
                    continue;
                }

                var rule = FindRule(root);
                var target = rule != null ? rule.keepTarget : null;
                result.Add(new Obstacle
                {
                    root = root,
                    rule = rule,
                    size = ObjectSize(root),
                    input = new BossObstacleInput
                    {
                        position = p,
                        radius = radius,
                        hasRule = rule != null,
                        mode = rule != null ? rule.mode : BossObstacleMode.Escape,
                        hasTarget = target != null,
                        target = target != null ? (Vector2)target.position : p
                    }
                });
            }

            return result;
        }

        /// <summary>候補の計算用の情報だけを並べる。</summary>
        public static BossObstacleInput[] Inputs(List<Obstacle> obstacles)
        {
            var inputs = new BossObstacleInput[obstacles.Count];
            for (var i = 0; i < inputs.Length; i++)
            {
                inputs[i] = obstacles[i].input;
            }

            return inputs;
        }

        public static BossObstacleRule FindRule(Transform root)
        {
            var rule = root.GetComponentInChildren<BossObstacleRule>(true);
            return rule != null ? rule : root.GetComponentInParent<BossObstacleRule>();
        }

        /// <summary>当たり判定の箱の大きさ（幅・高さ。無ければ 1 m 四方）。</summary>
        public static Vector2 ObjectSize(Transform root)
        {
            var any = false;
            var bounds = new Bounds(root.position, Vector3.one);
            foreach (var collider in root.GetComponentsInChildren<Collider2D>())
            {
                if (!any)
                {
                    bounds = collider.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(collider.bounds);
                }
            }

            return new Vector2(Mathf.Max(0.5f, bounds.size.x), Mathf.Max(0.5f, bounds.size.y));
        }

        public static float ObjectRadius(Transform root)
        {
            var radius = 0.5f;
            foreach (var collider in root.GetComponentsInChildren<Collider2D>())
            {
                var e = collider.bounds.extents;
                radius = Mathf.Max(radius, Mathf.Max(e.x, e.y));
            }

            return radius;
        }

        private static Rect NavigationArea()
        {
            var field = EnemyNavigation.Current as NavigationField;
            if (field == null && !Application.isPlaying)
            {
                field = UnityEngine.Object.FindFirstObjectByType<NavigationField>();
            }

            if (field != null)
            {
                var size = field.areaSize - new Vector2(2f, 2f);
                return new Rect(field.areaCenter - size * 0.5f, size);
            }

            return new Rect(-1000f, -1000f, 2000f, 2000f);
        }
    }
}
