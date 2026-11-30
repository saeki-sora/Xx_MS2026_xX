using System;
using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Stage
{
    /// <summary>
    /// シールの絵柄の一覧。デザイナーの PNG を入れると、エディタが 256×256 の配列テクスチャ（<see cref="atlas"/>）に詰める
    /// （アルファには「形からの距離」が入る。白いふち・ぷっくりの盛り上がり・焦げのぎざぎざはこの距離から作る）。
    /// </summary>
    [CreateAssetMenu(menuName = "Stage/Sticker Library", fileName = "StickerLibrary")]
    public sealed class StickerLibrary : ScriptableObject
    {
        /// <summary>配列テクスチャ1枚の大きさ（px）。</summary>
        public const int TileSize = 256;

        /// <summary>アルファに入れる距離の範囲（±px）。</summary>
        public const int SdfRangePx = 24;

        /// <summary>絵のまわりに空ける余白（px）。白いふち・影がはみ出さないように。</summary>
        public const int PaddingPx = 28;

        [Tooltip("絵柄の一覧。PNG を落とすと増える。")]
        public List<StickerDesign> designs = new List<StickerDesign>();

        [Tooltip("全部の絵柄を詰めた配列テクスチャ（自動で作る。このアセットの中に入っている）。")]
        public Texture2DArray atlas;

        [Tooltip("シール用の共通マテリアル（MS2026/Stage/Sticker）。")]
        public Material material;

        /// <summary>id の絵柄。無ければ null。</summary>
        public StickerDesign Find(string id)
        {
            if (string.IsNullOrEmpty(id) || designs == null)
            {
                return null;
            }

            foreach (var design in designs)
            {
                if (design != null && design.id == id)
                {
                    return design;
                }
            }

            return null;
        }
    }

    /// <summary>絵柄1つ。</summary>
    [Serializable]
    public sealed class StickerDesign
    {
        [Tooltip("見分けるための番号（自動。変えない）。")]
        public string id;

        [Tooltip("一覧に出す名前。")]
        public string displayName;

        [Tooltip("元の PNG（アセットの GUID）。ビルドに PNG を入れないよう、テクスチャを直接は持たない。")]
        public string sourceGuid;

        [Tooltip("見え方（紙・ホログラム・ぷっくり）。")]
        public StickerStyle style;

        [Tooltip("自動でばらまくときの大きさのめやす（m）。")]
        [Min(0.05f)] public float sizeMeters = 0.35f;

        [Tooltip("白いふちを付けるか。")]
        public bool border = true;

        [Tooltip("配列テクスチャの何枚目か（自動。-1 = まだ／PNG が見つからない）。")]
        public int slice = -1;
    }
}
