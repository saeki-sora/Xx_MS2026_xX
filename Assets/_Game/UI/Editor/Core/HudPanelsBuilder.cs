using DDrive.Runtime.Ui;
using MS2026.UI.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using B = MS2026.UI.EditorTools.UiTemplateBuilder;
using H = MS2026.UI.EditorTools.HudKillCounterBuilder;

namespace MS2026.UI.EditorTools
{
    /// <summary>
    /// ゲーム中HUD（画面 Hud）に、チームの絵を使った3つの部品を入れる（2026-10-17、ユーザーの見本画像どおりの配置）。
    /// ・上の中央「CoreBar」: 歯＋バーの枠（1枚の絵 teethBar_frame、2026-11-11 から）＋ ピンク→水色のバー ＋ 歯の中に「100%」。コアの体力（core.hp01）。
    ///   （2026-10-17〜11-11 は、歯のアイコン・紺の枠・バーの中央の「100%」が別々の絵だった。歯だけ揺れていたが、今は歯が枠と1枚なので数字が弾む）
    /// ・左下「PlayerPanel」: 自分のキャラの絵・「1P」の札・しまのゲージ（自分のスキルのゲージ local.skillGauge。暗い単色＝空、明るいしま＝溜まった分）。
    ///   （2026-12-04: チームの白黒の絵 HP_frame / skill_gage に差し替え。枠・札・しまに、自分のプレイヤーの色を UIOverlayTint＋CharacterColorApplier で乗せる。
    ///    前はピンクの枠に 1P の赤いキャラが描き込まれた1枚の絵で、誰が遊んでも 1P・ピンクだった。今は札の文字が「自分の札の文字」、札の中が選んだキャラの立ち絵（2026-12-08 から。顔の絵だった）。空の部分は 2026-12-07 から暗い単色）
    ///   （2026-10-31: 前は自分の熱 local.heat だったが、敵を倒して集めた光の粒のゲージに入れ替え。満タンでスキルが使える。ユーザー依頼）
    /// ・その上「OtherPlayers」: ほかの3人の丸いアイコン（other.1〜3。番号の小さい順）。灰色のアイコンの上に、つながっている人だけ番号（その人の色）とオーバーヒートの灯りを出す。
    ///   （2026-10-17: 最初は「アイコン＋熱のバー」の行だったが、バーが邪魔なのでアイコンだけの絵に差し替え。ユーザー依頼）
    ///   （2026-12-08: 丸にその人の色を乗せ、キャラの顔と番号を常に出すように。スキルが使える人は丸のまわりに虹色の炎。ユーザー依頼）
    /// UIの位置は全プレイヤー共通（ユーザー決定 2026-10-17。カメラの向きは P1〜P4 で違っても、HUD は同じ位置）。
    /// 前の「CoreStatus」（水晶のコアの札）・テンプレートの「Team」（左上の4人の熱）は消さずに隠す（ON にすれば戻る）。何度実行しても作り直すだけ。
    /// 絵は Tools/UIArt/HudSource/（白黒の絵は HudSource/Gray/）の元画像を Tools/UIArt/make_hud_panel_art.py で切り分けた Assets/_Game/UI/Art/Hud/Hud_*.png
    /// （コアのバーの Hud_CoreBar*.png だけは Tools/UIArt/make_ingame_header_art.py で作る）。
    /// </summary>
    public static class HudPanelsBuilder
    {
        public const string MenuPath = "Tools/UIスタジオ/プレイヤーのパネルとコアのバー（歯）をHUDに入れる";

        public const string CoreName = "CoreBar";
        private const string PanelName = "PlayerPanel";
        private const string OthersName = "OtherPlayers";
        private const string OldCoreName = "CoreStatus";
        private const string TemplateCoreName = "CoreHp";
        private const string TeamName = "Team";
        private const string HeatName = "LocalHeat";
        private const string DotPath = "Assets/_Game/UI/Art/Session/Session_Dot.png";

