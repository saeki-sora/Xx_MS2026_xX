using System;
using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Skills.Green
{
    /// <summary>
    /// デザイナーが描いた守護霊の連番アニメ（ユーザー決定 2026-12-01: 30コマ/秒・スキルは13秒のまま・しっぽは絵のものだけ）。
    /// 元の PNG（2560×1440、画面と同じ大きさ、絵の真ん中＝コア）を Source~/bake_green_spirit.py で
    /// 「絵のある所だけ切り抜いて縮め、大きな画像にまとめた」もの（pages）と、その並び表（layout）を持つ。
    /// 流れ（元のコマ番号）: 0〜 上から降りる / 50 着地「ドン」/ 81〜105 小さくなる / 105〜431 漂う（約106コマで1回の息づかいをくり返す）/
    /// 431〜464 もう一度腕を広げる / 464〜494 回りながら消える。
    /// スキルの時間割（着地・守る長さ・吸い込み）に合わせて、漂う所のくり返し回数を自動で変える（<see cref="FrameAt"/>）。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/スキル/緑の守護霊の連番アニメ", fileName = "GreenSpiritFlipbook")]
    public sealed class GreenSpiritFlipbook : ScriptableObject
    {
        [Tooltip("まとめた画像（bake_green_spirit.py が書き出した spirit_page_N.png を番号順に）。")]
        public Texture2D[] pages = new Texture2D[0];

        [Tooltip("並び表（bake_green_spirit.py が書き出した spirit_layout.json）。")]
        public TextAsset layout;

        [Tooltip("1秒に流すコマ数。")]
        [Min(1f)]
        public float fps = 30f;

        [Header("流れの目印（元のコマ番号）")]
        [Tooltip("着地の「ドン」のコマ。スキルの「着地の時刻」に、このコマが出る。")]
        public int landFrame = 50;

        [Tooltip("小さくなり始めるコマ（ここから体から煙がこぼれる）。")]
        public int shrinkStartFrame = 81;

        [Tooltip("小さくなり終わって、漂い始めるコマ。")]
        public int idleStartFrame = 105;

        [Tooltip("漂う所のうち、取り込んでいない1回分の始まり（ここで「くり返しの1回分」の始まりへ飛ぶ。見た目は同じ姿）。")]
        public int cycleJumpFrame = 119;

        [Tooltip("くり返す1回分の始まり（含む）。")]
        public int cycleStartFrame = 225;

        [Tooltip("くり返す1回分の終わり（含まない。ここの姿は始まりと同じ）。")]
        public int cycleEndFrame = 331;

        [Tooltip("おしまいの前に、もう一度腕を広げ始めるコマ。")]
        public int outroFrame = 431;

        [Tooltip("回りながら消え始めるコマ。スキルの「守る時間の終わり」に、このコマが出る（そこから吸い込みの秒数で最後まで）。")]
        public int suckFrame = 464;

        // 並び表（JSON）の形。JsonUtility が値を入れる。
#pragma warning disable 0649
        [Serializable]
        private sealed class LayoutData
        {
            public int canvasWidth;
            public int canvasHeight;
            public float scale;
            public int[] frames;
            public int pageWidth;
            public int[] pageHeights;
            public UniqueData[] uniques;
        }

        [Serializable]
        private sealed class UniqueData
        {
            public int page;
            public int x;
            public int y;
            public int w;
            public int h;
            public float ox;
            public float oy;
            public float sw;
            public float sh;
        }
#pragma warning restore 0649

        private LayoutData _data;
        private TextAsset _parsedFrom;

        /// <summary>元のコマの数（空のコマも含む）。並び表が読めなければ 0。</summary>
        public int FrameCount => Data?.frames?.Length ?? 0;

        /// <summary>元の絵（画面）の縦のピクセル数。</summary>
        public int CanvasHeight => Data?.canvasHeight ?? 1440;

        /// <summary>このファイルが使える状態か（画像と並び表がそろっている）。</summary>
        public bool IsUsable => pages != null && pages.Length > 0 && FrameCount > 0;

        private LayoutData Data
        {
            get
            {
                if (layout == null)
                {
                    return null;
                }

                if (_data == null || _parsedFrom != layout)
                {
                    _parsedFrom = layout;
                    try
                    {
                        _data = JsonUtility.FromJson<LayoutData>(layout.text);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[GreenSpiritFlipbook] 並び表が読めません: {e.Message}", this);
                        _data = null;
                    }
                }

                return _data;
            }
        }

        /// <summary>
        /// そのコマの絵の場所。見つからない・空のコマなら false。
        /// rect はまとめた画像の中のピクセル範囲（左下が原点）、offset は絵の左下の角の位置（元の絵のピクセル、画面の真ん中から・上が＋）、
        /// size は元の絵のピクセルでの大きさ。
        /// </summary>
        public bool TryGetFrame(int frame, out Texture2D page, out Rect rect, out Vector2 offset, out Vector2 size)
        {
            page = null;
            rect = default;
            offset = default;
            size = default;
            var data = Data;
            if (data == null || data.frames == null || data.uniques == null || frame < 0 || frame >= data.frames.Length)
            {
                return false;
            }

            var index = data.frames[frame];
            if (index < 0 || index >= data.uniques.Length)
            {
                return false;
            }

            var u = data.uniques[index];
            if (pages == null || u.page < 0 || u.page >= pages.Length || pages[u.page] == null)
            {
                return false;
            }

            page = pages[u.page];
            rect = new Rect(u.x, u.y, u.w, u.h);
            offset = new Vector2(u.ox, u.oy);
            size = new Vector2(u.sw, u.sh);
            return true;
        }

        /// <summary>まとめた画像のどのコマか（同じ絵のコマは同じ番号）。空・無いなら -1。スプライトの使い回し用。</summary>
        public int UniqueIndexOf(int frame)
        {
            var data = Data;
            if (data?.frames == null || frame < 0 || frame >= data.frames.Length)
            {
                return -1;
            }

            return data.frames[frame];
        }

        /// <summary>
        /// 守護霊の場面が始まってから t 秒の時に出す元のコマ番号（出さないなら -1）。
        /// land = 着地の時刻、guardEnd = 守る時間の終わり（吸い込み開始）、suckSeconds = 吸い込みの秒数。
        /// 着地まで・着地から漂い始めるまで・腕を広げ直して吸い込みまでは fps どおりに流し、漂う所だけ長さに合わせてくり返し回数と速さを変える。
        /// </summary>
        public int FrameAt(float t, float land, float guardEnd, float suckSeconds)
        {
            var count = FrameCount;
            if (count <= 0 || t < 0f)
            {
                return -1;
            }

            var last = count - 1;
            var rate = Mathf.Max(1f, fps);
            if (t >= guardEnd)
            {
                // 回りながら消える。
                var p = (t - guardEnd) / Mathf.Max(0.05f, suckSeconds);
                if (p >= 1f)
                {
                    return -1;
                }

                return Mathf.Clamp(suckFrame + Mathf.FloorToInt(p * (count - suckFrame)), suckFrame, last);
            }

            var idleStartTime = land + (idleStartFrame - landFrame) / rate;
            var outroTime = Mathf.Max(idleStartTime, guardEnd - (suckFrame - outroFrame) / rate);
            if (t < idleStartTime)
            {
                // 降りる・着地・小さくなる（そのままの速さ）。
                return Mathf.Clamp(landFrame + Mathf.FloorToInt((t - land) * rate), 0, Mathf.Max(0, idleStartFrame - 1));
            }

            if (t >= outroTime)
            {
                // 腕を広げ直す（そのままの速さ）。
                return Mathf.Clamp(outroFrame + Mathf.FloorToInt((t - outroTime) * rate), outroFrame, Mathf.Max(outroFrame, suckFrame - 1));
            }

            // 漂う: [idleStart, cycleJump) → くり返しの1回分 × n → [cycleEnd, outro)。cycleJump・cycleStart・cycleEnd は同じ姿なので、つなぎ目が見えない。
            var pre = Mathf.Max(0, cycleJumpFrame - idleStartFrame);
            var cycle = Mathf.Max(1, cycleEndFrame - cycleStartFrame);
            var post = Mathf.Max(0, outroFrame - cycleEndFrame);
            var duration = outroTime - idleStartTime;
            var n = Mathf.Max(0, Mathf.RoundToInt((duration * rate - pre - post) / cycle));
            var total = pre + n * cycle + post;
            var k = Mathf.Clamp(Mathf.FloorToInt((t - idleStartTime) / Mathf.Max(0.001f, duration) * total), 0, Mathf.Max(0, total - 1));
            if (k < pre)
            {
                return idleStartFrame + k;
            }

            k -= pre;
            if (k < n * cycle)
            {
                return cycleStartFrame + k % cycle;
            }

            return Mathf.Min(cycleEndFrame + (k - n * cycle), outroFrame - 1);
        }

        /// <summary>小さくなる場面の時刻（煙をこぼす用）。</summary>
        public void ShrinkWindow(float land, out float start, out float end)
        {
            var rate = Mathf.Max(1f, fps);
            start = land + (shrinkStartFrame - landFrame) / rate;
            end = land + (idleStartFrame - landFrame) / rate;
        }
    }

    /// <summary>連番アニメのスプライトを、使うコマの分だけ作って持っておく（使い終わったら消す）。</summary>
    internal sealed class GreenSpiritFlipbookSprites : IDisposable
    {
        private readonly Dictionary<int, Sprite> _sprites = new Dictionary<int, Sprite>();
        private GreenSpiritFlipbook _source;

        /// <summary>そのコマのスプライト（左下が原点、100ピクセル＝1単位）と、絵の左下の角の位置・元の絵での大きさ。無ければ null。</summary>
        public Sprite Get(GreenSpiritFlipbook flipbook, int frame, out Vector2 offset, out Vector2 size)
        {
            offset = default;
            size = default;
            if (flipbook == null)
            {
                return null;
            }

            if (_source != flipbook)
            {
                Clear();
                _source = flipbook;
            }

            if (!flipbook.TryGetFrame(frame, out var page, out var rect, out offset, out size))
            {
                return null;
            }

            var key = flipbook.UniqueIndexOf(frame);
            if (!_sprites.TryGetValue(key, out var sprite) || sprite == null)
            {
                sprite = Sprite.Create(page, rect, Vector2.zero, 100f, 0, SpriteMeshType.FullRect);
                sprite.name = $"GreenSpirit_{frame:000}";
                sprite.hideFlags = HideFlags.DontSave;
                _sprites[key] = sprite;
            }

            return sprite;
        }

        public void Clear()
        {
            foreach (var sprite in _sprites.Values)
            {
                GreenMintUtil.DestroySafe(sprite);
            }

            _sprites.Clear();
            _source = null;
        }

        public void Dispose()
        {
            Clear();
        }
    }
}
