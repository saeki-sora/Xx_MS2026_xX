using System;
using System.Linq;
using DDrive.Foundation.Identity;
using DDrive.Runtime.Audio;
using MS2026.Fortress;
using UnityEngine;

namespace MS2026.Title
{
    /// <summary>紙芝居で、前の絵から次の絵へ替わるときの見せ方。</summary>
    public enum TitleStoryTransition
    {
        [InspectorName("パッと切り替え")] Cut,
        [InspectorName("じわっと重なる")] Fade,
        [InspectorName("紙芝居の引き抜き（前の絵が横へ抜ける）")] Slide,
        [InspectorName("フラッシュ（色が光って切り替わる）")] Flash,
        [InspectorName("ドーン（大きく飛び込んで光る）")] Punch,
    }

    /// <summary>紙芝居で、ある絵に替わり始めた瞬間の BGM の扱い。</summary>
    public enum TitleStoryBgmChange
    {
        [InspectorName("そのまま")] Keep,
        [InspectorName("止める")] Stop,
        [InspectorName("止めて、少し後に別の曲を流す")] Switch,
    }

    /// <summary>
    /// タイトルでスタートした後、ロビー（キャラ選択）へ進む前に流す紙芝居（物語の絵の順番と動き）。
    /// 置き場所は Assets/Title/Resources/TitleStory/TitleStory.asset。無ければ同じフォルダの絵を名前の順に、決まった動きで流す。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/タイトル/紙芝居", fileName = "TitleStory")]
    public sealed class TitleStory : ScriptableObject
    {
        /// <summary>Resources から読む名前（設定ファイル）。</summary>
        public const string ResourcePath = "TitleStory/TitleStory";
        /// <summary>設定ファイルが無いときに絵を探す Resources のフォルダ。</summary>
        public const string SpriteFolder = "TitleStory";

        [Serializable]
        public sealed class Page
        {
            [Tooltip("メモ（何の場面か）。動きには関係しない。")]
            public string label;
            [Tooltip("この場面の絵（16:9。画面いっぱいに映す。はみ出す分は切れる）。")]
            public Sprite sprite;
            [Tooltip("替わり終わってから次の絵へ替わり始めるまでの秒数。")]
            [Min(0.1f)] public float seconds = 3f;

            [Header("前の絵からの替わり方")]
            public TitleStoryTransition transition = TitleStoryTransition.Slide;
            [Tooltip("替わるのにかける秒数。")]
            [Min(0f)] public float transitionSeconds = 0.5f;
            [Tooltip("フラッシュ・ドーンで光る色。")]
            public Color flashColor = Color.white;

            [Header("カメラの動き（絵の中をゆっくり動く）")]
            [Tooltip("始めの寄り（1 = 画面ぴったり、1.1 = 10%大きく）。揺れ・ずらし・傾きで画面の端が見えないよう、足りない分は自動で大きくする。")]
            [Min(1f)] public float zoomFrom = 1.04f;
            [Tooltip("終わりの寄り。")]
            [Min(1f)] public float zoomTo = 1.1f;
            [Tooltip("始めの絵のずらし（画面の幅・高さに対する割合。x+ = 絵が右へ ＝ カメラは左を見る）。")]
            public Vector2 panFrom;
            [Tooltip("終わりの絵のずらし。")]
            public Vector2 panTo;
            [Tooltip("始めの傾き（度）。")]
            public float tiltFrom;
            [Tooltip("終わりの傾き（度）。")]
            public float tiltTo;
            [Tooltip("寄り・ずらし・傾きの緩急。")]
            public TitleEaseType moveEase = TitleEaseType.InOutSine;

            [Header("揺れ")]
            [Tooltip("この絵が出た瞬間の揺れ（0〜1）。")]
            [Range(0f, 1f)] public float shakeOnEnter;
            [Tooltip("出た瞬間の揺れが収まるまでの秒数。")]
            [Min(0.05f)] public float shakeSeconds = 0.45f;
            [Tooltip("この絵の間ずっと続く小刻みな震え（0〜1。あせり・騒ぎの場面）。")]
            [Range(0f, 1f)] public float rumble;

            [Header("効果音（D-Drive）")]
            [Tooltip("この絵に替わり始めた瞬間に鳴らす（VFX は画面の真ん中）。")]
            public FortressEffect onEnter = new() { tintWithPlayerColor = false };
            [Tooltip("ON なら、次の絵に替わり始めたら（最後の絵なら暗くなり始めたら）この効果音を止める。サイレンなど、この絵の間だけ鳴らしたい長い音に使う。")]
            public bool stopSeOnLeave;
            [Tooltip("効果音を止めるとき、小さくしていく秒数（0 = すぐ消える）。")]
            [Min(0f)] public float seFadeOutSeconds = 0.3f;

