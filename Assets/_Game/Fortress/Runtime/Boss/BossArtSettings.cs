using System;
using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボスの体に重ねる絵1枚（足・まわりのエフェクトなど。<see cref="BossArtSettings"/>）。
    /// 場所と幅は体の半径を 1 とした値（+X が右＝コアと反対、+Y が上）。
    /// </summary>
    [Serializable]
    public sealed class BossArtLayer
    {
        [Tooltip("絵。空なら出さない。")]
        public Sprite sprite;

        [Tooltip("体の中心からの、絵の真ん中の場所（体の半径を 1 とした値）。")]
        public Vector2 offset;

        [Tooltip("絵の横幅（体の半径を 1 とした値）。高さは絵の縦横の比のまま。")]
        [Min(0.01f)]
        public float width = 0.5f;

        [Tooltip("揺らす角度（度）。0 なら揺らさない。足は少しずつ揺らす。")]
        [Range(0f, 30f)]
        public float wiggleDegrees;

        [Tooltip("揺らす速さ（1秒あたりの往復の回数）。")]
        [Min(0f)]
        public float wigglePerSecond = 0.65f;

        public bool HasSprite => sprite != null;
    }

    /// <summary>
    /// デザイナーの絵でボスを組み立てる決まり（2026-11-27。素材フォルダ「ボス」の boss_1〜9 とサンプル.png の配置）。
    /// 体の絵（口を閉じた・開けた）の上に足を重ね、目玉（部位）を顔の前で巡回させ、まわりのエフェクトを一番上に置く。
    /// 体の絵が空のときは、今までの仮の絵（丸い体）で描く。場所・大きさは体の半径を 1 とした値。
    /// </summary>
    [Serializable]
    public sealed class BossArtSettings
    {
        [Header("体")]
        [Tooltip("口を閉じた体の絵（ふだん。素材 boss_2）。空なら今までの仮の絵。")]
        public Sprite bodyMouthClosed;

        [Tooltip("口を開けた体の絵（雑魚を吐く瞬間と、綱引きの間。素材 boss_1）。空なら口を閉じた絵のまま。")]
        public Sprite bodyMouthOpen;

        [Tooltip("体の絵の横幅（体の半径を 1 とした値）。")]
        [Min(0.1f)]
        public float bodyWidth = 3.46f;

        [Tooltip("体の絵の真ん中の場所（体の中心からのずれ）。")]
        public Vector2 bodyOffset;

        [Tooltip("体の上に重ねる足（素材 boss_3・boss_4・boss_5。サンプルの場所）。")]
        public List<BossArtLayer> legs = new List<BossArtLayer>();

        [Tooltip("まわりのエフェクト（素材 boss_7）。ボスの絵の一番上に置く（デザイナーさんの指定）。")]
        public BossArtLayer aura = new BossArtLayer { offset = new Vector2(0.11f, 0.03f), width = 3.28f };

        [Tooltip("まわりのエフェクトが脈打つ大きさ（0.025 なら 2.5% ふくらむ）。")]
        [Range(0f, 0.2f)]
        public float auraPulse = 0.025f;

        [Header("当たり判定（体）")]
        [Tooltip("体の当たり判定（横長のカプセル）の真ん中。")]
        public Vector2 hitCenter = new Vector2(0.06f, -0.06f);

        [Tooltip("体の当たり判定の幅と高さ（体の半径を 1 とした値）。")]
        public Vector2 hitSize = new Vector2(3.27f, 1.85f);

        [Header("目玉（部位）")]
        [Tooltip("生きている目玉の絵（素材 boss_8）。")]
        public Sprite eye;

        [Tooltip("壊れた目玉の絵（閉じた目。素材 boss_9）。空なら「壊れた部位の絵」。")]
        public Sprite eyeClosed;

        [Tooltip("目玉の絵の直径（当たり判定の半径に対する倍率）。")]
        [Min(0.5f)]
        public float eyeSpriteScale = 2.1f;

        [Tooltip("目玉のまわりの光の色（デザイナーさんの希望: 目玉のまわりが光る。紫〜ピンク）。")]
        public Color eyeGlowColor = new Color(1f, 0.32f, 0.86f, 0.75f);

        [Tooltip("目玉のまわりの光の大きさ（目玉の直径に対する倍率）。0 で光らない。")]
        [Range(0f, 4f)]
        public float eyeGlowSize = 1.9f;

        [Tooltip("目玉が巡回する円の真ん中（体の中心から。サンプルの3つの目玉を通る円）。")]
        public Vector2 eyeOrbitCenter = new Vector2(-1.71f, 0.08f);

        [Tooltip("目玉が巡回する円の半径（体の半径を 1 とした値）。")]
        [Min(0f)]
        public float eyeOrbitRadius = 0.84f;

        [Tooltip("目玉が巡回する速さ（度/秒）。マイナスで時計回り（見本は約7秒で1周の時計回り）。")]
        public float eyeOrbitDegreesPerSecond = -52f;

        [Tooltip("目玉の軌道の魔法陣を出すか（2026-12-17 ユーザー決定の D 改: 輪の円周が目玉の中心を通り、目玉と同じ向き・同じ速さで回る）。")]
        public bool eyeOrbitRing = true;

        [Tooltip("目玉の軌道の魔法陣の濃さ（0〜1）。")]
        [Range(0f, 1f)]
        public float eyeOrbitRingOpacity = 0.75f;

        [Header("口と舌")]
        [Tooltip("口の場所（雑魚が出る所・舌の付け根）。")]
        public Vector2 mouth = new Vector2(-0.93f, -0.49f);

        [Tooltip("舌の絵（素材 boss_6。左の端が舌の先）。")]
        public Sprite tongue;

        [Tooltip("舌の太さ（体の半径を 1 とした値）。")]
        [Min(0.02f)]
        public float tongueThickness = 0.35f;

        [Header("大きさ（配置とカメラの計算に使う）")]
        [Tooltip("体の中心から、いちばん前（左。目玉が回る円の外側）までの距離（体の半径を 1 とした値）。")]
        [Min(0.5f)]
        public float frontExtent = 2.78f;

        [Tooltip("体の中心から、いちばん後ろ（右）までの距離。")]
        [Min(0.5f)]
        public float backExtent = 1.8f;

        /// <summary>デザイナーの絵が入っているか（入っていなければ今までの丸い仮の体で描く）。</summary>
        public bool HasBody => bodyMouthClosed != null;

        /// <summary>目玉 i の、体の中心からの場所（体の半径を 1 とした値）。angleDegrees は巡回が始まってからの角度。</summary>
        public Vector2 EyeOffset(float startDegrees, float orbitDegrees)
        {
            var a = (startDegrees + orbitDegrees) * Mathf.Deg2Rad;
            return eyeOrbitCenter + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * eyeOrbitRadius;
        }

        /// <summary>サンプル.png の配置で、足とまわりのエフェクトの場所を入れた既定。</summary>
        public static BossArtSettings CreateDefault() => new BossArtSettings
        {
            legs = new List<BossArtLayer>
            {
                new BossArtLayer { offset = new Vector2(0.06f, -0.84f), width = 0.49f, wiggleDegrees = 4f, wigglePerSecond = 0.64f },
                new BossArtLayer { offset = new Vector2(0.53f, -0.73f), width = 0.5f, wiggleDegrees = 4f, wigglePerSecond = 0.7f },
                new BossArtLayer { offset = new Vector2(0.99f, -0.64f), width = 0.4f, wiggleDegrees = 4f, wigglePerSecond = 0.6f },
            }
        };
    }
}
