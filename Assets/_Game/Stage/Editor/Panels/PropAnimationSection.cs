using MS2026.StudioKit;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// 「動き（アニメ）」: モデルにアニメが入っている物だけに出る区画。
    /// 「アニメさせる」で部品の付け外し、ONのときは速さ・始める場所・試し再生。
    /// </summary>
    public sealed class PropAnimationSection : PropSection
    {
        public PropAnimationSection() : base("動き（アニメ）", "モデルに入っているアニメ（クラゲのふわふわなど）を、ゲーム中ずっと繰り返し再生します。見た目だけで、通れない範囲は変わりません。")
        {
        }

        protected override void Build(StageProp prop)
        {
            // アニメの無いモデルでは区画ごと隠す（詳細を短く保つ）。
            var show = StagePropAnimationSetup.CanAnimate(prop);
            Root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show)
            {
                return;
            }

            if (StagePropAnimationSetup.IsSkeletonMissing(prop))
            {
                Body.Add(StudioUi.Note("このモデルは形だけが取り込まれていて、骨が入っていません（「中の物を別々にする」で取り込んだため）。このままではアニメで動きません。下のボタンで、骨ごとモデル全体に入れ直せます（位置・向き・大きさはそのまま、Ctrl+Z で戻せます）。", NoteKind.Warn));
                Body.Add(StudioUi.Button("骨ごと入れ直してアニメさせる", ReimportWhole, "元のモデル全体（骨入り）に差し替えて、アニメ再生を付けます。", primary: true));
                return;
            }

            prop.TryGetComponent<StagePropAnimation>(out var animation);
            var toggle = new Toggle("アニメさせる")
            {
                value = animation != null,
                tooltip = "ONにすると、モデルのアニメをゲーム中ずっと繰り返し再生します（各PCで再生するので通信はしません）。"
            };
            toggle.RegisterValueChangedCallback(e => SetEnabled(e.newValue));
            Body.Add(toggle);

            if (animation == null)
            {
                Body.Add(StudioUi.Note("このモデルにはアニメが入っています。ONにすると動きます。", NoteKind.Info));
                return;
            }

            var so = new SerializedObject(animation);
            var fields = PropAnimationUi.Build(so, animation, single: true);
            fields.Bind(so);
            Body.Add(fields);

            if (Prop.role.NeedsFootprint())
            {
                Body.Add(StudioUi.Note("通れない範囲は、アニメしていない元の形から作られます。大きく動くモデルなら、範囲を手で直してください。", NoteKind.Warn));
            }
        }

        private void ReimportWhole()
        {
            var prop = Prop;
            if (prop == null)
            {
                return;
            }

            if (StagePropAnimationSetup.ReimportWhole(prop) == null)
            {
                Debug.LogWarning($"[StageStudio] {prop.name}: 元のモデルが見つからないので入れ直せませんでした。「モデル」の「差し替える」でFBXを入れ直してください。");
            }

            Root.schedule.Execute(() => Bind(prop));
        }

        private void SetEnabled(bool on)
        {
            var prop = Prop;
            if (prop == null)
            {
                return;
            }

            if (on)
            {
                if (StagePropAnimationSetup.Enable(prop) == null)
                {
                    Debug.LogWarning($"[StageStudio] {prop.name}: モデルにアニメが見つかりませんでした。");
                }
            }
            else
            {
                StagePropAnimationSetup.Disable(prop);
            }

            // 付け外しで中身が変わるので作り直す（イベントの途中で消さないよう次のフレームで）。
            Root.schedule.Execute(() => Bind(prop));
        }
    }
}
