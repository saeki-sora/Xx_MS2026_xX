// 通常レーザーのまわりの「派手な光」の層（2026-12-11。案A「光るジェル」に、参考動画のような迫力を足す）。
// ビームの線と同じ形・ビームより太い LineRenderer に描く（BeamAuraDriver が作る。ビーム本体の歯磨き粉の見た目はそのまま）。
// ・キャラ色の光のにじみ（ビームの縁のすぐ外が一番明るく、外へ消える。表面と一緒に流れて揺らめく）
// ・ビームのまわりをはう稲妻（白い芯＋キャラ色の光。形がパチパチ変わり、ところどころ途切れる）
// ・ビームの縁から外へ飛び散る火花（白く生まれてキャラ色になって消える）
// ・発射口と着弾点の光のかたまり
// ・明るい床でも読めるよう、光のさらに外側をほんの少し暗くする（光のすぐそばに暗い所）
// 足し算の光（色は1より明るくなり、画面全体の光のにじみ(Bloom)で輝く）。弱く握っているときは控えめ。
// 値（_Aura* など）は BeamAuraDriver が毎フレーム MaterialPropertyBlock で入れる。線の色＝キャラ色。
Shader "MS2026/Fortress/BeamAura"
{
    Properties
    {
        [HideInInspector] _BeamLength ("Beam Length", Float) = 10
        [HideInInspector] _BeamWidth ("Beam Width", Float) = 0.3
        [HideInInspector] _BeamFlow ("Beam Flow", Float) = 0
        [HideInInspector] _BeamPower ("Beam Power", Float) = 0.5
        [HideInInspector] _AuraScale ("Aura Scale (aura width / beam width)", Float) = 4
        [HideInInspector] _AuraGlow ("Glow", Float) = 1
        [HideInInspector] _AuraShade ("Shade", Float) = 0.2
        [HideInInspector] _AuraLightning ("Lightning", Float) = 1
        [HideInInspector] _AuraLightningRate ("Lightning Rate", Float) = 16
        [HideInInspector] _AuraSparks ("Sparks", Float) = 1
        [HideInInspector] _AuraFlare ("Flare", Float) = 1
        [HideInInspector] _AuraTip ("Tip (1 = ends in the air)", Float) = 1
        [HideInInspector] _AuraSeed ("Seed", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BeamAura"
            Tags { "LightMode" = "UniversalForward" }

            // 色は足し算、アルファの分だけ下を暗くする（光のすぐ外の薄い影）。
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _BeamLength;
                float _BeamWidth;
                float _BeamFlow;
                half _BeamPower;
                float _AuraScale;
                half _AuraGlow;
                half _AuraShade;
                half _AuraLightning;
                float _AuraLightningRate;
                half _AuraSparks;
                half _AuraFlare;
                half _AuraTip;
                float _AuraSeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 w = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, w.x), lerp(c, d, w.x), w.y);
            }

            // 折れ線のノイズ（点と点をまっすぐ結ぶ）。稲妻のギザギザに使う。
            float Jag(float p, float seed)
            {
                float i = floor(p);
                float f = frac(p);
                return lerp(Hash21(float2(i, seed)), Hash21(float2(i + 1.0, seed)), f);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float scale = max(_AuraScale, 1.01);
                float halfWidth = max(_BeamWidth * 0.5, 1e-4);
                float along = input.uv.x * _BeamLength;          // 発射口からの距離（メートル）
                float edgeV = input.uv.y * 2.0 - 1.0;             // 光の帯の幅方向 -1〜1
                float X = edgeV * scale;                          // ビームの太さの半分を1とした幅方向（|X|<1 がビームの中）
                float aX = abs(X);
                float outside = max(aX - 1.0, 0.0) * halfWidth;   // ビームの縁からの距離（メートル）
                float auraHalf = halfWidth * scale;
                float pixel = max(fwidth(X * halfWidth), 1e-5);   // 1ピクセルの大きさ（メートル）
                half power = saturate(_BeamPower);
                half3 tint = input.color.rgb;
                float t = _Time.y + _AuraSeed * 7.31;
                float s = along - _BeamFlow;                      // 表面と一緒に先へ流れる座標

                // 光の帯の外側のふちで消す（四角く見えない）。
                half bandFade = 1.0 - smoothstep(0.55, 1.0, abs(edgeV));

                // 根元（発射口のすぐ後ろへ回り込まない）と先（何にも当たらないときは先へ消える）。
                half startFade = smoothstep(0.0, halfWidth * 0.8, along);
                float toEnd = _BeamLength - along;
                half tipFade = lerp(1.0, smoothstep(0.0, auraHalf * 1.2, toEnd), saturate(_AuraTip));

                half3 color = 0.0;
                half cover = 0.0; // 光が下の床を覆う量（明るい床で白飛びせず、キャラ色が読めるように）

                // ─── 光のにじみ: 縁のすぐ外が一番明るく、外へ消える。中は控えめ（歯磨き粉の色とふちを白飛びさせない）。
                {
                    float glowRadius = halfWidth * (0.55 + 0.9 * power);
                    half outer = exp(-outside / glowRadius * 1.6);
                    half inner = lerp(0.12, 1.0, smoothstep(0.92, 1.15, aX)); // 濃い色のふちをつぶさないよう、縁の外から明るくする
                    half shimmer = 0.75 + 0.5 * ValueNoise(float2(s * 1.4, X * 1.3 + _AuraSeed));
                    half flicker = 0.92 + 0.08 * sin(t * 37.0 + along * 3.0);
                    half glow = outer * inner * shimmer * flicker * _AuraGlow * (0.35 + 0.95 * power);
                    color += tint * glow * 1.6 + glow * glow * 0.2;
                    cover += glow * 0.5 * smoothstep(0.95, 1.1, aX);
                }

                // ─── 稲妻: ビームのまわりをはう細い光。形はパチパチ変わり、ところどころ途切れる。
                if (_AuraLightning > 0.001)
                {
                    float tick = floor(t * _AuraLightningRate);
                    [unroll]
                    for (int k = 0; k < 2; k++)
                    {
                        float seed = tick * 1.37 + k * 19.1 + _AuraSeed * 3.3;
                        // 稲妻の通り道（幅方向）。ビームの縁をまたいで、内と外を行き来する。
                        float path = Jag(along * 2.6, seed) * 0.7 + Jag(along * 9.0, seed + 5.7) * 0.3;
                        float side = k == 0 ? 1.0 : -1.0;
                        float centre = side * (0.55 + 1.5 * path * (0.6 + 0.4 * power));
                        float d = abs(X - centre) * halfWidth;
                        // ところどころだけ出る（強く握るほど多い）。
                        float segmentPos = along / max(halfWidth * 5.0, 0.2) + Hash11(seed) * 7.0;
                        float segmentLocal = frac(segmentPos);
                        half present = step(Hash21(float2(floor(segmentPos), seed)), _AuraLightning * (0.08 + 0.67 * power))
                            * smoothstep(0.0, 0.18, segmentLocal) * smoothstep(1.0, 0.82, segmentLocal);
                        half core = 1.0 - smoothstep(pixel * 0.6, pixel * 1.6, d);
                        half halo = exp(-d / (pixel * 3.5 + halfWidth * 0.08));
                        color += present * (core * (1.6 + 1.2 * power) + halo * tint * (0.7 + 0.8 * power));
                    }
                }

                // ─── 火花: ビームの縁から外へ飛び、白く生まれてキャラ色になって消える。
                if (_AuraSparks > 0.001)
                {
                    float spacing = max(halfWidth * 1.6, 0.12);
                    float cellId = floor(s / spacing);
                    half spark = 0.0;
                    half sparkHot = 0.0;
                    [unroll]
                    for (int c = -1; c <= 1; c++)
                    {
                        [unroll]
                        for (int j = 0; j < 2; j++)
                        {
                            float id = cellId + c;
                            float h0 = Hash21(float2(id, j * 7.0 + 1.0 + _AuraSeed));
                            float h1 = Hash21(float2(id, j * 7.0 + 2.0 + _AuraSeed));
                            float h2 = Hash21(float2(id, j * 7.0 + 3.0 + _AuraSeed));
                            if (h2 > _AuraSparks * (0.12 + 0.73 * power))
                            {
                                continue;
                            }

                            float period = 0.45 + 0.45 * h1;
                            float phase = frac(t / period + h0);
                            float travel = sqrt(phase);                                   // はじめ速く、だんだん止まる
                            float sideSign = j == 0 ? 1.0 : -1.0;
                            float sx = sideSign * (1.0 + travel * (scale - 1.0) * (0.45 + 0.4 * h1));
                            float sAlong = (id + 0.2 + 0.6 * h0) * spacing + travel * halfWidth * 0.8 * (h1 - 0.3);
                            float size = halfWidth * (0.1 + 0.08 * power) * (1.0 - phase * 0.7) + pixel * 0.7;
                            float dx = (s - sAlong);
                            float dy = (X - sx) * halfWidth;
                            // 飛ぶ向き（幅方向）に少し伸ばす
                            float dist = length(float2(dx, dy * 0.45));
                            half life = pow(1.0 - phase, 1.4);
                            half dot1 = (1.0 - smoothstep(size * 0.4, size, dist)) * life;
                            spark += dot1;
                            sparkHot += dot1 * (1.0 - phase);
                        }
                    }

                    color += (tint * spark * 1.8 + sparkHot * 1.6) * (0.6 + 0.6 * power);
                    cover += spark * 0.5;
                }

                // ─── 発射口と着弾点の光のかたまり。
                if (_AuraFlare > 0.001)
                {
                    float r0 = length(float2(along, X * halfWidth));
                    half flareStart = exp(-r0 / (halfWidth * (1.1 + 0.8 * power)));
                    float r1 = length(float2(toEnd, X * halfWidth));
                    half flareEnd = exp(-r1 / (halfWidth * (1.3 + 1.2 * power))) * (1.0 - saturate(_AuraTip));
                    half beat = 0.85 + 0.15 * sin(t * 23.0);
                    half flare = (flareStart * 0.8 + flareEnd * 1.3) * beat * _AuraFlare * (0.4 + 0.8 * power);
                    color += tint * flare * 1.6 + flare * flare * 1.2;
                    cover += flare * 0.4;
                }

                half fade = bandFade * startFade * tipFade;
                color *= fade;

                // 光の外側の薄い影（光のすぐそばに暗い所。明るい床でも光が読める）。ビームの中には付けない。
                half shadeRing = smoothstep(1.0, 1.6, aX) * exp(-outside / (halfWidth * 2.2)) * fade;
                half shade = min(shadeRing * _AuraShade * (0.5 + 0.5 * power) + cover * fade, 0.85);

                return half4(color, shade);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
