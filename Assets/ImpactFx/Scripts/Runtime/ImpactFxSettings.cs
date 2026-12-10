using System;
using MS2026.Fortress;
using UnityEngine;

namespace MS2026.ImpactFx
{
    /// <summary>
    /// 「コアの被弾を大げさに」「撃破を気持ちよさ優先で派手に」（2026-12-07）の調整値。
    /// `Resources/ImpactFx/ImpactFxSettings` に置いた物を使う（無ければ下の初期値）。見た目だけ・通信しない（各PCが自分で出す）。
    /// 今までの演出（歯の白い光・ひび・光る泡・アニメ調の破裂・吸い込みの光）はそのままで、その上に足す。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/ImpactFx Settings", fileName = "ImpactFxSettings")]
    public sealed class ImpactFxSettings : ScriptableObject
    {
        public const string ResourcePath = "ImpactFx/ImpactFxSettings";

        // 初期は OFF（2026-12-10 ユーザー決定）: main に同じ役目の「コアにダメージ」の演出（Fortress/Feedback/CoreDamage）が先に入ったので、
        // そちらを使う。ON にすると赤い縁・「-%」・歯の潰れが二重になる。
        [Tooltip("ONにすると、コアの被弾の演出を足す。main の「コアにダメージ」の演出（Resources/Fortress/Feedback/CoreDamage）と役目が重なるので、初期は OFF。")]
        public bool coreEnabled;

        [Tooltip("OFFにすると、撃破・コンボの演出を足さない。")]
        public bool killEnabled = true;

        public CoreSettings core = new CoreSettings();
        public KillSettings kill = new KillSettings();
        public ComboSettings combo = new ComboSettings();
        public SoundSettings sounds = new SoundSettings();

        [Serializable]
        public sealed class CoreSettings
        {
            [Range(0.01f, 0.25f), Tooltip("HP がこの割合（最大HPに対して）減るごとに「大きな反応」を出す。0.05 = 5% ごと。")]
            public float bigHitStep = 0.05f;

            [Header("毎回（小さく）")]
            [Range(0f, 0.3f), Tooltip("当たるたびに歯が縮む量（0.06 = 6%）。")]
            public float smallSquash = 0.05f;

            [Range(0f, 20f), Tooltip("当たるたびに歯がのけぞる角度（度）。")]
            public float smallLean = 4f;

            [Range(0.03f, 0.5f), Tooltip("小さな反応を出し直す最短の間隔（秒）。")]
            public float smallInterval = 0.12f;

            [Header("5% ごと（大きく）")]
            [Range(0f, 0.2f), Tooltip("歯だけを止める秒数（ヒットストップ。試合全体は止めない）。")]
            public float hitStopSeconds = 0.06f;

            [Range(0f, 0.5f), Tooltip("大きな反応で歯が縮む量。")]
            public float bigSquash = 0.2f;

            [Range(0f, 40f), Tooltip("大きな反応でのけぞる角度（度）。")]
            public float bigLean = 18f;

            [Range(0, 24), Tooltip("飛ぶ歯のかけらの数。")]
            public int chipCount = 9;

            [Tooltip("赤い衝撃の輪・歯の赤い光の色（HDR。1より明るいと光がにじむ）。")]
            [ColorUsage(true, true)]
            public Color hurtColor = new Color(2.2f, 0.25f, 0.32f, 1f);

            [Range(0f, 1f), Tooltip("画面の縁の赤の濃さ（5% ごとの脈）。")]
            public float edgePulse = 0.6f;

            [Range(0f, 6f), Tooltip("カメラの揺れの強さ（今の被弾の揺れを 1 として）。")]
            public float shakeScale = 3.5f;

            [Range(0f, 0.3f), Tooltip("カメラが一瞬寄る量（0 で寄らない）。")]
            public float zoomPunch = 0.06f;

            [Header("ずっと（危ないとき）")]
            [Range(0f, 1f), Tooltip("HP がこれ以下になったら、画面の縁が心臓の鼓動のように赤く脈打ち続ける。")]
            public float heartbeatBelow01 = 0.3f;

            [Range(0f, 1f), Tooltip("鼓動の赤の濃さ。")]
            public float heartbeatStrength = 0.45f;

            [Range(30f, 200f), Tooltip("鼓動の速さ（1分あたり）。HP が減るほど少し速くなる。")]
            public float heartbeatBpm = 96f;
        }

        [Serializable]
        public sealed class KillSettings
        {
            [Header("1体ごと（短く鋭く）")]
            [Range(0.1f, 2f), Tooltip("白い閃光の円の半径（m）。")]
            public float flashRadius = 0.75f;

