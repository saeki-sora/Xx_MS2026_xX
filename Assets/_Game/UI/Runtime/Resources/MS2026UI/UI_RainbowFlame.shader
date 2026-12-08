// スキルが溜まったときに、自分の札（キャラの立ち絵）のまわりに出る虹色の炎（2026-12-08 ユーザー依頼）。
// ・形の絵（_MainTex = Hud_PlayerFlameShape）: R = 札とその枠、G = 立ち絵が見えてよい所（札＋頭がはみ出す所）。
// ・立ち絵（_PortraitTex）の透明度を G の中だけ足して、「札＋はみ出した頭」の形のまわりに炎が付く。立ち絵の場所は HudSkillFlame が毎フレーム入れる。
// ・炎は形を少し太らせた輪郭から、ゆらぐノイズで上へ伸びる。色は時間と高さで虹色に回り、形に近いほど白っぽい。
// ・足し算で重ねる（暗い背景で光って見える）。強さ _Intensity と Image の Color の透明度で出し入れする。
Shader "MS2026/UI/RainbowFlame"
{
    Properties
    {
        [PerRendererData] _MainTex ("形の絵（R=札、G=立ち絵が見える所）", 2D) = "black" {}
        _PortraitTex ("立ち絵（HudSkillFlame が入れる）", 2D) = "black" {}
        _PortraitST ("立ち絵の場所（xy=倍率, zw=ずれ）", Vector) = (0, 0, 0, 0)
        _PortraitRect ("立ち絵の範囲（xy=最小, zw=最大）", Vector) = (0, 0, 0, 0)
        _Intensity ("強さ", Range(0, 2)) = 1
        _Aspect ("形の絵の 幅÷高さ（HudSkillFlame が入れる）", Float) = 0.836
        _Radius ("炎の太さ（形の絵の幅に対する割合）", Range(0, 0.1)) = 0.035
        _Rise ("炎の伸び（上へ）", Range(0, 0.3)) = 0.15
        _Wobble ("ゆらぎ（横）", Range(0, 0.1)) = 0.025
        _Speed ("炎の速さ", Range(0, 5)) = 1.6
        _NoiseScale ("炎の細かさ", Range(1, 30)) = 11
        _Stretch ("炎の縦長さ（小さいほど縦に長い舌）", Range(0.1, 1)) = 0.45
        _HueSpeed ("虹色の回る速さ", Range(0, 2)) = 0.45
        _HueSpread ("虹色の幅（高さ方向）", Range(0, 4)) = 1.3
        _Saturation ("色の濃さ", Range(0, 1)) = 0.9
        _Core ("芯の白さ", Range(0, 1)) = 0.4

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [HideInInspector] [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "False" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _PortraitTex;
            float4 _PortraitST;
            float4 _PortraitRect;
            float4 _ClipRect;
            float _Aspect;
            float _Intensity, _Radius, _Rise, _Wobble, _Speed, _NoiseScale, _Stretch, _HueSpeed, _HueSpread, _Saturation, _Core;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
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

            // 札＋はみ出した頭の形（0〜1）。
            float Shape(float2 uv)
            {
                float4 s = tex2Dlod(_MainTex, float4(uv, 0, 0));
                float2 puv = uv * _PortraitST.xy + _PortraitST.zw;
                float inside = step(_PortraitRect.x, puv.x) * step(puv.x, _PortraitRect.z) * step(_PortraitRect.y, puv.y) * step(puv.y, _PortraitRect.w);
                float portrait = tex2Dlod(_PortraitTex, float4(puv, 0, 0)).a * inside * s.g;
                return max(s.r, portrait);
            }

            float3 Hue(float h)
            {
                return saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float aspect = max(0.01, _Aspect); // 幅 / 高さ
                float2 np = float2(i.uv.x * aspect, i.uv.y * _Stretch) * _NoiseScale;

                // 上へ流れるノイズ（見る点を下へずらすほど、炎が上へ伸びる）。
                float n1 = Fbm(np + float2(0.0, -t));
                float n2 = Fbm(np * 1.7 + float2(3.3, -t * 1.45));
                float2 q = i.uv + float2((n1 - 0.5) * _Wobble, -n2 * _Rise);

                // 形を太らせる（まわりの 12 方向を見る。近い輪と遠い輪）。
                float2 r1 = float2(_Radius / aspect, _Radius);
                float near = Shape(q);
                float far = 0.0;
                [unroll]
                for (int k = 0; k < 12; k++)
                {
                    float a = k * 0.5235988;
                    float2 dir = float2(cos(a), sin(a));
                    near = max(near, Shape(q + dir * r1) * 0.85);
                    far = max(far, Shape(q + dir * r1 * 2.1) * 0.5);
                }

                float field = max(near, far);
                float flame = smoothstep(0.3, 0.8, field * (0.35 + 1.2 * n1));

                // 色: 時間と高さで虹色に回る。形に近いほど白い芯。
                float hue = frac(_Time.y * _HueSpeed - i.uv.y * _HueSpread + n2 * 0.35);
                float3 rgb = lerp(float3(1, 1, 1), Hue(hue), _Saturation);
                rgb = lerp(rgb, float3(1, 1, 1), saturate(near - 0.55) * 2.0 * _Core);
            #ifndef UNITY_COLORSPACE_GAMMA
                rgb = GammaToLinearSpace(rgb);
            #endif

                fixed4 color = fixed4(rgb, saturate(flame * _Intensity) * i.color.a);
            #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
            #endif
            #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
            #endif
                return color;
            }
            ENDCG
        }
    }
}
