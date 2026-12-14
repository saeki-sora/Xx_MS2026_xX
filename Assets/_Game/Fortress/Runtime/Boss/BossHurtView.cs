using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボスの「痛がる」見た目（2026-12-11 目玉ブレイクの演出 A＋E）。演出の係が <see cref="For"/> で取り出して使う。見た目だけで、各PCが自分で動かす。
    /// ・のけぞり（<see cref="Flinch"/>）: 右へ跳ねて、ゆっくり戻る。体は横につぶれてぷるんと揺れる。
    /// ・光る（<see cref="Blink"/>）: 体が一瞬その色に光って消える（爆発のたびに白く）。
    /// ・怒り（<see cref="Rage"/>）: 体が脈打つようにその色に染まる（赤く）。
    /// ・目をつぶる（<see cref="Wince"/>）: 残っている目玉が少しの間、閉じた絵になる。
    /// ・大技の「ため→ドン」（<see cref="SetWindup"/>。<see cref="BossMoveWindup"/> が毎フレーム入れる）: 体の伸び縮み・横のずれ・色。
    /// 場所は <see cref="BossActor"/> が毎フレーム決め直すので、ずらすのは LateUpdate だけ（通信する位置 <c>_x</c> は変えない）。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossHurtView : MonoBehaviour
    {
        private BossActor _actor;

        private float _flinchDistance;
        private float _flinchSeconds;
        private float _flinchTime = -1f;

        private Color _blinkColor;
        private float _blinkStrength;
        private float _blinkDecay = 0.05f;
        private float _blinkTime = -1f;

        private Color _rageColor;
        private float _rageStrength;
        private float _rageSeconds;
        private float _rageTime = -1f;

        private Color _hold = new Color(1f, 1f, 1f, 0f);

        private Vector2 _windupScale = Vector2.one;
        private float _windupOffset;
        private Color _windupTint = new Color(1f, 1f, 1f, 0f);

        public static BossHurtView For(BossActor actor)
        {
            if (actor == null)
            {
                return null;
            }

            var view = actor.GetComponent<BossHurtView>();
            if (view == null)
            {
                view = actor.gameObject.AddComponent<BossHurtView>();
                view._actor = actor;
            }

            return view;
        }

        /// <summary>右へ <paramref name="distance"/>（メートル）跳ねて、<paramref name="seconds"/> で戻る。</summary>
        public void Flinch(float distance, float seconds)
        {
            _flinchDistance = distance;
            _flinchSeconds = Mathf.Max(0.1f, seconds);
            _flinchTime = 0f;
        }

        /// <summary>体を <paramref name="color"/> で一瞬光らせ、<paramref name="decaySeconds"/> ほどで消す。</summary>
        public void Blink(Color color, float strength, float decaySeconds)
        {
            _blinkColor = color;
            _blinkStrength = Mathf.Clamp01(strength);
            _blinkDecay = Mathf.Max(0.01f, decaySeconds);
            _blinkTime = 0f;
        }

        /// <summary><paramref name="seconds"/> の間、体が <paramref name="color"/> に脈打つように染まる。</summary>
        public void Rage(Color color, float strength, float seconds)
        {
            _rageColor = color;
            _rageStrength = Mathf.Clamp01(strength);
            _rageSeconds = Mathf.Max(0.1f, seconds);
            _rageTime = 0f;
        }

        /// <summary>体を <paramref name="color"/> に光らせたままにする（<paramref name="strength"/> が 0 で止める）。とどめの大爆発の前に白く光らせ続けるのに使う。</summary>
        public void Hold(Color color, float strength)
        {
            _hold = color;
            _hold.a = Mathf.Clamp01(strength);
        }

        /// <summary>大技の「ため→ドン」の見た目（毎フレーム入れ直す。何もしない時は (1,1)・0・透明）。</summary>
        public void SetWindup(Vector2 scale, float offset, Color tint)
        {
            _windupScale = scale;
            _windupOffset = offset;
            _windupTint = tint;
        }

        /// <summary>残っている目玉を <paramref name="seconds"/> 秒だけ閉じる。</summary>
        public void Wince(float seconds)
        {
            var art = FortressBoss.Definition != null ? FortressBoss.Definition.art : null;
            var closed = art != null ? art.eyeClosed : null;
            if (_actor == null || closed == null)
            {
                return;
            }

            foreach (var part in _actor.Parts)
            {
                if (part != null && part.Alive && part.IsEye)
                {
                    part.Wince(closed, seconds);
                }
            }
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;

            // のけぞり: 0.08 秒で跳ね、あとはゆっくり戻る。体は横につぶれて揺れる。
            var offset = 0f;
            var squash = 0f;
            if (_flinchTime >= 0f)
            {
                _flinchTime += dt;
                var u = _flinchTime;
                offset = u < 0.08f ? _flinchDistance * (u / 0.08f) : _flinchDistance * Mathf.Exp(-(u - 0.08f) * 3.2f / Mathf.Max(0.3f, _flinchSeconds));
                squash = Mathf.Sin(u * 22f) * Mathf.Exp(-u * 5f);
                if (_flinchTime > _flinchSeconds * 2f)
                {
                    _flinchTime = -1f;
                }
            }

            offset += _windupOffset;
            if (Mathf.Abs(offset) > 1e-4f)
            {
                transform.position += new Vector3(offset, 0f, 0f);
            }

            var body = _actor != null ? _actor.BodyView : null;
            if (body != null)
            {
                body.transform.localScale = new Vector3((1f - squash * 0.07f) * _windupScale.x, (1f + squash * 0.07f) * _windupScale.y, 1f);

                var color = new Color(0f, 0f, 0f, 0f);
                if (_rageTime >= 0f)
                {
                    _rageTime += dt;
                    var u = _rageTime / _rageSeconds;
                    if (u >= 1f)
                    {
                        _rageTime = -1f;
                    }
                    else
                    {
                        var pulse = 0.7f + 0.3f * Mathf.Sin(_rageTime * 20f);
                        var fade = Mathf.Clamp01(_rageTime / 0.12f) * Mathf.Clamp01((1f - u) / 0.25f);
                        color = _rageColor;
                        color.a = _rageStrength * pulse * fade;
                    }
                }

                if (_blinkTime >= 0f)
                {
                    _blinkTime += dt;
                    var a = _blinkStrength * Mathf.Exp(-_blinkTime / _blinkDecay);
                    if (a < 0.01f)
                    {
                        _blinkTime = -1f;
                    }
                    else if (a > color.a)
                    {
                        color = _blinkColor;
                        color.a = a;
                    }
                }

                if (_hold.a > color.a)
                {
                    color = _hold;
                }

                if (_windupTint.a > color.a)
                {
                    color = _windupTint;
                }

                body.SetFlash(color);
            }
        }
    }
}
