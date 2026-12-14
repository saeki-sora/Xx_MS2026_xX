// スキルが溜まっている間、砲台のまわりの床に流れる波紋（キャラの色。2026-12-13 見本 A＋1 の「1 流れる波紋」）。
// TurretSkillAura が砲台の下に、床に寝かせた四角を1枚置く。輪は _Wave.x 秒ごとに生まれ、_Wave.y 秒かけて外へ広がって消える。
// 何本もの輪を、物を増やさずにこのシェーダーの中で数えて描く。輪は少しゆらいで手描きっぽく（_Wave.z）。
// _Clock.x は溜まってからの秒数、_Clock.y は輪を生まなくなった時点（使ったとき。溜まっている間は大きな値）。足し算で重ねる。
Shader "MS2026/Fortress/SkillRipple"
{
    Properties
    {
        _Color ("Color (rgb=色×明るさ)", Color) = (1, 1, 1, 1)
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
        }

        Blend One One
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "SkillRipple"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_RINGS 10

            CBUFFER_START(UnityPerMaterial)
                float4 _Geo;   // x=四角の一辺（ワールド） y=生まれる半径 z=広がりきる半径 w=線の太さ
                float4 _Wave;  // x=間隔（秒） y=寿命（秒） z=ゆらぎ w=光の太さ
                float4 _Clock; // x=溜まってからの秒数 y=生まなくなった時点 z=光の強さ w=ずらし
                half4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 world : TEXCOORD0; // 中心からの位置（ワールド単位）
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.world = input.positionOS.xy * _Geo.x;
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

            half4 Frag(Varyings input) : SV_Target
            {
                float r = length(input.world);
                float2 dir = input.world / max(r, 1e-4);
                float age = _Clock.x;
                float interval = max(_Wave.x, 0.05);
                float life = max(_Wave.y, 0.1);
                float width = max(_Geo.w, 1e-3);
                float glowWidth = max(_Wave.w, width);

                // 溜まってから 0.3 秒でふわっと出る。
                float fadeIn = saturate(age / 0.3);
                float phase = fmod(max(age, 0.0), interval);
                float sum = 0.0;

                [unroll]
                for (int j = 0; j < MAX_RINGS; j++)
                {
                    float ringAge = phase + j * interval;
                    float born = age - ringAge;
                    // まだ生まれていない・広がりきった・使った後に生まれるはずだった輪は描かない。
                    if (ringAge > life || born < -1e-3 || born > _Clock.y + 1e-3)
                    {
                        continue;
                    }

                    float k = ringAge / life;
                    float grow = 1.0 - (1.0 - k) * (1.0 - k); // 速く広がって、ゆっくり止まる
                    float radius = lerp(_Geo.y, _Geo.z, grow);
                    float seed = floor(born / interval + 0.5);
                    float wobble = (Noise(dir * 1.6 + float2(seed * 3.1 + _Clock.w, _Time.y * 0.7)) - 0.5) * _Wave.z;
                    float d = abs(r - (radius + wobble));
                    float stroke = 1.0 - saturate(d / width);
                    float glow = 1.0 - saturate(d / glowWidth);
                    float fade = pow(1.0 - k, 1.5);
                    sum += (stroke * stroke + glow * glow * _Clock.z) * fade;
                }

                return half4(_Color.rgb * (sum * fadeIn), 0.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
