// ボスの大技「鏡のすきま」の鏡（2026-12-11 見本ページの B「魔王の姿見」）。BossMirror が鏡1枚ごとに四角形を1枚置いて描く。
// 上が丸いアーチの枠（濃い紫）＋上の角2本＋下の牙3本＋てっぺんの宝石。鏡の面は暗い紫で、ピンクの渦がゆっくり回り、光の筋が流れる。
// 内側の縁はピンクに光る。レーザーが当たっている所には、その人の色の波紋が広がる（最大4人ぶん。_Hits[i] = 場所xy・強さz）。
// 形はすべて距離（SDF）で描くので、どの大きさでも縁がなめらか。値は MaterialPropertyBlock で入れる。
Shader "MS2026/Fortress/BossMirror"
{
    Properties
    {
        _Size ("Size (四角形の幅・高さ。ワールド単位)", Vector) = (1, 2, 0, 0)
        _Frame ("Frame (枠の幅の半分・高さの半分・枠の太さ・輪郭の太さ。ワールド単位)", Vector) = (0.3, 0.8, 0.07, 0.025)
        _FrameColor ("Frame Color", Color) = (0.17, 0.08, 0.32, 1)
        _OutlineColor ("Outline Color", Color) = (0.07, 0.03, 0.17, 1)
        _HornColor ("Horn Color", Color) = (0.29, 0.16, 0.54, 1)
        _SurfaceTop ("Surface Top", Color) = (0.09, 0.04, 0.19, 1)
        _SurfaceBottom ("Surface Bottom", Color) = (0.26, 0.13, 0.44, 1)
        _RimColor ("Rim Color (内側の縁の光)", Color) = (1, 0.16, 0.58, 1)
        _SwirlColor ("Swirl Color (渦。a=濃さ)", Color) = (1, 0.35, 0.8, 0.45)
        _SwirlSpeed ("Swirl Speed", Float) = 1.6
        _Phase ("Phase (鏡ごとのずれ)", Float) = 0
        _Clock ("Clock (秒)", Float) = 0
        _Flash ("Flash (白く光らせる 0〜1)", Float) = 0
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
            Name "BossMirror"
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
                float4 _Frame;
                half4 _FrameColor;
                half4 _OutlineColor;
                half4 _HornColor;
                half4 _SurfaceTop;
                half4 _SurfaceBottom;
                half4 _RimColor;
                half4 _SwirlColor;
                float _SwirlSpeed;
                float _Phase;
                float _Clock;
                float _Flash;
                float _Alpha;
            CBUFFER_END

            // 当たっている所（プレイヤーごと）。CBUFFER の外（配列は MaterialPropertyBlock.SetVectorArray で入れる）。
            float4 _Hits[4];
            float4 _HitColors[4];

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.p = input.positionOS.xy * _Size.xy;
                return output;
            }

            // 上が半円のアーチ（幅の半分 hw・高さの半分 hh。中心は原点）。
            float SdArch(float2 p, float hw, float hh)
            {
                float c = hh - hw;
                if (p.y > c)
                {
                    return length(float2(p.x, p.y - c)) - hw;
                }

                float2 d = float2(abs(p.x) - hw, -hh - p.y);
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
            }

            // 三角形（iq の式）。
            float SdTri(float2 p, float2 a, float2 b, float2 c)
            {
                float2 e0 = b - a, e1 = c - b, e2 = a - c;
                float2 v0 = p - a, v1 = p - b, v2 = p - c;
                float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / dot(e0, e0));
                float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / dot(e1, e1));
                float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / dot(e2, e2));
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                                   float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                                   float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(d.x) * sign(d.y);
            }

            // 下に色を重ねる（色は「掛けた透明度」で持つ）。
            void Over(inout half4 dst, half3 color, half alpha)
            {
                dst.rgb = color * alpha + dst.rgb * (1.0 - alpha);
                dst.a = alpha + dst.a * (1.0 - alpha);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.p;
                float hw = _Frame.x, hh = _Frame.y, band = _Frame.z, outlineW = _Frame.w;
                float aa = max(fwidth(p.x), 1e-4) * 1.2;
                float c = hh - hw;
                float t = _Clock;

                // 角（上の左右）と牙（下に3本）と宝石（てっぺん）。
                float horn = 1e5;
                [unroll] for (int s = -1; s <= 1; s += 2)
                {
                    float2 q = float2(p.x * s, p.y);
                    horn = min(horn, SdTri(q,
                        float2(hw * 0.92, c + hw * 0.42),
                        float2(hw * 1.62, c + hw * 1.55),
                        float2(hw * 0.30, c + hw * 0.92)));
                }

                float fang = 1e5;
                [unroll] for (int k = -1; k <= 1; k++)
                {
                    float x = k * hw * 0.52;
                    fang = min(fang, SdTri(p,
                        float2(x - hw * 0.2, -hh + band * 0.3),
                        float2(x + hw * 0.2, -hh + band * 0.3),
                        float2(x, -hh - hw * 0.42)));
                }

                float2 g = p - float2(0.0, hh + hw * 0.02);
                float gem = (abs(g.x) + abs(g.y) * 0.75) - hw * 0.2;

                float outer = SdArch(p, hw, hh);
                float inner = SdArch(p, hw - band, hh - band);
                float body = min(outer, min(horn, fang));

                half4 col = half4(0, 0, 0, 0);

                // 落ち影（右下へずらした形をぼかす）。
                float shadow = SdArch(p - float2(hw * 0.28, -hw * 0.38), hw, hh);
                Over(col, half3(0.08, 0.06, 0.2), 0.22 * saturate(1.0 - (shadow + hw * 0.08) / (hw * 0.35)));

                // 輪郭（一番外側の紺）。
                Over(col, _OutlineColor.rgb, saturate(0.5 - (body - outlineW) / aa));

                // 角（明るい紫。上の縁に光）。
                float hornIn = saturate(0.5 - horn / aa);
                half3 hornCol = _HornColor.rgb * (0.85 + 0.35 * saturate((p.y - c) / (hw * 1.5)));
                Over(col, hornCol, hornIn);

                // 牙（白。根元は少し影）。
                float fangIn = saturate(0.5 - fang / aa);
                half3 fangCol = lerp(half3(0.78, 0.74, 0.9), half3(1, 1, 1), saturate((p.y + hh + hw * 0.4) / (hw * 0.5)));
                Over(col, fangCol, fangIn);

                // 枠（濃い紫。左上から光が当たる面取り）。
                float frameIn = saturate(0.5 - outer / aa);
                float2 n = normalize(float2(p.x, p.y > c ? p.y - c : 0.0) + 1e-5);
                float bevel = saturate(dot(n, normalize(float2(-0.6, 0.8))));
                float edge01 = saturate(-outer / max(band, 1e-4));
                half3 frameCol = _FrameColor.rgb * (0.75 + 0.6 * bevel * (1.0 - edge01));
                frameCol += half3(0.5, 0.35, 0.8) * 0.35 * smoothstep(0.55, 0.0, abs(edge01 - 0.35)) * bevel;
                Over(col, frameCol, frameIn);

                // 鏡の面。
                float faceIn = saturate(0.5 - inner / aa);
                if (faceIn > 0.0)
                {
                    float v = saturate((p.y + hh) / (2.0 * hh));
                    half3 face = lerp(_SurfaceBottom.rgb, _SurfaceTop.rgb, v);

                    // 渦: 面の真ん中を中心に、ゆっくり回る3本の腕。
                    float2 sc = p - float2(0.0, (c - hh) * 0.5 + hw * 0.3);
                    float r = length(sc) / max(hw, 1e-4);
                    float a = atan2(sc.y, sc.x);
                    float arms = sin(a * 3.0 + r * 5.5 - t * _SwirlSpeed + _Phase);
                    float swirl = smoothstep(0.55, 1.0, arms) * smoothstep(2.6, 0.2, r);
                    face = lerp(face, _SwirlColor.rgb, swirl * _SwirlColor.a);
                    face += _SwirlColor.rgb * 0.18 * exp(-r * r * 1.5);

                    // ななめに流れる光の筋。
                    float sweep = frac(t * 0.35 + _Phase * 0.17);
                    float sy = lerp(-hh * 1.6, hh * 1.6, sweep);
                    float streak = exp(-pow((p.y - p.x * 0.7 - sy) / (hw * 0.18), 2.0));
                    face += streak * 0.28;

                    // 当たっている所の波紋（プレイヤーの色）。
                    [unroll] for (int i = 0; i < 4; i++)
                    {
                        float strength = _Hits[i].z;
                        if (strength > 0.001)
                        {
                            float2 d = (p - _Hits[i].xy) * float2(1.0, 0.45);
                            float dist = length(d) / max(hw, 1e-4);
                            float wave = 0.5 + 0.5 * sin(dist * 9.0 - t * 12.0);
                            float ringMask = exp(-dist * 1.3);
                            half3 hc = _HitColors[i].rgb;
                            face = lerp(face, hc, saturate(pow(wave, 3.0) * ringMask * strength * 0.85));
                            face += hc * strength * 0.6 * exp(-dist * dist * 6.0);
                        }
                    }

                    // 内側の縁が光る。
                    float rim = exp(-max(-inner, 0.0) / (hw * 0.12));
                    face = lerp(face, _RimColor.rgb, rim * 0.75);
                    Over(col, face, faceIn);
                }

                // 縁の光が枠の上にもにじむ（外へ少し）。
                float glow = exp(-abs(inner) / (hw * 0.08)) * (1.0 - faceIn);
                col.rgb += _RimColor.rgb * glow * 0.35 * frameIn;

                // 宝石（ピンク、上に白い光）。
                float gemIn = saturate(0.5 - gem / aa);
                half3 gemCol = lerp(_RimColor.rgb, half3(1, 1, 1), saturate((g.y + hw * 0.05) / (hw * 0.25)) * 0.6);
                Over(col, _OutlineColor.rgb, saturate(0.5 - (gem - outlineW * 0.8) / aa));
                Over(col, gemCol, gemIn);

                // 前触れの白い光。
                col.rgb = lerp(col.rgb, col.a.xxx, saturate(_Flash));

                return col * saturate(_Alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
