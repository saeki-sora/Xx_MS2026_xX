// 砲台の絵に重ねる「焼け」の層（2026-12-04 案 A＋1。TurretHeatSkin が砲台の絵と同じ絵で、1つ上の並び順に描く）。
// ・焼ける光: 足し算で重ねる（熱いほど 赤→橙→白 に光って見える）。陽炎のように少しちらつく。
// ・黒焦げ: すすの色で塗る（濃さは _SkinSoot.a）。中で火がくすぶる点（_SkinEmber）がちらちら光る。
// 足し算と塗りを1回で描くため、事前乗算アルファ（Blend One OneMinusSrcAlpha）で出力する。
// 絵を立たせる（ビルボード）計算は BillboardSprite.shader と同じ。元の絵が立っているときだけ立たせる（_SkinParams.x）。
// 床のまわりの光（ハロー）も同じシェーダーで、やわらかい丸の絵・すすなし・立たせない で描く。
// 値は TurretHeatSkin が MaterialPropertyBlock で入れる。
Shader "MS2026/Fortress/TurretHeatSkin"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [PerRendererData] _BillboardBounds ("Bounds (center xy, extents zw)", Vector) = (0, 0, 0.5, 0.5)
        [PerRendererData] _SkinHeat ("Heat (rgb = color x strength)", Color) = (0, 0, 0, 0)
        [PerRendererData] _SkinSoot ("Soot (rgb = color, a = amount)", Color) = (0, 0, 0, 0)
        [PerRendererData] _SkinEmber ("Ember (rgb = color, a = amount)", Color) = (0, 0, 0, 0)
        [PerRendererData] _SkinParams ("x=stand y=shimmer z=seed w=unused", Vector) = (0, 0, 0, 0)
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

        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual
        Offset -1, -1

        Pass
        {
            Name "TurretHeatSkin"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Assets/_Game/Fortress/Runtime/Billboard/Shaders/FortressBillboard.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            float _FortressBillboardStand;

            CBUFFER_START(UnityPerMaterial)
                float4 _BillboardBounds;
                half4 _SkinHeat;
                half4 _SkinSoot;
                half4 _SkinEmber;
                float4 _SkinParams;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float2 local : TEXCOORD1; // 絵の中の位置（メートル）。ちらつき・火の点の模様に使う
                UNITY_VERTEX_OUTPUT_STEREO
            };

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
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), w.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), w.x), w.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                SetUpSpriteInstanceProperties();

                float3 positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                float4x4 objectToWorld = GetObjectToWorldMatrix();
                float3x3 linearPart = (float3x3)objectToWorld;
                float3 pivotWS = float3(objectToWorld._m03, objectToWorld._m13, objectToWorld._m23);

                float2 offsetWS = mul(linearPart, positionOS).xy;
                float2 boundsCenterWS = mul(linearPart, float3(_BillboardBounds.xy * unity_SpriteProps.xy, 0.0)).xy;
                float2 boundsAxisXWS = mul(linearPart, float3(_BillboardBounds.z, 0.0, 0.0)).xy;
                float2 boundsAxisYWS = mul(linearPart, float3(0.0, _BillboardBounds.w, 0.0)).xy;

                float stand = _FortressBillboardStand * saturate(_SkinParams.x);
                float3 positionWS = pivotWS + FortressBillboardOffset(offsetWS, boundsCenterWS, boundsAxisXWS, boundsAxisYWS, stand);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.color = input.color * unity_SpriteColor;
                output.local = positionOS.xy;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * input.color.a;
                clip(mask - 0.01);

                float t = _Time.y;
                float seed = _SkinParams.z;

                // 陽炎のちらつき: 上へ流れるノイズで光を少し揺らす。
                float shimmerNoise = ValueNoise(input.local * 3.0 + float2(seed, -t * 2.5));
                half flicker = 1.0 - saturate(_SkinParams.y) * shimmerNoise;
                half3 heat = _SkinHeat.rgb * flicker;

                // 黒焦げの中でくすぶる火の点（ところどころが脈打つように光る）。
                float spotNoise = ValueNoise(input.local * 7.0 + seed * 13.0);
                half spots = smoothstep(0.6, 0.82, spotNoise) * (0.55 + 0.45 * sin(t * 9.0 + spotNoise * 25.0));
                half3 ember = _SkinEmber.rgb * (_SkinEmber.a * spots);

                half soot = saturate(_SkinSoot.a) * mask;
                half3 rgb = _SkinSoot.rgb * soot + (heat + ember) * mask;
                return half4(rgb, soot);
            }
            ENDHLSL
        }
    }
}
