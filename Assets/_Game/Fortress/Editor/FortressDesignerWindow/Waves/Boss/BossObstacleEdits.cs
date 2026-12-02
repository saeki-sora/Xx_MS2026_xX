using MS2026.Fortress;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// ボスのページの地図からの書き換え（どれも Ctrl+Z で戻る）。
    /// ステージの障害物に付ける「ボス戦での障害物の扱い」（<see cref="BossObstacleRule"/>）と、その行き先の目印を直す。
    /// Play 中は直した後にゲームへ並べ直しを頼む（<see cref="FortressBoss.RequestObstacleReplan"/>）。
    /// </summary>
    public static class BossObstacleEdits
    {
        /// <summary>行き先の目印をまとめて入れる、ステージのシーンのいちばん上の物の名前。</summary>
        public const string TargetHolderName = "[Boss] 障害物の行き先";

        private static int _group = -1;

        /// <summary>ドラッグを始めた（離すまでを Ctrl+Z 1回にまとめる）。</summary>
        public static void BeginDrag(string undoName)
        {
            Undo.IncrementCurrentGroup();
            _group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(undoName);
        }

        public static void EndDrag()
        {
            if (_group >= 0)
            {
                Undo.CollapseUndoOperations(_group);
            }

            _group = -1;
        }

        /// <summary>残す物の行き先を world へ（目印が無ければ作る。ステージごと）。</summary>
        public static void MoveTarget(BossObstacleMapContext ctx, int index, Vector2 world)
        {
            var obstacle = ctx.Obstacles[index];
            var rule = obstacle.rule != null ? obstacle.rule : BossFormationScene.FindRule(obstacle.root);
            if (rule == null)
            {
                return;
            }

            var target = rule.keepTarget;
            if (target == null)
            {
                target = CreateTarget(obstacle.root, world);
                Undo.RecordObject(rule, "ボス戦の障害物の行き先を決める");
                rule.keepTarget = target;
                EditorUtility.SetDirty(rule);
            }
            else
            {
                Undo.RecordObject(target, "ボス戦の障害物の行き先を動かす");
                target.position = new Vector3(world.x, world.y, target.position.z);
            }

            Replan();
        }

        /// <summary>
        /// 障害物 index の扱いを決める。自動のステージで初めて指定を付けるときは、今自動で残している物にも「残す」を付けて、
        /// 見た目が急に変わらないようにする（付けていない物は逃げる、の決まりのため）。答えはお知らせの文（無ければ null）。
        /// </summary>
        public static string SetMode(BossObstacleMapContext ctx, int index, BossObstacleMode mode, bool keepAtCurrentDestination)
        {
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("ボス戦の障害物の扱いを変える");
            string notice = null;
            if (!ctx.AnyRule)
            {
                var converted = PinAutoKept(ctx, index);
                notice = converted > 0
                    ? $"このステージを「障害物ごとの指定」に切り替えました（自動で残していた {converted} 個にも「残す」を付けました。指定の無い物は端へ逃げます）。"
                    : "このステージを「障害物ごとの指定」に切り替えました（指定の無い物は端へ逃げます）。";
            }

            var obstacle = ctx.Obstacles[index];
            var rule = EnsureRule(obstacle.root, obstacle.rule);
            rule.mode = mode;
            if (mode == BossObstacleMode.Keep && keepAtCurrentDestination)
            {
                var to = ctx.Outcomes[index].fate == BossObstacleFate.KeepAuto || ctx.Outcomes[index].fate == BossObstacleFate.KeepAtTarget
                    ? ctx.Outcomes[index].to
                    : obstacle.input.position;
                if (rule.keepTarget == null)
                {
                    rule.keepTarget = CreateTarget(obstacle.root, to);
                }
            }
            else if (mode == BossObstacleMode.Keep && !keepAtCurrentDestination)
            {
                RemoveTarget(rule);
            }

            EditorUtility.SetDirty(rule);
            Undo.CollapseUndoOperations(group);
            Replan();
            return notice;
        }

        /// <summary>
        /// 地図で残す物をつかんだ（自動のステージのとき）。自動の置き場は横の場所を共有し、近い物を選び直すので、
        /// 置き場を動かすとほかの物まで動いたり入れ替わったりする。そこで、自動で残していた物を全部「今の場所に残す」指定にしてから、
        /// つかんだ物だけを動かす（2026-12-01「1つ動かしたら他のも勝手に動く」）。<see cref="BeginDrag"/> の後に呼ぶ（Ctrl+Z 1回で戻る）。
        /// 答えはお知らせの文（自動でなければ null）。
        /// </summary>
        public static string PinForDrag(BossObstacleMapContext ctx)
        {
            if (ctx.AnyRule)
            {
                return null;
            }

            var count = PinAutoKept(ctx, -1);
            Replan();
            return $"このステージを「障害物ごとの指定」に切り替えました（自動で残していた {count} 個を今の場所に止めたので、1つずつ動かせます。指定の無い物は端へ逃げます。Ctrl+Z で戻せます）。";
        }

        // 自動で残している物（except 以外）に「残す」と、今の置き場の場所の行き先を付ける。付けた数を返す。
        private static int PinAutoKept(BossObstacleMapContext ctx, int except)
        {
            var count = 0;
            for (var i = 0; i < ctx.Obstacles.Count; i++)
            {
                if (i != except && ctx.Outcomes[i].fate == BossObstacleFate.KeepAuto)
                {
                    var r = EnsureRule(ctx.Obstacles[i].root, ctx.Obstacles[i].rule);
                    r.mode = BossObstacleMode.Keep;
                    r.keepTarget = CreateTarget(ctx.Obstacles[i].root, ctx.Outcomes[i].to);
                    EditorUtility.SetDirty(r);
                    count++;
                }
            }

            return count;
        }

        /// <summary>障害物 index の指定を外す（行き先の目印も消す）。</summary>
        public static void ClearRule(BossObstacleMapContext ctx, int index)
        {
            var rule = ctx.Obstacles[index].rule;
            if (rule == null)
            {
                return;
            }

            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("ボス戦の障害物の指定を外す");
            RemoveTarget(rule);
            Undo.DestroyObjectImmediate(rule);
            Undo.CollapseUndoOperations(group);
            Replan();
        }

        /// <summary>このステージの指定を全部外して、自動に戻す。</summary>
        public static void ClearAllRules(BossObstacleMapContext ctx)
        {
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("ボス戦の障害物を自動に戻す");
            foreach (var obstacle in ctx.Obstacles)
            {
                if (obstacle.rule != null)
                {
                    RemoveTarget(obstacle.rule);
                    Undo.DestroyObjectImmediate(obstacle.rule);
                }
            }

            Undo.CollapseUndoOperations(group);
            Replan();
        }

        /// <summary>
        /// ボスの止まる場所（上下にゆれる真ん中）を world へ。ステージにボスの止まる場所の目印（<see cref="BossFormationMarkers.bossStop"/>）があればそれを動かし、
        /// 無ければボスの設定ファイルの割合（全ステージ共通。手で置いた扱いになり、レーザーの届く距離で寄せない）を変える。次のボス戦から（2026-12-02）。
        /// </summary>
        public static void MoveBossStop(BossObstacleMapContext ctx, Vector2 world)
        {
            var marker = BossStopMarker();
            if (marker != null)
            {
                Undo.RecordObject(marker, "ボスの止まる場所を動かす");
                marker.position = new Vector3(world.x, world.y, marker.position.z);
                return;
            }

            var boss = ctx.Boss;
            if (boss == null)
            {
                return;
            }

            Undo.RecordObject(boss, "ボスの止まる場所を動かす");
            boss.formation ??= new BossFormationShape();
            BossFormationMath.MoveBossStop(boss.formation, world, ctx.Layout.area);
            EditorUtility.SetDirty(boss);
        }

        /// <summary>ボスの止まる場所を自動（右端寄り・レーザーの届く距離まで・高さは真ん中）に戻す（全ステージ共通）。</summary>
        public static void ResetBossStop(BossDefinition boss)
        {
            if (boss == null || boss.formation == null)
            {
                return;
            }

            var defaults = new BossFormationShape();
            Undo.RecordObject(boss, "ボスの止まる場所を自動に戻す");
            boss.formation.bossStopManual = false;
            boss.formation.bossStopX01 = defaults.bossStopX01;
            boss.formation.bossStopY01 = defaults.bossStopY01;
            EditorUtility.SetDirty(boss);
        }

        /// <summary>開いているステージの、ボスの止まる場所の目印（無ければ null）。</summary>
        public static Transform BossStopMarker()
        {
            var markers = Object.FindFirstObjectByType<BossFormationMarkers>();
            return markers != null ? markers.bossStop : null;
        }

        /// <summary>
        /// 席 seat の砲台の扇の、上の端（upper）か下の端を、真右から degrees 度にする（その端だけ。ボスの設定ファイル）。Play 中ならすぐ首振りへ。
        /// 扇の幅（上＋下）は 5 度より狭くしない。砲台ごとの扇がまだ無ければ、今の ±（4台共通）から4台分を作る（2026-12-02）。
        /// </summary>
        public static void SetFanEdge(BossDefinition boss, int seat, bool upper, float degrees)
        {
            if (boss == null || seat < 0 || seat >= 4)
            {
                return;
            }

            boss.GetTurretFan(seat, out var up, out var down);
            degrees = Mathf.Round(Mathf.Clamp(degrees, -90f, 90f));
            degrees = Mathf.Max(degrees, MinFanWidth - (upper ? down : up));
            if (Mathf.Approximately(upper ? up : down, degrees))
            {
                return;
            }

            Undo.RecordObject(boss, "ボス戦の砲台の扇の端を動かす");
            EnsureTurretFans(boss);
            if (upper)
            {
                boss.turretFans[seat].upDegrees = degrees;
            }
            else
            {
                boss.turretFans[seat].downDegrees = degrees;
            }

            EditorUtility.SetDirty(boss);
            RefreshSweep();
        }

        /// <summary>4台の扇を全部 ±degrees にそろえる（1台ずつ動かした分は消える）。</summary>
        public static void SetAllFans(BossDefinition boss, float degrees)
        {
            if (boss == null)
            {
                return;
            }

            degrees = Mathf.Round(Mathf.Clamp(degrees, 5f, 90f));
            Undo.RecordObject(boss, "ボス戦の砲台の扇を4台そろえる");
            boss.sweepHalfAngle = degrees;
            boss.turretFans = new BossTurretFan[4];
            for (var i = 0; i < 4; i++)
            {
                boss.turretFans[i] = new BossTurretFan { upDegrees = degrees, downDegrees = degrees };
            }

            EditorUtility.SetDirty(boss);
            RefreshSweep();
        }

        /// <summary>4台の扇が全部同じ ±（上と下が同じ）か。同じならその角度。</summary>
        public static bool FansUniform(BossDefinition boss, out float degrees)
        {
            boss.GetTurretFan(0, out var up0, out degrees);
            for (var i = 0; i < 4; i++)
            {
                boss.GetTurretFan(i, out var up, out var down);
                if (!Mathf.Approximately(up, up0) || !Mathf.Approximately(down, degrees) || !Mathf.Approximately(up, down))
                {
                    return false;
                }
            }

            return true;
        }

        private const float MinFanWidth = 5f;

        // 砲台ごとの扇が4台分そろっていなければ、今の値（足りない分は ±sweepHalfAngle）で4台分を作る。
        private static void EnsureTurretFans(BossDefinition boss)
        {
            if (boss.HasTurretFans)
            {
                return;
            }

            var fans = new BossTurretFan[4];
            for (var i = 0; i < 4; i++)
            {
                boss.GetTurretFan(i, out var up, out var down);
                fans[i] = new BossTurretFan { upDegrees = up, downDegrees = down };
            }

            boss.turretFans = fans;
        }

        /// <summary>Play 中なら、ゲームに砲台の扇を新しくしてもらう（並び替えの後だけ動く）。</summary>
        public static void RefreshSweep()
        {
            if (Application.isPlaying)
            {
                FortressBoss.RequestSweepRefresh();
            }
        }

        /// <summary>Play 中なら、ゲームに並べ直しを頼む（並び替えの後だけ動く）。</summary>
        public static void Replan()
        {
            if (Application.isPlaying)
            {
                FortressBoss.RequestObstacleReplan();
            }
        }

        private static BossObstacleRule EnsureRule(Transform root, BossObstacleRule rule)
        {
            if (rule != null)
            {
                Undo.RecordObject(rule, "ボス戦の障害物の扱いを変える");
                return rule;
            }

            return Undo.AddComponent<BossObstacleRule>(root.gameObject);
        }

        // 行き先の目印を、障害物と同じシーンのいちばん上の「[Boss] 障害物の行き先」の下に作る（障害物の子にすると、障害物と一緒に動いてしまう）。
        private static Transform CreateTarget(Transform obstacle, Vector2 world)
        {
            var scene = obstacle.gameObject.scene;
            var holder = FindHolder(scene);
            if (holder == null)
            {
                var go = new GameObject(TargetHolderName);
                SceneManager.MoveGameObjectToScene(go, scene);
                Undo.RegisterCreatedObjectUndo(go, "ボス戦の障害物の行き先を作る");
                holder = go.transform;
            }

            var target = new GameObject($"行き先_{obstacle.name}");
            Undo.RegisterCreatedObjectUndo(target, "ボス戦の障害物の行き先を作る");
            Undo.SetTransformParent(target.transform, holder, "ボス戦の障害物の行き先を作る");
            target.transform.position = new Vector3(world.x, world.y, obstacle.position.z);
            return target.transform;
        }

        // 目印を外す。この地図で作った目印（「[Boss] 障害物の行き先」の下）だけ消す。ほかの物を行き先にしていたら、つながりだけ外す。
        private static void RemoveTarget(BossObstacleRule rule)
        {
            var target = rule.keepTarget;
            if (target == null)
            {
                return;
            }

            Undo.RecordObject(rule, "ボス戦の障害物の行き先を外す");
            rule.keepTarget = null;
            EditorUtility.SetDirty(rule);
            var holder = target.parent;
            if (holder != null && holder.name == TargetHolderName && holder.parent == null)
            {
                Undo.DestroyObjectImmediate(target.gameObject);
                if (holder.childCount == 0)
                {
                    Undo.DestroyObjectImmediate(holder.gameObject);
                }
            }
        }

        private static Transform FindHolder(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return null;
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == TargetHolderName)
                {
                    return root.transform;
                }
            }

            return null;
        }
    }
}