        // キャラを選んでいないとき（Game を直接 Play したとき）に出す、席ごとの顔の絵（P1 赤・P2 青・P3 緑・P4 黄 = 席の色の並び）。
        private static readonly string[] SeatIconPaths =
        {
            "Assets/RedSkill/Art/red_sd.png", "Assets/RedSkill/Art/blue_sd.png",
            "Assets/RedSkill/Art/green_sd.png", "Assets/RedSkill/Art/yellow_sd.png"
        };

        // 同じく、左下の自分の札に出す席ごとの立ち絵は、キャラのデータ（立ち絵・HUD の顔の位置）から取る（P1 赤・P2 青・P3 緑・P4 黄）。
        private static readonly string[] SeatCharacterPaths =
        {
            "Assets/CharacterSelect/Data/Characters/Chara_Alpha.asset", "Assets/CharacterSelect/Data/Characters/Chara_Beta.asset",
            "Assets/CharacterSelect/Data/Characters/Chara_Gamma.asset", "Assets/CharacterSelect/Data/Characters/Chara_Delta.asset"
        };

        // 自分の札の立ち絵（Hud_PlayerFrameGray の px）。マスク Hud_PlayerPortraitMask は札の中＋その上（頭がはみ出せる）。
        private const float PortraitMaskTop = 90f;                           // make_hud_panel_art.py の MASK_TOP
        private static readonly Vector2 PortraitMaskSize = new Vector2(269f, 374f);
        private static readonly Vector2 PortraitFace = new Vector2(148f, 150f); // 顔の真ん中を置く所（札の真ん中より少し上）
        private const float PortraitHeadSize = 180f;                          // 頭（髪の上〜あご）の高さ（2026-12-08 ユーザー「もうちょい大きめ」で 150 → 180）

        // スキルが溜まったときの虹色の炎（Hud_PlayerFlameShape の置き場所。make_hud_panel_art.py の FLAME_BOX）。
        private static readonly Rect FlameBox = new Rect(-80f, -210f, 460f, 550f);
        private static readonly Rect OtherFlameBox = new Rect(-40f, -90f, 170f, 200f); // ほかの3人の丸（Hud_OtherFlameShape。OTHER_FLAME_BOX）

        // 見本（1920×1080）から測った置き場所。
        // 絵（576×118、見本と同じ大きさ）の上端。2026-11-11 からは上の中央にウェーブの帯（HudHeaderBuilder）があるので、その下（見本どおり）。前は 26。
        internal const float CoreTop = 104f;
        private static readonly Vector2 CoreSize = new Vector2(576f, 118f);
        private static readonly Color ToothNumber = new Color(0.33f, 0.19f, 0.65f); // 歯の中の数字（見本の紫）
        private static readonly Vector2 PanelPos = new Vector2(39f, 25f);  // 左下からの位置
        private static readonly Vector2 PanelSize = new Vector2(1240f, 360f); // 白黒の絵 Hud_PlayerFrameGray の大きさ
        private const float PanelScale = 0.5f;                                // 画面の上で 620×180（前のピンクの絵 1000×320×0.615 とほぼ同じ幅）
        private const float GaugeEmptyBrightness = 0.3f;                      // しまのゲージの空の部分（しま無しの単色で、自分の色を暗く。2026-12-07 ユーザー依頼）
        private const float OthersLeft = 44f;
        private const float OthersFirstBottom = 408f;                      // 1段目の下端（画面の下から）
        private const float OthersPitch = 90f;
        private static readonly Vector2 RowSize = new Vector2(89f, 81f);   // アイコンの絵の大きさ

        private static readonly Color Navy = new Color(0.05f, 0.06f, 0.4f);
        private static readonly Color Danger = new Color(1f, 0.3f, 0.45f, 0.6f);

        private static readonly string[] ArtFiles =
        {
            "Hud_CoreBarFrame.png", "Hud_CoreBarFill.png", "Hud_CoreBarTrail.png",
            "Hud_PlayerFrameGray.png", "Hud_PlayerGaugeGray.png", "Hud_PlayerGaugeSolid.png", "Hud_PlayerPortraitMask.png", "Hud_PlayerFlameShape.png", "Hud_OtherFlameShape.png", "Hud_OtherIcon.png"
        };

