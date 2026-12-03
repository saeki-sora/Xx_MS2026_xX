// 空気遠近法（遠くの物ほど空気の色に霞む）。
// ・どの物を霞ませるかは物ごと（ステージ背景スタジオ › オブジェクト › 見た目の反応 › 「空気遠近法で霞ませる」）。
//   ON の物のマテリアルだけ _STAGE_AERIAL が付き、ここの計算をする。OFF の物には何も足さない（シェーダーの切り替えで丸ごと消える）。
// ・霞の色・強さ・距離はステージに1組（StageAerialSettings、「光」ページで調整）。全体の値で届くのでマテリアルは書き換えず、SRP Batcher のまとめ描きもそのまま。
// ・霞む量は2つの理由を合わせて決める。
//     1) ステージの中心から遠いほど霞む（画面の外側＝遠景に置いた飾りが奥に引っ込んで見える）
//     2) 床に近い所ほど霞む（真上から見るカメラでは「低い所＝カメラから遠い所」なので、足もとが空気に沈む）
// ・霞むと「色が抜ける → 霞の色に寄る」の順で変わる。光・影・ビームの光を付けた後の色に掛けるので、遠くの物は明暗の差も弱まる。
#ifndef MS2026_STAGE_AERIAL_PERSPECTIVE_INCLUDED
#define MS2026_STAGE_AERIAL_PERSPECTIVE_INCLUDED

#if defined(_STAGE_AERIAL)

// 全体（StageAerialSettings.ApplyShaderGlobals が送る）
half4 _StageAerialColor;      // 霞の色（空気の色）
float4 _StageAerialAmount;    // x=強さ, y=色を抜く量, z=足もとの霞の強さ, w=足もとの霞が消える高さ（m）
float4 _StageAerialDistance;  // xy=霞の中心, z=霞まない距離（m）, w=霞みきる距離（m）

// 0 = 霞まない、1 = 霞の色そのもの。
half StageAerialAmount(float3 positionWS)
{
    float fromCenter = length(positionWS.xy - _StageAerialDistance.xy);
    half far01 = saturate((fromCenter - _StageAerialDistance.z) / max(_StageAerialDistance.w - _StageAerialDistance.z, 0.001));

    // マップは XY 平面（z = 0 が床）、上は −Z。
    float height = -positionWS.z;
    half low01 = 1.0 - smoothstep(0.0, max(_StageAerialAmount.w, 0.001), height);

    // 2つを「重ねる」（どちらかが強ければ霞む。両方なら少し足される）。
    half amount = 1.0 - (1.0 - far01) * (1.0 - _StageAerialAmount.z * low01);
    return saturate(amount * _StageAerialAmount.x);
}

half3 StageApplyAerialPerspective(half3 color, float3 positionWS)
{
    half amount = StageAerialAmount(positionWS);
    half luma = dot(color, half3(0.2126, 0.7152, 0.0722));
    color = lerp(color, luma.xxx, amount * _StageAerialAmount.y);
    return lerp(color, _StageAerialColor.rgb, amount);
}

#endif // _STAGE_AERIAL

#endif // MS2026_STAGE_AERIAL_PERSPECTIVE_INCLUDED
