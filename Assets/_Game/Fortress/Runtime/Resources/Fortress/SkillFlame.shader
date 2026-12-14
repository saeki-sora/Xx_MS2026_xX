// スキルが溜まっている間、砲台のまわりに出す虹色の炎（2026-12-13 見本 A＋1。左下の札の MS2026/UI/RainbowFlame と同じ考え方）。
// ・TurretSkillAura が砲台の子に、砲台の絵より少し大きい板（砲台のローカル座標の四角）を1枚置き、砲台の絵より奥に描く。
// ・形: 砲台の本体（_Body*）と砲身（_Part*）の絵の透明度。ローカルの位置 → 各絵のテクスチャの uv は 2行の式（_U・_V）で入れてもらう。
// ・炎は形を少し太らせた輪郭から、ゆらぐノイズで「このPCの画面の上」（_Up.xy、ローカル）へ伸びる。色は時間と高さで虹色に回り、形に近いほど白っぽい。
// ・足し算で重ねる（暗い床で光って見える）。値は MaterialPropertyBlock で入れる。
Shader "MS2026/Fortress/SkillFlame"
{
    Properties
    {
        [PerRendererData] _BodyTex ("本体の絵", 2D) = "black" {}
        [PerRendererData] _PartTex ("砲身の絵", 2D) = "black" {}
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "DisableBatching" = "True"
        }

        Blend SrcAlpha One
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "SkillFlame"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BodyTex);
            SAMPLER(sampler_BodyTex);
            TEXTURE2D(_PartTex);
            SAMPLER(sampler_PartTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BodyU;    // uv.x = dot(xy, local) + z
                float4 _BodyV;    // uv.y = dot(xy, local) + z
                float4 _BodyRect; // 絵の uv の範囲（xy=最小, zw=最大）
                float4 _PartU;
                float4 _PartV;
                float4 _PartRect;
                float4 _Up;       // xy=画面の上（ローカル）, zw=画面の右
                float4 _Params;   // x=太さ y=伸び z=ゆらぎ（ローカル）, w=細かさ（ローカル 1 あたり）
                float4 _Look;     // x=虹色の速さ y=虹色の幅（ローカル 1 あたり） z=色の濃さ w=芯の白さ
                float4 _Flame;    // x=強さ y=速さ z=縦長さ w=ずらし（砲台ごと）
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.local = input.positionOS.xy;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return Noise(p) * 0.55 + Noise(p * 2.03 + 7.1) * 0.3 + Noise(p * 4.01 + 13.7) * 0.15;
            }

            float Layer(TEXTURE2D_PARAM(tex, smp), float4 u, float4 v, float4 rect, float2 p)
            {
                float2 uv = float2(dot(u.xy, p) + u.z, dot(v.xy, p) + v.z);
                float inside = step(rect.x, uv.x) * step(uv.x, rect.z) * step(rect.y, uv.y) * step(uv.y, rect.w);
                return SAMPLE_TEXTURE2D_LOD(tex, smp, uv, 0).a * inside;
            }

            // 本体＋砲身の形（0〜1）。
            float Shape(float2 p)
            {
                float body = Layer(TEXTURE2D_ARGS(_BodyTex, sampler_BodyTex), _BodyU, _BodyV, _BodyRect, p);
                float part = Layer(TEXTURE2D_ARGS(_PartTex, sampler_PartTex), _PartU, _PartV, _PartRect, p);
                return max(body, part);
            }

            float3 ToLinear(float3 c)
            {
                return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);
            }

            float3 Hue(float h)
            {
                return saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.local;
                float2 up = _Up.xy;
                float2 right = _Up.zw;
                float t = _Time.y * _Flame.y;
                float h = dot(p, up);
                float2 np = float2(dot(p, right), h * _Flame.z) * _Params.w;

                // 上へ流れるノイズ（見る点を下へずらすほど、炎が上へ伸びる）。
                float n1 = Fbm(np + float2(_Flame.w * 50.0, -t));
                float n2 = Fbm(np * 1.7 + float2(3.3 + _Flame.w * 50.0, -t * 1.45));
                float2 q = p + right * ((n1 - 0.5) * _Params.z) - up * (n2 * _Params.y);

                // 形を太らせる（まわりの 12 方向を見る。近い輪と遠い輪）。
                float r1 = _Params.x;
                float nearV = Shape(q);
                float farV = 0.0;
                [unroll]
                for (int k = 0; k < 12; k++)
                {
                    float a = k * 0.5235988;
                    float2 dir = float2(cos(a), sin(a));
                    nearV = max(nearV, Shape(q + dir * r1) * 0.85);
                    farV = max(farV, Shape(q + dir * r1 * 2.1) * 0.5);
                }

                float field = max(nearV, farV);
                float flame = smoothstep(0.3, 0.8, field * (0.35 + 1.2 * n1));

                // 色: 時間と高さで虹色に回る。形に近いほど白い芯。
                float hue = frac(_Time.y * _Look.x - h * _Look.y + n2 * 0.35 + _Flame.w);
                float3 rgb = lerp(float3(1, 1, 1), Hue(hue), _Look.z);
                rgb = lerp(rgb, float3(1, 1, 1), saturate(nearV - 0.55) * 2.0 * _Look.w);
                rgb = ToLinear(rgb); // 色は見た目の色（sRGB）で考えているので、リニアに直して足す
                return half4(rgb, saturate(flame * _Flame.x));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
