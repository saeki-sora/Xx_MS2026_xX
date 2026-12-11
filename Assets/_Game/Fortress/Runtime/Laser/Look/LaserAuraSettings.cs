using System;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 通常レーザーのまわりの「派手な光」（2026-12-11。キャラ色の光のにじみ・ビームをはう稲妻・飛び散る火花・発射口と着弾点の光）。
    /// <see cref="LaserTuningConfig.aura"/> が持ち、<see cref="LaserTurretLook"/> → <see cref="BeamAuraDriver"/> が毎フレーム使う。
    /// 見た目だけで、当たり判定・ダメージ・熱の計算には影響しない。ネット対戦でも通信せず、各PCが自分で描く。
    /// 「使う」を OFF にするか、マテリアルを空にすると、この光は出なくなる（ビーム本体の見た目はそのまま）。
    /// </summary>
    [Serializable]
    public sealed class LaserAuraSettings
    {
        [Tooltip("OFFにすると、ビームのまわりの光・稲妻・火花を出さない（ビーム本体はそのまま）。")]
        public bool enabled = true;

        [Tooltip("光の層に使うマテリアル（シェーダー MS2026/Fortress/BeamAura）。空なら光は出さない。")]
        public Material material;

        [Min(1.2f), Tooltip("光の層の太さ（ビームの太さの何倍か）。火花が飛ぶ範囲もこの中。")]
        public float widthScale = 3.5f;

        [Min(0f), Tooltip("光の層の最小の太さ（メートル）。細いビームでも、これより細くはしない。")]
        public float minWidth = 0.6f;

        [Range(0f, 3f), Tooltip("キャラ色の光のにじみの強さ（弱く握っているときは自動で控えめになる）。")]
        public float glow = 1f;

        [Range(0f, 1f), Tooltip("光の外側を少し暗くする量（光のすぐそばに暗い所を作り、明るい床でも光が読めるようにする）。")]
        public float shade = 0.2f;

        [Range(0f, 2f), Tooltip("ビームのまわりをはう稲妻の量（0で出さない）。強く握るほど多い。")]
        public float lightning = 1f;

        [Range(2f, 40f), Tooltip("稲妻の形が変わる回数（1秒あたり）。多いほどパチパチ速い。")]
        public float lightningRate = 16f;

        [Range(0f, 2f), Tooltip("ビームの縁から外へ飛び散る火花の量（0で出さない）。強く握るほど多い。")]
        public float sparks = 1f;

        [Range(0f, 3f), Tooltip("発射口と着弾点の光のかたまりの強さ（0で出さない）。")]
        public float flare = 1f;
    }
}
