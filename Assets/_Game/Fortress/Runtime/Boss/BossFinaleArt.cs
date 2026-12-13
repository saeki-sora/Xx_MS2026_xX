using System;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// とどめの「4人の勝ちポーズ」（2026-12-13 見本ページの ④ C）に出す、その席の人のキャラの絵の出どころ。
    /// このアセンブリはキャラやスキルを知らないので、スキルの側（カットインの設定を持っている所）が <see cref="ForPlayer"/> を入れる。
    /// 入っていない・その人の絵が無いときは、プレイヤーの色の窓に「P1」などの文字だけを出す。
    /// </summary>
    public static class BossFinaleArt
    {
        /// <summary>窓に出す絵と、その中の顔の位置。</summary>
        public struct Picture
        {
            /// <summary>キャラの絵（叫ぶ顔など）。</summary>
            public Sprite sprite;

            /// <summary>絵の中の顔の真ん中（左上が 0,0、右下が 1,1）。</summary>
            public Vector2 face;

            /// <summary>顔の大きさの補正（カットインと同じ。0.55 が標準）。</summary>
            public float faceScale;
        }

        /// <summary>席の番号（0〜3）→ その人のキャラの絵（無ければ null）。</summary>
        public static Func<int, Picture?> ForPlayer;
    }
}
