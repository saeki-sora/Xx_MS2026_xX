using MS2026.Fortress.Cameras;
using MS2026.Fortress.Feedback;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 大技の始まりの「構えて、ドン」（2026-12-14 見本ページの A にユーザー決定。鏡も綱引きも）。<see cref="BossActor"/> の子に作り、毎フレーム段階と秒数を渡す。
    /// ・ため（鏡は <see cref="BossMirrorSettings.windupSeconds"/>、綱引きは前触れの間ずっと）: ボスが後ろへ縮んでぶるぶる震え、技の色
    ///   （鏡＝紫、舌＝赤。<see cref="BossMoveLookSettings"/> の帯の色）に光る。まわりの光の粒が口へ吸い込まれる。
    /// ・ドン（ためが終わった瞬間。鏡が飛び出す・舌が飛ぶ）: 体がぐっと伸びてぷるんと戻り、口から衝撃の輪、画面が少し揺れる。
    /// 文字や帯は出さない（真ん中を隠さない・やり方を先に言わない）。見た目だけで、各PCが自分の画面で出す（段階と秒数は Host から届く）。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossMoveWindup : MonoBehaviour
    {
        private const int Motes = 14;
        private const float BurstSeconds = 0.5f;
        private const float RingSeconds = 0.45f;

        private BossActor _actor;
        private BossDefinition _def;
        private float _radius;
        private BossMoveLookSettings _look;

        private SpriteRenderer _aura;
        private SpriteRenderer _ring;
        private SpriteRenderer _ringInner;
        private readonly SpriteRenderer[] _motes = new SpriteRenderer[Motes];

        private bool _charging;
        private bool _chargeMirror;
        private float _burstAt = -10f;
        private float _chompAt = -10f;
        private bool _zoomed;
        private const float ChompSeconds = 0.6f;
        private Color _burstColor = Color.white;
        private Vector2 _burstMouth;

        public static BossMoveWindup Create(BossActor actor, BossDefinition def, float radius)
        {
            var go = new GameObject("MoveWindup");
            go.transform.SetParent(actor.transform, false);
            var windup = go.AddComponent<BossMoveWindup>();
            windup._actor = actor;
            windup._def = def;
            windup._radius = Mathf.Max(0.5f, radius);
            windup.Build();
            return windup;
        }

        private void Build()
        {
            _look = FeedbackSettingsLoader.Load<BossMoveLookSettings>("BossMoveLook");
            _aura = Part("Aura", BossArt.SoftDisc, -1);
            _ring = Part("Ring", BossArt.Ring, 40);
            _ringInner = Part("RingInner", BossArt.Ring, 41);
            for (var i = 0; i < Motes; i++)
            {
                _motes[i] = Part($"Mote{i}", BossArt.SoftDisc, 39);
            }
        }

        private SpriteRenderer Part(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return renderer;
        }

        /// <summary>毎フレーム（全員のPC）。mouth は口の場所（ワールド）、z は描く奥行き。</summary>
        public void Tick(BossMovePhase phase, float phaseTime, Vector2 mouth, float z)
        {
            var moves = _def.moves;
            var mirrorWindup = moves != null ? moves.mirror.windupSeconds : 0f;
            var tugWindup = moves != null ? moves.tug.warnSeconds : 0f;
            float k;
            bool mirror;
            if (phase == BossMovePhase.MirrorWarn && phaseTime < mirrorWindup)
            {
                k = phaseTime / Mathf.Max(0.01f, mirrorWindup);
                mirror = true;
            }
            else if (phase == BossMovePhase.TugWarn && phaseTime < tugWindup)
            {
                k = phaseTime / Mathf.Max(0.01f, tugWindup);
                mirror = false;
            }
            else
            {
                k = -1f;
                mirror = false;
            }

            var charging = k >= 0f;
            if (charging && !_charging)
            {
                Play(_def.onMoveCharge, _actor.transform.position);
            }

            // 初めての大技（2026-12-16）: ためる間カメラがボスへ寄り、出すと同時に元の画角へ戻る。
            var zoom = moves != null && BossMoveIntro.Charging(moves, phase, phaseTime, FortressBoss.MoveFirstTime);
            if (zoom && !_zoomed)
            {
                ZoomIn(moves, mirror ? mirrorWindup : tugWindup);
            }
            else if (!zoom && _zoomed)
            {
                ZoomOut();
            }

            // ためが終わって技が出た瞬間（途中で大技が止まったとき = 段階が休みに戻ったときは、ドンしない）。
            if (!charging && _charging)
            {
                var fired = _chargeMirror ? phase == BossMovePhase.MirrorWarn : phase == BossMovePhase.TugShoot || phase == BossMovePhase.Tug;
                if (fired)
                {
                    Burst(mouth);
                }
            }

            _charging = charging;
            _chargeMirror = mirror;
            var color = MoveColor(charging ? mirror : _chargeMirror);
            var hurt = BossHurtView.For(_actor);
            var r = _radius;
            var now = Time.time;

            // 体: ため = 後ろ（右）へ縮んでふるえる / ドン = 伸びてぷるんと戻る。
            var scale = Vector2.one;
            var offset = 0f;
            var tint = new Color(1f, 1f, 1f, 0f);
            var auraA = 0f;
            if (charging)
            {
                var sq = EaseOut(k);
                scale = new Vector2(1f + 0.1f * sq, 1f - 0.1f * sq);
                offset = r * (0.16f * sq + 0.04f * sq * Mathf.Sin(now * 70f));
                tint = color;
                tint.a = 0.3f * sq * (0.75f + 0.25f * Mathf.Sin(now * 30f));
                auraA = sq;
            }
            else
            {
                var b = (now - _burstAt) / BurstSeconds;
                if (b >= 0f && b < 1f)
                {
                    var e = Mathf.Exp(-b * 5f) * Mathf.Cos(b * 14f);
                    scale = new Vector2(1f - 0.12f * e, 1f + 0.12f * e);
                    offset = -r * 0.22f * Mathf.Exp(-b * 6f);
                    tint = _burstColor;
                    tint.a = 0.35f * (1f - b);
                    auraA = 1f - b;
                }
                else
                {
                    // ボスが綱引きに勝った（コアを引っぱった）ガブッ: 体が縮んでぷるんと戻り、少し後ろ（右）へ引く。
                    var c = (now - _chompAt) / ChompSeconds;
                    if (c >= 0f && c < 1f)
                    {
                        var e = Mathf.Exp(-c * 4f) * Mathf.Cos(c * 16f);
                        scale = new Vector2(1f + 0.08f * e, 1f - 0.08f * e);
                        offset = r * 0.12f * Mathf.Clamp01(c / 0.15f) * Mathf.Exp(-c * 4f);
                    }
                }
            }

            hurt?.SetWindup(scale, offset, tint);

            // 後ろの光（技の色）
            var center = (Vector2)_actor.transform.position;
            _aura.enabled = auraA > 0.01f;
            if (_aura.enabled)
            {
                var c = charging ? color : _burstColor;
                c.a = 0.55f * auraA;
                _aura.color = c;
                _aura.transform.position = new Vector3(center.x - r * 0.2f, center.y, z + 0.3f);
                _aura.transform.localScale = Vector3.one * (r * 1.35f / Mathf.Max(0.001f, _actor.transform.lossyScale.x));
            }

            // 口へ吸い込まれる光の粒（ためている間だけ）
            var moteColor = Color.Lerp(color, Color.white, 0.6f);
            for (var i = 0; i < Motes; i++)
            {
                var on = charging;
                _motes[i].enabled = on;
                if (!on)
                {
                    continue;
                }

                var angle = Hash(i) * Mathf.PI * 2f;
                var ph = Mathf.Repeat(now * 2.2f + Hash(i + 5), 1f);
                var d = ((1f - ph) * 1.8f + 0.15f) * r;
                var p = mouth + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.8f) * d;
                var mc = moteColor;
                mc.a = 0.9f * EaseOut(k);
                _motes[i].color = mc;
                _motes[i].transform.position = new Vector3(p.x, p.y, z - 0.05f);
                _motes[i].transform.localScale = Vector3.one * (r * (0.035f + 0.035f * ph) / Mathf.Max(0.001f, _actor.transform.lossyScale.x));
            }

            // 衝撃の輪（ドンの瞬間に口から広がって消える）
            var ringK = (now - _burstAt) / RingSeconds;
            var ringOn = ringK >= 0f && ringK < 1f;
            _ring.enabled = ringOn;
            _ringInner.enabled = ringOn;
            if (ringOn)
            {
                var e = EaseOut(ringK);
                var size = r * (0.15f + 0.95f * e) / Mathf.Max(0.001f, _actor.transform.lossyScale.x);
                var c = _burstColor;
                c.a = 1f - ringK;
                _ring.color = c;
                _ring.transform.position = new Vector3(_burstMouth.x, _burstMouth.y, z - 0.06f);
                _ring.transform.localScale = Vector3.one * size;
                _ringInner.color = new Color(1f, 1f, 1f, 1f - ringK);
                _ringInner.transform.position = new Vector3(_burstMouth.x, _burstMouth.y, z - 0.07f);
                _ringInner.transform.localScale = Vector3.one * size * 0.8f;
            }
        }

        /// <summary>綱引きに負けた（ボスが勝った）瞬間のガブッ（見た目だけ）。</summary>
        public void Chomp()
        {
            _chompAt = Time.time;
        }

        private void Burst(Vector2 mouth)
        {
            _burstAt = Time.time;
            _burstMouth = mouth;
            _burstColor = MoveColor(_chargeMirror);
            if (_chargeMirror && _def.moves != null)
            {
                _actor.HoldMouthOpen(_def.moves.mirror.flySeconds + 0.15f); // 鏡は口から飛び出す
            }

            if (_chargeMirror)
            {
                Play(_def.onMirrorAppear, _actor.transform.position);
            }

            Play(_def.onMoveBurst, mouth);
            var rig = FortressCameraRig.Active;
            if (rig != null && _def.partBreakShake != null)
            {
                rig.AddModifier(new SimpleShakeModifier(_def.partBreakShake, 0.5f));
            }
        }

        private Color MoveColor(bool mirror)
        {
            if (_look == null)
            {
                return mirror ? new Color(0.48f, 0.27f, 1f, 1f) : new Color(1f, 0.17f, 0.32f, 1f);
            }

            return mirror ? _look.mirrorColor : _look.tugColor;
        }

        private void ZoomIn(BossMoveSettings moves, float windupSeconds)
        {
            var rig = FortressCameraRig.Active;
            if (rig == null)
            {
                return;
            }

            _zoomed = true;
            var view = BaseView(rig);
            var p = (Vector2)_actor.transform.position;
            view.center = new Vector2(p.x - _radius * 0.6f, p.y);
            rig.SetViewOverride(view.WithVisibleHalfHeight(view.VisibleHalfHeight / Mathf.Max(1f, moves.introZoom)), Mathf.Max(0.1f, windupSeconds * 0.85f));
        }

        private void ZoomOut()
        {
            _zoomed = false;
            var rig = FortressCameraRig.Active;
            if (rig != null)
            {
                rig.SetViewOverride(BaseView(rig), 0.45f);
            }
        }

        // ボス戦の全員同じ引きの画面（並び替えのときに決めた視点）。
        private static CameraViewSettings BaseView(FortressCameraRig rig) =>
            FortressBoss.View.distance > 0f || FortressBoss.View.orthographicSize > 0f ? FortressBoss.View : rig.CurrentView;

        /// <summary>大技の外（とどめ・倒れた時など）: ため・ドンの見た目を全部消す。</summary>
        public void Idle()
        {
            if (_zoomed)
            {
                ZoomOut();
            }

            if (!_charging && _aura != null && !_aura.enabled && !_ring.enabled && Time.time - _burstAt > BurstSeconds && Time.time - _chompAt > ChompSeconds)
            {
                return;
            }

            _charging = false;
            _burstAt = -10f;
            _chompAt = -10f;
            _aura.enabled = false;
            _ring.enabled = false;
            _ringInner.enabled = false;
            foreach (var mote in _motes)
            {
                mote.enabled = false;
            }

            BossHurtView.For(_actor)?.SetWindup(Vector2.one, 0f, new Color(1f, 1f, 1f, 0f));
        }

        private void OnDisable()
        {
            if (_actor != null)
            {
                BossHurtView.For(_actor)?.SetWindup(Vector2.one, 0f, new Color(1f, 1f, 1f, 0f));
            }
        }

        private static void Play(FortressEffect effect, Vector3 position)
        {
            if (effect != null && !effect.IsEmpty)
            {
                FortressEffectPlayer.PlayOnce(effect, position, Quaternion.identity);
            }
        }

        private static float Hash(int n)
        {
            var s = Mathf.Sin(n * 127.1f + 311.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        private static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }
    }
}
