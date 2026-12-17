using System.Collections.Generic;
using MS2026.Fortress;
using MS2026.StudioKit;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MS2026.Stage.EditorTools
{
    /// <summary>
    /// 壁・床に貼るシール。貼り方は2つ。
    /// ・自動でばらまく: 最初に見えるのは「量」「使う絵柄」「ばらまき直す」と枚数だけ（残りは閉じた「細かい設定」「1枚ずつ直す」の中）。
    /// ・1枚ずつ貼る（<see cref="StageStickerLayer.handOnly"/>）: 最初に見えるのは「貼る絵柄」「シーンで貼る」と枚数だけ。シーンビューでクリックした所に貼る。
    /// </summary>
    public sealed class PropStickerSection : PropSection
    {
        private const float TestSeconds = 1.5f;

        private StageStickerLayer _layer;
        private StagePropRole _builtRole;
        private bool _builtHasModel;
        private bool _builtHandOnly;
        private Label _count;
        private VisualElement _staleNote;
        private VisualElement _holoNote;
        private VisualElement _chips;
        private int _chipsHash;
        private Toggle _sceneToggle;
        private DropdownField _addDesign;
        private VisualElement _playButtons;
        private Label _live;
        private IVisualElementScheduledItem _rescatterJob;

        public PropStickerSection() : base("シール", "壁・床に貼るシール。スキルが当たると光って焦げます。")
        {
        }

        protected override void Build(StageProp prop)
        {
            _layer = null;
            _count = null;
            _playButtons = null;
            _builtRole = prop.role;
            _builtHasModel = prop.modelRoot != null;

            if (!StickerLayerOps.CanHaveStickers(prop))
            {
                Body.Add(StudioUi.Note("シールは壁・壊せる壁・床にだけ貼れます。", NoteKind.Info));
                return;
            }

            if (prop.modelRoot == null)
            {
                Body.Add(StudioUi.Note("モデルが入っていない物には貼れません。", NoteKind.Info));
                return;
            }

            _layer = StickerLayerOps.Find(prop);
            if (_layer == null)
            {
                BuildEmpty(prop);
                return;
            }

            _builtHandOnly = _layer.handOnly;
            if (_layer.handOnly)
            {
                BuildHandOnly(prop, _layer);
                return;
            }

            BuildMain(prop, _layer);
        }

        private void BuildEmpty(StageProp prop)
        {
            var library = AssetDatabase.LoadAssetAtPath<StickerLibrary>(StickerAssets.LibraryPath);
            if (library == null || library.designs.Count == 0)
            {
                Body.Add(StudioUi.Note("絵柄がまだありません。『絵柄の一覧を開く』から PNG を入れてください。", NoteKind.Info));
                Body.Add(StudioUi.Row(StudioUi.Button("絵柄の一覧を開く", OpenLibrary, "シールの絵柄（PNG）を入れる一覧を開きます。", small: true)));
            }

            // 床は「1枚ずつ」、壁は「自動でばらまく」を目立たせる
            var floor = prop.role == StagePropRole.Floor;
            var auto = StudioUi.Button("自動でばらまいて貼る", () =>
            {
                var layer = StickerLayerOps.Create(prop);
                if (layer != null)
                {
                    StickerLayerOps.Rescatter(prop, layer, keepHandEdited: false);
                    Selection.activeGameObject = prop.gameObject;
                }

                Bind(prop);
            }, "この物の上の面に、シールを自動でばらまいて貼ります。あとから1枚ずつ直せます。", primary: !floor);
            var hand = StudioUi.Button("1枚ずつ貼る", () =>
            {
                var layer = StickerLayerOps.Create(prop);
                if (layer != null)
                {
                    layer.handOnly = true;
                    StickerLayerOps.Rescatter(prop, layer, keepHandEdited: true);
                    Selection.activeGameObject = prop.gameObject;
                    StickerSceneTool.Begin(layer);
                }

                Bind(prop);
            }, "自動ではばらまきません。シーンビューでクリックした所に、選んだ絵柄を1枚ずつ貼ります。", primary: floor);
            Body.Add(floor ? StudioUi.Row(hand, auto) : StudioUi.Row(auto, hand));
        }

        private void BuildHandOnly(StageProp prop, StageStickerLayer layer)
        {
            AddFloorNote(prop);

            // 1. 貼る絵柄
            Body.Add(StudioUi.Styled(new Label("貼る絵柄（押して選ぶ）"), "sk-muted"));
            _chips = StudioUi.Row();
            _chips.style.flexWrap = Wrap.Wrap;
            Body.Add(_chips);
            RebuildChips(prop, layer);

            // 2. シーンで貼る
            _sceneToggle = new Toggle("シーンで貼る") { value = StickerSceneTool.Active == layer, tooltip = "オンにすると、シーンビューでクリックした所にシールを貼れます（Esc か、ほかの物を選ぶと終わります）。" };
            _sceneToggle.RegisterValueChangedCallback(e =>
            {
                if (e.newValue)
                {
                    StickerSceneTool.Begin(layer);
                }
                else if (StickerSceneTool.Active == layer)
                {
                    StickerSceneTool.End();
                }
            });
            Body.Add(_sceneToggle);
            Body.Add(StudioUi.Styled(new Label(
                "クリック: 貼る（シールの上なら選ぶ） ／ ドラッグ: 動かす ／ Q・E: 回す ／ [ ・ ]: 小さく・大きく ／ Delete: 消す ／ Esc: やめる"), "sk-muted"));

            // 3. 枚数
            _count = StudioUi.Styled(new Label(), "sk-muted");
            Body.Add(_count);

            // 必要なときだけ出す注意
            _staleNote = StudioUi.Note("モデルが変わりました。細かい設定 ›『面に合わせ直す』を押してください。", NoteKind.Warn);
            Body.Add(_staleNote);
            _holoNote = StudioUi.Note("", NoteKind.Warn);
            Body.Add(_holoNote);

            Body.Add(BuildHandOnlyDetails(prop, layer));
            AddPlayButtons(prop, layer);
            Refresh();
        }

        private VisualElement BuildHandOnlyDetails(StageProp prop, StageStickerLayer layer)
        {
            var foldout = new Foldout { text = "細かい設定", value = false, tooltip = "貼る大きさ・面に合わせ直す・自動でばらまく方にする・シールを外す など。" };
            var size = new Slider("貼る大きさの倍率", 0.5f, 2f) { value = layer.sizeScale, showInputField = true, tooltip = "これから貼るシールの大きさ（絵柄ごとの大きさのめやす × この値）。貼ったシールは [ ・ ] で変えます。" };
            size.RegisterValueChangedCallback(e =>
            {
                Undo.RecordObject(layer, "シールの大きさ");
                layer.sizeScale = e.newValue;
                EditorUtility.SetDirty(layer);
                SceneView.RepaintAll();
            });
            foldout.Add(size);

            var row = StudioUi.Row(
                StudioUi.Button("面に合わせ直す", () => StickerLayerOps.Rescatter(prop, layer, keepHandEdited: true), "モデルを変えた・動かしたときに、貼ったシールを今の面に沿わせ直します。", small: true),
                StudioUi.Button("自動でばらまく方にする", () =>
                {
                    Undo.RecordObject(layer, "自動でばらまく方にする");
                    layer.handOnly = false;
                    StickerLayerOps.Rescatter(prop, layer, keepHandEdited: true);
                    Bind(prop);
                }, "自動でもばらまくようにします。手で貼ったシールは残ります。", small: true),
                StudioUi.Button("絵柄の一覧を開く", OpenLibrary, "シールの絵柄（PNG）を足す・見え方を変える一覧を開きます。", small: true),
                RemoveButton(prop, layer));
            row.style.flexWrap = Wrap.Wrap;
            foldout.Add(row);
            return foldout;
        }

        private void AddFloorNote(StageProp prop)
        {
            // 床だけ: 敵が上を歩くので注意を1行
            if (prop.role == StagePropRole.Floor)
            {
                Body.Add(StudioUi.Note($"床のシールは敵の下に見えます。派手な絵柄や多すぎる量は敵を見づらくします（床は {StageStickerLayer.MaxFloorStickers} 枚まで）。", NoteKind.Info));
            }
        }

        private void AddPlayButtons(StageProp prop, StageStickerLayer layer)
        {
            // Play 中だけ押せる
            _live = StudioUi.Styled(new Label(), "sk-muted");
            Body.Add(_live);
            _playButtons = StudioUi.Row(
                StudioUi.Button("スキルを当ててみる", () => TestHit(prop, layer), $"Play 中に、この物の手前のまん中に、当たり続けるスキル（赤のレーザー）が {TestSeconds} 秒当たった状態を作ります。", small: true),
                StudioUi.Button("焦げを消す", () => layer.ClearMarks(), "Play 中に、この物のシールの光り・焦げを消します。", small: true));
            Body.Add(_playButtons);
        }

        private Button RemoveButton(StageProp prop, StageStickerLayer layer) =>
            StudioUi.Button("シールを外す", () =>
            {
                if (EditorUtility.DisplayDialog("シールを外す", "この物のシールを全部外します（元に戻すで戻せます）。", "外す", "やめる"))
                {
                    StickerLayerOps.Remove(layer);
                    Bind(prop);
                }
            }, "この物のシールを全部外します。", small: true);

        private void BuildMain(StageProp prop, StageStickerLayer layer)
        {
            AddFloorNote(prop);

            // 1. 量
            var density = new Slider("量", 0.2f, 2f) { value = layer.density, showInputField = true, tooltip = "シールの多さ（1 = ふつう）。変えると手で直したシールは残して、ばらまき直します。" };
            density.RegisterValueChangedCallback(e =>
            {
                Undo.RecordObject(layer, "シールの量");
                layer.density = e.newValue;
                ScheduleRescatter(prop, layer);
            });
            Body.Add(density);

            // 2. 使う絵柄
            Body.Add(StudioUi.Styled(new Label("使う絵柄（押すとオン／オフ）"), "sk-muted"));
            _chips = StudioUi.Row();
            _chips.style.flexWrap = Wrap.Wrap;
            Body.Add(_chips);
            RebuildChips(prop, layer);

            // 3. ばらまき直す
            Body.Add(StudioUi.Row(StudioUi.Button("ばらまき直す", () =>
            {
                Undo.RecordObject(layer, "シールをばらまき直す");
                layer.seed = Random.Range(1, 100000);
                StickerLayerOps.Rescatter(prop, layer, keepHandEdited: true);
            }, "別のばらまき方にします。手で直したシールは残します。", primary: true)));

            // 4. 枚数
            _count = StudioUi.Styled(new Label(), "sk-muted");
            Body.Add(_count);

            // 必要なときだけ出す注意
            _staleNote = StudioUi.Note("モデルが変わりました。『ばらまき直す』を押してください。", NoteKind.Warn);
            Body.Add(_staleNote);
            _holoNote = StudioUi.Note("", NoteKind.Warn);
            Body.Add(_holoNote);

            Body.Add(BuildDetails(prop, layer));
            Body.Add(BuildHandEdit(layer));
            AddPlayButtons(prop, layer);
            Refresh();
        }

        private VisualElement BuildDetails(StageProp prop, StageStickerLayer layer)
        {
            var foldout = new Foldout { text = "細かい設定", value = false, tooltip = "大きさ・回転のばらつき・シールを外す など。" };
            var size = new Slider("大きさの倍率", 0.5f, 2f) { value = layer.sizeScale, showInputField = true, tooltip = "絵柄ごとの大きさのめやす × この値。変えるとばらまき直します（手で直したシールは残します）。" };
            size.RegisterValueChangedCallback(e =>
            {
                Undo.RecordObject(layer, "シールの大きさ");
                layer.sizeScale = e.newValue;
                ScheduleRescatter(prop, layer);
            });
            foldout.Add(size);

            var jitter = new Slider("回転のばらつき（度）", 0f, 180f) { value = layer.rotationJitterDegrees, showInputField = true, tooltip = "自動でばらまくときに、シールをどれだけばらばらの向きにするか。0 ならまっすぐ。" };
            jitter.RegisterValueChangedCallback(e =>
            {
                Undo.RecordObject(layer, "シールの回転のばらつき");
                layer.rotationJitterDegrees = e.newValue;
                ScheduleRescatter(prop, layer);
            });
            foldout.Add(jitter);

            var row = StudioUi.Row(
                StudioUi.Button("手で直した分も消してばらまく", () => StickerLayerOps.Rescatter(prop, layer, keepHandEdited: false), "手で直したシールも消して、全部を自動でばらまき直します。", small: true),
                StudioUi.Button("1枚ずつ貼る方にする", () =>
                {
                    Undo.RecordObject(layer, "1枚ずつ貼る方にする");
                    layer.handOnly = true;
                    StickerLayerOps.Rescatter(prop, layer, keepHandEdited: true);
                    Bind(prop);
                }, "自動でばらまいたシールを消して、手で直した・足したシールだけにします。あとはクリックで1枚ずつ貼れます（元に戻すで戻せます）。", small: true),
                StudioUi.Button("絵柄の一覧を開く", OpenLibrary, "シールの絵柄（PNG）を足す・見え方を変える一覧を開きます。", small: true),
                RemoveButton(prop, layer));
            row.style.flexWrap = Wrap.Wrap;
            foldout.Add(row);
            return foldout;
        }

        private VisualElement BuildHandEdit(StageStickerLayer layer)
        {
            var foldout = new Foldout { text = "1枚ずつ直す", value = false, tooltip = "シーンビューで、シールを1枚ずつ動かす・回す・大きさを変える・消す・足す。" };
            _sceneToggle = new Toggle("シーンで直す") { value = StickerSceneTool.Active == layer, tooltip = "オンにすると、シーンビューでシールを直せます（Esc か、ほかの物を選ぶと終わります）。" };
            _sceneToggle.RegisterValueChangedCallback(e =>
            {
                if (e.newValue)
                {
                    StickerSceneTool.Begin(layer);
                }
                else if (StickerSceneTool.Active == layer)
                {
                    StickerSceneTool.End();
                }
            });
            foldout.Add(_sceneToggle);
            foldout.Add(StudioUi.Styled(new Label(
                "クリック: 選ぶ ／ Shift＋クリック: 足す ／ ドラッグ: 動かす ／ Q・E: 回す ／ [ ・ ]: 小さく・大きく ／ Delete: 消す ／ Esc: やめる\n直したシールは「ばらまき直す」でも残り、重なったら上に来ます。"), "sk-muted"));

            var names = new List<string>();
            var ids = new List<string>();
            if (layer.library != null)
            {
                foreach (var design in layer.library.designs)
                {
                    if (design != null)
                    {
                        names.Add(ChipText(design));
                        ids.Add(design.id);
                    }
                }
            }

            var current = ids.IndexOf(StickerSceneTool.AddDesignId);
            if (current < 0 && ids.Count > 0)
            {
                current = 0;
                StickerSceneTool.AddDesignId = ids[0];
            }

            _addDesign = new DropdownField("足す絵柄", names, current) { tooltip = "Shift＋クリックで足すときの絵柄。" };
            _addDesign.RegisterValueChangedCallback(e =>
            {
                var index = names.IndexOf(e.newValue);
                if (index >= 0)
                {
                    StickerSceneTool.AddDesignId = ids[index];
                }
            });
            foldout.Add(_addDesign);
            return foldout;
        }

        public override void Refresh()
        {
            if (Prop == null)
            {
                return;
            }

            // 役割・モデル・シールの有る無しが変わったら（元に戻す・外す など）作り直す
            var found = StickerLayerOps.CanHaveStickers(Prop) && Prop.modelRoot != null ? StickerLayerOps.Find(Prop) : null;
            if (Prop.role != _builtRole || (Prop.modelRoot != null) != _builtHasModel || !ReferenceEquals(found, _layer) ||
                (found != null && found.handOnly != _builtHandOnly))
            {
                Bind(Prop);
                return;
            }

            if (_layer == null || _count == null)
            {
                return;
            }

            var hand = 0;
            foreach (var p in _layer.placements)
            {
                if (p != null && p.handEdited)
                {
                    hand++;
                }
            }

            _count.text = _layer.handOnly
                ? $"シール {_layer.placements.Count} 枚（{StickerLayerOps.MaxStickers(Prop)} 枚まで）"
                : hand > 0 ? $"シール {_layer.placements.Count} 枚（手で直した {hand} 枚）" : $"シール {_layer.placements.Count} 枚";

            var playing = Application.isPlaying;
            _staleNote.style.display = !playing && StickerLayerOps.IsStale(Prop, _layer) ? DisplayStyle.Flex : DisplayStyle.None;
            var share = StickerLayerOps.HoloShare();
            var limit = (StageLookProfile.Current.stickers ?? new StickerLookSettings()).holoWarnShare;
            if (share > limit)
            {
                StudioUi.SetNote(_holoNote, $"ホログラムが全体の {share * 100f:0}% です。多いと敵が見づらくなります（目安 {limit * 100f:0}% まで）。", NoteKind.Warn);
                _holoNote.style.display = DisplayStyle.Flex;
            }
            else
            {
                _holoNote.style.display = DisplayStyle.None;
            }

            if (_layer.library != null && DesignHash(_layer.library) != _chipsHash)
            {
                RebuildChips(Prop, _layer);
            }

            if (_sceneToggle != null)
            {
                _sceneToggle.SetValueWithoutNotify(StickerSceneTool.Active == _layer);
                _sceneToggle.SetEnabled(!playing);
            }

            _playButtons.SetEnabled(playing);
            if (playing)
            {
                var glowing = 0;
                var burnt = 0;
                for (var i = 0; i < _layer.Heat.Count; i++)
                {
                    if (_layer.Heat.GetGlow(i) > 0.01f)
                    {
                        glowing++;
                    }

                    if (_layer.Heat.GetBurn(i) > 0.01f)
                    {
                        burnt++;
                    }
                }

                _live.text = $"今: 光っている {glowing} 枚 / 焦げた {burnt} 枚";
            }
            else
            {
                _live.text = "Play を押すと、ここでスキルが当たったときの見え方を試せます。";
            }
        }

        private void RebuildChips(StageProp prop, StageStickerLayer layer)
        {
            _chips.Clear();
            _chipsHash = layer.library != null ? DesignHash(layer.library) : 0;
            if (layer.library == null || layer.library.designs.Count == 0)
            {
                _chips.Add(StudioUi.Styled(new Label("絵柄がまだありません（細かい設定 › 絵柄の一覧を開く）。"), "sk-muted"));
                return;
            }

            if (layer.handOnly)
            {
                RebuildStampChips(layer);
                return;
            }

            foreach (var design in layer.library.designs)
            {
                if (design == null)
                {
                    continue;
                }

                var id = design.id;
                var on = layer.designIds.Contains(id);
                var chip = StudioUi.Chip(ChipText(design), on ? ChipKind.Accent : ChipKind.Plain,
                    on ? "使っています。押すと使わなくなり、ばらまき直します。" : "使っていません。押すと使うようにして、ばらまき直します。");
                chip.RegisterCallback<ClickEvent>(_ =>
                {
                    Undo.RecordObject(layer, "使う絵柄");
                    if (!layer.designIds.Remove(id))
                    {
                        layer.designIds.Add(id);
                    }

                    StickerLayerOps.Rescatter(prop, layer, keepHandEdited: true);
                    RebuildChips(prop, layer);
                });
                _chips.Add(chip);
            }
        }

        // 1枚ずつ貼るとき: 押した絵柄が次に貼る絵柄（1つだけ選ぶ）。
        private void RebuildStampChips(StageStickerLayer layer)
        {
            var current = StickerSceneTool.AddDesign(layer);
            if (current != null)
            {
                StickerSceneTool.AddDesignId = current.id;
            }

            foreach (var design in layer.library.designs)
            {
                if (design == null)
                {
                    continue;
                }

                var id = design.id;
                var on = current != null && current.id == id;
                var chip = StudioUi.Chip(ChipText(design), on ? ChipKind.Accent : ChipKind.Plain,
                    on ? "次にクリックで貼る絵柄です。" : "押すと、次にクリックで貼る絵柄にします。");
                chip.RegisterCallback<ClickEvent>(_ =>
                {
                    StickerSceneTool.AddDesignId = id;
                    _chips.Clear();
                    RebuildStampChips(layer);
                    SceneView.RepaintAll();
                });
                _chips.Add(chip);
            }
        }

        private static string ChipText(StickerDesign design) =>
            $"{(string.IsNullOrEmpty(design.displayName) ? "（名前なし）" : design.displayName)}（{StickerStyleNames.Display(design.style)}）";

        private static int DesignHash(StickerLibrary library)
        {
            unchecked
            {
                var hash = 17;
                foreach (var d in library.designs)
                {
                    if (d == null)
                    {
                        continue;
                    }

                    hash = hash * 31 + (d.id != null ? d.id.GetHashCode() : 0);
                    hash = hash * 31 + (d.displayName != null ? d.displayName.GetHashCode() : 0);
                    hash = hash * 31 + (int)d.style;
                }

                return hash;
            }
        }

        // スライダーを動かしている間は何度もばらまかず、止めてから1回だけ。
        private void ScheduleRescatter(StageProp prop, StageStickerLayer layer)
        {
            _rescatterJob?.Pause();
            _rescatterJob = Body.schedule.Execute(() =>
            {
                if (layer != null && prop != null)
                {
                    StickerLayerOps.Rescatter(prop, layer, keepHandEdited: true);
                }
            }).StartingIn(250);
        }

        private static void OpenLibrary()
        {
            var library = StickerAssets.EnsureDefaultLibrary();
            Selection.activeObject = library;
            EditorGUIUtility.PingObject(library);
        }

        private static void TestHit(StageProp prop, StageStickerLayer layer)
        {
            if (!Application.isPlaying || layer == null || prop == null)
            {
                return;
            }

            var bounds = prop.TryGetComponent<StagePropRenderer>(out var renderer) ? renderer.ComputeBounds() : prop.VisualBounds;
            var point = new Vector2(bounds.center.x, bounds.min.y);
            var until = EditorApplication.timeSinceStartup + TestSeconds;

            void Tick()
            {
                if (!Application.isPlaying || layer == null || EditorApplication.timeSinceStartup > until)
                {
                    EditorApplication.update -= Tick;
                    return;
                }

                layer.ReceiveHit(point, SkillSurfaceHitKind.Sustained);
            }

            EditorApplication.update += Tick;
        }
    }
}
