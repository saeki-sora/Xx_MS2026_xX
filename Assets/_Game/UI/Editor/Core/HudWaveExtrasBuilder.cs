using DDrive.Runtime.Ui;
using MS2026.Fortress;
using MS2026.UI.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using B = MS2026.UI.EditorTools.UiTemplateBuilder;
using H = MS2026.UI.EditorTools.HudKillCounterBuilder;
using W = MS2026.UI.EditorTools.HudWaveBuilder;

namespace MS2026.UI.EditorTools
{
    /// <summary>
    /// ウェーブの表示の続き（画面の外から来る敵の矢印・コーティング・歯みがきタイム・初めての人向けのヒント）を HUD に入れる。<see cref="HudWaveBuilder"/> から呼ぶ。
    /// 見た目はプロジェクトの絵（タイトル・キャラ選択・HUD のバー）とコンセプトアートに合わせた
    /// 「パステルの水色・ピンク・ラベンダー、白と紺の太い縁、すりガラスのパネル」（2026-10-25）。絵は Tools/UIArt/make_wave_art.py。
    /// </summary>
    internal static class HudWaveExtrasBuilder
    {
        internal const string EdgeName = "WaveEdgeMarkers";
        internal const string BrushName = "BrushTime";
        internal const string CoatingName = "WaveCoatingBadge";
        internal const string NewEnemiesName = "WaveNewEnemies";
        internal const string YouName = "WaveYouMarker";
        internal const string HintName = "WaveFirstHint";

        /// <summary>このビルダーが作る部品の名前（作り直すときに消す）。</summary>
        internal static readonly string[] OwnedNames = { EdgeName, BrushName, CoatingName, NewEnemiesName, YouName, HintName };

        internal static readonly Color Navy = new Color(0.09f, 0.1f, 0.31f);
        internal static readonly Color Hot = new Color(1f, 0.27f, 0.67f);
        internal static readonly Color Lavender = new Color(0.7f, 0.61f, 1f);

        public static void Build(Transform screen)
        {
            W.Remove(screen, OwnedNames);
            BuildEdgeMarkers(screen);
            BuildYouMarker(screen);
            BuildCoatingBadge(screen);
            BuildFirstHint(screen);
            BuildNewEnemies(screen);
            BuildBrushTime(screen);
        }

        // ───────── 初めての人向け ─────────

