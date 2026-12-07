using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 砲台をぽんと一瞬ふくらませて戻す（見た目だけ。2026-12-07 見本ページ ④ の B で、光の玉が着いた瞬間に使う）。
    /// 砲台の大きさ（localScale）を少しの間だけ書き換え、終わったら元に戻す。
    /// 途中でほかの係（席の移動のジャンプなど）が大きさを書き換えたら、そちらに任せて手を引く。
    /// </summary>
    internal sealed class TurretPop
    {
        private Transform _target;
        private Vector3 _base;
        private Vector3 _written;
        private float _age = -1f;
        private float _seconds;
        private float _amount;

        public void Begin(Transform target, float amount, float seconds)
        {
            if (target == null || amount <= 0f || seconds <= 0f)
            {
                return;
            }

            if (_target != target || !Running)
            {
                Finish();
                _target = target;
                _base = target.localScale;
            }

            _amount = amount;
            _seconds = seconds;
            _age = 0f;
            Write(1f + amount);
        }

        private bool Running => _target != null && _age >= 0f;

        public void Tick(float dt)
        {
            if (!Running)
            {
                return;
            }

            if (_target.localScale != _written)
            {
                // ほかの係が大きさを変えた。そちらに任せる。
                _target = null;
                _age = -1f;
                return;
            }

            _age += dt;
            var u = _age / _seconds;
            if (u >= 1f)
            {
                Finish();
                return;
            }

            // すぐ大きくなって、少し縮みすぎてから戻る。
            var k = (1f - u) * (1f - u);
            Write(1f + _amount * k * Mathf.Cos(u * Mathf.PI * 1.25f));
        }

        /// <summary>すぐ元の大きさに戻す。</summary>
        public void Finish()
        {
            if (Running && _target.localScale == _written)
            {
                _target.localScale = _base;
            }

            _target = null;
            _age = -1f;
        }

        private void Write(float s)
        {
            _written = new Vector3(_base.x * s, _base.y * s, _base.z);
            _target.localScale = _written;
        }
    }
}
