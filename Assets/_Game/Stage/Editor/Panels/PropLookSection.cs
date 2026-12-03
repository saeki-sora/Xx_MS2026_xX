using MS2026.StudioKit;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace MS2026.Stage.EditorTools
{
    /// <summary>見た目の反応（透け・敵の影・熱・揺れ・空気遠近法の霞）の設定と、Play中に試すボタン。</summary>
    public sealed class PropLookSection : PropSection
    {
        private VisualElement _playButtons;
        private Label _live;

        public PropLookSection() : base("見た目の反応", "この物が、手前で邪魔したとき・レーザーが当たったとき・敵に押されたときにどう見えるか。")
        {
        }

        protected override void Build(StageProp prop)
        {
            var so = new SerializedObject(prop);
            var fields = new VisualElement();
            fields.Add(Field(so, "look.occlusion", "砲台・コアを隠したとき"));
            fields.Add(Field(so, "look.wholeFadeAlpha", "全体を薄くしたときの濃さ"));
            fields.Add(Field(so, "look.showHiddenEnemies", "裏に隠れた敵を影で見せる"));
            fields.Add(Field(so, "look.heatReactive", "レーザーで光る・焦げる"));
            fields.Add(Field(so, "look.heatScale", "光り・焦げの強さ"));
            fields.Add(Field(so, "look.wobble", "敵に押されて揺れる"));
            fields.Add(Field(so, "look.wobbleStrength", "揺れの大きさ"));
            fields.Bind(so);
            Body.Add(fields);

            Body.Add(BuildAerialToggle(prop));

            Body.Add(StudioUi.Note("「裏に隠れた敵を影で見せる」を変えたら、「モデル」の「専用シェーダーに切り替え」を押すと反映されます（マテリアルの印を付け替えるため）。", NoteKind.Info));

            _live = StudioUi.Styled(new Label(), "sk-muted");
            Body.Add(_live);
            _playButtons = StudioUi.Row(
                StudioUi.Button("熱を当ててみる", HeatTest, "Play中に、この物の手前側にレーザーが2秒当たった状態を作ります。", small: true),
                StudioUi.Button("揺らしてみる", () => Wobble()?.Poke(Random.insideUnitCircle, 6f), "Play中に、この物をぷるんと揺らします。", small: true),
                StudioUi.Button("焦げを消す", () => Heat()?.ClearMarks(), "Play中に、焦げ跡を消します。", small: true));
            Body.Add(_playButtons);
        }

        public override void Refresh()
        {
            if (Prop == null || _playButtons == null)
            {
                return;
            }

            var playing = Application.isPlaying;
            _playButtons.SetEnabled(playing);
            var wobble = Wobble();
            var heat = Heat();
            _live.text = playing
                ? $"今: まわりの敵 {(wobble != null ? wobble.LastPressure : 0):0}体 / 傾き {(wobble != null ? wobble.CurrentTilt.magnitude : 0):0.0}° / 熱の点 {(heat != null ? heat.Buffer.Count : 0)}個"
                : "Playを押すと、ここで反応を試せます。";
        }

        private void HeatTest()
        {
            var heat = Heat();
            if (heat == null || !Prop.TryGetComponent<StagePropRenderer>(out var renderer))
            {
                return;
            }

            var bounds = renderer.ComputeBounds();
            var point = new Vector3(bounds.center.x, bounds.min.y, -StageLookProfile.Current.heatHeightOffset);
            for (var i = 0; i < 60; i++)
            {
                heat.ReceiveLaser(point, 0.3f, 1f / 30f);
            }
        }

        /// <summary>
        /// 「空気遠近法で霞ませる」。切り替えるとその場でマテリアルを霞む版／霞まない版に付け替える（Ctrl+Z で戻せる）。
        /// 霞の色・強さ・距離はステージに1組なので、ここには出さない（「光」ページ）。
        /// </summary>
        private static VisualElement BuildAerialToggle(StageProp prop)
        {
            var box = new VisualElement();
            var toggle = new Toggle("空気遠近法で霞ませる")
            {
                value = prop.look.aerial,
                tooltip = "ONにすると、ステージの中心から遠い所・床に近い所ほど霞の色に霞みます。遠景の飾り向け。霞の色・強さ・距離は「光」ページの「空気遠近法」でステージに1組です。"
            };
            toggle.RegisterValueChangedCallback(e =>
            {
                if (prop != null && e.newValue != prop.look.aerial)
                {
                    PropDetailPanel.SetAerial(prop, e.newValue);
                    SceneView.RepaintAll();
                }
            });

            // Ctrl+Z やインスペクターで変わったときも表示を合わせる。
            toggle.TrackPropertyValue(new SerializedObject(prop).FindProperty("look.aerial"), p => toggle.SetValueWithoutNotify(p.boolValue));
            box.Add(toggle);
            box.Add(StudioUi.Note("霞の色・強さ・距離は「光」ページの「空気遠近法」で、ステージ全体に1組です。", NoteKind.Info));
            return box;
        }

        private StagePropWobble Wobble() => Prop != null && Prop.TryGetComponent<StagePropWobble>(out var w) ? w : null;

        private StagePropHeat Heat() => Prop != null && Prop.TryGetComponent<StagePropHeat>(out var h) ? h : null;
    }
}