        [MenuItem(MenuPath)]
        private static void BuildFromMenu()
        {
            Build(true);
        }

        /// <summary>HUD にプレイヤーのパネルとコアのバーを入れる。できたら true。</summary>
        public static bool Build(bool interactive)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Notify(interactive, "再生中は作れません。再生を止めてから実行してください。");
                return false;
            }

            var hud = UiStudioSetup.Catalog.Find(H.HudScreenId);
            var path = hud != null ? AssetDatabase.GetAssetPath(hud) : null;
            if (string.IsNullOrEmpty(path))
            {
                Notify(interactive, $"画面「{H.HudScreenId}」（ゲーム中HUD）がありません。UIスタジオの「画面」ページで「ゲーム中HUD」を作ってから実行してください。");
                return false;
            }

            ConfigureArt();
            UiStudioSetup.RegisterGameValues(UiStudioSetup.ValueCatalog);

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var screen = root.transform;
                foreach (var old in new[] { CoreName, PanelName, OthersName })
                {
                    var found = screen.Find(old);
                    if (found != null)
                    {
                        Object.DestroyImmediate(found.gameObject);
                    }
                }

                // 前の部品は消さずに隠す（ON にすれば戻る）。
                foreach (var hide in new[] { OldCoreName, TemplateCoreName, TeamName, HeatName })
                {
                    var found = screen.Find(hide);
                    if (found != null)
                    {
                        found.gameObject.SetActive(false);
                    }
                }

                BuildCore(screen);
                BuildOthers(screen);
                BuildPanel(screen);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[UIスタジオ] 「{path}」にプレイヤーのパネルとコアのバー（歯）を入れました（前のコアの札 {OldCoreName} と左上の {TeamName} は隠しました。ON にすれば戻ります）。");
            if (interactive)
            {
                EditorUtility.DisplayDialog("プレイヤーのパネルとコアのバー",
                    "ゲーム中HUD に入れました。\n\n・上の中央: コアの体力（歯のアイコン＋バー＋割合）\n・左下: 自分のパネル（しまのゲージ＝スキルのゲージ。敵を倒して集めた光の粒で溜まる）\n・その上: ほかの3人の丸いアイコン（つながっている人だけ番号が出ます）\n\n" +
                    "前のコアの札と左上の4人の熱は隠しました（消してはいません）。\nUIスタジオの「値」ページで「サンプル値で表示」をONにすると、再生しなくても見た目を確かめられます。", "OK");
            }

