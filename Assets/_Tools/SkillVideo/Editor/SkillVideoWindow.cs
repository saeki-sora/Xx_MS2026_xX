using UnityEditor;
using UnityEngine;

namespace MS2026.SkillVideo.EditorTools
{
    /// <summary>
    /// 「スキル動画を撮る」画面。キャラごとに「撮る」ボタンが並ぶだけ（細かい撮り方は「撮り方を開く」の奥）。
    /// 試合を Play して敵が出てきたら、撮りたいキャラの「撮る」を押す。撮り終わると mp4 になり、キャラのファイルに入る。
    /// </summary>
    public sealed class SkillVideoWindow : EditorWindow
    {
        [MenuItem("Tools/キャラ選択/スキル動画を撮る", priority = 30)]
        private static void Open()
        {
            GetWindow<SkillVideoWindow>("スキル動画を撮る").minSize = new Vector2(320f, 200f);
        }

        private void OnEnable()
        {
            SkillVideoRecorder.Changed += Repaint;
        }

        private void OnDisable()
        {
            SkillVideoRecorder.Changed -= Repaint;
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("ゲームを Play して、敵が出てきたら「撮る」。撮るあいだは HUD とカットインを隠し、砲台を敵の多い向きへ向けてスキルを撃ちます。", MessageType.None);
            var shots = SkillVideoRecorder.LoadOrCreateShots();
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying || SkillVideoRecorder.Busy))
            {
                foreach (var shot in shots.shots)
                {
                    if (shot == null)
                    {
                        continue;
                    }

                    SkillVideoRecorder.TryFindCharacter(shot.characterId, out var character, out var skill);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var label = character != null ? $"{character.DisplayName}  {(skill != null ? skill.DisplayName : "")}" : shot.characterId;
                        var color = character != null ? character.themeColor : Color.gray;
                        var rect = GUILayoutUtility.GetRect(12f, 18f, GUILayout.Width(12f));
                        EditorGUI.DrawRect(new Rect(rect.x, rect.y + 3f, 10f, 12f), color);
                        EditorGUILayout.LabelField(label);
                        if (character != null && character.skillVideo != null)
                        {
                            GUILayout.Label("動画あり", EditorStyles.miniLabel, GUILayout.Width(48f));
                        }

                        if (GUILayout.Button("撮る", GUILayout.Width(60f)))
                        {
                            SkillVideoRecorder.Record(shot.characterId);
                        }
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying || SkillVideoRecorder.Busy || SkillVideoRecorder.PendingCount > 0))
                {
                    if (GUILayout.Button("全員を順に撮る"))
                    {
                        SkillVideoRecorder.RecordAll();
                    }
                }

                using (new EditorGUI.DisabledScope(!SkillVideoRecorder.Busy && SkillVideoRecorder.PendingCount == 0))
                {
                    if (GUILayout.Button("やめる", GUILayout.Width(60f)))
                    {
                        SkillVideoRecorder.CancelAll();
                    }
                }
            }

            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Play 中に押せます。", MessageType.Info);
            }

            if (!string.IsNullOrEmpty(SkillVideoRecorder.Status))
            {
                EditorGUILayout.LabelField(SkillVideoRecorder.Status, EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("撮り方を開く（長さ・寄り方など）"))
            {
                Selection.activeObject = shots;
                EditorGUIUtility.PingObject(shots);
            }
        }
    }
}
