using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI
{
    /// <summary>
    /// 白黒（グレースケール）の UI の絵に、色を乗せる（オーバーレイ。白い所は白、黒い所は黒のまま、灰色の所がその色になる）。
    /// 色違いの絵をキャラごとに作らなくてよい。シェーダーは MS2026/UI/OverlayTint（マテリアル Resources/MS2026UI/MAT_OverlayTint）。
    /// ・色は画像（Image など）の Color に入れて渡す（マテリアルを1つにまとめて、何枚あっても1回で描けるように）。
    ///   なので、この部品を付けた画像の Color は「乗せる色」になる。透明度（アルファ）は今までどおり。
    /// ・色を外から変える: <see cref="SetOverlayColor"/>。プレイヤーの色に合わせるなら CharacterColorApplier を一緒に付ける。
    /// ・付けると、マテリアルが空の画像には MAT_OverlayTint が自動で入る。
    /// （チームの共有資料「キャラクターカラーのUI反映」の UIOverlayTint と同じ名前・同じ使い方。2026-12-04）
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Graphic))]
    [AddComponentMenu("UI Studio/白黒の絵に色を乗せる (UIOverlayTint)")]
    public sealed class UIOverlayTint : MonoBehaviour
    {
        public const string MaterialResourcePath = "MS2026UI/MAT_OverlayTint";
        public const string ShaderName = "MS2026/UI/OverlayTint";

        [Tooltip("乗せる色。CharacterColorApplier を付けていれば、プレイヤーの色が自動で入る。")]
        public Color overlayColor = Color.white;

        [Tooltip("色の明るさの倍率（1 = そのまま）。ゲージの空の部分など、同じ色を暗く使いたいときに下げる。")]
        [Range(0f, 2f)]
        public float brightness = 1f;

        [Tooltip("ON なら、マテリアルが空（Unity の標準）の画像に MAT_OverlayTint を自動で入れる。")]
        public bool assignMaterial = true;

        private static Material _shared;
        private Graphic _graphic;

        /// <summary>白黒の絵に色を乗せるマテリアル（全部の画像で1つを使い回す）。</summary>
        public static Material SharedMaterial
        {
            get
            {
                if (_shared == null)
                {
                    _shared = Resources.Load<Material>(MaterialResourcePath);
                }

                return _shared;
            }
        }

        public Graphic Graphic => _graphic != null ? _graphic : _graphic = GetComponent<Graphic>();

        /// <summary>乗せる色を変える（透明度は画像のまま）。</summary>
        public void SetOverlayColor(Color color)
        {
            overlayColor = color;
            Apply();
        }

        private void OnEnable()
        {
            EnsureMaterial();
            Apply();
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled)
            {
                EnsureMaterial();
                Apply();
            }
        }

        private void EnsureMaterial()
        {
            var graphic = Graphic;
            if (!assignMaterial || graphic == null)
            {
                return;
            }

            var current = graphic.material;
            if (current != null && current != graphic.defaultMaterial)
            {
                return; // 自分で入れたマテリアルはそのまま
            }

            var shared = SharedMaterial;
            if (shared != null)
            {
                graphic.material = shared;
            }
            else
            {
                Debug.LogWarning($"[UIスタジオ] 白黒の絵に色を乗せるマテリアル「Resources/{MaterialResourcePath}」が見つかりません。", this);
            }
        }

        private void Apply()
        {
            var graphic = Graphic;
            if (graphic == null)
            {
                return;
            }

            var color = new Color(
                Mathf.Clamp01(overlayColor.r * brightness),
                Mathf.Clamp01(overlayColor.g * brightness),
                Mathf.Clamp01(overlayColor.b * brightness),
                graphic.color.a);
            if (graphic.color != color)
            {
                graphic.color = color;
            }
        }
    }
}
