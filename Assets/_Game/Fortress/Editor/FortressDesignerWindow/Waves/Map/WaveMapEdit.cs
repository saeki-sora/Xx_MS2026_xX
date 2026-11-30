using System;
using UnityEditor;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// ドラッグ中の書き換え（押してから離すまでを Ctrl+Z 1回にまとめる）。
    /// 1回で終わる書き換えは <see cref="WaveEntriesTarget.Modify"/> を使う。
    /// </summary>
    public static class WaveMapEdit
    {
        private static int _group = -1;
        private static string _name;

        /// <summary>ドラッグを始めた（ここから離すまでが1つの Undo）。</summary>
        public static void Begin(WaveEntriesTarget target, string undoName)
        {
            target.Serialized.ApplyModifiedProperties();
            Undo.IncrementCurrentGroup();
            _group = Undo.GetCurrentGroup();
            _name = undoName;
            Undo.SetCurrentGroupName(undoName);
        }

        /// <summary>ドラッグ中の1回分の書き換え。</summary>
        public static void Change(WaveEntriesTarget target, Action change)
        {
            Undo.RecordObject(target.Owner, _name ?? "敵ウェーブを直す");
            change();
            EditorUtility.SetDirty(target.Owner);
            target.Serialized.Update();
        }

        /// <summary>ドラッグを終えた。</summary>
        public static void End()
        {
            if (_group >= 0)
            {
                Undo.CollapseUndoOperations(_group);
            }

            _group = -1;
            _name = null;
        }
    }
}