            [Header("BGM（D-Drive）")]
            [Tooltip("この絵に替わり始めた瞬間に、流れている BGM をどうするか。")]
            public TitleStoryBgmChange bgmChange = TitleStoryBgmChange.Keep;
            [Tooltip("BGM を止めるとき、小さくしていく秒数（0 = すぐ消える）。")]
            [Min(0f)] public float bgmFadeOutSeconds = 0.2f;
            [Tooltip("「止めて、少し後に別の曲を流す」で流す曲。")]
            public AssetId<BgmMarker> nextBgm;
            [Tooltip("この絵に替わり始めてから、別の曲を流し始めるまでの秒数。")]
            [Min(0f)] public float nextBgmDelaySeconds = 2.5f;
        }

        [Tooltip("流す順の絵と動き。")]
        public Page[] pages = Array.Empty<Page>();

        [Header("全体")]
        [Tooltip("黒から1枚目が見えるまでの秒数。")]
        [Min(0f)] public float fadeInSeconds = 0.7f;
        [Tooltip("最後の絵から黒へ消える秒数。消えきったらロビーへ進む。")]
        [Min(0f)] public float fadeOutSeconds = 0.8f;
        [Tooltip("揺れの強さ 1 のときの最大のずれ（画面の高さに対する割合）。")]
        [Range(0f, 0.1f)] public float shakeScale = 0.025f;

        [Header("BGM（D-Drive）")]
        [Tooltip("紙芝居の始めから流す BGM。空ならタイトルの BGM のまま。途中で止める・替えるのは各場面の「BGM」で決める。")]
        public AssetId<BgmMarker> bgm;

        /// <summary>流せる絵が1枚以上あるか。</summary>
        public bool IsUsable => pages != null && pages.Any(p => p != null && p.sprite != null);

        /// <summary>絵のある場面だけ。</summary>
        public Page[] UsablePages => (pages ?? Array.Empty<Page>()).Where(p => p != null && p.sprite != null).ToArray();

        /// <summary>
        /// 設定ファイル（Resources/TitleStory/TitleStory）。無ければ Resources/TitleStory の絵を名前の順に並べ、
        /// <see cref="DefaultPage"/> の動きを付けた仮の設定を作る。絵も無ければ null。
        /// </summary>
        public static TitleStory LoadOrDefault()
        {
            var asset = Resources.Load<TitleStory>(ResourcePath);
            if (asset != null) return asset;

            var sprites = Resources.LoadAll<Sprite>(SpriteFolder).OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
            if (sprites.Length == 0) return null;
            var story = CreateInstance<TitleStory>();
            story.name = "TitleStory (default)";
            story.pages = sprites.Select((s, i) => DefaultPage(i, s)).ToArray();
            return story;
        }

