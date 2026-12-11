// 鏡に当たったレーザーが、コアへはね返る光（2026-12-11 見本ページの B）。BossMirror が1本ごとに四角形を1枚、
// 当たった所からコアまで伸ばして置く（x が長さの向き、y が太さの向き）。光は波打ちながら進み、ボスの紫が混ざる。
// 芯は白、まわりはプレイヤーの色とピンクの間の色。当たった所に小さな光のつぶ、コア側の端は細くなって消える。
Shader "MS2026/Fortress/BossMirrorBeam"
{
    Properties
    {
        _Size ("Size (長さ・四角形の太さ。ワールド単位)", Vector) = (4, 1, 0, 0)
        _Width ("Width (光の芯の太さ。ワールド単位)", Float) = 0.15
        _Wave ("Wave (波の大きさ。ワールド単位)", Float) = 0.12
        _WaveCount ("Wave Count (1ワールド単位あたりの波の数)", Float) = 0.9
        _Color ("Color (光の色)", Color) = (1, 0.4, 0.7, 1)
        _GlowColor ("Glow Color (まわりのにじみ)", Color) = (1, 0.3, 0.75, 0.4)
        _Clock ("Clock (秒)", Float) = 0
        _Alpha ("Alpha", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "BossMirrorBeam"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Size;
                float _Width;
                float _Wave;
                float _WaveCount;
                half4 _Color;
                half4 _GlowColor;
                float _Clock;
                float _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0;
                float u : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.p = input.positionOS.xy * _Size.xy;
                output.u = input.positionOS.x + 0.5;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = saturate(input.u);
                float along = u * _Size.x;
                // 両端では波を小さくする（当たった所とコアに、ぴたりと付くように）。
                float ends = sin(u * PI);
                float offset = _Wave * sin(along * _WaveCount * 2.0 * PI - _Clock * 14.0) * ends;
                float d = abs(input.p.y - offset);

                // コア側の端は細くなって消える。
                float taper = lerp(1.0, 0.45, u) * saturate((1.0 - u) * 12.0);
                float w = max(_Width * taper, 1e-4);

                float core = saturate(1.0 - d / (w * 0.35));
                float body = saturate(1.0 - d / w);
                float glow = exp(-pow(d / (w * 2.6), 2.0)) * _GlowColor.a;

                half3 col = _GlowColor.rgb;
                half a = glow;
                col = lerp(col, _Color.rgb, body);
                a = max(a, body);
                col = lerp(col, half3(1, 1, 1), core);
                a = max(a, core);

                // 光の中を流れる明るい粒（コアへ向かう）。
                float flow = frac(u * _Size.x * 0.6 - _Clock * 2.2);
                float pulse = exp(-pow((flow - 0.5) / 0.08, 2.0)) * body;
                col += pulse * 0.6;

                // 当たった所の光のつぶ。
                float spot = exp(-pow(length(float2(along, input.p.y)) / (w * 2.2), 2.0));
                col += _Color.rgb * spot * (0.8 + 0.2 * sin(_Clock * 40.0));
                a = max(a, spot);

                // ちらつき（光が生きているように）。
                float flicker = 0.88 + 0.12 * sin(_Clock * 23.0 + u * 7.0);
                a = saturate(a * flicker * _Alpha);
                return half4(saturate(col) * a, a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
