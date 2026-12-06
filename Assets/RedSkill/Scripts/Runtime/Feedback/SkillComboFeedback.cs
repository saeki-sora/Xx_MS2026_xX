using MS2026.Fortress;
using MS2026.Fortress.Feedback;
using UnityEngine;

namespace MS2026.Skills
{
    /// <summary>
    /// 「スキルで大量撃破」の褒める演出（2026-12-04）。スキルを撃っている間（効果が残っている間も）に倒した数を数え:
    /// ・自分のスキル: 砲台の上に「12 COMBO!」と数が出て、倒すたびにポンと跳ね、カチッという音が少しずつ高くなる。
    ///   撃ち終わったら、数に応じて「NICE!」→「GREAT!」→「AWESOME!!」と言葉が大きくなり（段が上がるほど一瞬止める・光る・揺れる）、ジャーン。
    /// ・ほかの人のスキル: 一番下の段以上なら、その人の砲台の上に小さく「45 COMBO!」とだけ出す。
    /// 数えるのは撃破数（<see cref="EnemyKillCounter"/>、Host が数えて全員に配る数）なので、どのPCでも同じ数になる。通信は増やさない。
    /// 設定は Resources/Fortress/Feedback/SkillCombo（<see cref="SkillComboSettings"/>）。
    /// </summary>
    public sealed class SkillComboFeedback : MonoBehaviour
    {
        private const int PlayerCount = 4;

        private sealed class Combo
        {
            public bool open;
            public int startKills;
            public int count;
            public float closedAt = -1f;
            public float lastActiveAt;
            public FeedbackPopup popup;
            public FeedbackOverlay overlay;
            public LaserTurret turret;
        }

        private readonly Combo[] _combos = { new Combo(), new Combo(), new Combo(), new Combo() };
        private SkillComboSettings _settings;
        private float _nextCountSound;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("[Feedback] SkillCombo");
            DontDestroyOnLoad(go);
            go.AddComponent<SkillComboFeedback>();
        }

        private void Awake()
        {
            _settings = FeedbackSettingsLoader.Load<SkillComboSettings>("SkillCombo");
        }

        private void Update()
        {
            var s = _settings;
            if (s == null || !s.enabled)
            {
                return;
            }

            var local = FeedbackOverlay.LocalPlayer;
            for (var p = 0; p < PlayerCount; p++)
            {
                Tick(p, p == local, s);
            }
        }

        private void Tick(int player, bool mine, SkillComboSettings s)
        {
            var combo = _combos[player];
            var slot = PlayerSkillSlot.Find(player);
            var now = Time.time;
            var kills = EnemyKillCounter.ByPlayer(player);

            var firing = slot != null && (slot.IsActive || (slot.Runner != null && slot.Runner.EffectsAlive));
            if (firing)
            {
                combo.lastActiveAt = now;
            }

            // 1回の溜めで何回か撃てるスキル（青など）は、次を撃つまでの「使える」の間も同じ1回として数え続ける。
            var waitingFollowUp = combo.open && slot != null && slot.IsReady && now - combo.lastActiveAt <= s.followUpSeconds;

            if (!combo.open)
            {
                if (!firing)
                {
                    return;
                }

                combo.open = true;
                combo.startKills = kills;
                combo.count = 0;
                combo.closedAt = -1f;
                combo.turret = slot.Turret;
                combo.popup = null;
            }

            if (kills < combo.startKills)
            {
                // 新しい試合で撃破数が0に戻った。
                Finish(player, combo, mine, s, false);
                return;
            }

            var count = kills - combo.startKills;
            if (count > combo.count)
            {
                combo.count = count;
                if (mine)
                {
                    ShowCount(player, combo, s);
                }
            }

            if (firing || waitingFollowUp)
            {
                combo.closedAt = -1f;
                return;
            }

            // 撃ち終わった。遅れて届く撃破を少し待ってから決める。
            if (combo.closedAt < 0f)
            {
                combo.closedAt = now;
            }

            if (now - combo.closedAt >= s.settleSeconds)
            {
                Finish(player, combo, mine, s, true);
            }
        }

        private void ShowCount(int player, Combo combo, SkillComboSettings s)
        {
            if (combo.count < s.showFrom || combo.turret == null)
            {
                return;
            }

            var text = string.Format(s.countFormat, combo.count);
            if (combo.overlay == null)
            {
                // シーンが変わって画面が作り直された。前の数の文字はもう無い。
                combo.popup = null;
            }

            if (combo.popup == null || !combo.popup.InUse)
            {
                var look = s.countText.Clone();
                look.color = Color.Lerp(FortressColors.PlayerColor(player), Color.white, 0.35f);
                var t = combo.turret.transform;
                combo.overlay = FeedbackOverlay.Instance;
                combo.popup = combo.overlay.Popup(text, look).FollowWorld(t.position, t, new Vector2(0f, s.countHeight));
                combo.popup.Hold(true);
            }
            else
            {
                combo.popup.SetText(text, true);
            }

            // 段に届いたら数の色もその段の色へ。
            var grade = SkillComboSettings.GradeIndex(s.grades, combo.count);
            if (grade >= 0)
            {
                combo.popup.SetColor(s.grades[grade].color);
            }

            if (Time.unscaledTime >= _nextCountSound)
            {
                _nextCountSound = Time.unscaledTime + s.countSoundInterval;
                FeedbackSound.Play(s.countSound, player, SkillComboSettings.CountPitch(combo.count, s.countSemitonesPerKill, s.countMaxSemitones));
            }
        }

        private void Finish(int player, Combo combo, bool mine, SkillComboSettings s, bool celebrate)
        {
            combo.open = false;
            if (combo.popup != null && combo.popup.InUse && combo.overlay != null)
            {
                combo.popup.Hold(false);
            }

            combo.popup = null;
            var grade = celebrate ? SkillComboSettings.GradeIndex(s.grades, combo.count) : -1;
            if (grade < 0)
            {
                return;
            }

            var g = s.grades[grade];
            if (mine)
            {
                var look = s.resultText.Clone();
                look.size = g.size;
                look.color = g.color;
                var text = string.IsNullOrEmpty(s.resultFormat) ? g.word : g.word + "\n<size=" + Mathf.RoundToInt(g.size * 0.45f) + ">" + string.Format(s.resultFormat, combo.count) + "</size>";
                FeedbackOverlay.Instance.Popup(text, look).AtScreen(s.resultPosition);
                if (g.hitStop > 0f)
                {
                    FeedbackOverlay.Instance.HitStop(g.hitStop);
                }

                if (g.flash > 0f)
                {
                    FeedbackOverlay.Instance.Flash(Color.white, g.color, 0.25f, g.flash);
                }

                if (g.shake > 0f)
                {
                    FeedbackOverlay.Shake(g.shake, 0.6f, 22f, 0.3f);
                }

                FeedbackSound.Play(s.resultSound, player, g.pitch);
            }
            else if (s.showOthers && combo.turret != null)
            {
                var look = s.otherText.Clone();
                look.color = Color.Lerp(FortressColors.PlayerColor(player), Color.white, 0.35f);
                var t = combo.turret.transform;
                FeedbackOverlay.Instance.Popup(string.Format(s.countFormat, combo.count), look).FollowWorld(t.position, t, new Vector2(0f, s.countHeight * 0.7f));
            }
        }
    }
}
