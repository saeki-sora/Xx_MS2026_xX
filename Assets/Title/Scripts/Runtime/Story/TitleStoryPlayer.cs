using System;
using MS2026.Fortress;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MS2026.Title
{
    /// <summary>
    /// 紙芝居（<see cref="TitleStory"/>）を画面の一番手前に流す。画面の部品は再生を始めたときにコードで作る（シーンには何も置かない）。
    /// 握力センサーを握り続ける（または A・スペース・Enter・Esc キー）と飛ばせる。最後まで流れるか飛ばすと、黒く消えてから <see cref="Finished"/>。
    /// 時間は Time.timeScale に左右されない。
    /// </summary>
    public sealed class TitleStoryPlayer : MonoBehaviour
    {
        /// <summary>タイトルの暗転（1000）より手前。</summary>
        public const int CanvasSortingOrder = 1100;

        private TitleStory story;
        private TitleStory.Page[] pages;
        private float gripOn;
        private float gripOff;

        private RectTransform canvasRect;
        private PageView viewA;
        private PageView viewB;
        private PageView current;
        private PageView previous;
        private Image flash;
        private Image fade;
        private CanvasGroup skipGroup;
        private Image skipRing;

        private int index = -1;
        private float pageTime;
        private float totalTime;
        private float fadeInSeconds;
        private float exitTime = -1f;
        private float exitSeconds;
        private float exitStartAlpha;
        private bool finished;

        private bool gripArmed;
        private float skipHold;

        /// <summary>流し終わって（飛ばして）黒くなった。</summary>
        public event Action Finished;

        public bool IsDone => finished;

        /// <summary>今の場面の番号（0 から。始まる前は -1）。</summary>
        public int PageIndex => index;

        /// <summary>
        /// 紙芝居を流し始める。<paramref name="gripStartThreshold"/>・<paramref name="gripReleaseThreshold"/> は飛ばすときの握りの強さ（タイトルのスタートと同じ値を渡す）。
        /// 流せる絵が無ければ null（呼んだ側はそのまま次へ進む）。
        /// </summary>
        public static TitleStoryPlayer Play(TitleStory story, float gripStartThreshold, float gripReleaseThreshold)
        {
            if (story == null || !story.IsUsable) return null;
            var go = new GameObject("[Title] Story（紙芝居）");
            var player = go.AddComponent<TitleStoryPlayer>();
            player.Begin(story, gripStartThreshold, gripReleaseThreshold);
            return player;
        }

        private void Begin(TitleStory s, float on, float off)
        {
            story = s;
            pages = s.UsablePages;
            gripOn = Mathf.Clamp(on, 0.01f, 1f);
            gripOff = Mathf.Min(off, gripOn);
            fadeInSeconds = s.fadeInSeconds;
            BuildUi();
            if (story.bgm.IsValid) StartCoroutine(FortressAudioMix.PlayBgmWhenReady(story.bgm));
            fade.color = Color.black;
            fade.enabled = true;
            ShowPage(0);
        }

        // ── 画面の部品 ─────────────────────────────

        private sealed class PageView
        {
            public RectTransform root;
            public Image image;
            public CanvasGroup group;
            public RectTransform shadow;
            public TitleStory.Page page;
            public float seed;
        }

        private void BuildUi()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasSortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)transform;

            var backdrop = CreateImage("Backdrop", transform);
            Stretch(backdrop.rectTransform);
            backdrop.color = Color.black;

            viewB = CreatePageView("Page B");
            viewA = CreatePageView("Page A");

            flash = CreateImage("Flash", transform);
            Stretch(flash.rectTransform);
            flash.enabled = false;

            fade = CreateImage("Fade", transform);
            Stretch(fade.rectTransform);

            BuildSkipUi();
        }

        private PageView CreatePageView(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            var root = (RectTransform)go.transform;
            root.SetParent(transform, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);

            // 前の絵が横へ抜けるとき、右の縁に落ちる影（紙が1枚浮いている感じ）。
            var shadow = CreateImage("Shadow", root);
            shadow.sprite = ShadowSprite();
            shadow.color = new Color(0f, 0f, 0f, 0.55f);
            var sr = shadow.rectTransform;
            sr.anchorMin = new Vector2(1f, 0f);
            sr.anchorMax = new Vector2(1f, 1f);
            sr.pivot = new Vector2(0f, 0.5f);
            sr.sizeDelta = new Vector2(90f, 0f);
            sr.anchoredPosition = Vector2.zero;

            var image = CreateImage("Image", root);
            Stretch(image.rectTransform);
            image.preserveAspect = false;

            var view = new PageView { root = root, image = image, group = go.GetComponent<CanvasGroup>(), shadow = sr };
            Hide(view);
            return view;
        }

        private void BuildSkipUi()
        {
            var go = new GameObject("Skip", typeof(RectTransform), typeof(CanvasGroup));
            var root = (RectTransform)go.transform;
            root.SetParent(transform, false);
            root.anchorMin = root.anchorMax = new Vector2(1f, 0f);
            root.pivot = new Vector2(1f, 0f);
            root.anchoredPosition = new Vector2(-48f, 40f);
            root.sizeDelta = new Vector2(260f, 84f);
            skipGroup = go.GetComponent<CanvasGroup>();
            skipGroup.alpha = 0f;

            var ringSprite = RingSprite();
            var back = CreateImage("RingBack", root);
            back.sprite = ringSprite;
            back.color = new Color(1f, 1f, 1f, 0.25f);
            PlaceRing(back.rectTransform);

            skipRing = CreateImage("Ring", root);
            skipRing.sprite = ringSprite;
            skipRing.type = Image.Type.Filled;
            skipRing.fillMethod = Image.FillMethod.Radial360;
            skipRing.fillOrigin = (int)Image.Origin360.Top;
            skipRing.fillClockwise = true;
            skipRing.fillAmount = 0f;
            skipRing.color = new Color(0.55f, 1f, 1f, 1f);
            PlaceRing(skipRing.rectTransform);

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline));
            var tr = (RectTransform)textGo.transform;
            tr.SetParent(root, false);
            tr.anchorMin = new Vector2(0f, 0f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = new Vector2(-96f, 0f);
            var text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 34;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleRight;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = "SKIP >>";
            var outline = textGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.35f, 0.1f, 0.45f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
        }

        private static void PlaceRing(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(76f, 76f);
            rt.anchoredPosition = Vector2.zero;
        }

        private static Image CreateImage(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Sprite shadowSprite;
        private static Sprite ringSprite;

        // 左が濃く右へ消える横のグラデーション。
        private static Sprite ShadowSprite()
        {
            if (shadowSprite != null) return shadowSprite;
            const int w = 64;
            var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "StoryShadow" };
            for (var x = 0; x < w; x++)
            {
                var a = 1f - x / (w - 1f);
                tex.SetPixel(x, 0, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply();
            return shadowSprite = Sprite.Create(tex, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f), 100f);
        }

        // 飛ばすゲージの輪。
        private static Sprite RingSprite()
        {
            if (ringSprite != null) return ringSprite;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "StorySkipRing" };
            var c = (size - 1) * 0.5f;
            const float outer = 62f;
            const float inner = 48f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    var a = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void Hide(PageView view)
        {
            view.page = null;
            view.root.gameObject.SetActive(false);
        }

        // ── 進行 ─────────────────────────────

        private void ShowPage(int next)
        {
            index = next;
            pageTime = 0f;
            var page = pages[next];

            // 前の絵を「previous」に回し、空いている方に新しい絵を入れる。
            if (previous != null) Hide(previous);
            previous = current;
            current = current == viewA ? viewB : viewA;
            current.page = page;
            current.seed = next * 7.31f + 3.7f;
            current.image.sprite = page.sprite;
            current.group.alpha = 1f;
            current.shadow.gameObject.SetActive(false);
            current.root.gameObject.SetActive(true);

            if (previous != null)
            {
                previous.shadow.gameObject.SetActive(false);
                var transition = next == 0 ? TitleStoryTransition.Cut : page.transition;
                // 重ね順: 引き抜き＝前の絵が上（抜けると下の新しい絵が見える）。それ以外＝新しい絵が上。
                var top = Mathf.Max(viewA.root.GetSiblingIndex(), viewB.root.GetSiblingIndex());
                if (transition == TitleStoryTransition.Slide)
                {
                    previous.root.SetSiblingIndex(top);
                    previous.shadow.gameObject.SetActive(true);
                }
                else
                {
                    current.root.SetSiblingIndex(top);
                }
                if (transition == TitleStoryTransition.Cut || page.transitionSeconds <= 0f)
                {
                    Hide(previous);
                    previous = null;
                }
            }

            if (next > 0 && (page.transition == TitleStoryTransition.Flash || page.transition == TitleStoryTransition.Punch))
            {
                flash.enabled = true;
                flash.color = page.flashColor;
            }

            TitleEffects.Play(page.onEnter, Vector3.zero);
        }

        private void Update()
        {
            if (finished) return;
            var dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f); // 読み込みの引っかかりで絵が飛ばないように
            pageTime += dt;
            totalTime += dt;

            UpdateSkip(dt);

            var page = pages[index];
            if (exitTime < 0f && pageTime >= TransitionSeconds(index) + page.seconds)
            {
                if (index + 1 < pages.Length) ShowPage(index + 1);
                else BeginExit(story.fadeOutSeconds);
                page = pages[index];
            }

            Layout(current, pageTime, 0f, 0f);
            UpdateTransition(page);
            UpdateFade(dt);
        }

        private float TransitionSeconds(int i) => i == 0 ? 0f : pages[i].transitionSeconds;

        private void UpdateTransition(TitleStory.Page page)
        {
            var dur = TransitionSeconds(index);
            var t = dur <= 0f ? 1f : Mathf.Clamp01(pageTime / dur);
            var transition = index == 0 ? TitleStoryTransition.Cut : page.transition;

            if (previous != null)
            {
                var prevTime = TransitionSeconds(index - 1) + pages[index - 1].seconds + pageTime;
                switch (transition)
                {
                    case TitleStoryTransition.Slide:
                    {
                        // 紙を横へ引き抜く: ゆっくり動き出して速く抜ける。少し傾いて、ほんの少し持ち上がる。
                        var e = TitleEase.Evaluate(TitleEaseType.InOutSine, t);
                        var w = canvasRect.rect.width;
                        Layout(previous, prevTime, -e * (w * 1.25f), -2.5f * e, 1f + 0.015f * Mathf.Sin(e * Mathf.PI));
                        break;
                    }
                    case TitleStoryTransition.Fade:
                        Layout(previous, prevTime, 0f, 0f);
                        current.group.alpha = TitleEase.Evaluate(TitleEaseType.InOutSine, t);
                        break;
                    case TitleStoryTransition.Punch:
                        Layout(previous, prevTime, 0f, 0f);
                        break;
                    default:
                        Layout(previous, prevTime, 0f, 0f);
                        break;
                }
                if (t >= 1f)
                {
                    Hide(previous);
                    previous = null;
                    current.group.alpha = 1f;
                }
            }

            if (transition == TitleStoryTransition.Punch && t < 1f)
            {
                // 大きく飛び込んで、行き過ぎずにピタッと止まる。
                var e = TitleEase.Evaluate(TitleEaseType.OutCubic, t);
                Layout(current, pageTime, 0f, 6f * (1f - e), Mathf.Lerp(1.45f, 1f, e));
                current.group.alpha = Mathf.Clamp01(t / 0.25f);
            }

            if (flash.enabled)
            {
                var fdur = Mathf.Max(0.05f, dur);
                var ft = Mathf.Clamp01(pageTime / fdur);
                var c = page.flashColor;
                var peak = transition == TitleStoryTransition.Punch ? 0.85f : 1f;
                c.a = peak * (1f - TitleEase.Evaluate(TitleEaseType.OutCubic, ft));
                flash.color = c;
                if (ft >= 1f) flash.enabled = false;
            }
        }

        // 絵の大きさ・位置・傾きを決める。extraX・extraTilt・extraScale は替わり方の分（引き抜き・ドーン）。
        private void Layout(PageView view, float time, float extraX, float extraTilt, float extraScale = 1f)
        {
            if (view?.page == null) return;
            var page = view.page;
            var rect = canvasRect.rect;
            var w = Mathf.Max(1f, rect.width);
            var h = Mathf.Max(1f, rect.height);

            // 絵を画面いっぱいに覆う大きさ（縦横比を保つ）。
            var spriteRect = page.sprite.rect;
            var spriteAspect = spriteRect.height > 0f ? spriteRect.width / spriteRect.height : w / h;
            var size = spriteAspect > w / h ? new Vector2(h * spriteAspect, h) : new Vector2(w, w / spriteAspect);
            view.root.sizeDelta = size;

            var span = Mathf.Max(0.01f, TransitionSecondsFor(view) + page.seconds);
            var u = TitleEase.Evaluate(page.moveEase, time / span);
            var zoom = Mathf.Lerp(page.zoomFrom, page.zoomTo, u);
            var pan = Vector2.Lerp(page.panFrom, page.panTo, u);
            var tilt = Mathf.Lerp(page.tiltFrom, page.tiltTo, u);

            // 揺れ（画面の高さに対する割合 → 幅・高さの割合へ）。
            var shake = TitleStoryMath.DecayingShake(time, page.shakeSeconds, view.seed) * page.shakeOnEnter
                        + TitleStoryMath.Noise(time * 16f, view.seed + 41f) * (page.rumble * 0.5f);
            shake *= story.shakeScale;
            var offset = pan + new Vector2(shake.x * h / w, shake.y);

            var scale = Mathf.Max(zoom, TitleStoryMath.RequiredCoverScale(offset, tilt, w / h)) * extraScale;
            view.root.localScale = new Vector3(scale, scale, 1f);
            view.root.anchoredPosition = new Vector2(offset.x * w + extraX, offset.y * h);
            view.root.localRotation = Quaternion.Euler(0f, 0f, tilt + extraTilt);
        }

        private float TransitionSecondsFor(PageView view)
        {
            var i = Array.IndexOf(pages, view.page);
            return i < 0 ? 0f : TransitionSeconds(i);
        }

        private void UpdateFade(float dt)
        {
            if (exitTime >= 0f)
            {
                var t = exitSeconds <= 0f ? 1f : Mathf.Clamp01((totalTime - exitTime) / exitSeconds);
                fade.enabled = true;
                fade.color = new Color(0f, 0f, 0f, Mathf.Lerp(exitStartAlpha, 1f, t));
                if (t >= 1f) Finish();
                return;
            }

            if (fade.enabled)
            {
                var a = fadeInSeconds <= 0f ? 0f : 1f - Mathf.Clamp01(totalTime / fadeInSeconds);
                fade.color = new Color(0f, 0f, 0f, a);
                if (a <= 0f) fade.enabled = false;
            }
        }

        /// <summary>今すぐ飛ばす（黒く消えてから終わる）。</summary>
        public void Skip()
        {
            BeginExit(story != null ? story.skipFadeSeconds : 0f);
        }

        private void BeginExit(float seconds)
        {
            if (exitTime >= 0f || finished) return;
            exitTime = totalTime;
            exitSeconds = seconds;
            exitStartAlpha = fade.enabled ? fade.color.a : 0f;
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            skipGroup.alpha = 0f;
            Finished?.Invoke();
        }

        // ── 飛ばす ─────────────────────────────

        private void UpdateSkip(float dt)
        {
            if (exitTime >= 0f)
            {
                skipGroup.alpha = Mathf.MoveTowards(skipGroup.alpha, 0f, dt * 4f);
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.aKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame
                                     || keyboard.enterKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
            {
                Skip();
                return;
            }

            var provider = MS2026.GripInputBridge.GripInputBridge.Provider;
            var grip = 0f;
            for (var player = 0; player < 4; player++) grip = Mathf.Max(grip, provider.GetGripValue(player));

            // スタートで握ったまま始まるので、一度ゆるめるまでは数えない。
            if (!gripArmed) gripArmed = grip <= gripOff;

            if (gripArmed && grip >= gripOn) skipHold += dt;
            else skipHold = Mathf.Max(0f, skipHold - dt * 2f);

            var need = Mathf.Max(0.1f, story.holdToSkipSeconds);
            skipRing.fillAmount = Mathf.Clamp01(skipHold / need);
            skipGroup.alpha = Mathf.MoveTowards(skipGroup.alpha, skipHold > 0f ? 1f : 0f, dt * (skipHold > 0f ? 8f : 3f));
            if (skipHold >= need) Skip();
        }
    }
}
