using System;
using System.Collections;
using DDrive.Foundation.Handle;
using DDrive.Foundation.Identity;
using DDrive.Runtime.Audio;
using MS2026.Fortress;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Title
{
    /// <summary>
    /// 紙芝居（<see cref="TitleStory"/>）を画面の一番手前に流す。画面の部品は再生を始めたときにコードで作る（シーンには何も置かない）。
    /// 飛ばすことはできない（2026-12-16 ユーザー決定。前は握り続ける・キーで飛ばせた）。最後まで流れると、黒く消えてから <see cref="Finished"/>。
    /// 時間は Time.timeScale に左右されない。
    /// </summary>
    public sealed class TitleStoryPlayer : MonoBehaviour
    {
        /// <summary>タイトルの暗転（1000）より手前。</summary>
        public const int CanvasSortingOrder = 1100;

        private TitleStory story;
        private TitleStory.Page[] pages;

        private RectTransform canvasRect;
        private PageView viewA;
        private PageView viewB;
        private PageView current;
        private PageView previous;
        private Image flash;
        private Image fade;

        private int index = -1;
        private float pageTime;
        private float totalTime;
        private float fadeInSeconds;
        private float exitTime = -1f;
        private float exitSeconds;
        private float exitStartAlpha;
        private bool finished;
        private Coroutine pendingBgm;
        // 「次の絵で止める」効果音（鳴っている間だけ有効）。
        private Handle<SeMarker> pageSe;
        private float pageSeFadeOut;
        private bool hasPageSe;

        /// <summary>流し終わって黒くなった。</summary>
        public event Action Finished;

        public bool IsDone => finished;

        /// <summary>今の場面の番号（0 から。始まる前は -1）。</summary>
        public int PageIndex => index;

        /// <summary>
        /// 紙芝居を流し始める。流せる絵が無ければ null（呼んだ側はそのまま次へ進む）。
        /// </summary>
        public static TitleStoryPlayer Play(TitleStory story)
        {
            if (story == null || !story.IsUsable) return null;
            var go = new GameObject("[Title] Story（紙芝居）");
            var player = go.AddComponent<TitleStoryPlayer>();
            player.Begin(story);
            return player;
        }

        private void Begin(TitleStory s)
        {
            story = s;
            pages = s.UsablePages;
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

            StopPageSe();
            var se = TitleEffects.Play(page.onEnter, Vector3.zero);
            if (page.stopSeOnLeave)
            {
                pageSe = se;
                hasPageSe = se != Handle<SeMarker>.Invalid;
                pageSeFadeOut = page.seFadeOutSeconds;
            }
            ApplyBgm(page);
        }

        // この絵に替わり始めた瞬間の BGM（止める・止めて少し後に別の曲）。
        // 前の絵の「この絵の間だけ」の効果音を止める。
        private void StopPageSe()
        {
            if (!hasPageSe) return;
            hasPageSe = false;
            if (Audio.IsBound) Audio.Stop(pageSe, pageSeFadeOut);
        }

        private void OnDestroy() => StopPageSe();

        private void ApplyBgm(TitleStory.Page page)
        {
            if (page.bgmChange == TitleStoryBgmChange.Keep) return;

            if (pendingBgm != null)
            {
                StopCoroutine(pendingBgm);
                pendingBgm = null;
            }
            if (Audio.IsBound) Audio.StopBgm(page.bgmFadeOutSeconds);

            if (page.bgmChange == TitleStoryBgmChange.Switch && page.nextBgm.IsValid)
            {
                pendingBgm = StartCoroutine(PlayBgmAfter(page.nextBgm, page.nextBgmDelaySeconds));
            }
        }

        private IEnumerator PlayBgmAfter(AssetId<BgmMarker> id, float seconds)
        {
            if (seconds > 0f) yield return new WaitForSecondsRealtime(seconds);
            pendingBgm = null;
            yield return FortressAudioMix.PlayBgmWhenReady(id);
        }

        private void Update()
        {
            if (finished) return;
            var dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f); // 読み込みの引っかかりで絵が飛ばないように
            pageTime += dt;
            totalTime += dt;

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

        private void BeginExit(float seconds)
        {
            if (exitTime >= 0f || finished) return;
            StopPageSe();
            exitTime = totalTime;
            exitSeconds = seconds;
            exitStartAlpha = fade.enabled ? fade.color.a : 0f;
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            Finished?.Invoke();
        }
    }
}
