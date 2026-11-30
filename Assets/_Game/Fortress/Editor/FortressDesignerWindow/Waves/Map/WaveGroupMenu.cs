using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 群れの右クリックのメニュー（地図の札・時間の帯の棒どちらでも）。
    /// 複製・向かいにも・挟み撃ち・十字・全部・ぐるっと一周・種類を変える・消す。同じ群れがすでにある所には写さない。
    /// </summary>
    public static class WaveGroupMenu
    {
        public static void Show(int index, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state)
        {
            var entries = target.List;
            if (index < 0 || index >= entries.Count || entries[index] == null)
            {
                return;
            }

            var source = entries[index];
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("複製（すぐ後ろに）"), false, () =>
            {
                var copy = source.Clone();
                copy.triggerTime = EnemyWaveStats.EndTime(source) + 1f;
                target.Modify("群れを複製", () => entries.Add(copy));
                state.SelectedIndex = entries.Count - 1;
            });
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("向かいにも"), false, () => Apply(target, state, WaveGroupOps.Opposite(source, entries, ctx.Spawns, ctx.Core), "向かいにも出す"));
            menu.AddItem(new GUIContent("挟み撃ちにする（向かいにも出す）"), false, () => Apply(target, state, WaveGroupOps.Opposite(source, entries, ctx.Spawns, ctx.Core), "挟み撃ちにする"));
            menu.AddItem(new GUIContent("十字にそろえる"), false, () => Apply(target, state, WaveGroupOps.Cross(source, entries, ctx.Spawns, ctx.Core), "十字にそろえる"));
            menu.AddItem(new GUIContent("全部の湧き位置にそろえる"), false, () => Apply(target, state, WaveGroupOps.AllPoints(source, entries, ctx.Spawns, ctx.Core), "全部の湧き位置にそろえる"));
            menu.AddItem(new GUIContent("ぐるっと一周にする（時計回りに順番）"), false, () => Apply(target, state, WaveGroupOps.Spin(source, entries, ctx.Spawns, ctx.Core), "ぐるっと一周にする"));
            menu.AddSeparator("");
            foreach (var type in ctx.AllTypes)
            {
                var t = type;
                menu.AddItem(new GUIContent($"敵の種類を変える/{WaveTimelinePanel.TypeName(t)}"), source.enemyType == t, () =>
                    target.Modify("敵の種類を変える", () => source.enemyType = t));
            }

            menu.AddSeparator("");
            menu.AddItem(new GUIContent("消す"), false, () =>
            {
                target.Modify("群れを消す", () => entries.Remove(source));
                state.SelectedIndex = -1;
            });
            menu.ShowAsContext();
        }

        /// <summary>写しを足して、結果を下の帯で知らせる。</summary>
        public static void Apply(WaveEntriesTarget target, WaveMapState state, GroupOpResult result, string undoName)
        {
            if (result.Added.Count > 0)
            {
                target.Modify(undoName, () => target.List.AddRange(result.Added));
            }

            if (result.Added.Count == 0 && result.Skipped == 0)
            {
                state.Notify("写す先の湧き位置が見つかりません（狙った向きの近くに湧き位置がありません）");
            }
            else if (result.Skipped > 0)
            {
                state.Notify($"{result.Added.Count}か所に写しました。同じ群れがすでにある所 {result.Skipped}か所は飛ばしました");
            }
            else
            {
                state.Notify($"{result.Added.Count}か所に写しました（Ctrl+Z で戻せます）");
            }
        }
    }
}
