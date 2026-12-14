using System.Collections.Generic;
using MS2026.Fortress;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI.Game
{
    /// <summary>
    /// 歯みがきタイムの画面の動き（値のつなぎでは出しにくい物だけ）。UIスタジオの「歯みがきタイムをHUDに入れる」が作る「BrushTime」に付く。
    /// 2026-12-14 にデザイン画（歯みがきタイムの素材）どおりに作り直した:
    /// ・真ん中にコア（歯）の絵、四隅に4人の砲台のアイコン（キャラ選択で選んだキャラの SD の絵）
    ///   どの隅に誰を置くかは、ゲームの中の砲台がコアのどちら側にいるかで決める（分からないときは決まった並び）
    /// ・にぎにぎするたびに、その人のアイコンからコアへ水のスプラッシュ（連番の絵）が飛び、当たるとコアがはずむ
    /// ・左下の丸の中: 握り方の手（開く／閉じるをくり返す）
    /// ・右上の残り時間の輪: 輪の端に白い丸
    /// ・きれい度のバーのピンクの部分（回復する予定の分）は、みがいている間ゆっくり明滅する
    /// 数字・バー・文字は値のつなぎ（brush.*）で出す。
    /// </summary>
    [AddComponentMenu("UI Studio/歯みがきタイムの動き (BrushTimeView)")]
    public sealed class BrushTimeView : MonoBehaviour
    {
        /// <summary>砲台のキャラの絵（SkillTurretPortrait が砲台の子に作る物）の名前。</summary>
        private const string TurretPortraitName = "[SkillPortrait]";

        private const int Players = 4;
        private const int SplashesPerPlayer = 3;

        [Header("コアと砲台")]
        [Tooltip("真ん中のコア（歯）の絵。スプラッシュが当たるとはずむ。")]
        public RectTransform core;

        [Tooltip("P1〜P4 の砲台のアイコン。")]
        public Image[] icons = new Image[Players];

        [Tooltip("アイコンを置く4つの場所（左上・右上・左下・右下の順。この物の中央からの px）。")]
        public Vector2[] slots =
        {
            new Vector2(-392f, 265f), new Vector2(392f, 265f), new Vector2(-392f, -149f), new Vector2(392f, -149f)
        };

        [Tooltip("ゲームの中の並びが分からないときに、P1〜P4 を置く場所（slots の番号）。デザイン画: 左上 赤・右下 青・左下 緑・右上 黄。")]
        public int[] defaultSlots = { 0, 3, 2, 1 };

        [Tooltip("キャラの絵が見つからないときの、席ごとの絵（P1〜P4）。")]
        public Sprite[] seatSprites = new Sprite[Players];

        [Tooltip("アイコンをコアの方へ傾ける量（0 = まっすぐ、1 = 絵の下をコアへ向ける。ゲームの砲台も絵の下が狙う向き）。")]
        [Range(0f, 1f)]
        public float iconFaceCore = 1f;

        [Header("スプラッシュ")]
        [Tooltip("スプラッシュの連番の絵（右下の角から左上へ飛ぶ絵）。")]
        public Sprite[] splashFrames = new Sprite[0];

        [Tooltip("スプラッシュの絵を置く親（アイコンより下、コアより上）。")]
        public RectTransform splashLayer;

        [Tooltip("1秒に何コマ進めるか。")]
        [Min(1f)]
        public float splashFps = 30f;

        [Tooltip("元の絵（1024px）の中で、右下の角から水の頭（ぶつかる所）までの距離（px）。")]
        [Min(1f)]
        public float splashHeadPx = 860f;

        [Tooltip("水がアイコンのどこから出るか（アイコンの中心からコアの方へ px）。")]
        public float splashFromIcon = 70f;

        [Tooltip("水の頭を、コアの中心からどれだけ手前で止めるか（px）。")]
        public float splashStopBeforeCore = 30f;

        [Tooltip("水がコアに当たるコマ（ここでコアがはずむ）。")]
        [Min(0)]
        public int splashHitFrame = 8;

        [Tooltip("当たったときにコアがはずむ大きさ。")]
        [Range(0f, 0.4f)]
        public float coreBounce = 0.08f;

        [Header("そのほか")]
        [Tooltip("にぎにぎの手（開いた手｜閉じた手 の2コマが横に並んだ絵）。")]
        public RawImage hand;

        [Tooltip("手が1秒に何回にぎにぎするか。")]
        [Min(0.5f)]
        public float handBeatsPerSecond = 3f;

        [Tooltip("残り時間の輪（Filled の絵）。")]
        public Image timerGage;

        [Tooltip("残り時間の輪の端に付く白い丸。")]
        public RectTransform timerDot;

        [Tooltip("白い丸を置く半径（px）。")]
        public float timerDotRadius = 94f;

        [Tooltip("きれい度のバーの、回復する予定の分（ピンク）。みがいている間ゆっくり明滅する。")]
        public Graphic healFill;

        [Tooltip("歯みがきの間だけ隠す、普段の HUD（自分のパネル・ほかの人・撃破数・WAVE の札など）。終わったら戻す。")]
        public GameObject[] hideWhileBrushing = new GameObject[0];

        private readonly int[] _seenPulses = new int[Players];
        private readonly int[] _slotOf = { 0, 3, 2, 1 };
        private readonly List<Splash> _splashes = new List<Splash>();
        private BrushingRunner _runner;
        private bool _hidden;
        private float _bounce;
        private Vector3 _coreScale = Vector3.one;
        private float _nextLayout;

        private sealed class Splash
        {
            public Image image;
            public int player = -1;
            public float age = 99f;
            public bool hit;
        }

        private void Awake()
        {
            if (core != null)
            {
                _coreScale = core.localScale;
            }
        }

        private void Update()
        {
            var runner = FortressWaves.BreakRunner as BrushingRunner;
            if (runner != _runner)
            {
                _runner = runner;
                ResetLook(runner);
            }

            SetOthersHidden(runner != null);
            if (runner == null)
            {
                return;
            }

            var dt = Time.unscaledDeltaTime;
            if (Time.unscaledTime >= _nextLayout)
            {
                // 席替えの途中などで砲台が動くこともあるので、ときどき並べ直す。
                _nextLayout = Time.unscaledTime + 0.5f;
                LayoutIcons();
            }

            if (hand != null)
            {
                var counting = runner.Stage != BrushingStage.Result;
                var frame = counting ? Mathf.FloorToInt(Time.unscaledTime * handBeatsPerSecond * 2f) % 2 : 0;
                hand.uvRect = new Rect(frame * 0.5f, 0f, 0.5f, 1f);
            }

            UpdateTimerDot();
            UpdateHealBlink(runner);
            SpawnForPulses(runner);
            UpdateSplashes(dt);
            UpdateCore(dt);
        }

        private void OnDisable()
        {
            SetOthersHidden(false);
        }

        // 普段の HUD を隠す／戻す（歯みがきの画面に集中できるように）。
        private void SetOthersHidden(bool hidden)
        {
            if (_hidden == hidden)
            {
                return;
            }

            _hidden = hidden;
            foreach (var other in hideWhileBrushing)
            {
                if (other != null)
                {
                    other.SetActive(!hidden);
                }
            }
        }

        private void ResetLook(BrushingRunner runner)
        {
            _bounce = 0f;
            _nextLayout = 0f;
            for (var p = 0; p < Players; p++)
            {
                _seenPulses[p] = runner != null ? runner.PulseCount(p) : 0;
            }

            foreach (var s in _splashes)
            {
                s.age = 99f;
                s.image.enabled = false;
            }

            if (core != null)
            {
                core.localScale = _coreScale;
            }
        }

        // ───────── アイコン ─────────

        // ゲームの中の砲台が、コアから見てどちら側（左上・右上・左下・右下）にいるかで隅を決め、キャラの絵を入れる。
        private void LayoutIcons()
        {
            var turrets = FindTurrets();
            ChooseSlots(turrets);
            for (var p = 0; p < Players && p < icons.Length; p++)
            {
                var icon = icons[p];
                if (icon == null)
                {
                    continue;
                }

                var sprite = PortraitOf(turrets[p]) ?? (seatSprites != null && p < seatSprites.Length ? seatSprites[p] : null);
                if (sprite != null && icon.sprite != sprite)
                {
                    icon.sprite = sprite;
                }

                var slot = SlotPosition(p);
                var rect = icon.rectTransform;
                rect.anchoredPosition = slot;
                var toCore = CoreCenter() - slot;
                var face = Mathf.Atan2(toCore.y, toCore.x) * Mathf.Rad2Deg + 90f; // 絵の下（-Y）をコアへ向ける角度
                rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.DeltaAngle(0f, face) * iconFaceCore);
            }
        }

        private static LaserTurret[] FindTurrets()
        {
            var result = new LaserTurret[Players];
            foreach (var turret in FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret != null && turret.playerIndex >= 0 && turret.playerIndex < Players && result[turret.playerIndex] == null)
                {
                    result[turret.playerIndex] = turret;
                }
            }

            return result;
        }

        private void ChooseSlots(LaserTurret[] turrets)
        {
            for (var p = 0; p < Players; p++)
            {
                _slotOf[p] = defaultSlots != null && p < defaultSlots.Length ? defaultSlots[p] : p;
            }

            var cam = Camera.main;
            var coreObject = FindFirstObjectByType<CoreCrystalController>();
            if (cam == null || coreObject == null)
            {
                return;
            }

            var center = (Vector2)cam.WorldToScreenPoint(coreObject.transform.position);
            var chosen = new int[Players];
            var used = 0;
            for (var p = 0; p < Players; p++)
            {
                if (turrets[p] == null)
                {
                    return;
                }

                var d = (Vector2)cam.WorldToScreenPoint(turrets[p].transform.position) - center;
                var slot = (d.y >= 0f ? 0 : 2) + (d.x >= 0f ? 1 : 0);
                if ((used & (1 << slot)) != 0)
                {
                    return; // 同じ隅に2人いる（ボスの並びなど）ときは決まった並びのまま
                }

                used |= 1 << slot;
                chosen[p] = slot;
            }

            for (var p = 0; p < Players; p++)
            {
                _slotOf[p] = chosen[p];
            }
        }

        private static Sprite PortraitOf(LaserTurret turret)
        {
            if (turret == null)
            {
                return null;
            }

            foreach (var renderer in turret.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.name == TurretPortraitName && renderer.sprite != null)
                {
                    return renderer.sprite;
                }
            }

            return null;
        }

        private Vector2 SlotPosition(int player)
        {
            var slot = _slotOf[player];
            return slots != null && slot >= 0 && slot < slots.Length ? slots[slot] : Vector2.zero;
        }

        private Vector2 CoreCenter() => core != null ? core.anchoredPosition : Vector2.zero;

        // ───────── スプラッシュ ─────────

        // にぎにぎした回数が増えた人のアイコンから、スプラッシュを1つ出す（一度にたくさん増えても2つまで）。
        private void SpawnForPulses(BrushingRunner runner)
        {
            for (var p = 0; p < Players; p++)
            {
                var count = runner.PulseCount(p);
                if (count < _seenPulses[p])
                {
                    _seenPulses[p] = count;
                }

                var added = Mathf.Min(2, count - _seenPulses[p]);
                _seenPulses[p] = count;
                for (var n = 0; n < added; n++)
                {
                    StartSplash(p, n * 0.06f);
                }
            }
        }

        private void StartSplash(int player, float delay)
        {
            if (splashFrames == null || splashFrames.Length == 0 || splashLayer == null)
            {
                return;
            }

            // その人のスプラッシュが SplashesPerPlayer 個出ていたら、いちばん古い物を出し直す。
            Splash free = null;
            Splash oldest = null;
            var active = 0;
            var life = splashFrames.Length / splashFps;
            foreach (var s in _splashes)
            {
                var running = s.age < life;
                if (s.player == player && running)
                {
                    active++;
                    if (oldest == null || s.age > oldest.age)
                    {
                        oldest = s;
                    }
                }
                else if (!running && free == null)
                {
                    free = s;
                }
            }

            var splash = active >= SplashesPerPlayer ? oldest : free;
            if (splash == null)
            {
                splash = new Splash { image = CreateSplashImage() };
                _splashes.Add(splash);
            }

            splash.player = player;
            splash.age = -delay;
            splash.hit = false;
            Aim(splash.image.rectTransform, player);
        }

        private Image CreateSplashImage()
        {
            var go = new GameObject("Splash", typeof(RectTransform));
            go.transform.SetParent(splashLayer, false);
            var image = go.AddComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(1f, 0f); // 水の出口（絵の右下の角）
            return image;
        }

        // 絵の右下の角をアイコンの出口に置き、水の頭がコアに届く大きさと向きにする。
        // 元の絵は左上（135 度）へ飛ぶ。右へ飛ばすときは左右を反転して（45 度）、回す量を少なくする。
        private void Aim(RectTransform rect, int player)
        {
            var from = SlotPosition(player);
            var to = CoreCenter();
            var dir = to - from;
            var distance = dir.magnitude;
            if (distance < 1f)
            {
                return;
            }

            dir /= distance;
            var start = from + dir * splashFromIcon;
            var reach = Mathf.Max(10f, distance - splashFromIcon - splashStopBeforeCore);
            var size = reach / splashHeadPx * 1024f;
            var angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            var mirror = dir.x > 0f;
            rect.anchoredPosition = start;
            rect.sizeDelta = new Vector2(size, size);
            rect.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle - (mirror ? 45f : 135f));
        }

        private void UpdateSplashes(float dt)
        {
            var frames = splashFrames != null ? splashFrames.Length : 0;
            foreach (var s in _splashes)
            {
                s.age += dt;
                var frame = Mathf.FloorToInt(s.age * splashFps);
                if (s.age < 0f || frame >= frames)
                {
                    s.image.enabled = false;
                    continue;
                }

                s.image.enabled = true;
                s.image.sprite = splashFrames[frame];
                if (!s.hit && frame >= splashHitFrame)
                {
                    s.hit = true;
                    _bounce = 1f;
                }
            }
        }

        // 水が当たったら、コアがぷにっとはずむ（縦に縮んで横に広がり、戻る）。
        private void UpdateCore(float dt)
        {
            if (core == null)
            {
                return;
            }

            _bounce = Mathf.Max(0f, _bounce - dt / 0.22f);
            var k = Mathf.Sin(_bounce * Mathf.PI) * coreBounce;
            core.localScale = new Vector3(_coreScale.x * (1f + k), _coreScale.y * (1f - k * 0.8f), _coreScale.z);
        }

        // ───────── 残り時間・バー ─────────

        // 白い丸を、残り時間の輪の端（上から反時計回り）に置く。
        private void UpdateTimerDot()
        {
            if (timerGage == null || timerDot == null)
            {
                return;
            }

            var a = timerGage.fillAmount * Mathf.PI * 2f;
            var sign = timerGage.fillClockwise ? 1f : -1f;
            timerDot.anchoredPosition = new Vector2(sign * Mathf.Sin(a), Mathf.Cos(a)) * timerDotRadius;
            timerDot.gameObject.SetActive(timerGage.fillAmount > 0.001f);
        }

        private void UpdateHealBlink(BrushingRunner runner)
        {
            if (healFill == null)
            {
                return;
            }

            var c = healFill.color;
            c.a = runner.Stage == BrushingStage.Result ? 1f : 0.72f + 0.28f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));
            healFill.color = c;
        }
    }
}
