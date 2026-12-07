using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 泡（スマッシュボール）を割ったときの光の玉（2026-12-07 見本ページ ④ の B）。自分の画面にだけ出す（通信しない）。
    /// 割れた所にかけら（自分の色の光の粒）が集まって光の玉になり、弧を描いて自分の砲台へ飛んでいく。後ろに光の尾を引く。
    /// 絵は <see cref="FeedbackOverlay"/> の上に置く（位置は毎フレーム世界の位置から求めるので、カメラが動いてもずれない）。
    /// </summary>
    internal sealed class SkillBallOrb
    {
        private const int GatherMotes = 8;
        private const int MaxTrail = 40;
        private const float FlashSeconds = 0.15f;

        private struct Trail
        {
            public Image Image;
            public Vector2 Position;
            public float Age;
        }

        private readonly List<Image> _motes = new List<Image>();
        private readonly Vector2[] _moteDirs = new Vector2[GatherMotes];
        private readonly List<Trail> _trail = new List<Trail>();
        private readonly Stack<Image> _trailPool = new Stack<Image>();

        private RectTransform _root;
        private Image _halo;
        private Image _core;
        private Image _flash;
        private float _flashAge = -1f;
        private Vector3 _from;
        private Transform _target;
        private Color _color;
        private float _age;
        private float _trailAcc;
        private bool _flying;

        /// <summary>玉か尾のどちらかが画面に出ているか。</summary>
        public bool Active => _flying || _trail.Count > 0 || _flashAge >= 0f;

        /// <summary>玉がまだ砲台に着いていないか。</summary>
        public bool Flying => _flying;

        /// <summary>飛ばし始める。<paramref name="from"/> は割れた所、<paramref name="target"/> は自分の砲台。</summary>
        public void Begin(Vector3 from, Transform target, Color color)
        {
            if (!EnsureImages())
            {
                return;
            }

            _from = from;
            _target = target;
            _color = color;
            _age = 0f;
            _trailAcc = 0f;
            _flying = target != null;
            for (var i = 0; i < GatherMotes; i++)
            {
                var a = (i + Random.Range(-0.3f, 0.3f)) / GatherMotes * Mathf.PI * 2f;
                _moteDirs[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.75f, 1.15f);
            }
        }

        /// <summary>1フレーム進める。玉が砲台に着いたフレームだけ true を返す。</summary>
        public bool Tick(float dt, SkillReadySettings s)
        {
            var arrived = false;
            var overlay = FeedbackOverlay.Instance;
            if (_root == null || overlay.Root != _root)
            {
                // シーンが変わって画面が作り直された。いったん全部やめる。
                Stop();
                return false;
            }

            if (_flying)
            {
                arrived = TickOrb(dt, s, overlay);
            }

            TickTrail(dt, s);
            TickFlash(dt, s, overlay);
            return arrived;
        }

        /// <summary>すぐに全部消す。</summary>
        public void Stop()
        {
            _flying = false;
            _flashAge = -1f;
            Show(false);
            if (_flash != null)
            {
                _flash.enabled = false;
            }

            foreach (var t in _trail)
            {
                ReleaseTrail(t.Image);
            }

            _trail.Clear();
        }

        private bool TickOrb(float dt, SkillReadySettings s, FeedbackOverlay overlay)
        {
            if (_target == null)
            {
                Stop();
                return false;
            }

            _age += dt;
            overlay.WorldToRoot(_from, out var from);
            overlay.WorldToRoot(_target.position, out var to);
            var gather = Mathf.Max(0.01f, s.orbGatherSeconds);
            var size = s.orbSize;
            var glow = Color.Lerp(_color, Color.white, 0.35f);

            if (_age < gather)
            {
                // かけらが割れた所に集まって、玉がふくらむ。
                var k = _age / gather;
                var e = k * k;
                for (var i = 0; i < _motes.Count; i++)
                {
                    var m = _motes[i];
                    m.enabled = true;
                    m.rectTransform.anchoredPosition = from + _moteDirs[i] * (s.orbGatherRadius * (1f - e));
                    var ms = size * Mathf.Lerp(0.7f, 0.35f, e);
                    m.rectTransform.sizeDelta = new Vector2(ms, ms);
                    var c = glow;
                    c.a = Mathf.Clamp01(k * 4f);
                    m.color = c;
                }

                Place(from, size * Mathf.Lerp(0.4f, 1f, k), glow, Mathf.Clamp01(k * 2f));
                return false;
            }

            ShowMotes(false);
            var u = Mathf.Clamp01((_age - gather) / Mathf.Max(0.05f, s.orbFlySeconds));
            var ease = u * u * (3f - 2f * u);
            var delta = to - from;
            var control = (from + to) * 0.5f + Vector2.up * (delta.magnitude * s.orbArc + 60f);
            var a = Vector2.Lerp(from, control, ease);
            var b = Vector2.Lerp(control, to, ease);
            var pos = Vector2.Lerp(a, b, ease);
            Place(pos, size * Mathf.Lerp(1f, 0.8f, u), glow, 1f);

            _trailAcc += dt * s.orbTrailPerSecond;
            while (_trailAcc >= 1f)
            {
                _trailAcc -= 1f;
                SpawnTrail(pos);
            }

            if (u < 1f)
            {
                return false;
            }

            _flying = false;
            Show(false);
            _flashAge = 0f;
            return true;
        }

        // 着いた所で、白い光がぱっと広がって消える。
        private void TickFlash(float dt, SkillReadySettings s, FeedbackOverlay overlay)
        {
            if (_flashAge < 0f || _flash == null)
            {
                return;
            }

            _flashAge += dt;
            var k = _flashAge / FlashSeconds;
            if (k >= 1f || _target == null)
            {
                _flashAge = -1f;
                _flash.enabled = false;
                return;
            }

            overlay.WorldToRoot(_target.position, out var at);
            _flash.enabled = true;
            _flash.transform.SetAsLastSibling();
            _flash.rectTransform.anchoredPosition = at;
            var size = s.orbSize * Mathf.Lerp(2f, 4.5f, Mathf.Sqrt(k));
            _flash.rectTransform.sizeDelta = new Vector2(size, size);
            _flash.color = new Color(1f, 1f, 1f, 1f - k);
        }

        private void TickTrail(float dt, SkillReadySettings s)
        {
            var life = Mathf.Max(0.05f, s.orbTrailSeconds);
            for (var i = _trail.Count - 1; i >= 0; i--)
            {
                var t = _trail[i];
                t.Age += dt;
                var k = t.Age / life;
                if (k >= 1f || t.Image == null)
                {
                    ReleaseTrail(t.Image);
                    _trail.RemoveAt(i);
                    continue;
                }

                var size = s.orbSize * 0.7f * (1f - k) + 4f;
                t.Image.rectTransform.anchoredPosition = t.Position;
                t.Image.rectTransform.sizeDelta = new Vector2(size, size);
                var c = _color;
                c.a = (1f - k) * 0.75f;
                t.Image.color = c;
                _trail[i] = t;
            }
        }

        private void Place(Vector2 position, float size, Color glow, float alpha)
        {
            Show(true);
            _halo.rectTransform.anchoredPosition = position;
            _halo.rectTransform.sizeDelta = new Vector2(size * 2.2f, size * 2.2f);
            var h = _color;
            h.a = 0.65f * alpha;
            _halo.color = h;
            _core.rectTransform.anchoredPosition = position;
            _core.rectTransform.sizeDelta = new Vector2(size, size);
            var c = Color.Lerp(glow, Color.white, 0.6f);
            c.a = alpha;
            _core.color = c;
        }

        private void SpawnTrail(Vector2 position)
        {
            if (_trail.Count >= MaxTrail)
            {
                return;
            }

            var image = _trailPool.Count > 0 ? _trailPool.Pop() : NewImage("OrbTrail");
            if (image == null)
            {
                return;
            }

            image.enabled = true;
            // 尾は玉の後ろに描く。
            image.transform.SetSiblingIndex(Mathf.Max(0, _halo.transform.GetSiblingIndex()));
            _trail.Add(new Trail { Image = image, Position = position, Age = 0f });
        }

        private void ReleaseTrail(Image image)
        {
            if (image == null)
            {
                return;
            }

            image.enabled = false;
            _trailPool.Push(image);
        }

        private void Show(bool on)
        {
            if (_halo != null)
            {
                _halo.enabled = on;
                _core.enabled = on;
                if (on)
                {
                    _halo.transform.SetAsLastSibling();
                    _core.transform.SetAsLastSibling();
                }
            }

            if (!on)
            {
                ShowMotes(false);
            }
        }

        private void ShowMotes(bool on)
        {
            foreach (var m in _motes)
            {
                if (m != null)
                {
                    m.enabled = on;
                }
            }
        }

        private bool EnsureImages()
        {
            var root = FeedbackOverlay.Instance.Root;
            if (root == null)
            {
                return false;
            }

            if (_root == root && _halo != null)
            {
                return true;
            }

            // 新しい画面（初めて、またはシーンが変わった）。古い絵は画面と一緒に消えている。
            _root = root;
            _motes.Clear();
            _trail.Clear();
            _trailPool.Clear();
            for (var i = 0; i < GatherMotes; i++)
            {
                _motes.Add(NewImage("OrbShard"));
            }

            _halo = NewImage("OrbHalo");
            _core = NewImage("OrbCore");
            _flash = NewImage("OrbArriveFlash");
            _flashAge = -1f;
            return true;
        }

        private Image NewImage(string name)
        {
            if (_root == null)
            {
                return null;
            }

            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_root, false);
            var image = go.GetComponent<Image>();
            image.sprite = FeedbackTextures.GlowSprite;
            image.raycastTarget = false;
            image.enabled = false;
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            return image;
        }
    }
}
