using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ボスウェーブ突入」の演出（2026-12-10 見本ページの B）を、ボスウェーブの「WARNING」の間（<see cref="WavePhase.BossWarning"/>）に画面いっぱいに出す。
    /// 紺色に閉じる → 顔アイコンが組み上がって目が開く → 警告テープが伸びる → 泡で画面が開く →
    /// 終わりは見本の A（アイコンが縮んで消え、テープが斜めに抜け、帯が左へ抜ける）→ ボスが右から入ってくる。
    /// 時間割は <see cref="BossIntroTimeline"/>、設定は Resources/Fortress/Feedback/BossIntro。
    /// 各PCが自分で出す（ウェーブの段階と経過秒だけを見るので、通信は増えない）。
    /// </summary>
    [AddComponentMenu("")]
    public sealed class BossIntroView : MonoBehaviour
    {
        private const int SortingOrder = 240; // HUD より上、ポーズや画面切り替えより下。
        private const string ShaderName = "Hidden/MS2026/Fortress/BossIntroCurtain";
        private const int MaxCircles = 32;

        /// <summary>演出を出すオブジェクトの名前（エディタで残り物を片付けるときにも使う）。</summary>
        public const string ObjectName = "[Feedback] BossIntro";

        private static BossIntroView _instance;
        private static BossIntroSettings _settings;

        private static readonly int CirclesId = Shader.PropertyToID("_Circles");
        private static readonly int CountId = Shader.PropertyToID("_Count");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

        private readonly Vector4[] _circles = new Vector4[MaxCircles];
        private readonly Image[] _sparkles = new Image[4];

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private RawImage _curtain;
        private Material _curtainMaterial;
        private RectTransform _tape;
        private RawImage _tapeBase;
        private RawImage _tapeDesign;
        private Image _burst;
        private RectTransform _icon;
        private RectTransform _legs;
        private RectTransform _eyes;
        private RectTransform _mouth;
        private RectTransform _band;
        private float _lastT = -1f;

        /// <summary>この演出が「WARNING」の帯の代わりに出るか（設定が有効で、絵がそろっているとき）。</summary>
        public static bool ReplacesWarning
        {
            get
            {
                var s = Settings;
                return s != null && s.HasArt && CurtainShader != null;
            }
        }

        private static Shader _shader;

        private static Shader CurtainShader => _shader != null ? _shader : _shader = Shader.Find(ShaderName);

        private static BossIntroSettings Settings
        {
            get
            {
                var s = _settings != null ? _settings : _settings = FeedbackSettingsLoader.Load<BossIntroSettings>("BossIntro");
                return s != null && s.enabled ? s : null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null)
            {
                return;
            }

            DestroyLeftovers();
            // DontSave は付けない（付けると再生を止めても消えず、止めた瞬間の絵がエディタの画面に張り付いたままになる。2026-12-10）。
            var go = new GameObject(ObjectName);
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BossIntroView>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _settings = null;
            _shader = null;
        }

        private void LateUpdate()
        {
            var def = FortressBoss.Definition;
            var show = FortressWaves.Phase == WavePhase.BossWarning && ReplacesWarning;
            var t = show ? BossIntroTimeline.ToDesignTime(FortressWaves.PhaseElapsed, def != null ? def.warningSeconds : BossIntroTimeline.DesignSeconds) : -1f;
            if (!show || t >= BossIntroTimeline.EndSeconds)
            {
                if (_canvas != null && _canvas.gameObject.activeSelf)
                {
                    _canvas.gameObject.SetActive(false);
                }

                _lastT = show ? t : -1f;
                return;
            }

            var s = Settings;
            Ensure(s);
            _canvas.gameObject.SetActive(true);
            PlaySounds(s, _lastT, t);
            _lastT = t;

            var size = _canvasRect.rect.size;
            var aspect = size.y > 0f ? size.x / size.y : 16f / 9f;
            UpdateCurtain(s, t, aspect);
            UpdateIcon(t, size);
            UpdateBand(t, size.x);
        }

        // ---- 幕（紺色に閉じて、泡で開く） ----

        private void UpdateCurtain(BossIntroSettings s, float t, float aspect)
        {
            var visible = BossIntroTimeline.CurtainVisible(t);
            _curtain.enabled = visible;
            if (!visible)
            {
                return;
            }

            var count = 0;
            // 最初の丸い穴（アイコンの場所へ縮んで閉じる）。
            var center = new Vector2(aspect * 0.5f, 0.5f + BossIntroTimeline.IconCenter.y / 1080f);
            var farthest = new Vector2(Mathf.Max(center.x, aspect - center.x), Mathf.Max(center.y, 1f - center.y)).magnitude;
            var iris = BossIntroTimeline.IrisOpen01(t);
            if (iris > 0f)
            {
                _circles[count++] = new Vector4(center.x, center.y, iris * farthest * 1.05f, 0f);
            }

            for (var i = 0; i < BossIntroTimeline.BubbleCount && count < MaxCircles; i++)
            {
                var u = BossIntroTimeline.Bubble01(t, i);
                if (u <= 0f)
                {
                    continue;
                }

                var c = BossIntroTimeline.BubbleCircle(i, aspect);
                _circles[count++] = new Vector4(c.x, c.y, c.z * BossIntroTimeline.EaseOut(u), u < 1f ? 0.9f * (1f - u) : 0f);
            }

            for (var i = count; i < MaxCircles; i++)
            {
                _circles[i] = Vector4.zero;
            }

            _curtainMaterial.SetVectorArray(CirclesId, _circles);
            _curtainMaterial.SetFloat(CountId, count);
            _curtainMaterial.SetFloat(AspectId, aspect);
            _curtainMaterial.SetColor(ColorId, s.curtainColor);
            _curtainMaterial.SetColor(RimColorId, s.bubbleRimColor);
        }

        // ---- 顔アイコン・テープ・輪・星 ----

        private void UpdateIcon(float t, Vector2 size)
        {
            var visible = BossIntroTimeline.IconVisible(t);
            var center = BossIntroTimeline.IconCenter;

            _icon.gameObject.SetActive(visible);
            if (visible)
            {
                _icon.anchoredPosition = center;
                _icon.localScale = Vector3.one * BossIntroTimeline.IconScale(t);
                _legs.localScale = new Vector3(BossIntroTimeline.LegsSpread(t), 1f, 1f);
                _eyes.localScale = new Vector3(1f, BossIntroTimeline.EyesOpen(t), 1f);
                var mouth = BossIntroTimeline.MouthScale(t);
                _mouth.localScale = new Vector3(mouth, mouth, 1f);
            }

            var tape = BossIntroTimeline.TapeLength01(t);
            _tape.gameObject.SetActive(tape > 0f);
            if (tape > 0f)
            {
                var length = tape * size.magnitude * 1.2f;
                // 終わりは斜めの線に沿って、テープの長さぶん抜けていく（見本の A）。
                var angle = BossIntroTimeline.TapeAngle * Mathf.Deg2Rad;
                var exit = BossIntroTimeline.TapeExit01(t) * length;
                _tape.anchoredPosition = BossIntroTimeline.IconCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * exit;
                _tape.sizeDelta = new Vector2(length, BossIntroTimeline.TapeHeight);
                // 横にくり返し、模様だけ流す（見本と同じ速さ）。
                var tile = TileWidth(_tapeBase.texture);
                var repeat = length / tile;
                _tapeBase.uvRect = new Rect(-repeat * 0.5f, 0f, repeat, 1f);
                _tapeDesign.uvRect = new Rect(-repeat * 0.5f - t * 480f / tile, 0f, repeat, 1f);
            }

            var burst = BossIntroTimeline.Burst(t);
            _burst.enabled = burst.y > 0f;
            if (_burst.enabled)
            {
                ((RectTransform)_burst.transform).anchoredPosition = center;
                ((RectTransform)_burst.transform).sizeDelta = Vector2.one * burst.x;
                _burst.color = new Color(1f, 1f, 1f, burst.y);
            }

            for (var i = 0; i < _sparkles.Length; i++)
            {
                var sp = BossIntroTimeline.Sparkle(t, i);
                var on = sp.x > 0.5f && t < BossIntroTimeline.OutroAt;
                _sparkles[i].enabled = on;
                if (on)
                {
                    var rt = (RectTransform)_sparkles[i].transform;
                    rt.anchoredPosition = center + BossIntroTimeline.SparkleOffsets[i];
                    rt.sizeDelta = Vector2.one * sp.x * 2f;
                    rt.localEulerAngles = new Vector3(0f, 0f, -sp.y);
                }
            }
        }

        private static float TileWidth(Texture tex)
        {
            return tex != null && tex.height > 0 ? BossIntroTimeline.TapeHeight * tex.width / tex.height : 1000f;
        }

        // ---- 下の帯「BOSS出現!!」 ----

        private void UpdateBand(float t, float width)
        {
            var x = BossIntroTimeline.BandX(t, width);
            _band.gameObject.SetActive(x.HasValue);
            if (x.HasValue)
            {
                _band.anchoredPosition = new Vector2(x.Value, BossIntroTimeline.BandY);
                _band.sizeDelta = new Vector2(width + 80f, BossIntroTimeline.BandHeight);
            }
        }

        // ---- 音 ----

        private static void PlaySounds(BossIntroSettings s, float from, float to)
        {
            if (to < from)
            {
                return;
            }

            Cross(s.popSound, BossIntroTimeline.PopAt);
            Cross(s.eyesSound, BossIntroTimeline.EyesAt);
            Cross(s.tapeSound, BossIntroTimeline.TapeAt);
            Cross(s.bubbleSound, BossIntroTimeline.BubblesAt);
            Cross(s.outroSound, BossIntroTimeline.OutroAt);

            void Cross(FortressEffect effect, float at)
            {
                if (from < at && to >= at)
                {
                    FeedbackSound.Play(effect);
                }
            }
        }

        // ---- 作る ----

        private void Ensure(BossIntroSettings s)
        {
            if (_canvas != null)
            {
                return;
            }

            var go = new GameObject("[Feedback] BossIntro Canvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f; // 高さを 1080 にそろえる（時間割の単位）。
            _canvasRect = (RectTransform)go.transform;

            _curtainMaterial = new Material(CurtainShader) { name = "BossIntroCurtain (instance)" };
            _curtainMaterial.SetVectorArray(CirclesId, _circles);
            _curtain = NewRaw("Curtain", _canvasRect, null);
            _curtain.material = _curtainMaterial;
            Stretch(_curtain.rectTransform);

            _tape = NewRect("Tape", _canvasRect);
            _tape.localEulerAngles = new Vector3(0f, 0f, BossIntroTimeline.TapeAngle);
            _tapeBase = NewRaw("Base", _tape, s.tapeBase.texture);
            Stretch(_tapeBase.rectTransform);
            _tapeDesign = NewRaw("Design", _tape, s.tapeDesign.texture);
            Stretch(_tapeDesign.rectTransform);

            _burst = NewImage("Burst", _canvasRect, RingSprite);

            _icon = NewRect("Icon", _canvasRect);
            _icon.sizeDelta = Vector2.one * BossIntroTimeline.IconSize;
            _legs = Part("Legs", s.iconLegs, new Vector2(0.5f, 0.5f));
            NewImage("Head", _icon, s.iconHead).rectTransform.sizeDelta = _icon.sizeDelta;
            // 目と口は、それぞれの真ん中を中心に大きさを変える（絵の中の位置。左上が 0,0）。
            _eyes = Part("Eyes", s.iconEyes, new Vector2(0.479f, 0.522f));
            _mouth = Part("Mouth", s.iconMouth, new Vector2(0.504f, 0.722f));

            for (var i = 0; i < _sparkles.Length; i++)
            {
                _sparkles[i] = NewImage("Sparkle" + i, _canvasRect, SparkleSprite);
            }

            _band = NewRect("Band", _canvasRect);
            var bandImage = NewImage("Bg", _band, s.band);
            Stretch(bandImage.rectTransform);
            var text = NewImage("Text", _band, s.bandText);
            var aspect = s.bandText.rect.height > 0f ? s.bandText.rect.width / s.bandText.rect.height : 4.4f;
            text.rectTransform.sizeDelta = new Vector2(BossIntroTimeline.TextHeight * aspect, BossIntroTimeline.TextHeight);
        }

        // アイコンの部品。pivot01（絵の中の位置。左上が 0,0）を中心に大きさを変えられるように、入れ物をそこへ置く。
        private RectTransform Part(string name, Sprite sprite, Vector2 pivot01)
        {
            var size = BossIntroTimeline.IconSize;
            var holder = NewRect(name, _icon);
            var offset = new Vector2((pivot01.x - 0.5f) * size, (0.5f - pivot01.y) * size);
            holder.anchoredPosition = offset;
            var image = NewImage("Art", holder, sprite);
            image.rectTransform.sizeDelta = Vector2.one * size;
            image.rectTransform.anchoredPosition = -offset;
            return holder;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite)
        {
            var image = NewRect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static RawImage NewRaw(string name, Transform parent, Texture texture)
        {
            var image = NewRect(name, parent).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// 前の版（DontSave を付けていた）で残ってしまった演出の画面を片付ける。再生の始めと、エディタで読み込んだとき（BossIntroSetup）に呼ぶ。
        /// </summary>
        public static void DestroyLeftovers()
        {
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go == null || go.transform.parent != null || !go.name.StartsWith(ObjectName, System.StringComparison.Ordinal))
                {
                    continue;
                }

                if (_instance != null && go == _instance.gameObject)
                {
                    continue;
                }

#if UNITY_EDITOR
                if (UnityEditor.EditorUtility.IsPersistent(go))
                {
                    continue;
                }
#endif
                if (Application.isPlaying)
                {
                    Destroy(go);
                }
                else
                {
                    DestroyImmediate(go);
                }
            }
        }

        // 止めたとき・消えるときは、途中の絵を残さない。
        private void OnDisable()
        {
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_curtainMaterial != null)
            {
                Destroy(_curtainMaterial);
            }
        }

        // ---- コードで作る絵（画像ファイルを増やさない） ----

        private static Sprite _ring;
        private static Sprite _sparkle;

        /// <summary>白い輪（外側にピンクのふち）。目が開いたときに広がる。</summary>
        private static Sprite RingSprite => _ring != null ? _ring : _ring = MakeSprite("BossIntroRing", 256, (dx, dy) =>
        {
            var r = Mathf.Sqrt(dx * dx + dy * dy);
            var white = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.06f * 1f);
            var pink = Mathf.Clamp01(1f - Mathf.Abs(r - 0.95f) / 0.04f);
            var a = Mathf.Max(white, pink);
            var c = Color.Lerp(new Color(1f, 0.16f, 0.58f), Color.white, white >= pink ? 1f : 0f);
            return new Color(c.r, c.g, c.b, Mathf.SmoothStep(0f, 1f, a * 1.6f));
        });

        /// <summary>4つの角がある星（キラッ）。</summary>
        private static Sprite SparkleSprite => _sparkle != null ? _sparkle : _sparkle = MakeSprite("BossIntroSparkle", 128, (dx, dy) =>
        {
            var ax = Mathf.Abs(dx);
            var ay = Mathf.Abs(dy);
            // 細くとがった十字（|x|^0.5 + |y|^0.5 < 1 の形）。
            var d = Mathf.Sqrt(ax) + Mathf.Sqrt(ay);
            var a = Mathf.Clamp01((1f - d) / 0.08f);
            return new Color(1f, 1f, 1f, a);
        });

        private static Sprite MakeSprite(string name, int size, System.Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    pixels[y * size + x] = pixel((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            return sprite;
        }
    }
}
