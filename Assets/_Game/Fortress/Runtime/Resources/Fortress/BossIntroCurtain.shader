// ボスウェーブ突入の演出（2026-12-10 見本ページの B）の、紺色の幕（全画面）。
// 丸い穴（_Circles: xy=中心、z=半径、w=ふちの白さ 0〜1。単位は「画面の高さ＝1」）が開いているところだけ透ける。
// 最初は大きな穴1つが縮んで画面を閉じ、後から泡（たくさんの丸）がふくらんで画面を開く。BossIntroView が毎フレーム値を入れる。
Shader "Hidden/MS2026/Fortress/BossIntroCurtain"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Color ("幕の色", Color) = (0.11,0.12,0.33,1)
        _RimColor ("泡のふちの色", Color) = (1,1,1,1)
        _RimWidth ("泡のふちの太さ（画面の高さ＝1）", Float) = 0.012
        _Aspect ("画面の横長さ", Float) = 1.7777
        _Count ("丸の数", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "False" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define MAX_CIRCLES 32

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            fixed4 _Color;
            fixed4 _RimColor;
            float _RimWidth, _Aspect, _Count;
            float4 _Circles[MAX_CIRCLES];

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x * _Aspect, i.uv.y);
                float cover = 1;   // 幕が残っているか（どの穴にも入っていなければ 1）
                float rim = 0;     // 穴のふちの白さ
                int count = (int)min(_Count, MAX_CIRCLES);
                for (int k = 0; k < MAX_CIRCLES; k++)
                {
                    if (k >= count) break;
                    float4 c = _Circles[k];
                    if (c.z <= 0) continue;
                    float d = length(p - c.xy) - c.z;
                    float aa = fwidth(d) + 1e-5;
                    cover *= smoothstep(-aa, aa, d);
                    rim = max(rim, c.w * (1 - smoothstep(0, aa, abs(d + _RimWidth * 0.5) - _RimWidth * 0.5)));
                }

                fixed4 col = fixed4(_Color.rgb, _Color.a * cover);
                // ふちは幕の上でも、開いたところでも見える（泡がはじける輪）。
                col.rgb = lerp(col.rgb, _RimColor.rgb, rim);
                col.a = max(col.a, rim * _RimColor.a);
                col.a *= i.color.a;
                return col;
            }
            ENDCG
        }
    }
}
