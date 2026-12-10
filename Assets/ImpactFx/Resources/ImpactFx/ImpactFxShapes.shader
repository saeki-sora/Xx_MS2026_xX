// 当たり・撃破の演出（ImpactFxShapes が毎フレーム作る四角形の集まり）。形は画像を使わず、四角形の中で計算して切り抜く（アニメのベタ塗り。ふちはくっきり）。
// uv0 = 四角形の中の位置(-1〜1)、uv1.x = 形、uv1.y = 形ごとの値。
//   0 = 円（値: ふちのやわらかさ 0〜1）
//   1 = 4つのとげの星（縦長の四角形に入れると光の筋になる）
//   2 = 三角のかけら
//   3 = 輪（値: 太さ）
//   4 = 5つのとげの星（値: へこみの深さ 0〜1）
//   5 = やわらかい光
// 色は HDR（1より明るいと、後の光のにじみでぼんやり光る）。光の影響・影・深度は無し。
Shader "Hidden/MS2026/ImpactFx/Shapes"
{
    Properties
    {
        // 4 = LEqual（物の後ろは隠れる）、8 = Always（いつも手前。コアの演出は土台の器に隠れないように）
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+70" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            Name "ImpactFxShapes"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv0 = input.uv0;
                output.uv1 = input.uv1;
                return output;
            }

            // 距離 d（0より小さいと内側）を、画素1つ分だけなめらかにして 0〜1 の濃さにする。
            float Fill(float d)
            {
                float w = max(fwidth(d), 1e-4);
                return 1.0 - smoothstep(-w, w, d);
            }

            // 5つのとげの星（中心から外側の先までが 1）。inner = へこんだ所の半径。
            float Star5(float2 p, float inner)
            {
                const float k = 6.2831853 / 5.0;
                float a = atan2(p.x, p.y);
                float sector = a - k * floor(a / k + 0.5);
                float2 q = length(p) * float2(cos(sector), abs(sin(sector)));
                float2 tip = float2(1.0, 0.0);
                float2 valley = inner * float2(cos(k * 0.5), sin(k * 0.5));
                float2 e = valley - tip;
                float2 w = q - tip;
                float side = e.x * w.y - e.y * w.x;
                float2 proj = tip + e * saturate(dot(w, e) / dot(e, e));
                float d = length(q - proj);
                return side > 0.0 ? -d : d; // 辺の内側（中心のある側）がマイナス
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv0;
                float kind = input.uv1.x;
                float param = input.uv1.y;
                float3 rgb = input.color.rgb;
                float r = length(p);
                float alpha;

                if (kind < 0.5)
                {
                    float crisp = Fill(r - 1.0);
                    float soft = saturate(1.0 - r);
                    alpha = lerp(crisp, soft * soft, saturate(param));
                }
                else if (kind < 1.5)
                {
                    float f = sqrt(abs(p.x)) + sqrt(abs(p.y));
                    alpha = Fill(f - 1.0);
                }
                else if (kind < 2.5)
                {
                    // 正三角形（上向き）。
                    const float k = 1.7320508;
                    float2 q = float2(abs(p.x) - 0.9, p.y + 0.9 / k);
                    if (q.x + k * q.y > 0.0)
                    {
                        q = float2(q.x - k * q.y, -k * q.x - q.y) * 0.5;
                    }

                    q.x -= clamp(q.x, -1.8, 0.0);
                    float d = -length(q) * sign(q.y);
                    alpha = Fill(d);
                }
                else if (kind < 3.5)
                {
                    float thick = max(param, 0.01);
                    alpha = Fill(abs(r - (1.0 - thick)) - thick);
                }
                else if (kind < 4.5)
                {
                    alpha = Fill(Star5(p, lerp(0.75, 0.3, saturate(param))));
                }
                else
                {
                    float soft = saturate(1.0 - r * r);
                    alpha = soft * soft;
                }

                return float4(rgb, alpha * input.color.a);
            }
            ENDHLSL
        }
    }
}
