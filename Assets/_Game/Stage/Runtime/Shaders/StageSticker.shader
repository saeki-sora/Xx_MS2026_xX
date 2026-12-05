// 障害物に貼るシール用シェーダー（見本: Docs/superpowers/specs/2026-11-26-obstacle-stickers-look-demo.html）。
// ・全シールを1つのメッシュにまとめて描く（StickerMeshBuilder）。1枚ごとの値は頂点で届く:
//     UV0 = (u, v, 配列の何枚目, 見え方 0=紙 1=ホログラム 2=ぷっくり)
//     UV1 = (光り 0..1, 焦げ 0..1, ばらつき 0..1, 白いふち 0/1)
// ・絵柄は _Atlas（Texture2DArray）。RGB=絵の色、A=形からの符号付き距離（0.5 + 距離px/48。+ が内側）。
// ・調整の値は全体の値（_Sticker*。StageLookProfile.stickers → StickerLookSettings.ApplyGlobals）。幅はすべて px のまま届く。
// ・障害物と同じに、透け穴・全体の薄さ・溶け・暗さ・被弾の光り（StagePropEffects.hlsl。StagePropRenderer が渡す）に乗る。
//   障害物の熱（ふだんの砲台のレーザーの光り・焦げ = StageModifySurface）は使わない。シールが反応するのはスキルだけ。
// ・壁の上（Geometry+10）に、ふちをなめらかにするため事前乗算のブレンドで描く（ぷっくりの影も形の外に描ける）。影は落とさない。
Shader "MS2026/Stage/Sticker"
{
    Properties
    {
        [NoScaleOffset] _Atlas("絵柄（自動で入る）", 2DArray) = "" {}
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Assets/_Game/Stage/Runtime/Shaders/StagePropEffects.hlsl"

    TEXTURE2D_ARRAY(_Atlas);
    SAMPLER(sampler_Atlas);

    CBUFFER_START(UnityPerMaterial)
    float4 _Atlas_ST;
    CBUFFER_END

    // 全体の値（StickerShaderIds）
    float _StickerBorder;          // 白いふちの太さ（px）
    half4 _StickerBorderColor;
    float4 _StickerPaperShine;     // x=光の帯の間隔（秒）, y=横切る長さ（秒）
    float4 _StickerHolo;           // x=虹の速さ, y=星の速さ
    float4 _StickerPuffy;          // x=盛り上がりの幅（px）, yz=影のずれ, w=つやの間隔（秒）
    half4 _StickerPaperGlow;
    half4 _StickerHoloGlow;
    half4 _StickerPuffyGlow;
    half4 _StickerScorch;
    half4 _StickerPaperTan;
    half4 _StickerEmber;
    float _StickerAnimate;         // 1=キラキラが動く（Play 中）, 0=止まる（編集中。StickerSparkleSwitch）

    #define STICKER_SDF_SCALE 48.0  // = 2 * StickerLibrary.SdfRangePx
    #define STICKER_TILE 256.0

    struct StickerAttributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 uv0 : TEXCOORD0;
        float4 uv1 : TEXCOORD1;
    };

    struct StickerVaryings
    {
        float4 positionCS : SV_POSITION;
        float3 positionWS : TEXCOORD0;
        float3 normalWS : TEXCOORD1;
        float4 uv0 : TEXCOORD2;
        float4 uv1 : TEXCOORD3;
        float fogFactor : TEXCOORD4;
    };

    StickerVaryings StickerVertex(StickerAttributes input)
    {
        StickerVaryings o;
        o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(input.normalOS);
        o.uv0 = input.uv0;
        o.uv1 = input.uv1;
        o.fogFactor = ComputeFogFactor(o.positionCS.z);
        return o;
    }

    // 全体の値が一度も入っていないとき（StageLookProfile が無いシーン）でも見え方が崩れないように。
    float StickerBorderPx() { return clamp(_StickerBorder, 0.0, 24.0); }
    float StickerBevelPx() { return _StickerPuffy.x > 0.5 ? clamp(_StickerPuffy.x, 1.0, 24.0) : 12.0; }
    half3 StickerBorderColor() { return _StickerBorderColor.a > 0.0 ? _StickerBorderColor.rgb : half3(0.965h, 0.94h, 0.89h); }
    half3 StickerScorchColor() { return any(_StickerScorch.rgb > 0.0) ? _StickerScorch.rgb : half3(0.027h, 0.016h, 0.012h); }

    // 形からの距離（px、+ が内側）。
    float StickerDistance(float2 uv, float slice)
    {
        half a = SAMPLE_TEXTURE2D_ARRAY(_Atlas, sampler_Atlas, uv, slice).a;
        return (a - 0.5) * STICKER_SDF_SCALE;
    }

    // シールの外形（白いふち込み）の距離。焦げ・しぼみで形が変わる分もここで入れる（色の描画と深度で同じ形にする）。
    float StickerOuterDistance(float d, float2 uv, int style, bool hasBorder, float burn, float seed)
    {
        float outer = d + (hasBorder ? StickerBorderPx() : 0.0);
        if (style == 2)
        {
            outer -= 3.0 * burn; // ぷっくり: 焦げると少ししぼむ
        }
        else if (style == 0 && burn > 0.5)
        {
            // 紙: 焦げた所のふちがぎざぎざに欠ける
            float jag = StageNoise(float3(uv * 14.0 + seed * 31.0, seed * 7.0));
            outer -= saturate((burn - 0.5) * 2.0) * jag * 9.0;
        }

        return outer;
    }
    ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "Queue" = "Geometry+10"
        }

        Pass
        {
            Name "StickerForward"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend One OneMinusSrcAlpha
            ZWrite On
            Cull Back
            Offset -1, -1

            Stencil
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StickerVertex
            #pragma fragment StickerFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half3 StickerSRGBToLinear(half3 c) { return c * (c * (c * 0.305306011h + 0.682171111h) + 0.012522878h); }

            half3 StickerHue(float h)
            {
                float3 rgb = saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
                return (half3)rgb;
            }

            float StickerHash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            // 4本の光の筋の星（見本の star4）。q はシールの uv での中心からのずれ。
            float StickerStar(float2 q, float r)
            {
                float2 a = abs(q) / max(r, 1e-4);
                float rays = saturate(1.0 - a.x - a.y * 9.0) + saturate(1.0 - a.y - a.x * 9.0);
                float core = saturate(1.0 - length(a) * 3.0);
                return saturate(rays + core);
            }

            void StickerFragment(StickerVaryings input, out half4 outColor : SV_Target0)
            {
                float2 uv = input.uv0.xy;
                float slice = input.uv0.z;
                int style = (int)round(input.uv0.w);
                float glow = saturate(input.uv1.x);
                float burn = saturate(input.uv1.y);
                float seed = input.uv1.z;
                bool hasBorder = input.uv1.w > 0.5;
                float animate = saturate(_StickerAnimate); // 編集中は 0（キラキラを止める）
                float sparkle = (1.0 - burn) * animate; // キラキラは焦げると止まる
                float timeY = _Time.y * animate;

                half4 tex = SAMPLE_TEXTURE2D_ARRAY(_Atlas, sampler_Atlas, uv, slice);
                float d = (tex.a - 0.5) * STICKER_SDF_SCALE;
                if (style == 2)
                {
                    d -= 3.0 * burn;
                }

                float borderPx = hasBorder ? StickerBorderPx() : 0.0;
                float outer = StickerOuterDistance((tex.a - 0.5) * STICKER_SDF_SCALE, uv, style, hasBorder, burn, seed);
                float aa = max(fwidth(outer), 1e-3);
                float shapeAlpha = saturate(outer / aa + 0.5);
                float artMask = hasBorder ? saturate(d / max(fwidth(d), 1e-3) + 0.5) : 1.0;

                // ぷっくりの影（形の外に、少しずらして落とす）
                float shadowAlpha = 0.0;
                if (style == 2)
                {
                    float2 suv = uv - _StickerPuffy.yz;
                    float sd = StickerDistance(suv, slice) + borderPx - 3.0 * burn;
                    shadowAlpha = smoothstep(-5.0, 4.0, sd) * 0.3;
                }

                float alpha = shapeAlpha + shadowAlpha * (1.0 - shapeAlpha);
                clip(alpha - 0.004);
                StageClip(input.positionWS, input.positionCS);

                half3 art = tex.rgb;
                half3 borderColor = StickerBorderColor();
                half3 scorch = StickerScorchColor();
                half3 emission = 0;
                float3 normalWS = normalize(input.normalWS);
                half specular = 0;

                half3 albedo;
                if (style == 0)
                {
                    // ── 紙 ──
                    half3 paperBorder = burn < 0.5
                        ? lerp(borderColor, _StickerPaperTan.rgb, burn * 2.0)
                        : lerp(_StickerPaperTan.rgb, scorch * 1.8, (burn - 0.5) * 2.0);
                    art = lerp(art, scorch, burn * 0.85);
                    albedo = lerp(paperBorder, art, artMask);
                    // 焦げたふちが黒く
                    float rim = (1.0 - saturate(outer / 3.0)) * saturate((burn - 0.3) * 1.4);
                    albedo = lerp(albedo, scorch * 0.6, rim);

                    // 当たる: ふちに近いほど強くオレンジ
                    float edge = lerp(0.2, 1.0, 1.0 - saturate(outer / (borderPx + 18.0)));
                    emission += _StickerPaperGlow.rgb * glow * edge;

                    // ときどき光の帯がすっと横切る（1枚ごとに間隔とタイミングをずらす）
                    float period = max(_StickerPaperShine.x, 0.5) * lerp(0.8, 1.25, StickerHash(seed * 91.7 + 3.1));
                    float len = clamp(_StickerPaperShine.y > 0.0 ? _StickerPaperShine.y : 0.6, 0.05, period);
                    float t = frac((_Time.y + seed * 97.0) / period) * period;
                    if (animate > 0.5 && t < len)
                    {
                        float p = t / len;
                        float x = (uv.x + (1.0 - uv.y)) * 0.5;
                        float band = saturate(1.0 - abs(x - lerp(-0.25, 1.25, p)) / 0.11);
                        emission += band * band * 0.6 * saturate(1.0 - burn * 3.3);
                    }
                }
                else if (style == 1)
                {
                    // ── ホログラム ──
                    float hue = timeY * _StickerHolo.x + dot(input.positionWS.xy, float2(0.7, 0.4)) + seed + (uv.x + uv.y) * 0.25;
                    half3 rainbow = StickerSRGBToLinear(lerp(1.0h, StickerHue(hue), 0.7h)) ;
                    half3 holoArt = lerp(art, rainbow, 0.55h);
                    half3 holoBorder = lerp(borderColor, rainbow, 0.18h);
                    albedo = lerp(holoBorder, holoArt, artMask);
                    // 焦げ: 虹色が抜けて灰色になり、暗くなる
                    half luma = dot(albedo, half3(0.2126h, 0.7152h, 0.0722h));
                    albedo = lerp(albedo, luma.xxx, burn);
                    albedo *= lerp(1.0, 0.35, burn);
                    if (burn > 0.35)
                    {
                        float dots = 0.0;
                        [unroll]
                        for (int i = 0; i < 3; i++)
                        {
                            float ang = seed * 6.2831853 + i * 2.0943951; // 3つを散らす
                            float2 c = 0.5 + float2(cos(ang), sin(ang)) * (0.13 + 0.09 * StickerHash(seed * 29.0 + i * 5.3));
                            float r = 0.05 + 0.05 * StickerHash(seed * 7.0 + i);
                            dots = max(dots, 1.0 - smoothstep(r * 0.8, r, length(uv - c)));
                        }

                        albedo = lerp(albedo, scorch * 0.5, dots * saturate((burn - 0.35) * 1.6));
                    }

                    // 当たる: 白っぽく強く
                    albedo = lerp(albedo, 1.0h, glow * 0.25);
                    emission += _StickerHoloGlow.rgb * glow * 0.55;

                    // 小さな星がまたたく
                    float tw = pow(max(0.0, sin(_Time.y * 6.2831853 * _StickerHolo.y + seed * 20.0)), 16.0) * sparkle;
                    float2 sp = float2(0.3 + 0.4 * StickerHash(seed * 13.7), 0.3 + 0.4 * StickerHash(seed * 7.3));
                    emission += StickerStar(uv - sp, 0.2) * tw * 1.3;
                }
                else
                {
                    // ── ぷっくり ──
                    half3 col = lerp(borderColor, art, artMask);
                    col = lerp(col, scorch, burn * 0.9);
                    // 中心ほど明るい（ゼリーの中の光）
                    float inner = saturate((d + borderPx) / 24.0);
                    albedo = col * lerp(0.85, 1.12, inner * (1.0 - burn));

                    // ふちが丸く盛り上がる: 距離の傾きで法線を曲げる
                    float bevel = StickerBevelPx();
                    float e = 1.0 / STICKER_TILE;
                    float gx = StickerDistance(uv + float2(e, 0), slice) - StickerDistance(uv - float2(e, 0), slice);
                    float gy = StickerDistance(uv + float2(0, e), slice) - StickerDistance(uv - float2(0, e), slice);
                    float dh = 1.0 - smoothstep(0.0, bevel, d + borderPx); // ふちほど傾く
                    float3 dpdx = ddx(input.positionWS);
                    float3 dpdy = ddy(input.positionWS);
                    float2 duvdx = ddx(uv);
                    float2 duvdy = ddy(uv);
                    float det = duvdx.x * duvdy.y - duvdx.y * duvdy.x;
                    if (abs(det) > 1e-12)
                    {
                        float3 tu = normalize((dpdx * duvdy.y - dpdy * duvdx.y) / det);
                        float3 tv = normalize((dpdy * duvdx.x - dpdx * duvdy.x) / det);
                        float2 g = float2(gx, gy) * 0.5; // px あたりの距離の変化（内向き）
                        float tilt = dh * 1.4 * (1.0 - 0.6 * burn);
                        normalWS = normalize(normalWS - (tu * g.x + tv * g.y) * tilt);
                    }

                    // つやの楕円と、ときどききらっと光る点
                    float period = max(_StickerPuffy.w, 0.5);
                    float t = frac((_Time.y + seed * 53.0) / period);
                    float glint = pow(saturate(1.0 - abs(t - 0.5) * period / 0.22), 3.0) * sparkle;
                    float2 hc = float2(0.33, 0.68);
                    float2 hq = uv - hc;
                    float2 hr = float2(hq.x * 0.866 + hq.y * 0.5, -hq.x * 0.5 + hq.y * 0.866);
                    float ell = 1.0 - smoothstep(0.8, 1.0, length(hr / float2(0.15, 0.065)));
                    emission += ell * (0.35 + 0.45 * glint) * (1.0 - burn) * artMask; // ふだんのつや（動かない）は編集中も見せる
                    emission += StickerStar(uv - hc, 0.17 + glint * 0.08) * glint * 1.4;
                    specular = (1.0 - burn) * 0.55;

                    // 当たる: 中から明かりがともる（中心ほど強い・暖かい色。白く飛ばさない）
                    albedo = lerp(albedo, albedo * _StickerPuffyGlow.rgb, glow * 0.6);
                    emission += _StickerPuffyGlow.rgb * glow * lerp(0.15, 0.6, inner);

                    // 焦げ: 熱いうちは赤いひびが走る
                    if (glow > 0.1 && burn > 0.2)
                    {
                        float n = StageNoise(float3(uv * 9.0 + seed * 17.0, seed * 3.0));
                        float crack = 1.0 - saturate(abs(n - 0.5) / 0.035);
                        emission += _StickerEmber.rgb * crack * glow * saturate((burn - 0.2) * 3.0) * saturate((d + borderPx) / 4.0);
                    }
                }

                // 障害物と同じ: 耐久が減ると暗く、被弾で光る、溶けるふちが光る
                albedo *= 1.0 - saturate(_StageDarken);
                emission += _StageFlashColor.rgb * saturate(_StageFlash);
                if (_StageDissolve > 0.0)
                {
                    float n = StageNoise(input.positionWS * 3.0);
                    emission += _StageDissolveColor.rgb * (1.0 - saturate((n - _StageDissolve) / 0.08));
                }

                // 光: メインの光 × 2段のトゥーン × 影 + まわりの光
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
            #else
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = dot(normalWS, mainLight.direction);
                half toon = smoothstep(0.0h, 0.08h, ndl);
                half atten = mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                half3 lit = mainLight.color * (toon * atten) + SampleSH(normalWS);
                half3 color = albedo * lit + emission;
                if (specular > 0.0)
                {
                    float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    float3 h = normalize(mainLight.direction + viewDir);
                    color += mainLight.color * atten * specular * smoothstep(0.86, 0.9, saturate(dot(normalWS, h)));
                }

                color = MixFog(color, input.fogFactor);

                // 事前乗算: 形の中はシールの色、形の外の影の所は黒を薄く重ねる
                outColor = half4(color * shapeAlpha, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StickerVertex
            #pragma fragment StickerDepthFragment

            half StickerDepthFragment(StickerVaryings input) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D_ARRAY(_Atlas, sampler_Atlas, input.uv0.xy, input.uv0.z);
                float outer = StickerOuterDistance((tex.a - 0.5) * STICKER_SDF_SCALE, input.uv0.xy, (int)round(input.uv0.w), input.uv1.w > 0.5, saturate(input.uv1.y), input.uv1.z);
                clip(outer);
                StageClip(input.positionWS, input.positionCS);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StickerVertex
            #pragma fragment StickerDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 StickerDepthNormalsFragment(StickerVaryings input) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D_ARRAY(_Atlas, sampler_Atlas, input.uv0.xy, input.uv0.z);
                float outer = StickerOuterDistance((tex.a - 0.5) * STICKER_SDF_SCALE, input.uv0.xy, (int)round(input.uv0.w), input.uv1.w > 0.5, saturate(input.uv1.y), input.uv1.z);
                clip(outer);
                StageClip(input.positionWS, input.positionCS);
                float3 normalWS = normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                return half4(PackFloat2To888(remapped), 0.0);
            #else
                return half4(normalWS, 0.0);
            #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