            return true;
        }

        // ───────── 上の中央: コアの体力（歯＋バー） ─────────

        private static void BuildCore(Transform screen)
        {
            var root = B.Rect(screen, CoreName);
            B.Place(root, new Vector2(0.5f, 1f), new Vector2(0f, -CoreTop), CoreSize);
            B.AddMotion(root.gameObject, UiMotionTrigger.OnShow, UiPreset.SlideFadeInTop, 0.45f);
            var core = H.Body(root, CoreSize, 1f); // 大きさは Body の Scale で変える（外側の出る動きとぶつからないように）

            // 3割を切ったら、枠の後ろが赤くゆっくり脈打つ（強い点滅はしない）。出し入れは外枠、脈打つのは中の絵。
            var danger = B.Rect(core, "Danger");
            B.Stretch(danger);
            danger.gameObject.AddComponent<CanvasGroup>();
            var dangerVisible = danger.gameObject.AddComponent<UiBindVisible>();
            dangerVisible.key = FortressUiKeys.CoreHp01;
            dangerVisible.condition = UiVisibleCondition.WhenLess;
            dangerVisible.threshold = 0.3f;
            var glow = H.Picture(danger, "Glow", "Hud_CoreBarFrame.png", Danger);
            Px(glow.rectTransform, CoreSize, -10f, -8f, 596f, 134f);
            B.AddMotion(glow.gameObject, UiMotionTrigger.Loop, UiPreset.Breathe, 1.2f);

            // 歯の場所の目印（絵は枠と1枚。回復の演出 HudCoreHealFx が、この後ろに光を出す）。
            var tooth = B.Rect(core, "Tooth");
            Px(tooth, CoreSize, 4f, 4f, 96f, 108f);

            // 枠（歯＋バーの枠＋空の溝が1枚の絵）。バーは溝の上に重ねる。
            var frame = H.Picture(core, "Frame", "Hud_CoreBarFrame.png", Color.white);
            Px(frame.rectTransform, CoreSize, 0f, 0f, 576f, 118f);

            // バー（白い残像・グラデーションの中身。両端の丸い絵を、左から右へ塗る）。バーは揺らさず、右から減るだけ（ユーザー決定 2026-10-17）。
            var gauge = B.Rect(core, "Gauge");
            Px(gauge, CoreSize, 111f, 45f, 450f, 25f);
            var trail = H.Picture(gauge, "Trail", "Hud_CoreBarTrail.png", new Color(1f, 1f, 1f, 0.8f));
            H.FillHorizontal(trail);
            var fill = H.Picture(gauge, "Fill", "Hud_CoreBarFill.png", Color.white);
            H.FillHorizontal(fill);
            var bindFill = fill.gameObject.AddComponent<UiBindFill>();
            bindFill.key = FortressUiKeys.CoreHp01;
            bindFill.fill = fill;
            bindFill.trail = trail;
            bindFill.smoothSeconds = 0.12f;

            // 残りの割合（歯の中。見本どおり紫の数字、% だけ小さく）。減ったら弾む（前は歯が揺れていた）。
            var percent = B.Text(core, "Percent", "100%", 34, ToothNumber, TextAnchor.MiddleCenter, true);
            percent.horizontalOverflow = HorizontalWrapMode.Overflow;
            percent.supportRichText = true;
            Px(percent.rectTransform, CoreSize, 15f, 30f, 76f, 40f);
            H.Bind(percent, FortressUiKeys.CoreHp01, "{0:0'<size=18>'%'</size>'}", 0f);
            B.AddMotion(percent.gameObject, UiMotionTrigger.OnValueDown, UiPreset.PunchScale, 0.25f, 0f, FortressUiKeys.CoreHp01);
        }

        /// <summary>コアのバーだけ作り直す（ほかの部品は触らない）。<see cref="HudHeaderBuilder"/> から呼ぶ。</summary>
        internal static void RebuildCore(Transform screen)
        {
            var old = screen.Find(CoreName);
            var index = old != null ? old.GetSiblingIndex() : -1;
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            BuildCore(screen);
            if (index >= 0)
            {
                screen.Find(CoreName).SetSiblingIndex(index);
            }
        }

        // ───────── 左下: 自分のパネル ─────────

        private static void BuildPanel(Transform screen)
        {
            var root = B.Rect(screen, PanelName);
            B.Place(root, Vector2.zero, PanelPos, PanelSize * PanelScale);
            B.AddMotion(root.gameObject, UiMotionTrigger.OnShow, UiPreset.SlideFadeInLeft, 0.45f);
            var body = H.Body(root, PanelSize, PanelScale);

            // スキルが使えるあいだ、札（立ち絵）のまわりに虹色の炎（一番後ろ。2026-12-08 ユーザー依頼）。立ち絵は下で作ってからつなぐ。
            var flame = H.Picture(body, "SkillFlame", "Hud_PlayerFlameShape.png", Color.white);
            Px(flame.rectTransform, PanelSize, FlameBox.x, FlameBox.y, FlameBox.width, FlameBox.height);
            flame.material = Resources.Load<Material>(HudSkillFlame.MaterialPath);
            flame.enabled = false;
            var skillFlame = flame.gameObject.AddComponent<HudSkillFlame>();
            skillFlame.source = HudPlayerPortrait.Source.Local;

            // しまのゲージ（枠の穴の後ろ）。スキルのゲージ: 暗い単色＝空、明るいしま＝集めた光の粒（左から伸びる）。どちらも自分の色。
            // （空の部分は 2026-12-07 から、しま無しの単色。ユーザー依頼「溜まってない所は単色で暗く」）
            // 粒が砲台に吸い込まれるのに合わせて、少しゆっくり伸ばす。
            var gaugeBack = H.Picture(body, "GaugeBack", "Hud_PlayerGaugeSolid.png", Color.white);
            Px(gaugeBack.rectTransform, PanelSize, 349f, 135f, 828f, 149f);
            Tint(gaugeBack, GaugeEmptyBrightness);
            var gaugeFill = H.Picture(body, "GaugeFill", "Hud_PlayerGaugeGray.png", Color.white);
            Px(gaugeFill.rectTransform, PanelSize, 349f, 135f, 828f, 149f);
            gaugeFill.type = Image.Type.Filled;
            gaugeFill.fillMethod = Image.FillMethod.Horizontal;
            gaugeFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            Tint(gaugeFill, 1f);
            var bindFill = gaugeFill.gameObject.AddComponent<UiBindFill>();
            bindFill.key = FortressUiKeys.LocalSkillGauge;
            bindFill.fill = gaugeFill;
            bindFill.smoothSeconds = 0.25f;

            // 枠・キャラの札・矢印の札（白黒の1枚の絵に自分の色を乗せる）。スキルが使えるようになった瞬間に弾む。
            var frame = H.Picture(body, "Frame", "Hud_PlayerFrameGray.png", Color.white);
            Px(frame.rectTransform, PanelSize, 0f, 0f, 1240f, 360f);
            Tint(frame, 1f);
            B.AddMotion(body.gameObject, UiMotionTrigger.OnValueUp, UiPreset.PunchScale, 0.35f, 0f, FortressUiKeys.LocalSkillReady);

            // キャラの札の中: 選んだキャラの立ち絵の顔のあたり（キャラ選択を通っていないときは、席ごとの立ち絵）。
            // 札の形のマスクで下と横を切り、頭は札の上にはみ出せる（前のピンクのパネルの絵と同じ見せ方。2026-12-08 ユーザー依頼「自分のアイコンは立ち絵」）。
            // 歯みがき粉のチューブは枠の絵の一部で、マスクから外してあるので、立ち絵の上に見える。
            var maskRect = B.Rect(body, "PortraitMask");
            Px(maskRect, PanelSize, 0f, -PortraitMaskTop, PortraitMaskSize.x, PortraitMaskSize.y);
            var maskImage = maskRect.gameObject.AddComponent<Image>();
            maskImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{H.ArtFolder}/Hud_PlayerPortraitMask.png");
            maskImage.raycastTarget = false;
            maskRect.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var standingRect = B.Rect(maskRect, "Portrait");
            var standing = standingRect.gameObject.AddComponent<Image>();
            standing.raycastTarget = false;
            standing.enabled = false;
            var portrait = maskRect.gameObject.AddComponent<HudPlayerPortrait>();
            portrait.source = HudPlayerPortrait.Source.Local;
            portrait.art = HudPlayerPortrait.Art.Standing;
            portrait.target = standing;
            portrait.headSize = PortraitHeadSize;
            portrait.faceAnchor = new Vector2(PortraitFace.x - PortraitMaskSize.x * 0.5f, PortraitMaskSize.y * 0.5f - (PortraitFace.y + PortraitMaskTop));
            portrait.seatStanding = SeatStanding();
            skillFlame.portrait = standing;

            // 矢印の札の文字（「1P」〜「4P」。前は絵に描き込まれていて、誰が遊んでも 1P だった）。
            var seat = B.Text(body, "SeatLabel", "1P", 56, Color.white, TextAnchor.MiddleCenter, true);
            seat.fontStyle = FontStyle.BoldAndItalic;
            seat.horizontalOverflow = HorizontalWrapMode.Overflow;
            Px(seat.rectTransform, PanelSize, 345f, 15f, 150f, 66f);
            H.Bind(seat, FortressUiKeys.LocalSeatLabel, "{0}", 0f);
        }

        /// <summary>白黒の絵に自分のプレイヤーの色を乗せる（UIOverlayTint＋CharacterColorApplier）。brightness で同じ色を暗くできる。</summary>
        private static void Tint(Image image, float brightness, CharacterColorApplier.Source source = CharacterColorApplier.Source.Local)
        {
            var tint = image.gameObject.AddComponent<UIOverlayTint>();
            tint.brightness = brightness;
            image.material = UIOverlayTint.SharedMaterial;
            var applier = image.gameObject.AddComponent<CharacterColorApplier>();
            applier.source = source;
            applier.tint = tint;
        }

        /// <summary>席ごとの立ち絵（キャラのデータの sprite・hudFace・hudHeadHeight）。キャラ選択のアセンブリを参照しないよう SerializedObject で読む。</summary>
        private static HudPlayerPortrait.StandingArt[] SeatStanding()
        {
            var arts = new HudPlayerPortrait.StandingArt[SeatCharacterPaths.Length];
            for (var i = 0; i < SeatCharacterPaths.Length; i++)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SeatCharacterPaths[i]);
                if (data == null)
                {
                    Debug.LogWarning($"[UIスタジオ] 席ごとの立ち絵のキャラのデータ「{SeatCharacterPaths[i]}」がありません。");
                    continue;
                }

                var so = new SerializedObject(data);
                arts[i] = new HudPlayerPortrait.StandingArt
                {
                    sprite = so.FindProperty("sprite")?.objectReferenceValue as Sprite,
                    face = so.FindProperty("hudFace")?.vector2Value ?? new Vector2(0.5f, 0.15f),
                    headHeight = so.FindProperty("hudHeadHeight")?.floatValue ?? 0.15f
                };
            }

            return arts;
        }

        /// <summary>その人のキャラの顔の絵（HudPlayerPortrait）を rect に入れる。</summary>
        private static Image Portrait(RectTransform rect, HudPlayerPortrait.Source source)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;
            var portrait = rect.gameObject.AddComponent<HudPlayerPortrait>();
            portrait.source = source;
            portrait.target = image;
            portrait.seatIcons = new Sprite[SeatIconPaths.Length];
            for (var i = 0; i < SeatIconPaths.Length; i++)
            {
                portrait.seatIcons[i] = AssetDatabase.LoadAssetAtPath<Sprite>(SeatIconPaths[i]);
                if (portrait.seatIcons[i] == null)
                {
                    Debug.LogWarning($"[UIスタジオ] 席ごとの顔の絵「{SeatIconPaths[i]}」がありません（スプライトとして読み込まれているか確かめてください）。");
                }
            }

            return image;
        }

        // ───────── その上: ほかの3人 ─────────

        private static void BuildOthers(Transform screen)
        {
            var root = B.Rect(screen, OthersName);
            B.Stretch(root);
            var dot = AssetDatabase.LoadAssetAtPath<Sprite>(DotPath);
            for (var s = 0; s < FortressUiKeys.OtherCount; s++)
            {
                var row = B.Rect(root, $"Other{s + 1}");
                B.Place(row, Vector2.zero, new Vector2(OthersLeft, OthersFirstBottom - s * OthersPitch), RowSize);
                B.AddMotion(row.gameObject, UiMotionTrigger.OnShow, UiPreset.SlideFadeInLeft, 0.4f, 0.08f * (s + 1));
                var body = H.Body(row, RowSize, 1f);

                // 丸（白黒の絵）にその人の色を乗せ、上にその人のキャラの顔。右下に番号（2026-12-08 ユーザー依頼。前は灰色の丸に、つながっている人だけ番号）。
                // 4人そろって遊ぶ前提なので（CPU の席も含めて）、つながっているかに関係なく出す。
                var other = (CharacterColorApplier.Source)((int)CharacterColorApplier.Source.Other1 + s);
                var who = (HudPlayerPortrait.Source)((int)HudPlayerPortrait.Source.Other1 + s);

                // その人のスキルが使えるあいだ、丸と顔のまわりに虹色の炎（一番後ろ。2026-12-08 ユーザー依頼「他3人のアイコンも」）。
                var flame = H.Picture(body, "SkillFlame", "Hud_OtherFlameShape.png", Color.white);
                Px(flame.rectTransform, RowSize, OtherFlameBox.x, OtherFlameBox.y, OtherFlameBox.width, OtherFlameBox.height);
                flame.material = Resources.Load<Material>(HudSkillFlame.MaterialPath);
                flame.enabled = false;
                var skillFlame = flame.gameObject.AddComponent<HudSkillFlame>();
                skillFlame.source = who;

                var back = H.Picture(body, "Back", "Hud_OtherIcon.png", Color.white);
                B.Stretch(back.rectTransform);
                Tint(back, 1f, other);

                var face = B.Rect(body, "Face");
                Px(face, RowSize, -6f, -10f, 92f, 92f);
                skillFlame.portrait = Portrait(face, who);

                var label = B.Text(body, "Label", $"{s + 2}P", 22, Color.white, TextAnchor.MiddleCenter, true);
                label.fontStyle = FontStyle.BoldAndItalic;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                Px(label.rectTransform, RowSize, 52f, 52f, 44f, 30f);
                var labelLine = label.gameObject.AddComponent<Outline>();
                labelLine.effectColor = Navy;
                labelLine.effectDistance = new Vector2(2f, -2f);
                H.Bind(label, FortressUiKeys.OtherLabel(s), "{0}", 0f);

                // オーバーヒートの灯りは、つながっている人だけ。
                var live = B.Rect(body, "Live");
                B.Stretch(live);
                live.gameObject.AddComponent<CanvasGroup>();
                var liveVisible = live.gameObject.AddComponent<UiBindVisible>();
                liveVisible.key = FortressUiKeys.OtherConnected(s);
                liveVisible.condition = UiVisibleCondition.WhenOn;

                // アイコンの右上: オーバーヒート中だけ赤く光る。
                var lamp = B.Rect(live, "Overheat");
                Px(lamp, RowSize, 60f, 0f, 22f, 22f);
                lamp.gameObject.AddComponent<CanvasGroup>();
                var lampVisible = lamp.gameObject.AddComponent<UiBindVisible>();
                lampVisible.key = FortressUiKeys.OtherOverheated(s);
                lampVisible.condition = UiVisibleCondition.WhenOn;
                var light = B.Rect(lamp, "Light").gameObject.AddComponent<Image>();
                B.Stretch(light.rectTransform);
                light.sprite = dot;
                light.color = new Color(1f, 0.3f, 0.4f);
                light.raycastTarget = false;
                B.AddMotion(light.gameObject, UiMotionTrigger.Loop, UiPreset.Pulse, 0.6f);
            }
        }

        // ───────── 部品 ─────────

        /// <summary>絵の左上を原点にした px（x, y, 幅, 高さ）で、親（大きさ parentSize）の中央基準に置く。</summary>
        private static void Px(RectTransform rect, Vector2 parentSize, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x + w * 0.5f - parentSize.x * 0.5f, parentSize.y * 0.5f - (y + h * 0.5f));
        }

        internal static void ConfigureArt()
        {
            foreach (var file in ArtFiles)
            {
                var path = $"{H.ArtFolder}/{file}";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                {
                    Debug.LogWarning($"[UIスタジオ] HUD の絵「{path}」がありません（Tools/UIArt/make_hud_panel_art.py・make_ingame_header_art.py で作れます）。");
                    continue;
                }

                if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
                    !importer.mipmapEnabled && importer.alphaIsTransparency && importer.npotScale == TextureImporterNPOTScale.None)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }

        private static void Notify(bool interactive, string message)
        {
            if (interactive)
            {
                EditorUtility.DisplayDialog("プレイヤーのパネルとコアのバー", message, "OK");
            }
            else
            {
                Debug.LogWarning("[UIスタジオ] " + message);
            }
        }
    }
}
