using System.Collections;
using System.Collections.Generic;
using MS2026.Fortress.Cameras;
using MS2026.Fortress.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「褒める・知らせる演出」（2026-12-04）の共通の画面。各PCが自分の画面にだけ出す（通信しない）。
    /// できること: 画面のフラッシュ（明暗を交互）／画面の縁の色の脈打ち／一瞬止める（見た目だけ。試合の時間は止めない）／
    /// 文字のポップ（画面の位置か、世界の位置に付いていく）／カメラの揺れ。
    /// 初めて使われたときに今のシーンへ「[Feedback] Overlay」を作る（Play を止めれば消える）。
    /// 重なり順はカットイン（150）の下・HUD の上。文字のフォントは <see cref="FeedbackOverlayStyle"/>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FeedbackOverlay : MonoBehaviour
    {
        public const int SortingOrder = 140;

        private static FeedbackOverlay _instance;

        private Canvas _canvas;
        private RectTransform _root;
        private RawImage _freeze;
        private Image _flash;
        private Image _edge;
        private RenderTexture _freezeTexture;
        private bool _freezing;
        private float _freezeUntil;

        private float _flashTime;
        private float _flashDuration;
        private float _flashAlpha;
        private Color _flashLight;
        private Color _flashDark;

        private float _edgeTime;
        private float _edgeDuration;
        private float _edgeStrength;
        private Color _edgeColor;

        private readonly List<FeedbackPopup> _popups = new List<FeedbackPopup>();
        private FeedbackOverlayStyle _style;

        /// <summary>今のシーンの画面（無ければ作る）。</summary>
        public static FeedbackOverlay Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[Feedback] Overlay");
                    _instance = go.AddComponent<FeedbackOverlay>();
                }

                return _instance;
            }
        }

        /// <summary>
        /// カメラのリグが無い所（研修の練習のシーン）で「このPCの人」の番号を決める（0〜3。-1 = 決めない）。
        /// 決めた係（研修の係 PracticeSceneDriver）が、いなくなるときに -1 へ戻す（2026-12-16）。
        /// </summary>
        public static int LocalPlayerOverride = -1;

        /// <summary>カメラのリグが無い所（研修の練習のシーン）で、今の画面を映しているカメラ（null = 決めない）。決めた係が外す（2026-12-16）。</summary>
        public static Camera ViewCameraOverride;

        // 「ドメインの再読み込みなしで再生」でも、前の再生で決めたままにならないように。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOverrides()
        {
            LocalPlayerOverride = -1;
            ViewCameraOverride = null;
        }

        /// <summary>このPCの人のプレイヤー番号（0〜3）。ネット対戦でないときはカメラの持ち主、分からなければ 0。</summary>
        public static int LocalPlayer
        {
            get
            {
                if (LocalPlayerOverride >= 0 && LocalPlayerOverride < 4)
                {
                    return LocalPlayerOverride;
                }

                var bootstrap = FortressNetworkBootstrap.Instance;
                if (bootstrap != null && bootstrap.LocalPlayerIndex >= 0)
                {
                    return bootstrap.LocalPlayerIndex;
                }

                var rig = FortressCameraRig.Active;
                return rig != null && ViewerIndex.IsPlayer(rig.CurrentViewer) ? rig.CurrentViewer : 0;
            }
        }

        /// <summary>今の画面を映しているカメラ。</summary>
        public static Camera ViewCamera
        {
            get
            {
                if (ViewCameraOverride != null)
                {
                    return ViewCameraOverride;
                }

                var rig = FortressCameraRig.Active;
                if (rig != null && rig.targetCamera != null)
                {
                    return rig.targetCamera;
                }

                return Camera.main;
            }
        }

        public FeedbackOverlayStyle Style => _style;

        /// <summary>この画面のいちばん外の枠（左下が 0,0。1920×1080 の割合に合わせて伸び縮みする）。演出の絵を自分で置くときの親。</summary>
        public RectTransform Root => _root;

        /// <summary>世界の位置 → <see cref="Root"/> の中の位置（左下が 0,0）。カメラの後ろなら false。</summary>
        public bool WorldToRoot(Vector3 world, out Vector2 position)
        {
            var cam = ViewCamera;
            position = Vector2.zero;
            if (cam == null)
            {
                return false;
            }

            var sp = cam.WorldToScreenPoint(world);
            var size = _root.rect.size;
            position = new Vector2(sp.x / Mathf.Max(1f, Screen.width) * size.x, sp.y / Mathf.Max(1f, Screen.height) * size.y);
            return sp.z > 0f;
        }

        /// <summary>画面の位置（ピクセル、左下が 0,0）→ <see cref="Root"/> の中の位置。</summary>
        public Vector2 ScreenToRoot(Vector2 screen)
        {
            var size = _root.rect.size;
            return new Vector2(screen.x / Mathf.Max(1f, Screen.width) * size.x, screen.y / Mathf.Max(1f, Screen.height) * size.y);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            _style = FeedbackOverlayStyle.Load();
            Build();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            if (_freezeTexture != null)
            {
                _freezeTexture.Release();
                Destroy(_freezeTexture);
            }
        }

        private void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)transform;

            _freeze = MakeFull<RawImage>("Freeze");
            _freeze.enabled = false;
            _edge = MakeFull<Image>("Edge");
            _edge.sprite = FeedbackTextures.EdgeSprite;
            _edge.enabled = false;
            _flash = MakeFull<Image>("Flash");
            _flash.enabled = false;
        }

        private T MakeFull<T>(string name) where T : Graphic
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var graphic = go.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        // ───────── フラッシュ ─────────

        /// <summary>
        /// 画面全体を光らせる。白一色だと見づらいので、<paramref name="light"/> と <paramref name="dark"/> を 0.05 秒ごとに交互に出し、
        /// <paramref name="seconds"/> で消える。<paramref name="alpha"/> は最初の濃さ。
        /// </summary>
        public void Flash(Color light, Color dark, float seconds, float alpha)
        {
            if (_style != null && !_style.allowFlash)
            {
                return;
            }

            _flashLight = light;
            _flashDark = dark;
            _flashDuration = Mathf.Max(0.02f, seconds);
            _flashTime = 0f;
            _flashAlpha = Mathf.Clamp01(alpha * (_style != null ? _style.flashScale : 1f));
            _flash.enabled = true;
        }

        // ───────── 画面の縁 ─────────

        /// <summary>画面の縁（四隅）に色を入れ、<paramref name="seconds"/> で引く。強いほど内側まで濃い。</summary>
        public void EdgePulse(Color color, float strength, float seconds)
        {
            strength = Mathf.Clamp01(strength);
            if (_edge.enabled && strength < _edgeStrength * (1f - _edgeTime / Mathf.Max(0.01f, _edgeDuration)))
            {
                return;
            }

            _edgeColor = color;
            _edgeStrength = strength;
            _edgeDuration = Mathf.Max(0.05f, seconds);
            _edgeTime = 0f;
            _edge.enabled = true;
        }

        // ───────── 一瞬止める ─────────

        /// <summary>
        /// 一瞬止める（見た目だけ）。今の画面を写真に撮り、<paramref name="seconds"/> の間その写真を出しておく。
        /// 裏でゲームは進み続ける（試合の時間・通信は止めない）。止めている最中に呼ばれたら長い方に延ばす。
        /// </summary>
        public void HitStop(float seconds)
        {
            if (seconds <= 0f || (_style != null && !_style.allowHitStop))
            {
                return;
            }

            if (_freezing)
            {
                _freezeUntil = Mathf.Max(_freezeUntil, Time.unscaledTime + seconds);
                return;
            }

            StartCoroutine(Freeze(seconds));
        }

        private IEnumerator Freeze(float seconds)
        {
            _freezing = true;
            yield return new WaitForEndOfFrame();
            var w = Mathf.Max(16, Screen.width);
            var h = Mathf.Max(16, Screen.height);
            if (_freezeTexture == null || _freezeTexture.width != w || _freezeTexture.height != h)
            {
                if (_freezeTexture != null)
                {
                    _freezeTexture.Release();
                    Destroy(_freezeTexture);
                }

                _freezeTexture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "FeedbackFreeze" };
            }

            ScreenCapture.CaptureScreenshotIntoRenderTexture(_freezeTexture);
            _freeze.texture = _freezeTexture;
            // 一部の環境（DirectX など）では写真が上下逆になる。
            _freeze.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
            _freeze.enabled = true;
            _freezeUntil = Time.unscaledTime + seconds;
            while (Time.unscaledTime < _freezeUntil)
            {
                yield return null;
            }

            _freeze.enabled = false;
            _freezing = false;
        }

        // ───────── 文字 ─────────

        /// <summary>文字を出す。位置は返ってきた物の <see cref="FeedbackPopup.FollowWorld"/> / <see cref="FeedbackPopup.AtScreen"/> で決める（既定は画面の真ん中）。</summary>
        public FeedbackPopup Popup(string text, FeedbackPopupLook look)
        {
            FeedbackPopup popup = null;
            foreach (var p in _popups)
            {
                if (!p.InUse)
                {
                    popup = p;
                    break;
                }
            }

            if (popup == null)
            {
                popup = FeedbackPopup.Create(_root, _style);
                _popups.Add(popup);
            }

            popup.Begin(text, look ?? new FeedbackPopupLook());
            return popup;
        }

        // ───────── カメラの揺れ ─────────

        /// <summary>このPCのカメラを揺らす。<paramref name="amplitude"/> はワールド単位、<paramref name="roll"/> は度。</summary>
        public static void Shake(float amplitude, float roll, float frequency, float seconds)
        {
            var rig = FortressCameraRig.Active;
            if (rig == null || seconds <= 0f)
            {
                return;
            }

            var style = _instance != null ? _instance._style : null;
            var scale = style != null ? style.shakeScale : 1f;
            if (scale <= 0f)
            {
                return;
            }

            rig.AddModifier(new SimpleShakeModifier(new SimpleShakeSettings
            {
                amplitude = amplitude * scale,
                rollAmplitude = roll * scale,
                frequency = Mathf.Max(0.1f, frequency),
                duration = seconds
            }, 1f));
        }

        private void LateUpdate()
        {
            var dt = Time.unscaledDeltaTime;
            if (_flash.enabled)
            {
                _flashTime += dt;
                var u = _flashTime / _flashDuration;
                if (u >= 1f)
                {
                    _flash.enabled = false;
                }
                else
                {
                    var c = Mathf.FloorToInt(_flashTime / 0.05f) % 2 == 0 ? _flashLight : _flashDark;
                    c.a *= _flashAlpha * (1f - u);
                    _flash.color = c;
                }
            }

            if (_edge.enabled)
            {
                _edgeTime += dt;
                var u = _edgeTime / _edgeDuration;
                if (u >= 1f)
                {
                    _edge.enabled = false;
                }
                else
                {
                    // 入りは一瞬、引きはゆっくり。
                    var a = _edgeStrength * Mathf.Min(1f, u * 12f) * (1f - u) * (1f - u);
                    var c = _edgeColor;
                    c.a *= Mathf.Clamp01(a);
                    _edge.color = c;
                    var grow = 1f + (1f - _edgeStrength) * 0.25f;
                    _edge.rectTransform.localScale = new Vector3(grow, grow, 1f);
                }
            }

            var cam = ViewCamera;
            foreach (var p in _popups)
            {
                if (p.InUse)
                {
                    p.Tick(dt, cam, _root);
                }
            }
        }
    }
}
