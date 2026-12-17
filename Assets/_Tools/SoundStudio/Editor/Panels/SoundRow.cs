using DDrive.Runtime.Audio;
using MS2026.Fortress;
using MS2026.StudioKit;
using UnityEditor;
using UnityEngine.UIElements;

namespace MS2026.SoundStudio
{
    /// <summary>
    /// 1行: 印・名前（その人／声の小さな印）・音（無ければオレンジの「音を入れる…」）・この場所の音量のバー・▶。
    /// 候補の行は紫の点線で、名前と「コードを足すと使えます」だけ。行に wav を落とすと登録してこの欄に入れる。
    /// </summary>
    public sealed class SoundRow : VisualElement
    {
        private const long WriteDelayMs = 400;

        private readonly SoundStudioContext _context;
        private readonly SoundSlot _slot;
        private readonly Label _mark;
        private IVisualElementScheduledItem _pendingWrite;
        private float _pendingScale;
        private Button _play;
        private readonly Label _chevron;
        private bool _hasPending;

        public SoundRow(SoundStudioContext context, SoundSlot slot, bool showOwner)
        {
            _context = context;
            _slot = slot;
            AddToClassList("ss-row");
            // 押すと下に細かい設定が開き、もう一度押すと閉じる。
            RegisterCallback<ClickEvent>(_ => _context.Select(_context.Selected == _slot ? null : _slot));

            _chevron = StudioUi.Styled(new Label("▸"), "ss-row-chevron");
            _chevron.tooltip = "押すと細かい設定を開く・閉じる。";
            Add(_chevron);

            _mark = StudioUi.Styled(new Label("●"), "ss-row-mark");
            _mark.tooltip = "この場所の設定（音量・鳴らすPC）を初期値から変えています。右クリックで戻せます。";
            Add(_mark);

            var name = new VisualElement();
            name.AddToClassList("ss-row-name");
            name.Add(StudioUi.Styled(new Label(slot.Label), "ss-row-label"));
            if (showOwner && !string.IsNullOrEmpty(slot.OwnerName))
            {
                name.Add(StudioUi.Styled(new Label(slot.OwnerName), "ss-row-owner"));
            }

            if (slot.Personal)
            {
                name.Add(StudioUi.Chip("その人", ChipKind.Info, "その人の事の音。鳴らすPCを選べる（初期は、その人のPCだけで鳴らす）。"));
            }

            if (slot.Voice)
            {
                name.Add(StudioUi.Chip("声", ChipKind.Accent, "声の欄。「はじめに」の全体の音量の「声」が効く。"));
            }

            if (!slot.Active)
            {
                AddToClassList("ss-row--inactive");
                name.Add(StudioUi.Chip("使っていない", ChipKind.Plain,
                    "この設定では、この仕組みを使っていない（例: 爆弾ではない敵の「爆発した」）。音を入れても鳴らない。音がない数にも数えない。"));
            }

            name.tooltip = string.IsNullOrEmpty(slot.Tooltip) ? slot.Label : slot.Tooltip;
            Add(name);

            if (slot.Kind == SoundSlotKind.Candidate)
            {
                AddToClassList("ss-row--candidate");
                Add(StudioUi.Chip(slot.Candidate.Number, ChipKind.Plain, "設計書の候補の番号。"));
                Add(StudioUi.Styled(new Label("コードを足すと使えます"), "ss-row-candidate-note"));
                _mark.AddToClassList("ss-hidden");
                return;
            }

            var soundName = _context.SoundName(slot);
            var sound = StudioUi.Button(soundName ?? "音を入れる…", () => SePicker.Open(_context, _slot),
                soundName == null ? "まだ音が入っていない。押して音を選ぶか、wav をこの行に落とす。" : "入っている音。押すと別の音を選べる。", small: true);
            sound.AddToClassList("ss-row-sound");
            sound.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            if (soundName == null)
            {
                sound.AddToClassList("ss-row-sound--empty");
                AddToClassList("ss-row--missing");
            }

            Add(sound);

            if (slot.Kind == SoundSlotKind.Effect && slot.Value is FortressEffect effect)
            {
                var scale = new Slider(0f, 1f) { value = effect.volumeScale, tooltip = "この場所だけの音量（0〜1）。ここだけ小さくしたいときに下げる。大きくしたいときは、行を押して「音そのもの」の音量を上げる。" };
                scale.AddToClassList("ss-row-scale");
                scale.RegisterCallback<ClickEvent>(e => e.StopPropagation());
                scale.RegisterValueChangedCallback(e => QueueScale(e.newValue));
                Add(scale);
            }
            else if (slot.Kind == SoundSlotKind.Bgm && _context.Library.Bgm(SoundStudioContext.SoundIdOf(slot)) is BgmData bgm)
            {
                // BGM の行のバーは「曲そのものの音量」（その曲を使う所すべてに効く）。聞きながら動かすと、その場で変わる。
                var volume = new Slider(0f, 1f) { value = bgm.Volume, tooltip = "この BGM の音量（0〜1）。この曲を使う所すべてに効く。試聴しながら、または Play 中にゲームで鳴っているときに動かすと、その場で変わる。" };
                volume.AddToClassList("ss-row-scale");
                volume.RegisterCallback<ClickEvent>(e => e.StopPropagation());
                volume.RegisterValueChangedCallback(e =>
                {
                    Undo.RecordObject(bgm, "サウンドスタジオ: BGM の音量");
                    bgm.Volume = e.newValue;
                    EditorUtility.SetDirty(bgm);
                    _context.Preview.ApplyBgmVolume(bgm);
                });
                volume.RegisterCallback<PointerCaptureOutEvent>(_ => AssetDatabase.SaveAssetIfDirty(bgm));
                volume.RegisterCallback<DetachFromPanelEvent>(_ => AssetDatabase.SaveAssetIfDirty(bgm));
                Add(volume);
            }
            else
            {
                Add(StudioUi.Styled(new VisualElement(), "ss-row-scale"));
            }

            _play = StudioUi.Button("▶", TogglePlay, "聞く（Play していなくても鳴る）。鳴っている間は ■ になり、押すと止まる。", small: true);
            _play.AddToClassList("ss-row-play");
            _play.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            Add(_play);
            schedule.Execute(UpdatePlayButton).Every(200);

            this.AddManipulator(new ContextualMenuManipulator(menu =>
            {
                menu.menu.AppendAction("この場所の設定を初期値に戻す", _ =>
                {
                    _context.Report(SoundSlotWriter.ResetPlace(_slot));
                }, _ => SoundSlotWriter.IsChanged(_slot) ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
                menu.menu.AppendAction("音を外す", _ => SoundDetailPanel.Clear(_context, _slot),
                    _ => _slot.HasSound ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
            }));

            WavDrop.Attach(this, _context, _slot);

            // 書く前にページが替わった・描き直した（行が外れた）ときも、動かした音量は書く。
            RegisterCallback<DetachFromPanelEvent>(_ => FlushScale());
            UpdateMark();
        }

        public void SetSelected(bool selected)
        {
            EnableInClassList("ss-row--selected", selected);
            _chevron.text = selected ? "▾" : "▸";
        }

        /// <summary>Play 中に鳴ったとき、少しの間光らせる。</summary>
        public void Flash()
        {
            AddToClassList("ss-row--flash");
            schedule.Execute(() => RemoveFromClassList("ss-row--flash")).StartingIn(900);
        }

        private void TogglePlay()
        {
            if (_context.Preview.IsPlaying(_slot))
            {
                _context.Preview.Stop();
            }
            else
            {
                var problem = _context.Preview.Play(_slot, _context.Library);
                if (problem != null)
                {
                    _context.Notify(problem);
                }
            }

            UpdatePlayButton();
        }

        private void UpdatePlayButton()
        {
            var playing = _context.Preview.IsPlaying(_slot);
            _play.text = playing ? "■" : "▶";
            _play.EnableInClassList("ss-row-play--playing", playing);
        }

        // バーを動かしている間は書かず、止めて少し経ってから1回だけ書く（シーンの欄は書くたびにシーンを開くため）。
        private void QueueScale(float value)
        {
            _pendingScale = value;
            _hasPending = true;
            if (_pendingWrite == null)
            {
                _pendingWrite = schedule.Execute(WriteScale);
            }

            _pendingWrite.ExecuteLater(WriteDelayMs);
        }

        private void FlushScale()
        {
            if (_pendingWrite != null && _hasPending)
            {
                _pendingWrite.Pause();
                WriteScale();
            }
        }

        private void WriteScale()
        {
            if (!_hasPending)
            {
                return;
            }

            _hasPending = false;
            var result = SoundSlotWriter.SetVolumeScale(_slot, _pendingScale);
            if (result != SoundWriteResult.Saved)
            {
                _context.Report(result);
            }

            UpdateMark();
        }

        private void UpdateMark()
        {
            _mark.EnableInClassList("ss-hidden", !SoundSlotWriter.IsChanged(_slot));
        }
    }
}
