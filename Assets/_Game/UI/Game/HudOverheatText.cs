using System.Collections.Generic;
using MS2026.Fortress;
using MS2026.Fortress.Cameras;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI.Game
{
    /// <summary>
    /// HUD の「OVERHEAT」を、灼けた鉄のような文字にする（2026-12-14、見本ページ「OVERHEAT の文字」の B）。uGUI の Text に付けると:
    /// ・1文字ずつ、上から「白→黄→橙→赤」のグラデーション（文字を横に細切りにして色を付ける）
    /// ・太くて丸い縁取りと、縁取りごと下にずらした影（ほかの掛け声の文字 FeedbackTextFx と同じ作り）
    /// ・出た瞬間にポンと大きく出てから戻る
    /// ・熱いうちは1文字ずつガタガタ震え、湯気が上がる
    /// ・冷めていく（熱の値が下がる）につれて色が暗い赤→灰色に落ち、震えが止まり、湯気が増える
    /// を足す。出ている／隠れているは、親の <see cref="UiBindVisible"/>（無ければこの部品が有効か）で見る。
    /// 冷め具合は、出た瞬間の熱の値（<see cref="heatKey"/>）から今の値がどれだけ下がったかで決める。
    /// </summary>
    [RequireComponent(typeof(Text))]
    [AddComponentMenu("UI Studio/灼けた OVERHEAT の文字 (HudOverheatText)")]
    public sealed class HudOverheatText : BaseMeshEffect
    {
        [Header("熱いときの色（上から下へ）")]
        public Color top = new Color(1f, 0.984f, 0.878f, 1f);
        public Color upper = new Color(1f, 0.878f, 0.4f, 1f);
        public Color lower = new Color(1f, 0.541f, 0.122f, 1f);
        public Color bottom = new Color(1f, 0.18f, 0.18f, 1f);

        [Tooltip("1文字を横に何本に切って色を付けるか（多いほどなめらか、重い）。")]
        [Range(2, 8)]
        public int strips = 5;

        [Header("冷めていく")]
        [Tooltip("冷め具合を読む値（0〜1 の熱）。")]
        public string heatKey = FortressUiKeys.LocalHeat;

        [Tooltip("冷めきったときの明るさ（1 = 熱いときのまま）。")]
        [Range(0f, 1f)]
        public float cooledBrightness = 0.55f;

        [Tooltip("冷めきったときの色の濃さ（0 = 灰色、1 = 熱いときのまま）。")]
        [Range(0f, 1f)]
        public float cooledSaturation = 0.25f;

        [Tooltip("熱の値が取れないときに、冷めきるまでの秒数。")]
        [Min(0.1f)]
        public float fallbackSeconds = 3f;

        [Header("震え（熱いほど強い）")]
        [Tooltip("1文字ずつ震える幅（文字の大きさに対する割合）。")]
        [Range(0f, 0.1f)]
        public float shake = 0.025f;

        [Tooltip("1文字ずつ傾く角度（度）。")]
        [Range(0f, 10f)]
        public float shakeTilt = 2.5f;

        [Tooltip("1文字ずつ上下にゆらぐ幅（文字の大きさに対する割合）。")]
        [Range(0f, 0.1f)]
        public float bob = 0.02f;

        [Tooltip("震えの速さ。")]
        [Min(0f)]
        public float shakeSpeed = 26f;

        [Header("出た瞬間")]
        [Tooltip("出た瞬間の大きさ（1 = 大きくしない）。")]
        [Min(1f)]
        public float popScale = 1.7f;

        [Tooltip("大きく出てから元の大きさに戻るまでの秒数。")]
        [Min(0.01f)]
        public float popSeconds = 0.25f;

        [Header("縁取り・影")]
        public Color outlineColor = new Color(0.086f, 0.043f, 0.18f, 1f);

        [Tooltip("縁取りの太さ（文字の大きさに対する割合）。")]
        [Range(0f, 0.3f)]
        public float outlineWidth = 0.13f;

        [Tooltip("縁取りを何方向に重ねるか（多いほど丸く、重い）。")]
        [Range(4, 24)]
        public int directions = 10;

        public Color shadowColor = new Color(0.086f, 0.043f, 0.18f, 0.85f);

        [Tooltip("影を下にずらす量（文字の大きさに対する割合）。")]
        [Range(0f, 0.3f)]
        public float shadowDrop = 0.1f;

        [Header("湯気")]
        [Range(0, 12)]
        public int steamCount = 6;

        public Color steamColor = new Color(1f, 1f, 1f, 0.55f);

        [Tooltip("湯気の粒の大きさ（文字の大きさに対する割合）。")]
        [Range(0.05f, 1.5f)]
        public float steamSize = 0.45f;

        [Tooltip("湯気が上る高さ（文字の大きさに対する割合）。")]
        [Range(0f, 4f)]
        public float steamRise = 1.6f;

        [Tooltip("湯気が1回上りきるまでの回数（1秒あたり）。")]
        [Min(0.05f)]
        public float steamSpeed = 0.9f;

        [Header("自分の砲台の近くに出す（2026-12-16）")]
        [Tooltip("ON: このPCのプレイヤーの砲台の上に付いていく。OFF: HUD に置いた場所（画面の下）に出す。")]
        public bool followLocalTurret = true;

        [Tooltip("砲台から画面の上へ離す量（HUD の基準 1920×1080 での px）。")]
        public float followOffset = 130f;

        [Tooltip("画面の上からこの px の帯（WAVE の札・コアのバーがある所）には重ねない。重なるときは砲台の下に出す。")]
        public float topReserved = 230f;

        [Tooltip("画面の左右・下の端から、これ以上は離す（px）。")]
        public float screenMargin = 24f;

        /// <summary>
        /// 熱の値（0〜1）を <see cref="heatKey"/> の代わりにここから読む（null なら heatKey）。
        /// HUD が無い研修の画面で、その画面が自分の砲台の熱を渡すのに使う（2026-12-16）。
        /// </summary>
        public System.Func<float> heatSource;

        private static readonly List<UIVertex> Source = new List<UIVertex>();
        private static readonly List<UIVertex> Fill = new List<UIVertex>();
        private static readonly List<UIVertex> Result = new List<UIVertex>();
        private static Sprite s_steamSprite;

        private Text _text;
        private UiBindVisible _bind;
        private bool _wasVisible;
        private float _age;
        private float _heatAtShow;
        private float _cool01;
        private float _heat01Shake;
        private Image[] _steam;
        private LaserTurret _turret;
        private int _turretPlayer = -1;
        private Canvas _canvas;

        /// <summary>出てからの秒数（見せていないときは使わない）。</summary>
        public float Age => _age;

        /// <summary>冷め具合（0 = 出た瞬間の熱さ、1 = 冷めきった）。</summary>
        public float Cool01 => _cool01;

        protected override void OnEnable()
        {
            base.OnEnable();
            _text = GetComponent<Text>();
            _bind = GetComponentInParent<UiBindVisible>();
            _wasVisible = false;
        }

        protected override void OnDisable()
        {
            SetSteamVisible(false);
            base.OnDisable();
        }

        private float ReadHeat() => heatSource != null ? heatSource() : UiValues.GetNumber(heatKey, 0f);

        private bool IsShown => _bind != null ? _bind.isActiveAndEnabled && _bind.IsVisible : isActiveAndEnabled;

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            var shown = IsShown;
            if (shown && !_wasVisible)
            {
                _age = 0f;
                _heatAtShow = ReadHeat();
            }

            _wasVisible = shown;
            if (!shown)
            {
                SetSteamVisible(false);
                return;
            }

            _age += Time.unscaledDeltaTime;
            // オーバーヒート中の熱は下がる一方なので、出ている間の一番高い値を「出た瞬間の熱さ」にする
            // （出た瞬間にまだ値が届いていなくても、次の画面で正しくなる）。
            var heat = ReadHeat();
            _heatAtShow = Mathf.Max(_heatAtShow, heat);
            _cool01 = _heatAtShow > 0.05f
                ? Mathf.Clamp01(1f - (heat / _heatAtShow))
                : Mathf.Clamp01(_age / fallbackSeconds);
            _heat01Shake = 1f - _cool01;
            UpdateSteam();
            if (graphic != null)
            {
                graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
            {
                return;
            }

            if (_text == null)
            {
                _text = GetComponent<Text>();
            }

            Source.Clear();
            vh.GetUIVertexStream(Source);
            var count = Source.Count;
            if (count < 6)
            {
                return;
            }

            var size = _text != null ? _text.fontSize : 72;
            var playing = Application.isPlaying;
            var cool = playing ? _cool01 : 0f;
            var amp = playing ? _heat01Shake : 0f;
            var pop = playing && _age < popSeconds ? Mathf.Lerp(popScale, 1f, EaseOutBack(_age / popSeconds)) : 1f;
            var time = playing ? Time.unscaledTime : 0f;

            // 文字全体の真ん中（出た瞬間の大きさはここを中心に）。
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (var i = 0; i < count; i++)
            {
                var p = Source[i].position;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }

            var center = (min + max) * 0.5f;
            var n = Mathf.Max(1, strips);
            Fill.Clear();
            for (int q = 0, g = 0; q + 5 < count; q += 6, g++)
            {
                // Text の1文字は「左上・右上・右下・右下・左下・左上」の順。
                var tl = Source[q];
                var tr = Source[q + 1];
                var br = Source[q + 2];
                var bl = Source[q + 4];
                var glyphCenter = (Vector2)(tl.position + tr.position + br.position + bl.position) * 0.25f;
                var alpha = tl.color.a / 255f;

                var j = Mathf.Sin((time * shakeSpeed) + (g * 2.1f)) * amp;
                var jy = Mathf.Cos((time * shakeSpeed * 0.85f) + (g * 1.3f)) * amp;
                var wave = Mathf.Sin((time * 9f) + g) * amp;
                var offset = new Vector2(j * shake * size, ((jy * shake) + (wave * bob)) * size);
                var rot = Quaternion.Euler(0f, 0f, j * shakeTilt);

                for (var s = 0; s < n; s++)
                {
                    var t0 = (float)s / n;
                    var t1 = (float)(s + 1) / n;
                    var l0 = Lerp(tl, bl, t0);
                    var r0 = Lerp(tr, br, t0);
                    var l1 = Lerp(tl, bl, t1);
                    var r1 = Lerp(tr, br, t1);
                    var c0 = ColorAt(t0, cool, alpha);
                    var c1 = ColorAt(t1, cool, alpha);
                    l0.color = r0.color = c0;
                    l1.color = r1.color = c1;
                    l0 = Place(l0, glyphCenter, rot, offset, center, pop);
                    r0 = Place(r0, glyphCenter, rot, offset, center, pop);
                    l1 = Place(l1, glyphCenter, rot, offset, center, pop);
                    r1 = Place(r1, glyphCenter, rot, offset, center, pop);
                    Fill.Add(l0);
                    Fill.Add(r0);
                    Fill.Add(r1);
                    Fill.Add(r1);
                    Fill.Add(l1);
                    Fill.Add(l0);
                }
            }

            var width = size * outlineWidth * pop;
            var drop = size * shadowDrop * pop;
            var dirs = outlineWidth > 0f ? Mathf.Max(4, directions) : 0;

            Result.Clear();
            if (shadowColor.a > 0f && drop > 0f)
            {
                AddRing(dirs, width, new Vector2(0f, -drop), shadowColor);
            }

            if (dirs > 0)
            {
                AddRing(dirs, width, Vector2.zero, outlineColor);
            }

            Result.AddRange(Fill);
            vh.Clear();
            vh.AddUIVertexTriangleStream(Result);
        }

        // 上（t=0）から下（t=1）への熱い色。冷めるほど暗く、灰色に寄せる。
        private Color32 ColorAt(float t, float cool, float alpha)
        {
            Color c;
            if (t < 0.3f)
            {
                c = Color.Lerp(top, upper, t / 0.3f);
            }
            else if (t < 0.62f)
            {
                c = Color.Lerp(upper, lower, (t - 0.3f) / 0.32f);
            }
            else
            {
                c = Color.Lerp(lower, bottom, (t - 0.62f) / 0.38f);
            }

            var gray = c.grayscale;
            var sat = Mathf.Lerp(1f, cooledSaturation, cool);
            var bright = Mathf.Lerp(1f, cooledBrightness, cool);
            c = Color.Lerp(new Color(gray, gray, gray), c, sat) * bright;
            c.a = alpha;
            return c;
        }

        private static UIVertex Lerp(UIVertex a, UIVertex b, float t)
        {
            var v = a;
            v.position = Vector3.Lerp(a.position, b.position, t);
            v.uv0 = Vector4.Lerp(a.uv0, b.uv0, t);
            v.uv1 = Vector4.Lerp(a.uv1, b.uv1, t);
            return v;
        }

        private static UIVertex Place(UIVertex v, Vector2 glyphCenter, Quaternion rot, Vector2 offset, Vector2 center, float pop)
        {
            var p = (Vector2)v.position;
            p = glyphCenter + (Vector2)(rot * (p - glyphCenter)) + offset;
            p = center + ((p - center) * pop);
            v.position = new Vector3(p.x, p.y, v.position.z);
            return v;
        }

        private static void AddRing(int dirs, float width, Vector2 offset, Color color)
        {
            var steps = Mathf.Max(1, dirs);
            for (var d = 0; d < steps; d++)
            {
                var a = d * Mathf.PI * 2f / steps;
                var shift = dirs > 0 ? (new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * width) + offset : offset;
                for (var i = 0; i < Fill.Count; i++)
                {
                    var v = Fill[i];
                    var c = color;
                    c.a *= v.color.a / 255f;
                    v.color = c;
                    v.position += (Vector3)shift;
                    Result.Add(v);
                }
            }
        }

        private static float EaseOutBack(float x)
        {
            x = Mathf.Clamp01(x);
            const float c = 2.2f;
            return 1f + ((c + 1f) * Mathf.Pow(x - 1f, 3f)) + (c * Mathf.Pow(x - 1f, 2f));
        }

        // ---- 自分の砲台の近くに出す ----

        private void LateUpdate()
        {
            if (!Application.isPlaying || _text == null)
            {
                return;
            }

            var rt = _text.rectTransform;
            var parent = rt.parent as RectTransform;
            if (!followLocalTurret || parent == null || !_wasVisible || !TryTurretScreenPoint(out var screen))
            {
                rt.anchoredPosition = Vector2.zero; // HUD に置いた場所のまま。
                return;
            }

            if (_canvas == null)
            {
                _canvas = _text.canvas != null ? _text.canvas.rootCanvas : null;
            }

            var uiCamera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            var scale = _canvas != null ? _canvas.scaleFactor : 1f;
            var halfW = ((Mathf.Min(_text.preferredWidth, rt.rect.width) * 0.5f) + (_text.fontSize * outlineWidth) + screenMargin) * scale;
            var halfH = ((_text.fontSize * 0.6f) + screenMargin) * scale;

            // 砲台の上に出す。画面の上の帯にかかるなら砲台の下に出す。
            var above = screen.y + ((followOffset * scale) + halfH);
            var top = Screen.height - (topReserved * scale);
            var y = above <= top ? screen.y + (followOffset * scale) : screen.y - (followOffset * scale);
            var point = new Vector2(
                Mathf.Clamp(screen.x, halfW, Mathf.Max(halfW, Screen.width - halfW)),
                Mathf.Clamp(y, halfH, Mathf.Max(halfH, top - halfH)));

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, point, uiCamera, out var local))
            {
                // 文字は外枠いっぱいに広げてあるので、外枠の真ん中からのずれで置く（外枠の揺れはそのまま乗る）。
                rt.anchoredPosition = local - parent.rect.center;
            }
        }

        private bool TryTurretScreenPoint(out Vector2 screen)
        {
            screen = default;
            var turret = FindTurret(LocalPlayer());
            var rig = FortressCameraRig.Active;
            var camera = rig != null && rig.targetCamera != null ? rig.targetCamera : Camera.main;
            if (turret == null || camera == null)
            {
                return false;
            }

            var p = camera.WorldToScreenPoint(turret.transform.position);
            if (p.z < 0f)
            {
                return false;
            }

            screen = p;
            return true;
        }

        // このPCのプレイヤー（WaveYouMarker と同じ決め方）。
        private static int LocalPlayer()
        {
            var bootstrap = MS2026.Fortress.Net.FortressNetworkBootstrap.Instance;
            if (bootstrap != null && bootstrap.LocalPlayerIndex >= 0)
            {
                return bootstrap.LocalPlayerIndex;
            }

            var rig = FortressCameraRig.Active;
            return rig != null && ViewerIndex.IsPlayer(rig.CurrentViewer) ? rig.CurrentViewer : 0;
        }

        private LaserTurret FindTurret(int player)
        {
            if (_turret != null && _turretPlayer == player)
            {
                return _turret;
            }

            _turretPlayer = player;
            _turret = null;
            foreach (var turret in FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret.playerIndex == player)
                {
                    _turret = turret;
                    break;
                }
            }

            return _turret;
        }

        // ---- 湯気（ゲーム中だけ作る。プレハブには保存しない） ----

        private void UpdateSteam()
        {
            if (steamCount <= 0 || _text == null)
            {
                SetSteamVisible(false);
                return;
            }

            EnsureSteam();
            var size = _text.fontSize;
            var halfWidth = Mathf.Min(_text.preferredWidth, _text.rectTransform.rect.width) * 0.5f;
            var popping = _age < popSeconds;
            for (var i = 0; i < _steam.Length; i++)
            {
                var img = _steam[i];
                var p = Mathf.Repeat((_age * steamSpeed) + ((float)i / _steam.Length), 1f);
                var u = _steam.Length > 1 ? (float)i / (_steam.Length - 1) : 0.5f;
                var x = Mathf.Lerp(-halfWidth * 0.8f, halfWidth * 0.8f, u) + (Mathf.Sin((p * 6f) + i) * size * 0.12f);
                var y = (size * 0.25f) + (p * size * steamRise);
                var rt = img.rectTransform;
                rt.anchoredPosition = new Vector2(x, y);
                var scale = 0.6f + (p * 1.4f);
                rt.sizeDelta = Vector2.one * size * steamSize * scale;
                var c = steamColor;
                c.a *= popping ? 0f : (1f - p) * (0.4f + (_cool01 * 0.6f));
                img.color = c;
                img.enabled = true;
            }
        }

        private void EnsureSteam()
        {
            if (_steam != null && _steam.Length == steamCount && _steam[0] != null)
            {
                return;
            }

            if (_steam != null)
            {
                foreach (var old in _steam)
                {
                    if (old != null)
                    {
                        Destroy(old.gameObject);
                    }
                }
            }

            _steam = new Image[steamCount];
            for (var i = 0; i < steamCount; i++)
            {
                var go = new GameObject("Steam", typeof(RectTransform), typeof(Image)) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                var img = go.GetComponent<Image>();
                img.sprite = SteamSprite;
                img.raycastTarget = false;
                img.enabled = false;
                _steam[i] = img;
            }
        }

        private void SetSteamVisible(bool visible)
        {
            if (_steam == null)
            {
                return;
            }

            foreach (var img in _steam)
            {
                if (img != null)
                {
                    img.enabled = visible;
                }
            }
        }

        // ふちに向かってやわらかく消える白い丸。
        private static Sprite SteamSprite
        {
            get
            {
                if (s_steamSprite != null)
                {
                    return s_steamSprite;
                }

                const int size = 32;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "OverheatSteam" };
                var pixels = new Color32[size * size];
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var dx = ((x + 0.5f) / size * 2f) - 1f;
                        var dy = ((y + 0.5f) / size * 2f) - 1f;
                        var r = Mathf.Sqrt((dx * dx) + (dy * dy));
                        var a = Mathf.Pow(Mathf.Clamp01(1f - r), 2f);
                        pixels[(y * size) + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                s_steamSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                s_steamSprite.name = "OverheatSteam";
                return s_steamSprite;
            }
        }
    }
}
