using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI.Game
{
    /// <summary>
    /// その人のスキルが使えるあいだ（local.skillReady / other.N.skillReady が ON）、HUD のその人の絵のまわりに虹色の炎を出す
    /// （2026-12-08 ユーザー依頼。対戦ゲームで、とどめの大技が使えるキャラのまわりに出る虹色の炎のような感じ）。
    /// ・自分: 左下の札（立ち絵）。形は Hud_PlayerFlameShape（札）＋立ち絵の透明度（はみ出した頭）。
    /// ・ほかの3人: 左の丸。形は Hud_OtherFlameShape（丸）＋顔の絵の透明度。
    /// 炎の絵はシェーダー MS2026/UI/RainbowFlame（材質 Resources/MS2026UI/MAT_RainbowFlame）。
    /// 絵はキャラで変わるので、再生中は毎フレーム、絵の画像と場所をシェーダーに渡す。出し入れは少しだけふわっと（<see cref="fadeSeconds"/>）。
    /// </summary>
    [AddComponentMenu("UI Studio/スキルが溜まったら虹色の炎 (HudSkillFlame)")]
    [RequireComponent(typeof(Image))]
    public sealed class HudSkillFlame : UiBinding
    {
        public const string MaterialPath = "MS2026UI/MAT_RainbowFlame";

        private static readonly int PortraitTexId = Shader.PropertyToID("_PortraitTex");
        private static readonly int PortraitStId = Shader.PropertyToID("_PortraitST");
        private static readonly int PortraitRectId = Shader.PropertyToID("_PortraitRect");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");

        [Tooltip("誰のスキルで炎を出すか（自分／ほかの人の1〜3人目）。")]
        public HudPlayerPortrait.Source source = HudPlayerPortrait.Source.Local;

        [Tooltip("炎のまわりに付ける絵（自分の札の立ち絵・ほかの人の顔の絵）。空なら形の絵だけに炎が付く。")]
        public Image portrait;

        [Tooltip("この炎だけの強さ（材質の「強さ」に掛ける。1 = 材質のまま）。")]
        [Range(0f, 2f)]
        public float intensity = 1f;

        [Tooltip("出る・消えるのにかかる秒数。")]
        [Min(0f)]
        public float fadeSeconds = 0.2f;

        private Image _image;
        private Material _source;
        private Material _material;
        private float _target;
        private float _shown;
        private readonly Vector3[] _corners = new Vector3[4];

        public static string KeyFor(HudPlayerPortrait.Source source)
        {
            return source == HudPlayerPortrait.Source.Local ? FortressUiKeys.LocalSkillReady : FortressUiKeys.OtherSkillReady((int)source - 1);
        }

        protected override void OnEnable()
        {
            key = KeyFor(source);
            _image = GetComponent<Image>();
            if (Application.isPlaying && _material == null)
            {
                _source = Resources.Load<Material>(MaterialPath);
                if (_source != null)
                {
                    _material = new Material(_source) { name = _source.name + " (HUD)", hideFlags = HideFlags.DontSave };
                    _image.material = _material;
                }
            }

            base.OnEnable();
            _shown = _target;
            Refresh();
        }

        protected override void OnValidate()
        {
            key = KeyFor(source);
            base.OnValidate();
        }

        private void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
            }
        }

        protected override void Apply(UiValue value)
        {
            _target = value.AsBool ? 1f : 0f;
            if (!Application.isPlaying)
            {
                _shown = _target;
                Refresh();
            }
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

#if UNITY_EDITOR
            // Play 中に材質（MAT_RainbowFlame）の数字を変えたら、その場で4人分の炎に写す（調整しやすいように。エディタだけ）。
            if (_material != null && _source != null)
            {
                _material.CopyPropertiesFromMaterial(_source);
            }
#endif
            _shown = fadeSeconds <= 0f ? _target : Mathf.MoveTowards(_shown, _target, Time.unscaledDeltaTime / fadeSeconds);
            Refresh();
            if (_shown > 0f)
            {
                FeedPortrait();
            }
        }

        private void Refresh()
        {
            if (_image == null)
            {
                return;
            }

            var visible = _shown > 0.001f;
            if (_image.enabled != visible)
            {
                _image.enabled = visible;
            }

            var color = _image.color;
            if (!Mathf.Approximately(color.a, _shown))
            {
                color.a = _shown; // 頂点の作り直しになるので、変わったときだけ
                _image.color = color;
            }
            if (_material != null)
            {
                _material.SetFloat(IntensityId, (_source != null ? _source.GetFloat(IntensityId) : 1f) * intensity);
                var size = _image.rectTransform.rect.size;
                _material.SetFloat(AspectId, size.y > 0f ? size.x / size.y : 1f);
            }
        }

        // 立ち絵の画像と、炎の絵の uv → 立ち絵のテクスチャの uv の変換をシェーダーに渡す。
        private void FeedPortrait()
        {
            if (_material == null)
            {
                return;
            }

            var sprite = portrait != null && portrait.enabled ? portrait.sprite : null;
            if (sprite == null || sprite.texture == null)
            {
                _material.SetVector(PortraitRectId, Vector4.zero);
                _material.SetVector(PortraitStId, Vector4.zero);
                return;
            }

            var flameRect = _image.rectTransform;
            portrait.rectTransform.GetWorldCorners(_corners);
            var min = (Vector2)flameRect.InverseTransformPoint(_corners[0]);
            var max = (Vector2)flameRect.InverseTransformPoint(_corners[2]);
            var span = max - min;
            if (portrait.preserveAspect && sprite.rect.height > 0f && Mathf.Abs(span.y) > 0.001f)
            {
                // 縦横比を保つ絵は、枠の中に収まる大きさで真ん中に描かれる。
                var spriteAspect = sprite.rect.width / sprite.rect.height;
                var center = (min + max) * 0.5f;
                if (span.x / span.y > spriteAspect)
                {
                    span.x = span.y * spriteAspect;
                }
                else
                {
                    span.y = span.x / spriteAspect;
                }

                min = center - span * 0.5f;
            }

            if (Mathf.Abs(span.x) < 0.001f || Mathf.Abs(span.y) < 0.001f)
            {
                return;
            }

            var local = flameRect.rect;
            var texture = sprite.texture;
            var texSize = new Vector2(texture.width, texture.height);
            var texRect = sprite.textureRect;
            var uvMin = texRect.min / texSize;
            var uvSize = texRect.size / texSize;
            // 炎の uv u → 炎の中の位置 local.min + u * local.size → 立ち絵の中の割合 (位置 - min) / span → テクスチャの uv。
            var scale = new Vector2(local.size.x / span.x * uvSize.x, local.size.y / span.y * uvSize.y);
            var offset = new Vector2((local.min.x - min.x) / span.x * uvSize.x + uvMin.x, (local.min.y - min.y) / span.y * uvSize.y + uvMin.y);
            _material.SetTexture(PortraitTexId, texture);
            _material.SetVector(PortraitStId, new Vector4(scale.x, scale.y, offset.x, offset.y));
            _material.SetVector(PortraitRectId, new Vector4(uvMin.x, uvMin.y, uvMin.x + uvSize.x, uvMin.y + uvSize.y));
        }
    }
}
