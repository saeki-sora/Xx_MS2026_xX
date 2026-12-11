using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボスの部位1つ（<see cref="BossActor"/> が作る）。レーザー・スキルが当たると HP が減り、0 で壊れる（生え直さない）。
    /// ダメージを決めるのは Host（オフラインでは自分）だけ。普段のレーザーは砲台の情報付き（<see cref="IAttributedLaserTarget"/>）で届き、
    /// 砲台の情報が無いもの（スキル）はスキルの倍率を掛ける（2026-11-15 ユーザー決定）。
    /// 目玉（<see cref="BossPartKind.Eye"/>。2026-11-27）は、ボスが毎フレーム巡回する円の上へ動かし（<see cref="SetLocalOffset"/>）、
    /// まわりを紫〜ピンクに光らせる。新しい大技が出るまで守っている間は白い輪を出す。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossPart : MonoBehaviour, IAttributedLaserTarget
    {
        private const float HitFlashSeconds = 0.08f;

        private SpriteRenderer _renderer;
        private Transform _visual;
        private SpriteRenderer _barBack;
        private SpriteRenderer _barFill;
        private SpriteRenderer _glow;
        private SpriteRenderer _guardRing;
        private CircleCollider2D _collider;
        private float _hitFlash;
        private float _bodyRadius;
        private float _spriteScale = 1f;
        private Color _glowColor;
        private float _glowSize;
        private Sprite _aliveSprite;
        private Sprite _winceSprite;
        private float _wince;

        public BossActor Owner { get; private set; }

        public int Index { get; private set; }

        public BossPartDefinition Definition { get; private set; }

        public float Health { get; set; }

        public bool Alive { get; private set; } = true;

        /// <summary>壊した人（P1〜P4 = 0〜3。分からない・まだ壊れていなければ −1）。Client へ配って、壊れたときの色をそろえる。</summary>
        public int BrokenBy { get; internal set; } = -1;

        /// <summary>次の攻撃までの秒数（Host が数える）。</summary>
        public float Cooldown { get; set; }

        /// <summary>この部位の世界での半径（メートル）。</summary>
        public float WorldRadius { get; private set; }

        public float Health01 => Definition != null && Definition.maxHealth > 0f ? Mathf.Clamp01(Health / Definition.maxHealth) : 0f;

        public bool IsEye => Definition != null && Definition.kind == BossPartKind.Eye;

        internal void Setup(BossActor owner, int index, BossPartDefinition definition, float bodyRadius, Sprite sprite, int layer, BossArtSettings art = null)
        {
            Owner = owner;
            Index = index;
            Definition = definition;
            Health = definition.maxHealth;
            Cooldown = definition.firstDelaySeconds;
            WorldRadius = Mathf.Max(0.05f, definition.radius * bodyRadius);
            _bodyRadius = bodyRadius;
            gameObject.layer = layer;
            transform.localPosition = new Vector3(definition.offset.x, definition.offset.y, 0f) * bodyRadius;
            _spriteScale = definition.kind == BossPartKind.Cannon ? 1.45f : definition.kind == BossPartKind.Eye && art != null ? art.eyeSpriteScale * 0.5f : 1.2f;

            _collider = gameObject.AddComponent<CircleCollider2D>();
            _collider.radius = WorldRadius;
            var body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.simulated = true;

            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            _renderer = _visual.gameObject.AddComponent<SpriteRenderer>();
            _renderer.sprite = sprite;
            _renderer.sortingOrder = 5;
            _aliveSprite = sprite;
            FitVisual(sprite, WorldRadius * _spriteScale);

            if (definition.kind == BossPartKind.Eye && art != null && art.eyeGlowSize > 0f)
            {
                _glowColor = art.eyeGlowColor;
                _glowSize = art.eyeGlowSize;
                _glow = MakeChild("Glow", BossArt.SoftDisc, 4, WorldRadius * _spriteScale * _glowSize);
            }

            _guardRing = MakeChild("GuardRing", BossArt.Ring, 6, WorldRadius * 1.35f);
            _guardRing.enabled = false;

            _barBack = MakeBar("HpBack", new Color(0.08f, 0.04f, 0.1f, 0.85f), 7);
            _barFill = MakeBar("HpFill", new Color(1f, 0.82f, 0.4f, 1f), 8);
            UpdateBar();
        }

        // 仮の絵（2×2 単位）もデザイナーの絵（大きさまちまち）も、半径 radius の丸に収まる大きさにする。
        private void FitVisual(Sprite sprite, float radius)
        {
            var size = sprite != null ? Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y) : 2f;
            _visual.localScale = Vector3.one * (radius * 2f / Mathf.Max(0.001f, size));
        }

        private SpriteRenderer MakeChild(string name, Sprite sprite, int order, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.001f * (6 - order));
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            go.transform.localScale = Vector3.one * radius;
            return renderer;
        }

        /// <summary>体の中心からの場所（体の半径を 1 とした値）へ動かす（目玉の巡回）。</summary>
        internal void SetLocalOffset(Vector2 offset01)
        {
            transform.localPosition = new Vector3(offset01.x * _bodyRadius, offset01.y * _bodyRadius, 0f);
        }

        private SpriteRenderer MakeBar(string name, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = BossArt.White;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        /// <summary>撃つ向き（コアの方）へ絵を向ける（砲口だけ）。</summary>
        internal void Aim(Vector2 worldTarget)
        {
            if (Definition == null || Definition.kind != BossPartKind.Cannon || !Alive || _visual == null)
            {
                return;
            }

            var dir = worldTarget - (Vector2)transform.position;
            if (dir.sqrMagnitude > 1e-6f)
            {
                _visual.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            }
        }

        /// <summary>砲口の先（弾が出る場所）。</summary>
        internal Vector2 Muzzle(Vector2 worldTarget)
        {
            var origin = (Vector2)transform.position;
            var dir = worldTarget - origin;
            return dir.sqrMagnitude > 1e-6f ? origin + dir.normalized * WorldRadius * 1.25f : origin;
        }

        internal void Break(Sprite brokenSprite)
        {
            if (!Alive)
            {
                return;
            }

            Alive = false;
            Health = 0f;
            if (_collider != null)
            {
                _collider.enabled = false;
            }

            if (_renderer != null)
            {
                _renderer.sprite = brokenSprite;
                _renderer.color = Color.white;
                _visual.rotation = Quaternion.identity;
                FitVisual(brokenSprite, IsEye ? WorldRadius * _spriteScale : WorldRadius * 1.1f);
            }

            if (_glow != null)
            {
                _glow.enabled = false;
            }

            if (_guardRing != null)
            {
                _guardRing.enabled = false;
            }

            UpdateBar();
        }

        internal void FlashHit()
        {
            _hitFlash = HitFlashSeconds;
        }

        /// <summary>生きている目玉を <paramref name="seconds"/> 秒だけ閉じた絵にする（仲間の目玉が壊れて、ぎゅっとつぶる。見た目だけ）。</summary>
        internal void Wince(Sprite closed, float seconds)
        {
            if (!Alive || closed == null || seconds <= 0f)
            {
                return;
            }

            _winceSprite = closed;
            _wince = Mathf.Max(_wince, seconds);
        }

        private void LateUpdate()
        {
            _hitFlash = Mathf.Max(0f, _hitFlash - Time.deltaTime);
            _wince = Mathf.Max(0f, _wince - Time.deltaTime);
            var alpha = Owner != null ? Owner.Alpha : 1f;
            if (_renderer != null && Alive && _aliveSprite != null)
            {
                var want = _wince > 0f && _winceSprite != null ? _winceSprite : _aliveSprite;
                if (_renderer.sprite != want)
                {
                    _renderer.sprite = want;
                    FitVisual(want, WorldRadius * _spriteScale);
                }
            }
            if (_renderer != null && Alive)
            {
                var c = _hitFlash > 0f ? new Color(1f, 0.55f, 0.6f, 1f) : Color.white;
                c.a = alpha;
                _renderer.color = c;
            }

            if (_glow != null && Alive)
            {
                // 目玉のまわりの光（脈打つ。撃った瞬間は強く）。
                var k = 0.7f + 0.3f * Mathf.Sin(Time.time * 4f + Index * 2.1f) + (Cooldown < 0.25f ? 0.35f : 0f);
                var c = _glowColor;
                c.a *= Mathf.Clamp01(k) * alpha;
                _glow.color = c;
            }

            if (_collider != null && Alive)
            {
                var solid = Owner == null || !Owner.PartsIntangible;
                if (_collider.enabled != solid)
                {
                    _collider.enabled = solid;
                }
            }

            if (_guardRing != null)
            {
                var guarded = Alive && Owner != null && Owner.PartsGuarded;
                _guardRing.enabled = guarded;
                if (guarded)
                {
                    _guardRing.color = new Color(1f, 1f, 1f, (0.65f + 0.25f * Mathf.Sin(Time.time * 6f)) * alpha);
                }
            }

            UpdateBar();
        }

        private void UpdateBar()
        {
            if (_barBack == null || _barFill == null)
            {
                return;
            }

            var show = Alive && Owner != null && Owner.ShowsHealthBars;
            _barBack.enabled = _barFill.enabled = show;
            if (!show)
            {
                return;
            }

            var width = WorldRadius * 1.8f;
            var height = Mathf.Max(0.12f, WorldRadius * 0.18f);
            var y = -WorldRadius - height * 1.6f;
            _barBack.transform.localPosition = new Vector3(0f, y, -0.01f);
            _barBack.transform.localScale = new Vector3(width + height * 0.6f, height * 1.6f, 1f);
            var k = Health01;
            _barFill.transform.localPosition = new Vector3(-width * 0.5f * (1f - k), y, -0.02f);
            _barFill.transform.localScale = new Vector3(width * k, height, 1f);
        }

        // 普段のレーザー（砲台の情報付き）。
        public void ApplyLaserDamage(float baseDamage, LaserTuningConfig tuning, LaserTurret attacker)
        {
            var multiplier = Owner != null ? Owner.LaserDamageMultiplier : 1f;
            Owner?.DamagePart(this, baseDamage * multiplier, attacker != null ? attacker.playerIndex : -1);
        }

        // 砲台の情報が無いもの（スキルのビームなど）。
        public void ApplyLaserDamage(float baseDamage, LaserTuningConfig tuning)
        {
            var multiplier = Owner != null ? Owner.SkillDamageMultiplier : 1f;
            Owner?.DamagePart(this, baseDamage * multiplier, -1);
        }
    }
}