        /// <summary>
        /// 1〜6枚目の決まった動き（絵コンテ 2026-12-10 の流れに合わせたもの）。7枚目からは「引き抜き＋ゆっくり寄る」。
        /// 1 歯の会社へ歩いていく → 2 受付 → 3 警報（赤く光って震える）→ 4 ばいきんが押し寄せる → 5 赤の子がドーン → 6 引っぱって連れていく。
        /// </summary>
        public static Page DefaultPage(int index, Sprite sprite)
        {
            var p = new Page { sprite = sprite };
            switch (index)
            {
                case 0: // 歯の形の会社へ、くまが歩いていく。扉へゆっくり寄る。
                    p.label = "1 歯の会社へ";
                    p.seconds = 3.6f;
                    p.transition = TitleStoryTransition.Cut;
                    p.transitionSeconds = 0f;
                    p.zoomFrom = 1.02f; p.zoomTo = 1.16f;
                    p.panFrom = new Vector2(0f, 0f); p.panTo = new Vector2(-0.01f, 0.025f);
                    p.moveEase = TitleEaseType.InOutSine;
                    break;
                case 1: // 受付。くまが左へ進むのに合わせて、カメラも左へ流れる。
                    p.label = "2 受付";
                    p.seconds = 2.8f;
                    p.transition = TitleStoryTransition.Slide;
                    p.transitionSeconds = 0.6f;
                    p.zoomFrom = 1.1f; p.zoomTo = 1.06f;
                    p.panFrom = new Vector2(-0.03f, 0f); p.panTo = new Vector2(0.02f, 0f);
                    p.moveEase = TitleEaseType.OutCubic;
                    break;
                case 2: // 警報。赤く光ってガタガタ震える。
                    p.label = "3 警報";
                    p.seconds = 2.4f;
                    p.transition = TitleStoryTransition.Flash;
                    p.transitionSeconds = 0.3f;
                    p.flashColor = new Color(1f, 0.35f, 0.5f, 1f);
                    p.zoomFrom = 1.06f; p.zoomTo = 1.12f;
                    p.panFrom = new Vector2(0.02f, 0f); p.panTo = new Vector2(-0.01f, 0.01f);
                    p.moveEase = TitleEaseType.OutCubic;
                    p.shakeOnEnter = 0.7f; p.shakeSeconds = 0.4f;
                    p.rumble = 0.18f;
                    break;
                case 3: // ばいきんが歯の会社に押し寄せる。グッと寄って揺れ続ける。
                    p.label = "4 ばいきん襲来";
                    p.seconds = 2.4f;
                    p.transition = TitleStoryTransition.Flash;
                    p.transitionSeconds = 0.25f;
                    p.flashColor = new Color(1f, 0.3f, 0.95f, 1f);
                    p.zoomFrom = 1.02f; p.zoomTo = 1.2f;
                    p.panFrom = Vector2.zero; p.panTo = new Vector2(0f, 0.02f);
                    p.moveEase = TitleEaseType.OutCubic;
                    p.shakeOnEnter = 0.8f; p.shakeSeconds = 0.5f;
                    p.rumble = 0.3f;
                    break;
                case 4: // 赤の子が怒って飛び込んでくる。
                    p.label = "5 赤の子ドーン";
                    p.seconds = 2.6f;
                    p.transition = TitleStoryTransition.Punch;
                    p.transitionSeconds = 0.28f;
                    p.flashColor = Color.white;
                    p.zoomFrom = 1.08f; p.zoomTo = 1.12f;
                    p.panFrom = new Vector2(0f, 0f); p.panTo = new Vector2(0f, -0.01f);
                    p.tiltFrom = -4f; p.tiltTo = -2f;
                    p.moveEase = TitleEaseType.OutCubic;
                    p.shakeOnEnter = 1f; p.shakeSeconds = 0.6f;
                    break;
                case 5: // 赤の子がくまを引っぱっていく（左へ）。青・緑もついてくる。
                    p.label = "6 連れていく";
                    p.seconds = 3.6f;
                    p.transition = TitleStoryTransition.Slide;
                    p.transitionSeconds = 0.6f;
                    p.zoomFrom = 1.1f; p.zoomTo = 1.05f;
                    p.panFrom = new Vector2(0.03f, 0f); p.panTo = new Vector2(-0.015f, 0f);
                    p.moveEase = TitleEaseType.OutCubic;
                    p.shakeOnEnter = 0.25f; p.shakeSeconds = 0.3f;
                    break;
                default:
                    p.label = $"{index + 1}";
                    break;
            }
            return p;
        }
    }

    /// <summary>紙芝居の計算（画面を覆う大きさ・揺れ）。テストしやすいよう Unity の物に頼らない形にしてある。</summary>
    public static class TitleStoryMath
    {
        /// <summary>
        /// 画面と同じ縦横比の絵を、ずらし（画面の幅・高さに対する割合）と傾き（度）を付けても画面の端が見えない最小の倍率。
        /// </summary>
        public static float RequiredCoverScale(Vector2 offset, float tiltDegrees, float aspect)
        {
            aspect = Mathf.Max(0.01f, aspect);
            var rad = Mathf.Abs(tiltDegrees) * Mathf.Deg2Rad;
            var cos = Mathf.Cos(rad);
            var sin = Mathf.Sin(rad);
            // 傾けた絵が画面の4隅を覆うには、横は cos + sin/aspect、縦は cos + sin*aspect 倍要る（縦の方が厳しい）。
            var rotate = Mathf.Max(cos + sin / aspect, cos + sin * aspect);
            var shift = 2f * Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y));
            return rotate + shift;
        }

        /// <summary>
        /// 減っていく揺れ（-1〜1 の2次元）。<paramref name="t"/> は揺れ始めからの秒、<paramref name="seed"/> で場面ごとに形を変える。
        /// </summary>
        public static Vector2 DecayingShake(float t, float seconds, float seed)
        {
            if (seconds <= 0f || t < 0f || t >= seconds) return Vector2.zero;
            var fade = 1f - t / seconds;
            fade *= fade;
            return Noise(t * 28f, seed) * fade;
        }

        /// <summary>続く震え（-1〜1 の2次元）。</summary>
        public static Vector2 Noise(float t, float seed)
        {
            return new Vector2(
                Mathf.PerlinNoise(t, seed) * 2f - 1f,
                Mathf.PerlinNoise(seed + 17.3f, t) * 2f - 1f);
        }
    }
}
