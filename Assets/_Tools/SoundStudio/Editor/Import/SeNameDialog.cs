using System;
using MS2026.StudioKit;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MS2026.SoundStudio
{
    /// <summary>
    /// 新しい音の英字の名前を聞く小さな窓。「はじめに」に落としたとき（欄が決まっていないとき）は、効果音か BGM かも選ぶ。
    /// </summary>
    public sealed class SeNameDialog : EditorWindow
    {
        private Action<string, bool> _onOk;
        private TextField _field;
        private Label _preview;
        private string _folder;
        private bool _isBgm;
        private Button _seButton;
        private Button _bgmButton;

        /// <param name="chooseKind">true なら効果音／BGM の切り替えを出す（欄が決まっていないとき）。</param>
        /// <param name="isBgm">最初に選んでおく種類（切り替えを出さないときは、この種類で決まり）。</param>
        public static void Ask(string suggested, string folder, bool chooseKind, bool isBgm, Action<string, bool> onOk)
        {
            var window = CreateInstance<SeNameDialog>();
            window._onOk = onOk;
            window._folder = folder;
            window._isBgm = isBgm;
            window.titleContent = new GUIContent("新しい音の名前");
            window.minSize = window.maxSize = new Vector2(400, chooseKind ? 200 : 160);
            window.Build(suggested, chooseKind);
            window.ShowUtility();
        }

        private void Build(string suggested, bool chooseKind)
        {
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StudioShell.StylePath);
            if (sheet != null)
            {
                rootVisualElement.styleSheets.Add(sheet);
            }

            rootVisualElement.AddToClassList("sk-root");
            rootVisualElement.style.paddingLeft = 10;
            rootVisualElement.style.paddingRight = 10;
            rootVisualElement.style.paddingTop = 8;

            if (chooseKind)
            {
                rootVisualElement.Add(StudioUi.Lead("どちらとして登録しますか？"));
                _seButton = StudioUi.Button("効果音（SE）", () => SetKind(false), "短い音。効果音の欄（音を入れる…）の候補に出る。");
                _bgmButton = StudioUi.Button("BGM", () => SetKind(true), "曲。BGM の欄の候補に出る。");
                rootVisualElement.Add(StudioUi.Row(_seButton, _bgmButton));
            }

            rootVisualElement.Add(StudioUi.Lead("英字の名前を付けてください（D-Drive の番号札の名前になります。日本語は使えません）。"));
            _field = new TextField("名前") { value = suggested, tooltip = "英字と数字だけ。単語の頭は大文字にする（例 StartPush）。" };
            _field.RegisterValueChangedCallback(_ => UpdatePreview());
            rootVisualElement.Add(_field);
            _preview = new Label();
            rootVisualElement.Add(_preview);
            rootVisualElement.Add(StudioUi.Row(
                StudioUi.Button("登録する", Ok, "D-Drive の素材フォルダに入れて登録する。", primary: true),
                StudioUi.Button("やめる", Close, "何もしない。")));
            SetKind(_isBgm);

            // 開いたら名前の欄に入り、中の文字を選んでおく（そのまま打つと置き換わる）。
            _field.selectAllOnFocus = true;
            _field.schedule.Execute(() =>
            {
                _field.Focus();
                _field.SelectAll();
            }).StartingIn(50);
            _field.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    Ok();
                }
            });
        }

        private void SetKind(bool isBgm)
        {
            _isBgm = isBgm;
            _seButton?.EnableInClassList("sk-button--primary", !isBgm);
            _bgmButton?.EnableInClassList("sk-button--primary", isBgm);
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            if (_preview == null || _field == null)
            {
                return;
            }

            _preview.text = "番号札の名前: " + (_isBgm ? "BGMID." : "SEID.") + _folder + SeImportNaming.SuggestName(_field.value, null);
        }

        private void Ok()
        {
            var name = SeImportNaming.SuggestName(_field.value, null);
            var callback = _onOk;
            var isBgm = _isBgm;
            Close();
            callback?.Invoke(name, isBgm);
        }
    }
}
