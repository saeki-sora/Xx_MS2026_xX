using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 大技「舌で綱引き」の舌（<see cref="BossTugSettings"/>。2026-11-26 ユーザー決定）。<see cref="BossActor"/> の子に作る。
    /// ・口からコアまでまっすぐ伸び、コアを赤い輪でつかむ（素材 boss_6。左の端が舌の先）
    /// ・綱引きの間だけ当たり判定を持ち、レーザーが当たった分（太さ × 秒数）を撃った人ごとに数える（数えるのは Host だけ）
    /// ・綱引きの間だけ、4台の砲台を扇の往復から外して舌の上の決まった場所へ向ける（P1 が口寄り、P4 がコア寄り）
    /// 伸び具合は「段階と段階の秒数」だけで決まるので、Client も同じ値で同じように描ける。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossTongue : MonoBehaviour, IAttributedLaserTarget
    {
        private readonly float[] _contribution = new float[4];
        private readonly List<LaserTurret> _turrets = new List<LaserTurret>();

        private BossDefinition _def;
        private BossTugSettings _settings;
        private float _radius;
        private float _coreRadius;
        private SpriteRenderer _renderer;
        private BoxCollider2D _collider;
        private SpriteRenderer _ring;
        private float _gripThisFrame;
        private float _length01;
        private Vector2 _mouth;
        private Vector2 _tip;
        private bool _aiming;
        private BossFormationLayout _layout;

        public static BossTongue Create(Transform parent, BossDefinition def, float radius, float coreRadius, int layer, BossFormationLayout layout)
        {
            var go = new GameObject("Tongue") { layer = layer };
            go.transform.SetParent(parent, false);
            var tongue = go.AddComponent<BossTongue>();
            tongue.Build(def, radius, coreRadius, layout);
            return tongue;
        }

        private void Build(BossDefinition def, float radius, float coreRadius, BossFormationLayout layout)
        {
            _def = def;
            _settings = def.moves != null && def.moves.tug != null ? def.moves.tug : new BossTugSettings();
            _radius = radius;
            _coreRadius = coreRadius;
            _layout = layout;

            _collider = gameObject.AddComponent<BoxCollider2D>();
            _collider.enabled = false;
            var body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            _renderer = visual.AddComponent<SpriteRenderer>();
            var sprite = def.art != null && def.art.tongue != null ? def.art.tongue : BossArt.BeamSoft;
            _renderer.sprite = sprite;
            _renderer.color = def.art != null && def.art.tongue != null ? Color.white : new Color(0.88f, 0.06f, 0.23f, 1f);
            _renderer.sortingOrder = 3;
            _renderer.enabled = false;

            var ring = new GameObject("Grab");
            ring.transform.SetParent(transform.parent, false);
            _ring = ring.AddComponent<SpriteRenderer>();
            _ring.sprite = BossArt.Ring;
            _ring.sortingOrder = 6;
            _ring.enabled = false;

            foreach (var turret in FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
            {
                if (turret != null && turret.playerIndex >= 0 && turret.playerIndex < 4)
                {
                    _turrets.Add(turret);
                }
            }
        }

        /// <summary>今の綱引きで、いちばん長く強く握った人（だれも当てていなければ −1）。</summary>
        public int BestPlayer
        {
            get
            {
                var best = -1;
                var most = 0.0001f;
                for (var i = 0; i < _contribution.Length; i++)
                {
                    if (_contribution[i] > most)
                    {
                        most = _contribution[i];
                        best = i;
                    }
                }

                return best;
            }
        }

        /// <summary>このフレームに舌へ当たったレーザーの「太さ × 秒数」の合計を受け取り、数え直す（Host）。</summary>
        public float ConsumeGripSeconds()
        {
            var value = _gripThisFrame;
            _gripThisFrame = 0f;
            return value;
        }

        public void ResetContribution()
        {
            System.Array.Clear(_contribution, 0, _contribution.Length);
            _gripThisFrame = 0f;
        }

        /// <summary>毎フレーム（全員のPC）: 段階と秒数・口とコアの場所・ゲージで舌を描き、砲台を向ける。</summary>
        public void Tick(BossMovePhase phase, float phaseTime, Vector2 mouth, Vector2 core, float tugGauge, float z, float alpha)
        {
            var s = _settings;
            var yank = 0f;
            switch (phase)
            {
                case BossMovePhase.TugShoot:
                    _length01 = Mathf.Clamp01(phaseTime / Mathf.Max(0.05f, s.shootSeconds));
                    break;
                case BossMovePhase.Tug:
                    _length01 = 1f;
                    break;
                case BossMovePhase.TugLose:
                {
                    // 負け（2026-12-14 見本ページの A）: グイッとコアを引っぱって放す → コアが戻り、舌が速く引っこむ。
                    var yankSeconds = Mathf.Max(0.02f, s.loseYankSeconds);
                    float k;
                    if (phaseTime < yankSeconds)
                    {
                        _length01 = 1f;
                        k = BossFormationMath.EaseOut(phaseTime / yankSeconds);
                    }
                    else
                    {
                        var after = phaseTime - yankSeconds;
                        _length01 = 1f - Mathf.Clamp01(after / 0.3f);
                        k = 1f - BossFormationMath.EaseOut(after / 0.35f);
                    }

                    yank = Mathf.Max(0f, k) * s.loseYankDistance * _coreRadius;
                    break;
                }
                case BossMovePhase.TugTimeout:
                    _length01 = 1f - Mathf.Clamp01(phaseTime / 0.5f);
                    break;
                default:
                    _length01 = 0f; // 前触れ（口を開けるだけ）・勝ち（ちぎれた）・ほか
                    break;
            }

            // 負けそうなほど、コアをつかんだ先がボスのほうへ引っぱられて見える。
            var pull = phase == BossMovePhase.Tug ? Mathf.Max(0f, -tugGauge) * s.corePullVisual * _radius : 0f;

            // 競り合いの演出（2026-12-17 見本ページの A）: 綱引きの間、コア（歯）が小きざみに揺れる。見た目だけ。
            var struggle = phase == BossMovePhase.Tug ? Mathf.Clamp01(StruggleShake) : 0f;
            if (struggle > 0f)
            {
                var t = Time.time;
                yank += (Mathf.Sin(t * 53f) * 0.6f + Mathf.Sin(t * 31f) * 0.4f) * _coreRadius * 0.05f * struggle;
            }

            FortressBoss.CoreYank = yank;
            var target = core + new Vector2(_coreRadius * 0.6f + pull + yank, 0f);
            _mouth = mouth;
            _tip = Vector2.Lerp(mouth, target, _length01);

            var visible = _length01 > 0.01f;
            _renderer.enabled = visible;
            _collider.enabled = phase == BossMovePhase.Tug;
            if (visible)
            {
                var delta = _tip - mouth;
                var length = delta.magnitude + _radius * 0.25f; // 付け根は口の中へ少し入れる
                var thin = phase == BossMovePhase.Tug ? 1f - Mathf.Max(0f, tugGauge) * 0.35f : 1f;
                var thickness = _def.art != null ? _def.art.tongueThickness * _radius : _radius * 0.35f;
                thickness *= thin * (1f + 0.03f * Mathf.Sin(Time.time * 14f));
                var dir = delta.sqrMagnitude > 1e-6f ? delta.normalized : Vector2.left;
                var center = mouth + dir * (length * 0.5f - _radius * 0.25f);
                if (struggle > 0f)
                {
                    // ピンと張って細かく震える（横にぶれる）。
                    var side = new Vector2(-dir.y, dir.x);
                    center += side * Mathf.Sin(Time.time * 47f) * _radius * 0.025f * struggle;
                }

                Thickness = thickness;
                transform.position = new Vector3(center.x, center.y, z);
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg); // 絵の左（舌の先）をコア側へ
                var size = _renderer.sprite.bounds.size;
                _renderer.transform.localScale = new Vector3(length / Mathf.Max(1e-4f, size.x), thickness / Mathf.Max(1e-4f, size.y), 1f);
                _collider.size = new Vector2(length, thickness);
                var c = _renderer.color;
                c.a = alpha;
                _renderer.color = c;
            }

            var grab = phase == BossMovePhase.Tug || (phase == BossMovePhase.TugShoot && _length01 >= 1f);
            _ring.enabled = grab;
            if (grab)
            {
                var shake = pull > 0.01f ? Random.insideUnitCircle * _radius * 0.03f : Vector2.zero;
                _ring.transform.position = new Vector3(core.x + pull * 0.3f + shake.x, core.y + shake.y, z - 0.01f);
                _ring.transform.localScale = Vector3.one * _coreRadius * 1.5f;
                _ring.color = new Color(0.88f, 0.06f, 0.23f, 0.9f * alpha);
            }

            AimTurrets(phase == BossMovePhase.TugShoot || phase == BossMovePhase.Tug);
        }

        /// <summary>
        /// 砲台がねらう舌の上の場所: 4人の列から口までの、手前 2〜3 割の所（舌がまっすぐコアへ向かうので、4人の列のすぐ右を通る）。
        /// 奥（口の近く）をねらうと、途中の障害物や回ってくる目玉にさえぎられやすい（2026-11-30 Unity で確かめた）。
        /// </summary>
        public Vector2 AimPoint(LaserTurret turret)
        {
            var spanX = _mouth.x - _tip.x;
            if (Mathf.Abs(spanX) < 1e-3f)
            {
                return PointOnTongue(0.5f);
            }

            var fraction = 0.18f + 0.04f * Mathf.Abs(turret.playerIndex - 1.5f);
            var x = turret.transform.position.x + (_mouth.x - turret.transform.position.x) * fraction;
            return PointOnTongue(Mathf.Clamp01((_mouth.x - x) / spanX));
        }

        /// <summary>4台の砲台の熱を下げる（綱引きの前触れ。Host・オフラインで効く）。</summary>
        public void CoolTurrets(float heat01)
        {
            foreach (var turret in _turrets)
            {
                if (turret != null)
                {
                    turret.CoolTo01(heat01);
                }
            }
        }

        /// <summary>舌の上の、t（0 が口・1 が先）の場所。</summary>
        public Vector2 PointOnTongue(float t) => Vector2.Lerp(_mouth, _tip, t);

        /// <summary>
        /// 綱引きの間の「競り合い」の揺れの強さ 0〜1（2026-12-17 見本ページの A。<c>BossTugStruggleFeedback</c> が毎フレーム入れる）。
        /// 0 なら今までどおり（揺れない）。
        /// </summary>
        internal static float StruggleShake;

        /// <summary>今の舌の付け根（口）と先（コア）・太さ（演出の係が使う）。</summary>
        internal Vector2 Mouth => _mouth;

        internal Vector2 Tip => _tip;

        internal float Thickness { get; private set; }

        /// <summary>舌が出ている（綱引きの間・伸びている途中）か。</summary>
        internal bool Visible => _renderer != null && _renderer.enabled;

        // 綱引きの間だけ、砲台を舌の上の決まった場所へ向ける（扇の幅 0 の往復 = その向きで止まる）。
        private void AimTurrets(bool aim)
        {
            if (aim)
            {
                foreach (var turret in _turrets)
                {
                    if (turret == null)
                    {
                        continue;
                    }

                    var point = AimPoint(turret);
                    var dir = point - (Vector2)turret.transform.position;
                    var degrees = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f; // 砲台の向きは 0 度で真上
                    turret.Sweep = TurretSweep.AimAt(degrees, _settings.aimDegreesPerSecond);
                }

                _aiming = true;
                return;
            }

            if (_aiming)
            {
                RestoreTurrets();
            }
        }

        /// <summary>砲台を扇の往復に戻す（砲台ごとの扇。戻すときのボスの設定を使うので、Play 中に直した扇にも戻る）。</summary>
        public void RestoreTurrets()
        {
            _aiming = false;
            foreach (var turret in _turrets)
            {
                if (turret != null)
                {
                    turret.Sweep = _def.SweepFor(turret.playerIndex, _layout);
                }
            }
        }

        /// <summary>
        /// 勝ちの演出の係が舌のちぎれる所を自分で描くとき true（2026-12-17 見本ページの A 改。BossTugWinFeedback が設定を見て決める）。
        /// true の間は、下の <see cref="Snap"/> は粒を出さずに舌を隠すだけ。
        /// </summary>
        internal static bool SnapDrawnElsewhere;

        /// <summary>最後にちぎれたときの、口（付け根）と舌の先の場所・舌の太さ（演出の係が使う）。</summary>
        internal Vector2 SnapMouth { get; private set; }

        internal Vector2 SnapTip { get; private set; }

        internal float SnapThickness { get; private set; }

        internal Sprite TongueSprite => _renderer != null ? _renderer.sprite : null;

        /// <summary>勝ったとき: 舌がちぎれて飛び散る（全員のPC）。</summary>
        public void Snap(Color color)
        {
            // この時はまだ綱引き中の場所が残っている（段階が変わった直後で、Tick の前）。
            SnapMouth = _mouth;
            SnapTip = _tip;
            SnapThickness = _def.art != null ? _def.art.tongueThickness * _radius : _radius * 0.35f;
            if (SnapDrawnElsewhere)
            {
                _length01 = 0f;
                _renderer.enabled = false;
                _ring.enabled = false;
                return;
            }

            var z = transform.position.z;
            for (var i = 0; i <= 10; i++)
            {
                var p = PointOnTongue(i / 10f);
                var c = i % 2 == 0 ? new Color(0.88f, 0.06f, 0.23f, 0.95f) : color;
                BossPuff.Spawn(new Vector3(p.x, p.y, z), _radius * 0.08f, _radius * Random.Range(0.3f, 0.55f), Random.Range(0.35f, 0.6f), c, Random.insideUnitCircle * _radius * 1.5f);
            }

            _length01 = 0f;
            _renderer.enabled = false;
            _ring.enabled = false;
        }

        public void Hide()
        {
            _length01 = 0f;
            _renderer.enabled = false;
            _collider.enabled = false;
            _ring.enabled = false;
            if (_aiming)
            {
                RestoreTurrets();
            }
        }

        private void OnDestroy()
        {
            // 砲台の向きは、ボスの係の片付け（扇の往復をやめる）に任せる（ここで戻すと片付けの後で上書きしてしまう）。
            if (_ring != null)
            {
                Destroy(_ring.gameObject);
            }
        }

        // Host（オフラインでは自分）だけに届く: 当たった分を撃った人ごとに数える。
        public void ApplyLaserDamage(float baseDamage, LaserTuningConfig tuning, LaserTurret attacker)
        {
            if (tuning == null)
            {
                return;
            }

            // 太さ(0〜1) × 当てた秒数。1回で1フレームぶんより多くは数えない。
            var grip = Mathf.Min(baseDamage / Mathf.Max(1e-4f, tuning.maxDamagePerSecond), Time.deltaTime);
            _gripThisFrame += grip;
            if (attacker != null && attacker.playerIndex >= 0 && attacker.playerIndex < _contribution.Length)
            {
                _contribution[attacker.playerIndex] += grip;
            }
        }

        // スキルのビームなど（だれのか分からない）は、1本の一番太いレーザーと同じ強さで引っぱり返す（スキルの強いダメージをそのまま数えない）。
        public void ApplyLaserDamage(float baseDamage, LaserTuningConfig tuning)
        {
            if (baseDamage > 0f)
            {
                _gripThisFrame += Time.deltaTime;
            }
        }
    }
}
