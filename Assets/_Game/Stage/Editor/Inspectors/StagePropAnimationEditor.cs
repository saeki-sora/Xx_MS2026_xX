using MS2026.StudioKit;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace MS2026.Stage.EditorTools
{
    /// <summary>「アニメ再生」（StagePropAnimation）を日本語の項目名で並べる。よく触る物だけ見せ、残りは「くわしく」へ。</summary>
    [CustomEditor(typeof(StagePropAnimation))]
    [CanEditMultipleObjects]
    public sealed class StagePropAnimationEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = StageInspectorUi.Root();
            root.Add(PropAnimationUi.Build(serializedObject, (StagePropAnimation)target, targets.Length == 1));
            root.Bind(serializedObject);
            return root;
        }

        private void OnDisable()
        {
            // インスペクターを閉じたら試し再生も止める（動いたまま忘れないように）。
            if (target is StagePropAnimation animation && StagePropAnimationPreview.IsPreviewing(animation))
            {
                StagePropAnimationPreview.Stop();
            }
        }
    }

    /// <summary>インスペクターとステージ背景スタジオで同じ並びを使うための部品。</summary>
    internal static class PropAnimationUi
    {
        public static VisualElement Build(SerializedObject so, StagePropAnimation animation, bool single)
        {
            var box = new VisualElement();
            StageInspectorUi.AddFields(box, so,
                ("speed", "速さ（1で元の速さ・0で止まる）"),
                ("randomStart", "始める場所をランダムに"),
                ("startAt", "始める場所（0=最初）"));

            // 「ランダムに」がONのとき「始める場所」は効かないので薄くする。
            var startAt = box[2];
            void SyncStartAt(SerializedProperty p) => startAt.SetEnabled(p.hasMultipleDifferentValues || !p.boolValue);
            var randomProperty = so.FindProperty("randomStart");
            SyncStartAt(randomProperty);
            box.TrackPropertyValue(randomProperty, SyncStartAt);

            if (single)
            {
                box.Add(BuildPreviewRow(animation));
            }

            var more = StageInspectorUi.Folded("くわしく（アニメ・当てる先・スロー演出）", "Animation.More");
            StageInspectorUi.AddFields(more, so,
                ("clip", "再生するアニメ"),
                ("followSlowMotion", "スロー演出のときゆっくりにする"),
                ("animator", "当てる先（空なら自動）"));
            box.Add(more);
            return box;
        }

        private static VisualElement BuildPreviewRow(StagePropAnimation animation)
        {
            var box = new VisualElement();
            var button = StudioUi.Button("▶ シーンで動かしてみる", () => StagePropAnimationPreview.Toggle(animation),
                "Playしなくても、シーンビューでこの物のアニメを動かします。止めると元の姿勢に戻り、シーンには書き込まれません。", small: true);
            var status = StudioUi.Styled(new Label(), "sk-muted");
            box.Add(StudioUi.Row(button, status));

            void Sync()
            {
                if (animation == null)
                {
                    return;
                }

                var playing = UnityEngine.Application.isPlaying;
                button.SetEnabled(!playing);
                button.text = StagePropAnimationPreview.IsPreviewing(animation) ? "■ 止める" : "▶ シーンで動かしてみる";
                status.text = playing
                    ? animation.IsRunning ? $"再生中 {animation.NormalizedTime * 100f:0}%" : "再生していません（アニメか当てる先が空かも）"
                    : animation.clip != null ? $"アニメ「{animation.clip.name}」{animation.clip.length:0.0}秒" : "アニメが入っていません";
            }

            Sync();
            box.schedule.Execute(Sync).Every(200);
            return box;
        }
    }
}
