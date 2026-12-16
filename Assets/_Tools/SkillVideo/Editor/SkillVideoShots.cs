using System;
using UnityEngine;

namespace MS2026.SkillVideo.EditorTools
{
    /// <summary>
    /// キャラ選択のモニターに流すスキル動画の「撮り方」（キャラ1人 = 1行）。
    /// 「スキル動画を撮る」の画面から使う。値を変えて撮り直せば、同じ動画ファイルが上書きされる。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/キャラ選択/スキル動画の撮り方", fileName = "SkillVideoShots")]
    public sealed class SkillVideoShots : ScriptableObject
    {
        public enum AimStyle
        {
            [InspectorName("開けた向き")]
            Open,

            [InspectorName("跳ね返り（少し先に壁）")]
            Bounce,
        }

        [Serializable]
        public sealed class Shot
        {
            [Tooltip("キャラの id（キャラのファイルの「id」。alpha = 赤 など）。")]
            public string characterId = "alpha";

            [Tooltip("撮る長さ（秒。スキルを撃つ前の「溜め」も含む）。")]
            [Min(1f)]
            public float seconds = 6f;

            [Tooltip("スキルを撃つ前に映しておく秒数。短いほど、カーソルを合わせてすぐスキルが見える。")]
            [Min(0f)]
            public float leadInSeconds = 0.6f;

            [Tooltip("切り抜く大きさ（画面の高さに対する割合。1 = 画面ぜんぶ、0.5 = 2倍に寄る）。")]
            [Range(0.3f, 1f)]
            public float zoom = 0.7f;

            [Tooltip("切り抜く真ん中を、砲台から狙う向きへどれだけずらすか（ワールドの長さ）。")]
            public float leadDistance = 5f;

            [Tooltip("切り抜く真ん中を、砲台からコアのほうへどれだけずらすか（ワールドの長さ）。コアのまわりに出るスキル（緑の精霊）用。")]
            public float towardCore;

            [Tooltip("真ん中の位置の追加のずれ（ワールドの長さ）。")]
            public Vector2 centerOffset;

            [Tooltip("狙う向きを、敵がいちばん多い向きに合わせる。オフなら砲台の今の向きのまま。")]
            public bool aimAtCrowd = true;

            [Tooltip("狙う向きの選び方。開けた向き = レーザー・投げ物、跳ね返り = 少し先に壁がある向き（矢が枠の中で跳ね返る）。")]
            public AimStyle aimStyle = AimStyle.Open;

            [Tooltip("コアやほかの砲台を横切らない向きにする（スキルが味方を撃っているように見えないように）。")]
            public bool avoidAllies = true;

            [Tooltip("狙う向きを選ぶとき、左右この角度（度）まで障害物にさえぎられない向きにする（太いスキルほど大きく）。")]
            [Range(0f, 45f)]
            public float clearHalfAngle = 5f;

            [Tooltip("スキルを撃つとき握っている秒数（プレイヤーと同じく握って撃つ）。0 なら握らずにすぐ撃つ。\n青の渦は、握る長さで投げる距離が決まる。")]
            [Min(0f)]
            public float gripSeconds = 0.3f;

            [Tooltip("握る強さ（0〜1）。")]
            [Range(0f, 1f)]
            public float gripStrength = 1f;

            [Tooltip("撮り始める前に、狙う先へ足す敵の数（0 = 足さない）。絵がさみしいときに。")]
            [Min(0)]
            public int extraGerms;

            [Tooltip("足す敵を置く距離（砲台から狙う向きへ。ワールドの長さ）。")]
            public float extraGermsDistance = 8f;

            [Tooltip("足す敵を散らす半径。")]
            public float extraGermsRadius = 3f;

            [Tooltip("くり返し再生のつなぎ目をなめらかにする秒数（最後を最初に重ねて溶かす）。0 なら重ねない。")]
            [Min(0f)]
            public float loopBlendSeconds = 0.5f;
        }

        [Tooltip("動画の横の大きさ（縦は 16:9 で決まる）。モニターは画面上 758×425 なので 1280 で十分。")]
        public int width = 1280;

        [Tooltip("1秒のコマ数。")]
        public int fps = 30;

        [Tooltip("動画の細かさ（ビット/秒）。大きいほどきれいでファイルが重い。")]
        public int bitsPerSecond = 6_000_000;

        [Tooltip("撮るあいだ、カットインを出さない（スキルの中身だけを見せる）。")]
        public bool hideCutIn = true;

        [Tooltip("撮るあいだ、画面に重なる UI（HUD など）を隠す。")]
        public bool hideOverlayUi = true;

        [Tooltip("動画の保存先（Assets からのパス）。")]
        public string outputFolder = "Assets/CharacterSelect/Art/SkillVideos";

        public Shot[] shots = Array.Empty<Shot>();

        public Shot Find(string characterId)
        {
            foreach (var shot in shots)
            {
                if (shot != null && shot.characterId == characterId)
                {
                    return shot;
                }
            }

            return null;
        }
    }
}
