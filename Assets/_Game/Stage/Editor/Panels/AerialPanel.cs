using System;
using System.Collections.Generic;
using MS2026.StudioKit;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// 光ページ: 空気遠近法（遠く・足もとほど霞む）の値。ステージに1組（StageSet.aerial）。
    /// どの物を霞ませるかはオブジェクトページの「見た目の反応」で選ぶので、ここには今霞ませている物の数だけ出す。
    /// </summary>
    public static class AerialPanel
    {
        private const int MaxNamesShown = 3;

        public static VisualElement Build(StageSet stage, SerializedObject so, Action onApplied)
        {
            var card = StudioUi.Card();
            card.Add(StudioUi.Section("空気遠近法（遠くが霞む）",
                "ステージの中心から遠い所・床に近い所ほど、霞の色に霞ませます。霞ませる物はオブジェクトページの「見た目の反応」で1つずつ選びます。"));

            var status = StudioUi.Styled(new Label(), "sk-muted");
            status.style.whiteSpace = WhiteSpace.Normal;
            card.Add(status);
            UpdateStatus(status);
            status.schedule.Execute(() => UpdateStatus(status)).Every(1000);

            var color = Field(so, "aerial.color", "霞の色");
            color.style.flexGrow = 1;
            var fromBackground = StudioUi.Button("背景の色にする", () => UseBackgroundColor(stage, so, onApplied),
                "画面の奥の絵（画面いっぱいの背景）の平均の色を、霞の色に入れます（Ctrl+Z で戻せます）。", small: true);
            var colorRow = StudioUi.Row(color, fromBackground);
            colorRow.style.alignItems = Align.Center;
            card.Add(colorRow);
            card.Add(Field(so, "aerial.strength", "霞の強さ"));
            card.Add(Field(so, "aerial.desaturate", "霞むときに色を抜く量"));

            card.Add(StudioUi.Section("中心から遠いほど霞む", "ステージの中心からの距離で霞ませます。画面の外側の遠景が奥に引っ込んで見えます。"));
            card.Add(Field(so, "aerial.center", "霞の中心（XY）"));
            card.Add(Field(so, "aerial.near", "霞まない距離（m）"));
            card.Add(Field(so, "aerial.far", "霞みきる距離（m）"));

            card.Add(StudioUi.Section("床に近いほど霞む", "真上から見るカメラでは低い所ほど遠いので、足もとを空気に沈ませます。"));
            card.Add(Field(so, "aerial.floor", "足もとの霞の強さ"));
            card.Add(Field(so, "aerial.floorHeight", "足もとの霞が消える高さ（m）"));

            card.Bind(so);
            card.TrackSerializedObjectValue(so, _ => onApplied?.Invoke());
            return card;
        }

        /// <summary>今のシーンで霞ませている物の数と名前（先頭の数個）。</summary>
        private static void UpdateStatus(Label status)
        {
            var names = new List<string>();
            var count = 0;
            foreach (var prop in StageProp.All)
            {
                if (prop == null || !prop.look.aerial)
                {
                    continue;
                }

                count++;
                if (names.Count < MaxNamesShown)
                {
                    names.Add(prop.name);
                }
            }

            status.text = count == 0
                ? "まだ霞ませている物がありません。オブジェクトページで物を選び、「見た目の反応」の「空気遠近法で霞ませる」を ON にしてください。"
                : $"霞ませている物: {count} 個（{string.Join("・", names)}{(count > names.Count ? " など" : "")}）。物の ON/OFF はオブジェクトページの「見た目の反応」で選びます。";
        }

        private static void UseBackgroundColor(StageSet stage, SerializedObject so, Action onApplied)
        {
            var background = FindBackground();
            if (background == null || background.texture == null)
            {
                EditorUtility.DisplayDialog("背景の色にする", "このステージに「画面いっぱいの背景」（画像入り）が見つかりません。", "OK");
                return;
            }

            var average = AverageColor(background.texture) * background.tint;
            average.a = 1f;
            Undo.RecordObject(stage, "霞の色を背景の色にする");
            stage.aerial.color = average;
            EditorUtility.SetDirty(stage);
            so.Update();
            onApplied?.Invoke();
        }

        private static StageScreenBackground FindBackground()
        {
            var root = StageSceneService.FindRoot();
            StageScreenBackground fallback = null;
            foreach (var background in UnityEngine.Object.FindObjectsByType<StageScreenBackground>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (root != null && background.gameObject.scene == root.gameObject.scene)
                {
                    return background;
                }

                fallback ??= background;
            }

            return fallback;
        }

        /// <summary>
        /// 画像の平均の色（色の欄と同じ sRGB の値）。読み取り不可の画像でも使えるよう、小さな描画先に縮めて描いてから読む。
        /// </summary>
        public static Color AverageColor(Texture texture)
        {
            const int size = 32;
            var target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var readback = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                readback.Apply();

                var sum = Color.clear;
                var pixels = readback.GetPixels();
                foreach (var pixel in pixels)
                {
                    sum += pixel;
                }

                return sum / pixels.Length;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(readback);
            }
        }

        private static PropertyField Field(SerializedObject so, string path, string label)
        {
            var property = so.FindProperty(path);
            return new PropertyField(property, label) { tooltip = property?.tooltip };
        }
    }
}
