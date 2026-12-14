using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// スキルが溜まっている間、4人それぞれの砲台に「虹色の炎」と「キャラの色の流れる波紋」を出す（2026-12-13 見本ページの A＋1）。
    /// <see cref="SkillReadyFeedback"/> が持って毎フレーム呼ぶ。描くのは砲台ごとの <see cref="TurretSkillAura"/>。
    /// ・溜まったかどうかは左下の札の炎と同じ値（<see cref="SkillGaugeShow.ShownReady"/>）を見るので、泡の光の玉が着くのと同時に燃え出す。
    /// ・溜まった瞬間に「ボッ」と大きく燃えて落ち着き、使うとぱっと燃え上がって消える。波紋はもう生まれた輪が広がりきるまで残る。
    /// ・ほかの人の砲台は控えめ（強さと波紋の間隔は設定）。オーバーヒート中も出し続ける（2026-12-13 ユーザー決定）。
    /// 溜まったかどうかはネット対戦でも各PCに届いているので、通信は増やさない。
    /// </summary>
    internal sealed class SkillReadyAura
    {
        private const int Players = 4;
        private const float NotStopped = 1e6f;

        private readonly TurretSkillAura[] _auras = new TurretSkillAura[Players];
        private readonly bool[] _known = new bool[Players];
        private readonly bool[] _ready = new bool[Players];
        private readonly float[] _readyAt = new float[Players];
        private readonly float[] _stopAt = new float[Players];

        public void Tick(SkillAuraSettings s, int local)
        {
            if (s == null || !s.enabled || (!s.flame && !s.ripple))
            {
                HideAll();
                return;
            }

            var now = Time.time;
            for (var p = 0; p < Players; p++)
            {
                var turret = FeedbackTurrets.Find(p);
                if (turret == null)
                {
                    Drop(p);
                    continue;
                }

                if (_auras[p] == null || _auras[p].Turret != turret)
                {
                    Drop(p);
                    _auras[p] = new TurretSkillAura(turret);
                }

                var ready = PlayerSkillGauge.HasSkill(p) && SkillGaugeShow.ShownReady(p, PlayerSkillGauge.IsReady(p));
                if (!_known[p])
                {
                    // 見つけた瞬間（試合の始め・途中参加）は「ボッ」とさせない。
                    _known[p] = true;
                    _ready[p] = ready;
                    _readyAt[p] = now - 10f;
                    _stopAt[p] = -NotStopped;
                }
                else if (ready && !_ready[p])
                {
                    _ready[p] = true;
                    _readyAt[p] = now;
                }
                else if (!ready && _ready[p])
                {
                    _ready[p] = false;
                    _stopAt[p] = now;
                }

                var sinceReady = now - _readyAt[p];
                var sinceStop = ready ? -1f : now - _stopAt[p];
                var mine = p == local;
                var strength = mine ? 1f : s.othersStrength;
                var flame = SkillAuraMath.Flame(ready, sinceReady, sinceStop, s.igniteSeconds, s.igniteOvershoot, s.useFlareSeconds);

                // 止めた時点（溜まってからの秒数）。それより後に生まれる輪は描かない。止めたのが溜まる前（試合の始め）なら何も描かない。
                var stopAge = ready ? NotStopped : _stopAt[p] - _readyAt[p];
                var rippleOn = SkillAuraMath.RippleVisible(ready, sinceStop, s.rippleLife) && stopAge >= 0f;
                var rippleAmount = rippleOn ? strength : 0f; // 出始めのふわっとした入りはシェーダーがする

                _auras[p].Draw(s, FortressColors.PlayerColor(p), flame, strength, sinceReady, stopAge, rippleAmount, mine ? 1f : s.othersIntervalScale);
            }
        }

        public void HideAll()
        {
            foreach (var aura in _auras)
            {
                aura?.Hide();
            }
        }

        public void DestroyAll()
        {
            for (var p = 0; p < Players; p++)
            {
                Drop(p);
            }
        }

        private void Drop(int p)
        {
            _auras[p]?.Destroy();
            _auras[p] = null;
            _known[p] = false;
        }
    }
}
