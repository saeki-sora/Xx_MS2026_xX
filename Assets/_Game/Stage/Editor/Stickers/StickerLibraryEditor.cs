using System.Collections.Generic;
using System.IO;
using MS2026.StudioKit;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MS2026.Stage.EditorTools
{
    /// <summary>絵柄の一覧の画面。PNG を落とすと絵柄になり、絵柄ごとに見え方・大きさ・白いふちを選べる。</summary>
    [CustomEditor(typeof(StickerLibrary))]
    public sealed class StickerLibraryEditor : Editor
    {
        private static readonly StickerStyle[] Styles = { StickerStyle.Paper, StickerStyle.Holo, StickerStyle.Puffy };

        private VisualElement _root;
        private VisualElement _rows;
        private VisualElement _note;
        private Label _summary;
        private IVisualElementScheduledItem _packJob;
        private IVisualElementScheduledItem _rebuildJob;

        private StickerLibrary Library => (StickerLibrary)target;

        public override VisualElement CreateInspectorGUI()
        {
            _root = new VisualElement();
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StudioShell.StylePath);
            if (sheet != null)
            {
                _root.styleSheets.Add(sheet);
            }

            _root.Add(StudioUi.Lead("PNG をここに落とすと絵柄になります。見え方は絵柄ごとに選べます。"));
            _root.Add(DropZone());
            _note = StudioUi.Note("", NoteKind.Warn);
            _note.style.display = DisplayStyle.None;
            _root.Add(_note);
            _summary = StudioUi.Styled(new Label(), "sk-muted");
            _root.Add(_summary);
            _rows = new VisualElement();
            _root.Add(_rows);
            _root.Add(StudioUi.Row(StudioUi.Button("絵柄を詰め直す", PackNow,
                "PNG を描き直したときなどに押す。全部の絵柄を読み直して、シールの見た目を作り直します。", small: true)));

            RebuildRows();
            _root.RegisterCallback<AttachToPanelEvent>(_ => Undo.undoRedoPerformed += OnUndoRedo);
            _root.RegisterCallback<DetachFromPanelEvent>(_ => Undo.undoRedoPerformed -= OnUndoRedo);
            return _root;
        }

        private VisualElement DropZone()
        {
            var zone = StudioUi.Card();
            zone.tooltip = "プロジェクトの PNG（複数でも可）をここへドラッグして落とします。同じ PNG は二度は入りません。";
            zone.style.minHeight = 56;
            zone.style.alignItems = Align.Center;
            zone.style.justifyContent = Justify.Center;
            zone.style.borderTopWidth = zone.style.borderBottomWidth = zone.style.borderLeftWidth = zone.style.borderRightWidth = 1;
            zone.style.borderTopColor = zone.style.borderBottomColor = zone.style.borderLeftColor = zone.style.borderRightColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            zone.Add(new Label("ここに PNG を落とす"));

            zone.RegisterCallback<DragUpdatedEvent>(_ =>
            {
                DragAndDrop.visualMode = DroppedImages().Count > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            });
            zone.RegisterCallback<DragPerformEvent>(_ =>
            {
                DragAndDrop.AcceptDrag();
                AddImages(DroppedImages());
            });
            return zone;
        }

        private static List<string> DroppedImages()
        {
            var guids = new List<string>();
            foreach (var obj in DragAndDrop.objectReferences)
            {
                if (!(obj is Texture2D))
                {
                    continue;
                }

                var path = AssetDatabase.GetAssetPath(obj);
                var ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg")
                {
                    guids.Add(AssetDatabase.AssetPathToGUID(path));
                }
            }

            return guids;
        }

        private void AddImages(List<string> guids)
        {
            var added = 0;
            Undo.RecordObject(Library, "絵柄を足す");
            foreach (var guid in guids)
            {
                if (string.IsNullOrEmpty(guid) || Library.designs.Exists(d => d != null && d.sourceGuid == guid))
                {
                    continue;
                }

                Library.designs.Add(new StickerDesign
                {
                    id = System.Guid.NewGuid().ToString("N"),
                    displayName = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)),
                    sourceGuid = guid,
                    style = StickerStyle.Paper,
                    sizeMeters = 0.35f,
                    border = true
                });
                added++;
            }

            if (added == 0)
            {
                return;
            }

            EditorUtility.SetDirty(Library);
            RebuildRows();
            SchedulePack();
        }

        private void RebuildRows()
        {
            if (_rows == null)
            {
                return;
            }

            _rows.Clear();
            var holo = 0;
            foreach (var design in Library.designs)
            {
                if (design == null)
                {
                    continue;
                }

                if (design.style == StickerStyle.Holo)
                {
                    holo++;
                }

                _rows.Add(Row(design));
            }

            _summary.text = Library.designs.Count == 0
                ? "絵柄はまだありません。"
                : $"絵柄 {Library.designs.Count} 個（ホログラム {holo} 個）";
        }

        private VisualElement Row(StickerDesign design)
        {
            var card = StudioUi.Card();
            var row = StudioUi.Row();
            row.style.alignItems = Align.Center;

            var image = new Image { scaleMode = ScaleMode.ScaleToFit, tooltip = "元の PNG。" };
            image.style.width = 44;
            image.style.height = 44;
            image.style.marginRight = 6;
            var path = AssetDatabase.GUIDToAssetPath(design.sourceGuid);
            image.image = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            row.Add(image);

            var fields = new VisualElement();
            fields.style.flexGrow = 1;
            var name = new TextField("名前") { value = design.displayName, isDelayed = true, tooltip = "一覧・スタジオに出す名前。" };
            name.RegisterValueChangedCallback(e => Change("絵柄の名前", () => design.displayName = e.newValue, rebuildMeshes: false));
            fields.Add(name);

            var choices = new List<string>();
            foreach (var s in Styles)
            {
                choices.Add(StickerStyleNames.Display(s));
            }

            var style = new DropdownField("見え方", choices, System.Array.IndexOf(Styles, design.style))
            {
                tooltip = "紙: マットで、ときどき光の帯が横切る（目立ちすぎない）。ホログラム: 虹色が流れて星がまたたく（いちばん派手）。ぷっくり: ゼリーのように盛り上がって影が付く。"
            };
            style.RegisterValueChangedCallback(e =>
            {
                var index = choices.IndexOf(e.newValue);
                if (index >= 0)
                {
                    Change("絵柄の見え方", () => design.style = Styles[index], rebuildMeshes: true);
                }
            });
            fields.Add(style);

            var size = new FloatField("大きさ（m）") { value = design.sizeMeters, isDelayed = true, tooltip = "自動でばらまくときの大きさのめやす（1辺の長さ）。次に「ばらまき直す」と効きます。" };
            size.RegisterValueChangedCallback(e => Change("絵柄の大きさ", () => design.sizeMeters = Mathf.Max(0.05f, e.newValue), rebuildMeshes: false));
            fields.Add(size);

            var border = new Toggle("白いふち") { value = design.border, tooltip = "絵の形のまわりに白いふちを付けます。" };
            border.RegisterValueChangedCallback(e => Change("白いふち", () => design.border = e.newValue, rebuildMeshes: true));
            fields.Add(border);

            if (design.slice < 0)
            {
                fields.Add(StudioUi.Styled(new Label("まだ見た目に入っていません（PNG が見つからないか、詰める前）。"), "sk-muted"));
            }

            row.Add(fields);
            row.Add(StudioUi.Button("消す", () => Remove(design), "この絵柄を一覧から消します。使っているシールは見えなくなります。", small: true));
            card.Add(row);
            return card;
        }

        private void Change(string undoName, System.Action apply, bool rebuildMeshes)
        {
            Undo.RecordObject(Library, undoName);
            apply();
            EditorUtility.SetDirty(Library);
            if (rebuildMeshes)
            {
                ScheduleMeshRebuild();
                _summary.text = $"絵柄 {Library.designs.Count} 個（ホログラム {Library.designs.FindAll(d => d != null && d.style == StickerStyle.Holo).Count} 個）";
            }
        }

        private void Remove(StickerDesign design)
        {
            var used = 0;
            foreach (var layer in StickerMeshAssets.SceneLayers())
            {
                if (layer.library != Library)
                {
                    continue;
                }

                foreach (var p in layer.placements)
                {
                    if (p != null && p.designId == design.id)
                    {
                        used++;
                    }
                }
            }

            if (used > 0 && !EditorUtility.DisplayDialog("絵柄を消す", $"この絵柄を使っている {used} 枚のシールが見えなくなります。消しますか？", "消す", "やめる"))
            {
                return;
            }

            Undo.RecordObject(Library, "絵柄を消す");
            Library.designs.Remove(design);
            EditorUtility.SetDirty(Library);
            RebuildRows();
            SchedulePack();
        }

        // 変更をまとめてから詰める（続けて変えたときに何度も詰めないように）。
        private void SchedulePack()
        {
            _packJob?.Pause();
            _packJob = _root.schedule.Execute(PackNow).StartingIn(300);
        }

        private void ScheduleMeshRebuild()
        {
            _rebuildJob?.Pause();
            _rebuildJob = _root.schedule.Execute(() => StickerMeshAssets.RebuildAllUsing(Library)).StartingIn(300);
        }

        private void PackNow()
        {
            _packJob?.Pause();
            StickerLibraryPacker.Pack(Library, out var message);
            if (string.IsNullOrEmpty(message))
            {
                _note.style.display = DisplayStyle.None;
            }
            else
            {
                StudioUi.SetNote(_note, message, NoteKind.Warn);
                _note.style.display = DisplayStyle.Flex;
            }

            RebuildRows();
        }

        private void OnUndoRedo()
        {
            if (target == null)
            {
                return;
            }

            RebuildRows();
            SchedulePack();
        }
    }
}
