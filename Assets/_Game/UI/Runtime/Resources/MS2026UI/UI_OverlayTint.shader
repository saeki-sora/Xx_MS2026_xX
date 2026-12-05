// 白黒（グレースケール）の UI の絵に、色を「オーバーレイ」で乗せる（キャラの色ごとの色違いの絵を作らなくてよいように）。
// ・乗せる色 = 画像（Image）の Color。UIOverlayTint 部品が入れる（Material を1つにまとめるので、何枚あっても1回で描ける）。
// ・白い所は白のまま、黒い所は黒のまま、灰色（50%）の所がちょうどその色になる（Photoshop のオーバーレイと同じ式）。
// ・Color の透明度（アルファ）は今までどおり透明度として効く。マスク（Mask / RectMask2D）も効く。
// ・プロジェクトはリニア色空間なので、計算だけ見た目どおりのガンマ空間で行う。
Shader "MS2026/UI/OverlayTint"
{
    Properties
    {
        [PerRendererData] _MainTex ("絵（白黒）", 2D) = "white" {}
        _Strength ("色の乗り（0=白黒のまま、1=全部）", Range(0, 1)) = 1
        _Lift ("絵の明るさの足し引き（色を明るくしたいとき＋）", Range(-0.5, 0.5)) = 0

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
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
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
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float _Strength;
            float _Lift;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) + _TextureSampleAdd;
                float3 baseRgb = tex.rgb;
                float3 tint = i.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                baseRgb = LinearToGammaSpace(baseRgb);
                tint = LinearToGammaSpace(tint);
            #endif
                // 絵の明るさ（白黒の濃さ）。少しだけ色が残っている絵でも、明るさだけ使う。
                float g = saturate(dot(baseRgb, float3(0.299, 0.587, 0.114)) + _Lift);
                float3 low = 2.0 * g * tint;
                float3 high = 1.0 - 2.0 * (1.0 - g) * (1.0 - tint);
                float3 overlay = lerp(low, high, step(0.5, g));
                float3 rgb = lerp(float3(g, g, g), overlay, _Strength);
            #ifndef UNITY_COLORSPACE_GAMMA
                rgb = GammaToLinearSpace(rgb);
            #endif
                fixed4 color = fixed4(rgb, tex.a * i.color.a);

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
