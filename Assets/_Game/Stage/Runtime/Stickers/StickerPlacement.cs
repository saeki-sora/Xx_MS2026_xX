using System;
using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>
    /// 貼ったシール1枚。座標はすべて <see cref="StageStickerLayer"/>（子「Stickers」）のローカル。
    /// 表面に沿わせた GridSide×GridSide の格子（<see cref="gridPositions"/>[j*GridSide+i] が列 i・行 j。u=i/(GridSide-1)）をエディタで作って保存する
    /// （実行中にモデルのメッシュを読まなくて済むように）。
    /// </summary>
    [Serializable]
    public sealed class StickerPlacement
    {
        /// <summary>
        /// 1枚の格子の一辺の頂点数。鏡のふちのような細い丸みにも沿うよう細かめにしてある（ユーザー 2026-12-03「オブジェクトに沿って貼りたい」）。
        /// 変えたら、古い格子のシールはエディタが開いたときに作り直す（StickerGridUpgrade）。
        /// </summary>
        public const int GridSide = 13;

        [Tooltip("絵柄（StickerLibrary の id）。")]
        public string designId;

        [Tooltip("貼った所の中心（ローカル）。")]
        public Vector3 center;

        [Tooltip("貼った所の面の向き（ローカル）。")]
        public Vector3 normal;

        [Tooltip("回転（度）。")]
        public float rotationDegrees;

        [Tooltip("大きさ（一辺の長さ。m）。")]
        public float size;

        [Tooltip("キラキラのばらつき（0〜1。光るタイミングをずらす）。")]
        public float seed;

        [Tooltip("手で直したシール（ばらまき直しても残る）。")]
        public bool handEdited;

        [HideInInspector] public Vector3[] gridPositions;
        [HideInInspector] public Vector3[] gridNormals;
    }
}