        // 試合の最初だけ、自分の砲台の上に「YOU」の矢印（場所は各PCのカメラで計算）。
        private static void BuildYouMarker(Transform screen)
        {
            var root = B.Rect(screen, YouName);
            B.Stretch(root);
            var marker = B.Rect(root, "Marker");
            marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 0.5f);
            marker.sizeDelta = new Vector2(180f, 170f);
            var arrow = H.Picture(marker, "Arrow", "Wave_Arrow.png", Color.white);
            H.Center(arrow.rectTransform, new Vector2(0f, -36f), new Vector2(84f, 84f));
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f); // 下向き（砲台を指す）
            var tag = H.Picture(marker, "Tag", "Brush_Chip.png", Color.white);
            tag.type = Image.Type.Sliced;
            H.Center(tag.rectTransform, new Vector2(0f, 42f), new Vector2(170f, 70f));
            var label = W.Glitch(H.Label(tag.rectTransform, "Label", "YOU", 46, Color.white, TextAnchor.MiddleCenter), 3f);
            B.Stretch(label.rectTransform);
            var you = root.gameObject.AddComponent<WaveYouMarker>();
            you.marker = marker;
            you.arrow = arrow.rectTransform;
            you.tag = tag.rectTransform;
            you.tinted = new Graphic[] { arrow, label };
            marker.gameObject.SetActive(false);
        }

        // 試合の最初だけ、画面の下に握り方のヒント（すりガラスのパネル）。
        private static void BuildFirstHint(Transform screen)
        {
            var root = B.Rect(screen, HintName);
            B.Place(root, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1060f, 150f));
            W.Visible(root, FortressUiKeys.WaveFirstHint, UiVisibleCondition.WhenOn, 0.5f);
            B.AddMotion(root.gameObject, UiMotionTrigger.OnShow, UiPreset.SlideFadeInBottom, 0.4f);
            var back = H.Picture(root, "Back", "Wave_Panel.png", Color.white);
            back.type = Image.Type.Sliced;
            B.Stretch(back.rectTransform);
            var hand = B.Rect(root, "Hand").gameObject.AddComponent<RawImage>();
            hand.texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{H.ArtFolder}/Brush_Hand.png");
            hand.uvRect = new Rect(0.5f, 0f, 0.5f, 1f); // 握った手
            hand.raycastTarget = false;
            H.Center(hand.rectTransform, new Vector2(-440f, 0f), new Vector2(130f, 130f));
            B.AddMotion(hand.gameObject, UiMotionTrigger.Loop, UiPreset.HeartBeat, 0.8f);
            var line1 = W.Glitch(H.Label(root, "Line1", "握ると ビーム！ 強く握るほど 太くなる！", 44, Navy, TextAnchor.MiddleLeft), 2f);
            H.Center(line1.rectTransform, new Vector2(-360f, 24f), new Vector2(860f, 60f), new Vector2(0f, 0.5f));
            var line2 = H.Label(root, "Line2", "握りっぱなしは 熱くなって しばらく撃てない（オーバーヒート）", 28, Hot, TextAnchor.MiddleLeft);
            H.Center(line2.rectTransform, new Vector2(-360f, -32f), new Vector2(860f, 40f), new Vector2(0f, 0.5f));
        }

        // 発表のとき、初めて出てくる敵のカード（最大3枚、画面の右）。中身は WaveNewEnemyCards が入れる。
        private static void BuildNewEnemies(Transform screen)
        {
            var root = B.Rect(screen, NewEnemiesName);
            B.Place(root, new Vector2(1f, 0.5f), new Vector2(-36f, -210f), new Vector2(460f, 560f));
            W.Visible(root, FortressUiKeys.WaveShowNewEnemies, UiVisibleCondition.WhenOn, 0.5f);
            B.AddMotion(root.gameObject, UiMotionTrigger.OnShow, UiPreset.SlideFadeInRight, 0.4f);
            var cards = new WaveNewEnemyCards.Card[3];
            for (var i = 0; i < cards.Length; i++)
            {
                var card = B.Rect(root, $"Card{i + 1}");
                H.Center(card, new Vector2(0f, 186f - 186f * i), new Vector2(460f, 176f));
                var back = card.gameObject.AddComponent<Image>();
                back.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{H.ArtFolder}/Wave_Panel.png");
                back.type = Image.Type.Sliced;
                back.raycastTarget = false;
                var tagBack = H.Picture(card, "TagBack", "Wave_Bar.png", Hot);
                tagBack.type = Image.Type.Sliced;
                H.Center(tagBack.rectTransform, new Vector2(-48f, 70f), new Vector2(200f, 34f));
                var tag = H.Label(tagBack.rectTransform, "Tag", "NEW ENEMY!", 24, Color.white, TextAnchor.MiddleCenter);
                B.Stretch(tag.rectTransform);
                var fallback = H.Picture(card, "Dot", "Brush_Bubble.png", Color.white);
                H.Center(fallback.rectTransform, new Vector2(-158f, -8f), new Vector2(104f, 104f));
                var picture = B.Rect(card, "Picture").gameObject.AddComponent<RawImage>();
                picture.raycastTarget = false;
                H.Center(picture.rectTransform, new Vector2(-158f, -8f), new Vector2(124f, 124f));
                B.AddMotion(picture.gameObject, UiMotionTrigger.Loop, UiPreset.Float, 1.6f);
                var title = H.Label(card, "Name", "", 34, Navy, TextAnchor.MiddleLeft);
                title.horizontalOverflow = HorizontalWrapMode.Wrap;
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 20;
                title.resizeTextMaxSize = 34;
                H.Center(title.rectTransform, new Vector2(-86f, 22f), new Vector2(300f, 46f), new Vector2(0f, 0.5f));
                // 紹介文は30文字まで（EnemyTypeDefinition.IntroTextMaxLength）。枠に収まるよう文字を小さくする。
                var body = B.Text(card, "Text", "", 26, new Color(0.25f, 0.27f, 0.5f), TextAnchor.UpperLeft);
                body.fontStyle = FontStyle.Bold;
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                body.verticalOverflow = VerticalWrapMode.Truncate;
                body.resizeTextForBestFit = true;
                body.resizeTextMinSize = 18;
                body.resizeTextMaxSize = 26;
                H.Center(body.rectTransform, new Vector2(-86f, -36f), new Vector2(300f, 86f), new Vector2(0f, 0.5f));
                cards[i] = new WaveNewEnemyCards.Card { root = card.gameObject, picture = picture, fallback = fallback, title = title, body = body };
                card.gameObject.SetActive(false);
            }

            root.gameObject.AddComponent<WaveNewEnemyCards>().cards = cards;
        }

        // 画面の外から来る敵の矢印（赤い線と同じ間だけ、画面のふちに出る）。
        private static void BuildEdgeMarkers(Transform screen)
        {
            var root = B.Rect(screen, EdgeName);
            B.Stretch(root);
            var markers = root.gameObject.AddComponent<WaveEdgeMarkers>();
            markers.arrow = AssetDatabase.LoadAssetAtPath<Sprite>($"{H.ArtFolder}/Wave_Arrow.png");
            root.SetAsFirstSibling(); // ほかの表示より奥
        }

        // ───────── コーティング（コアのバーの下） ─────────

        private static void BuildCoatingBadge(Transform screen)
        {
            var root = B.Rect(screen, CoatingName);
            B.Place(root, new Vector2(0.5f, 1f), new Vector2(60f, -166f), new Vector2(330f, 64f));
            W.Visible(root, FortressUiKeys.CoreHasCoating, UiVisibleCondition.WhenOn, 0.5f);
            B.AddMotion(root.gameObject, UiMotionTrigger.OnShow, UiPreset.PopIn, 0.3f);
            B.AddMotion(root.gameObject, UiMotionTrigger.OnValueDown, UiPreset.Shake, 0.25f, 0f, FortressUiKeys.CoreCoating);
            var back = H.Picture(root, "Back", "Brush_Chip.png", Color.white);
            back.type = Image.Type.Sliced;
            B.Stretch(back.rectTransform);
            var shine = H.Picture(root, "Sparkle", "Brush_Sparkle.png", Color.white);
            H.Center(shine.rectTransform, new Vector2(-136f, 0f), new Vector2(46f, 46f));
            B.AddMotion(shine.gameObject, UiMotionTrigger.Loop, UiPreset.Pulse, 1f);
            var label = H.Label(root, "Label", "", 28, Navy, TextAnchor.MiddleCenter);
            H.Center(label.rectTransform, new Vector2(16f, 0f), new Vector2(280f, 50f));
            H.Bind(label, FortressUiKeys.CoreCoating, "コーティング {0:0}", 0f);
        }

        // ───────── 歯みがきタイム ─────────
        // デザイン画（2026-12-14、UIデザイナーの素材。絵は Assets/_Game/UI/Art/Hud/BrushTime）。画面（1920×1080）:
        // 上の中央に「歯みがきタイム!!」のロゴ、右上に「あと○秒」の輪、真ん中にコア（歯）と四隅に4人の砲台のアイコン、
        // 左下に「みんなでにぎってキレイにしよう!!」の丸（中に握り方の手）、下にきれい度のバー（入ったときの体力 ＋ 回復する予定の分）。
        // にぎにぎするたびに、その人のアイコンからコアへ水のスプラッシュ（連番の絵）が飛ぶ（動きは BrushTimeView）。
        // 前の作り（歯のバイキン・歯ブラシ・「+1」・あと○回・4人の頑張りのバー・いま HP・結果の帯）はやめた（ユーザー決定。シンクロ！だけ残して見た目を寄せた）。

        /// <summary>「歯みがきタイム」だけを作り直す（ほかの部品は作り直さないので、手で直した分も残る）。</summary>
        public const string BrushMenuPath = "Tools/UIスタジオ/歯みがきタイムをHUDに入れる";

        internal const string BrushArtFolder = H.ArtFolder + "/BrushTime";
        private const string BrushFontPath = "Assets/HowToPlay/Art/Fonts/ZenMaruGothic-Bold.ttf";
        private const int SplashFrameCount = 24;

        /// <summary>席ごとの砲台の絵（P1 赤・P2 青・P3 緑・P4 黄）。キャラの絵が見つからないときに出す。</summary>
        private static readonly string[] SeatSpritePaths =
        {
            "Assets/RedSkill/Art/red_sd.png", "Assets/RedSkill/Art/blue_sd.png", "Assets/RedSkill/Art/green_sd.png", "Assets/RedSkill/Art/yellow_sd.png"
        };

        /// <summary>砲台のアイコンの場所（左上・右上・左下・右下。デザイン画から測った px）。</summary>
        private static readonly Vector2[] BrushIconSlots =
        {
            new Vector2(-392f, 265f), new Vector2(392f, 265f), new Vector2(-392f, -149f), new Vector2(392f, -149f)
        };

        /// <summary>ゲームの中の並びが分からないときの、P1〜P4 の場所（BrushIconSlots の番号）。</summary>
        private static readonly int[] BrushDefaultSlots = { 0, 3, 2, 1 };

        // デザイン画の色（きれい度の数字から取った）。
        private static readonly Color BrushPink = new Color(1f, 0.05f, 0.53f);
        private static readonly Color BrushBlue = new Color(0.2f, 0.52f, 0.97f);
        private static readonly Color BrushViolet = new Color(0.76f, 0.27f, 0.72f);
        private static readonly Color BrushGlow = new Color(0.66f, 0.42f, 0.95f, 0.8f);

        [MenuItem(BrushMenuPath)]
        private static void BuildBrushTimeFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("歯みがきタイム", "再生中は作れません。再生を止めてから実行してください。", "OK");
                return;
            }

            var hud = UiStudioSetup.Catalog.Find(H.HudScreenId);
            var path = hud != null ? AssetDatabase.GetAssetPath(hud) : null;
            if (string.IsNullOrEmpty(path))
            {
                EditorUtility.DisplayDialog("歯みがきタイム", $"画面「{H.HudScreenId}」（ゲーム中HUD）がありません。UIスタジオの「画面」ページで「ゲーム中HUD」を作ってから実行してください。", "OK");
                return;
            }

            ConfigureBrushArt();
            UiStudioSetup.RegisterGameValues(UiStudioSetup.ValueCatalog);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var screen = root.transform;
                var old = screen.Find(BrushName);
                var index = old != null ? old.GetSiblingIndex() : -1;
                W.Remove(screen, new[] { BrushName });
                var brush = BuildBrushTime(screen);
                if (index >= 0)
                {
                    brush.SetSiblingIndex(Mathf.Min(index, screen.childCount - 1));
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[UIスタジオ] 「{path}」に歯みがきタイムを入れました（ほかの部品はそのまま）。");
            EditorUtility.DisplayDialog("歯みがきタイム",
                "ゲーム中HUD に歯みがきタイム（デザイン画の版）を入れました。\n\n" +
                "絵は Assets/_Game/UI/Art/Hud/BrushTime にあります（同じ名前で上書きすると差し替わります）。\n" +
                "スプラッシュの速さ・届く長さ・アイコンの場所などは、HUD の「BrushTime」に付いている「歯みがきタイムの動き」で変えられます。", "OK");
        }

        /// <summary>歯みがきタイムの絵を「UIの絵（Sprite）」として読み込む。スプラッシュの連番は 512px に縮めて軽くする。</summary>
        internal static void ConfigureBrushArt()
        {
            var files = new System.Collections.Generic.List<(string path, int max)>
            {
                ($"{BrushArtFolder}/BrushTime_Logo.png", 2048), ($"{BrushArtFolder}/BrushTime_TimerFrame.png", 2048),
                ($"{BrushArtFolder}/BrushTime_TimerGage.png", 2048), ($"{BrushArtFolder}/BrushTime_TimerDot.png", 2048),
                ($"{BrushArtFolder}/BrushTime_GaugeBase.png", 2048), ($"{BrushArtFolder}/BrushTime_GaugeBar.png", 2048),
                ($"{BrushArtFolder}/BrushTime_GaugeBarWhite.png", 2048), ($"{BrushArtFolder}/BrushTime_GaugeFrame.png", 2048),
                ($"{BrushArtFolder}/BrushTime_Sticker.png", 2048)
            };
            for (var i = 0; i < SplashFrameCount; i++)
            {
                files.Add((SplashPath(i), 512));
            }

            foreach (var (path, max) in files)
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                {
                    Debug.LogWarning($"[UIスタジオ] 歯みがきタイムの絵「{path}」がありません。");
                    continue;
                }

                if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
                    !importer.mipmapEnabled && importer.alphaIsTransparency && importer.maxTextureSize == max)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = max;
                importer.SaveAndReimport();
            }
        }

        private static string SplashPath(int frame) => $"{BrushArtFolder}/Splash/BrushTime_Splash_{frame:00}.png";

        private static RectTransform BuildBrushTime(Transform screen)
        {
            var root = B.Rect(screen, BrushName);
            root.SetAsLastSibling();
            B.Stretch(root);
            W.Visible(root, FortressUiKeys.BrushActive, UiVisibleCondition.WhenOn, 0.5f);
            B.AddMotion(root.gameObject, UiMotionTrigger.OnShow, UiPreset.FadeIn, 0.3f);

            // デザイン画は白い地。ゲームの画面を淡い白で覆って、絵と文字が読めるようにする。
            var cover = B.Rect(root, "Cover").gameObject.AddComponent<Image>();
            B.Stretch(cover.rectTransform);
            cover.color = new Color(0.98f, 0.97f, 1f, 0.9f);
            cover.raycastTarget = false;

            var font = AssetDatabase.LoadAssetAtPath<Font>(BrushFontPath);
            var logo = BrushPicture(root, "Logo", "BrushTime_Logo.png");
            H.Center(logo.rectTransform, new Vector2(0f, 402f), new Vector2(660f, 154f));
            B.AddMotion(logo.gameObject, UiMotionTrigger.OnShow, UiPreset.BounceIn, 0.5f);

            // コア（歯）。BrushTimeView が、水が当たるたびにはずませる。
            var core = B.Rect(root, "Core");
            H.Center(core, new Vector2(0f, 58f), new Vector2(286f, 300f));
            B.AddMotion(core.gameObject, UiMotionTrigger.OnShow, UiPreset.PopIn, 0.4f, 0.15f);
            var tooth = H.Picture(core, "Tooth", "Brush_Tooth.png", Color.white);
            B.Stretch(tooth.rectTransform);
            B.AddMotion(tooth.gameObject, UiMotionTrigger.Loop, UiPreset.Float, 2.4f);

            // スプラッシュはコアより上、アイコンより下。
            var splashes = B.Rect(root, "Splashes");
            B.Stretch(splashes);

            var icons = new Image[4];
            for (var p = 0; p < 4; p++)
            {
                var icon = B.Rect(root, $"P{p + 1}").gameObject.AddComponent<Image>();
                icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SeatSpritePaths[p]);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                // 再生中は BrushTimeView がゲームの中の並びで置き直す。ここではデザイン画の並び（左上 赤・右下 青・左下 緑・右上 黄）。
                var slot = BrushIconSlots[BrushDefaultSlots[p]];
                H.Center(icon.rectTransform, slot, new Vector2(214f, 210f));
                // 絵の下（台座の側）をコアへ向ける（ゲームの砲台も絵の下が狙う向き）。
                var toCore = core.anchoredPosition - slot;
                icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(toCore.y, toCore.x) * Mathf.Rad2Deg + 90f);
                B.AddMotion(icon.gameObject, UiMotionTrigger.OnShow, UiPreset.PopIn, 0.35f, 0.2f + 0.06f * p);
                icons[p] = icon;
            }

            var hand = BuildBrushSticker(root);
            var timer = BuildBrushTimer(root, font, out var dot);
            var healFill = BuildBrushGauge(root, font);
            BuildBrushSync(root, font);

            var view = root.gameObject.AddComponent<BrushTimeView>();
            view.core = core;
            view.icons = icons;
            view.slots = (Vector2[])BrushIconSlots.Clone();
            view.defaultSlots = (int[])BrushDefaultSlots.Clone();
            view.iconFaceCore = 1f;
            view.seatSprites = new Sprite[4];
            for (var p = 0; p < 4; p++)
            {
                view.seatSprites[p] = AssetDatabase.LoadAssetAtPath<Sprite>(SeatSpritePaths[p]);
            }

            view.splashFrames = new Sprite[SplashFrameCount];
            for (var i = 0; i < SplashFrameCount; i++)
            {
                view.splashFrames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(SplashPath(i));
            }

            view.splashLayer = splashes;
            view.hand = hand;
            view.timerGage = timer;
            view.timerDot = dot;
            view.healFill = healFill;
            // 歯みがきの間は、普段の HUD を隠す。
            view.hideWhileBrushing = FindHiddenWhileBrushing(screen);
            return root;
        }

        /// <summary>歯みがきの間だけ隠す、普段の HUD の部品の名前。</summary>
        private static readonly string[] HiddenWhileBrushing =
        {
            "PlayerPanel", "OtherPlayers", HudHeaderBuilder.MeterName, HudHeaderBuilder.HeaderName, HudPanelsBuilder.CoreName, CoatingName
        };

        private static GameObject[] FindHiddenWhileBrushing(Transform screen)
        {
            var others = new System.Collections.Generic.List<GameObject>();
            foreach (var name in HiddenWhileBrushing)
            {
                var found = screen.Find(name);
                if (found != null)
                {
                    others.Add(found.gameObject);
                }
            }

            return others.ToArray();
        }

        /// <summary>歯みがきタイムの表示（BrushTimeView）が隠す部品を、今の HUD の部品で選び直す（部品を作り直したときに呼ぶ）。</summary>
        internal static void RefreshHiddenWhileBrushing(Transform screen)
        {
            var view = screen.GetComponentInChildren<BrushTimeView>(true);
            if (view != null)
            {
                view.hideWhileBrushing = FindHiddenWhileBrushing(screen);
            }
        }

        // 左下: 「みんなでにぎってキレイにしよう!!」の丸。中に握り方の手（開く／閉じる）。
        private static RawImage BuildBrushSticker(RectTransform root)
        {
            var sticker = B.Rect(root, "Sticker");
            H.Center(sticker, new Vector2(-745f, -318f), new Vector2(383f, 347f));
            B.AddMotion(sticker.gameObject, UiMotionTrigger.OnShow, UiPreset.SlideFadeInLeft, 0.4f, 0.1f);
            var back = BrushPicture(sticker, "Back", "BrushTime_Sticker.png");
            B.Stretch(back.rectTransform);
            var hand = B.Rect(sticker, "Hand").gameObject.AddComponent<RawImage>();
            hand.texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{H.ArtFolder}/Brush_Hand.png");
            hand.uvRect = new Rect(0f, 0f, 0.5f, 1f);
            hand.raycastTarget = false;
            H.Center(hand.rectTransform, new Vector2(-4f, -4f), new Vector2(196f, 196f)); // 絵の中の丸（中心 187,177 px・半径 130 px）
            return hand;
        }

        // 右上: 「あと ○ 秒」の輪（白い枠の上に、残り時間で減るピンクの輪と、その端の白い丸）。
        private static Image BuildBrushTimer(RectTransform root, Font font, out RectTransform dot)
        {
            var timer = B.Rect(root, "Timer");
            H.Center(timer, new Vector2(775f, 333f), new Vector2(250f, 250f));
            B.AddMotion(timer.gameObject, UiMotionTrigger.OnShow, UiPreset.SlideFadeInRight, 0.4f, 0.1f);
            var frame = BrushPicture(timer, "Frame", "BrushTime_TimerFrame.png");
            B.Stretch(frame.rectTransform);
            var gage = BrushPicture(timer, "Gage", "BrushTime_TimerGage.png");
            B.Stretch(gage.rectTransform);
            gage.type = Image.Type.Filled;
            gage.fillMethod = Image.FillMethod.Radial360;
            gage.fillOrigin = (int)Image.Origin360.Top;
            gage.fillClockwise = false;
            var fill = gage.gameObject.AddComponent<UiBindFill>();
            fill.key = FortressUiKeys.BrushTime01;
            fill.fill = gage;
            fill.smoothSeconds = 0.1f;
            var dotImage = BrushPicture(timer, "Dot", "BrushTime_TimerDot.png");
            H.Center(dotImage.rectTransform, new Vector2(0f, 94f), new Vector2(35f, 36f)); // 輪の太さの真ん中（280px の絵で半径 105px）
            dot = dotImage.rectTransform;

            var number = BrushText(timer, "Number", "10", font, 92, TextAnchor.MiddleCenter);
            H.Center(number.rectTransform, new Vector2(0f, 0f), new Vector2(170f, 120f));
            BrushFx(number, BrushPink, BrushPink, 0f, 0f);
            H.Bind(number, FortressUiKeys.BrushTimeLeft, "{0:0}", 0f);
            B.AddMotion(number.gameObject, UiMotionTrigger.OnValueDown, UiPreset.PunchScale, 0.2f, 0f, FortressUiKeys.BrushTimeLeft);
            return gage;
        }

        // 下: きれい度のバー。灰色の下地 → ピンク（入ったときの体力＋回復する予定の分まで）→ 色のグラデーション（入ったときの体力まで）→ 枠。
        // 枠の絵の「00 + 00」は消してあり（BrushTime_GaugeFrame.png）、数字はここで出す。「きれい度」と「%」は絵のまま。
        private static Graphic BuildBrushGauge(RectTransform root, Font font)
        {
            var gauge = B.Rect(root, "Gauge");
            H.Center(gauge, new Vector2(0f, -372f), new Vector2(811f, 245f));
            B.AddMotion(gauge.gameObject, UiMotionTrigger.OnShow, UiPreset.PopIn, 0.4f, 0.2f);

            var bar = B.Rect(gauge, "Bar");
            H.Center(bar, new Vector2(0f, -35f), new Vector2(760f, 121f)); // 枠の中の穴（x 31〜780・y 103〜212 px）の真ん中
            var back = BrushPicture(bar, "Back", "BrushTime_GaugeBase.png");
            B.Stretch(back.rectTransform);
            var heal = BrushPicture(bar, "Heal", "BrushTime_GaugeBarWhite.png");
            heal.color = BrushPink;
            H.FillHorizontal(heal);
            var healBind = heal.gameObject.AddComponent<UiBindFill>();
            healBind.key = FortressUiKeys.BrushEnd01;
            healBind.fill = heal;
            healBind.smoothSeconds = 0.15f;
            var health = BrushPicture(bar, "Health", "BrushTime_GaugeBar.png");
            H.FillHorizontal(health);
            var healthBind = health.gameObject.AddComponent<UiBindFill>();
            healthBind.key = FortressUiKeys.BrushStart01;
            healthBind.fill = health;
            healthBind.smoothSeconds = 0.15f;
            var frame = BrushPicture(gauge, "Frame", "BrushTime_GaugeFrame.png");
            B.Stretch(frame.rectTransform);

            // 「00 + 00」: 枠の絵の px（左上が原点）で、左の数字は x=485 に右寄せ、「+」は x=545、右の数字は x=588 から左寄せ。高さは y=38。
            var start = BrushText(gauge, "Start", "60", font, 96, TextAnchor.MiddleRight);
            H.Center(start.rectTransform, Vector2.zero, new Vector2(240f, 120f), new Vector2(1f, 0.5f), 485f - 405.5f);
            start.rectTransform.anchoredPosition = new Vector2(485f - 405.5f, 122.5f - 38f);
            BrushFx(start, BrushBlue, BrushViolet, 0.45f, 0f);
            H.Bind(start, FortressUiKeys.BrushStartHp, "{0:00}", 0f);

            var plus = BrushText(gauge, "Plus", "+", font, 72, TextAnchor.MiddleCenter);
            H.Center(plus.rectTransform, new Vector2(545f - 405.5f, 122.5f - 40f), new Vector2(80f, 100f));
            BrushFx(plus, BrushPink, BrushPink, 0f, 0f);

            var planned = BrushText(gauge, "Heal", "20", font, 96, TextAnchor.MiddleLeft);
            H.Center(planned.rectTransform, Vector2.zero, new Vector2(240f, 120f), new Vector2(0f, 0.5f), 588f - 405.5f);
            planned.rectTransform.anchoredPosition = new Vector2(588f - 405.5f, 122.5f - 38f);
            BrushFx(planned, BrushPink, BrushPink, 0f, 0f);
            H.Bind(planned, FortressUiKeys.BrushHealPlan, "{0:00}", 0.2f);
            B.AddMotion(planned.gameObject, UiMotionTrigger.OnValueUp, UiPreset.PunchScale, 0.15f, 0f, FortressUiKeys.BrushHealPlan);
            return heal;
        }

        // シンクロ！（全員がそろって握った）。きれい度の数字と同じ丸い文字・色で、白い縁と淡い紫の光。コアの上にぽんと出る。
        private static void BuildBrushSync(RectTransform root, Font font)
        {
            var sync = B.Rect(root, "Sync");
            H.Center(sync, new Vector2(0f, 58f), new Vector2(1000f, 150f));
            sync.localRotation = Quaternion.Euler(0f, 0f, 4f);
            W.Visible(sync, FortressUiKeys.BrushSyncShowing, UiVisibleCondition.WhenOn, 0.5f);
            B.AddMotion(sync.gameObject, UiMotionTrigger.OnShow, UiPreset.PopIn, 0.2f);
            var text = BrushText(sync, "Label", "シンクロ！ボーナス！", font, 84, TextAnchor.MiddleCenter);
            B.Stretch(text.rectTransform);
            BrushFx(text, BrushBlue, BrushPink, 0.3f, 0.12f);
            B.AddMotion(text.gameObject, UiMotionTrigger.Loop, UiPreset.HeartBeat, 0.6f);
        }

        private static Image BrushPicture(Transform parent, string name, string file)
        {
            return H.Picture(parent, name, $"BrushTime/{file}", Color.white);
        }

        private static Text BrushText(Transform parent, string name, string text, Font font, int size, TextAnchor anchor)
        {
            var label = B.Text(parent, name, text, size, Color.white, anchor);
            if (font != null)
            {
                label.font = font;
            }

            label.fontStyle = FontStyle.Normal;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        // 文字の色（左→右のグラデーション）と、白い縁（outline = 0 なら縁も光もなし）。
        private static void BrushFx(Text text, Color left, Color right, float slant, float outline)
        {
            var fx = text.gameObject.AddComponent<BrushTextFx>();
            fx.leftColor = left;
            fx.rightColor = right;
            fx.slant = slant;
            fx.outlineColor = outline > 0f ? Color.white : new Color(1f, 1f, 1f, 0f);
            fx.outlineWidth = outline;
            fx.glowColor = outline > 0f ? BrushGlow : new Color(1f, 1f, 1f, 0f);
            fx.glowWidth = outline * 1.7f;
        }
    }
}
