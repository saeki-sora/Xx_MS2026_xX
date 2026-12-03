using System;
using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>
    /// ステージごとの空気遠近法（遠く・足もとほど空気の色に霞む）の値。ステージに1組。
    /// どの背景オブジェクトを霞ませるかは物ごとの <see cref="StagePropLookSettings.aerial"/> で選ぶ（ON の物のマテリアルだけが霞の計算をする）。
    /// 値は全体の値（Shader.SetGlobal）として送るので、マテリアルは書き換えない。見た目だけで、通信はしない。
    /// 計算は Runtime/Shaders/StageAerialPerspective.hlsl。
    /// </summary>
    [Serializable]
    public sealed class StageAerialSettings
    {
        // ── 霞の色と強さ ──（見出しはステージ背景スタジオの「光」ページが出す）
        [Tooltip("霞の色（空気の色）。画面の奥の絵（背景）の色に近いほど、奥に溶けこんで見える。")]
        public Color color = new Color(0.62f, 0.68f, 0.8f);

        [Tooltip("いちばん霞んだときの強さ。0で霞まない、1で霞の色そのものになる。")]
        [Range(0f, 1f)] public float strength = 0.7f;

        [Tooltip("霞むときに色を抜く量。上げるとくすんで遠く見え、下げると色を残したまま霞の色に寄る。")]
        [Range(0f, 1f)] public float desaturate = 0.5f;

        // ── 中心からの遠さ ──
        [Tooltip("霞の中心（床の上の XY）。ふつうはステージの中心（0, 0）。ここから遠い物ほど霞む。")]
        public Vector2 center = Vector2.zero;

        [Tooltip("中心からこの距離（m）までは霞まない。")]
        [Min(0f)] public float near = 12f;

        [Tooltip("中心からこの距離（m）で霞みきる。")]
        [Min(0f)] public float far = 40f;

        // ── 足もと ──
        [Tooltip("床に近い所ほど霞ませる強さ。真上から見るカメラでは低い所ほど遠いので、足もとが空気に沈んで見える。0で足もとの霞なし。")]
        [Range(0f, 1f)] public float floor = 0.5f;

        [Tooltip("床からこの高さ（m）より上では、足もとの霞が消える。")]
        [Min(0.01f)] public float floorHeight = 2.5f;

        /// <summary>背景用シェーダーが読む全体の値を送る。</summary>
        public void ApplyShaderGlobals()
        {
            Shader.SetGlobalColor(StageShaderIds.AerialColor, color);
            Shader.SetGlobalVector(StageShaderIds.AerialAmount, new Vector4(strength, desaturate, floor, Mathf.Max(0.01f, floorHeight)));
            Shader.SetGlobalVector(StageShaderIds.AerialDistance, new Vector4(center.x, center.y, near, Mathf.Max(near + 0.01f, far)));
        }

        /// <summary>背景が無くなったときに霞を消す（強さ0）。</summary>
        public static void ClearShaderGlobals()
        {
            Shader.SetGlobalVector(StageShaderIds.AerialAmount, Vector4.zero);
        }
    }
}