            [Range(0.02f, 0.2f), Tooltip("白い閃光が見えている秒数（1〜3コマ）。")]
            public float flashSeconds = 0.05f;

            [Range(0, 10), Tooltip("倒した人の色の星がはじける数。")]
            public int starCount = 5;

            [Range(0.2f, 3f), Tooltip("星が飛ぶ距離（m）。")]
            public float starDistance = 1.4f;

            [Range(0.05f, 0.8f), Tooltip("星の大きさ（m）。")]
            public float starSize = 0.3f;

            [Range(0.1f, 1f), Tooltip("星が消えるまでの秒数。")]
            public float starSeconds = 0.3f;

            [Min(0f), Tooltip("星の色の明るさ（倒した人の色に掛ける。1より大きいと光がにじむ）。")]
            public float colorBrightness = 1.7f;

            [Header("まとめて倒したとき")]
            [Range(2, 30), Tooltip("この数以上を、近くで短い間にまとめて倒したら、1つの大きな破裂にする。")]
            public int clusterMinKills = 5;

            [Range(0.05f, 0.6f), Tooltip("「まとめて」と数える時間（秒）。")]
            public float clusterWindow = 0.2f;

            [Range(1f, 10f), Tooltip("「近く」と数えるマスの大きさ（m）。")]
            public float clusterCell = 3f;

            [Range(0.5f, 6f), Tooltip("大きな破裂のいちばん大きいときの半径（m）。倒した数が多いほど大きくなる。")]
            public float clusterMaxRadius = 3.2f;

            [Header("重さの上限")]
            [Range(1, 64), Tooltip("1フレームに出す1体ごとの演出の最大数（超えた分は、まとめた破裂の大きさに入る）。")]
            public int maxNewPerFrame = 14;

            [Range(64, 4096), Tooltip("同時に出ている図形の最大数。")]
            public int maxShapes = 1600;
        }

        [Serializable]
        public sealed class ComboSettings
        {
            [Tooltip("この数のコンボに届いたら、ビームの先に大きな星の破裂と「x30!」の文字を出す。")]
            public int[] milestones = { 10, 30, 50, 100 };

            [Range(0, 200), Tooltip("最後の節目の後は、この数ごとに出す（0 で出さない）。")]
            public int stepAfterLast = 50;

            [Range(1f, 8f), Tooltip("大きな星の破裂の半径（m。節目が大きいほど少し大きくなる）。")]
            public float burstRadius = 3.4f;

            [Range(40f, 200f), Tooltip("「x30!」の文字の大きさ（画面のピクセル。1080p 基準）。")]
            public float textSize = 96f;

            [Tooltip("文字の色。")]
            public Color textColor = new Color(1f, 0.33f, 0.66f, 1f);

            [Tooltip("文字のふちの色。")]
            public Color textOutline = new Color(0.12f, 0.08f, 0.3f, 1f);
        }

        [Serializable]
        public sealed class SoundSettings
        {
            [Tooltip("コアの大きな反応（5% ごと）の音。「ガツン」。全員のPCで鳴らす。")]
            public FortressEffect onCoreBigHit = new FortressEffect { tintWithPlayerColor = false, audience = SoundAudience.Everyone };

            [Tooltip("自分が敵を倒したときの音。「ポン」。コンボが続くほど少しずつ高くなる。")]
            public FortressEffect onKill = new FortressEffect { tintWithPlayerColor = false };

            [Range(0f, 0.05f), Tooltip("コンボ 1 つごとに上げる音の高さ（1 = 元の高さ）。")]
            public float pitchPerCombo = 0.012f;

            [Range(1f, 2f), Tooltip("音の高さの上限。")]
            public float maxPitch = 1.5f;

            [Range(0.02f, 0.3f), Tooltip("撃破の音を続けて鳴らす最短の間隔（秒）。")]
            public float killSoundInterval = 0.06f;

            [Tooltip("コンボの節目（10・30・50・100）の音。")]
            public FortressEffect onComboMilestone = new FortressEffect { tintWithPlayerColor = false };
        }

        private static ImpactFxSettings _loaded;
        private static bool _tried;

        /// <summary>使う設定（Resources に無ければ初期値の物を作る）。</summary>
        public static ImpactFxSettings Current
        {
            get
            {
                if (_loaded != null)
                {
                    return _loaded;
                }

                if (!_tried)
                {
                    _tried = true;
                    _loaded = Resources.Load<ImpactFxSettings>(ResourcePath);
                }

                if (_loaded == null)
                {
                    _loaded = CreateInstance<ImpactFxSettings>();
                    _loaded.hideFlags = HideFlags.DontSave;
                }

                return _loaded;
            }
        }
    }
}
