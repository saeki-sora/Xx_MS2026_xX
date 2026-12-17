using System;
using DDrive.Foundation.Handle;
using DDrive.Runtime.Audio;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 要塞の中心にあるコアクリスタルの耐久値管理。
    /// 見た目がプレイスタイルで変化する仕様は将来フェーズで拡張する想定で、
    /// ここではHPと破壊イベントのみを扱う最小実装にしている。
    /// </summary>
    public sealed class CoreCrystalController : MonoBehaviour
    {
        [Min(1f)]
        public float maxHealth = 100f;

        [Tooltip("ダメージを受けたとき・壊れたときの演出（エフェクトと効果音）。")]
        public CoreEffectSettings effects = new CoreEffectSettings();

        [Tooltip("コアが危ないほど画面全体が赤く熱っぽくなる演出（見た目だけ）。")]
        public CoreDangerLookSettings dangerLook = new CoreDangerLookSettings();

        [Tooltip("コアを宝石のように見せる見た目（屈折・脈打つ光・HP が減るとひび）。見た目だけ。")]
        public CoreGemLookSettings gemLook = new CoreGemLookSettings();

        [Tooltip("コアを3Dモデル（歯）にしたときの見た目（汚れのしみ・ふちの光・ひび）。光の色・脈の速さ・ひびが入り始める HP は上の宝石の設定と同じ値を使う。見た目だけ。")]
        public CoreToothLookSettings toothLook = new CoreToothLookSettings();

        [Tooltip("ダメージを受けた瞬間に広がる警告の光の輪。見た目だけ。")]
        public CoreHitRingSettings hitRing = new CoreHitRingSettings();

        [Tooltip("受けるダメージの倍率（1 = そのまま、0.5 = 半分）。試合の決まり（FortressMatchRules）が試合の始めに入れる。")]
        [Min(0f)]
        public float damageMultiplier = 1f;

        public event Action<float, float> OnHealthChanged;
        public event Action OnCoreDestroyed;

        /// <summary>
        /// 褒める・知らせる演出「コアにダメージ」（Feedback/CoreDamage）が代わりの演出を出している間 true。
        /// そのときは「ダメージ」欄（onDamaged）を鳴らさない（壊れた・ピンチ・回復の欄はそのまま）。
        /// </summary>
        public static bool DamageEffectReplaced;

        public float CurrentHealth { get; private set; }

        /// <summary>
        /// コーティング（2026-10-24、歯みがきタイムのごほうび）: ダメージを先に受けてくれる盾の量。0 になるまで HP は減らない。
        /// 決めるのは Host（オフラインでは自分）。Client には試合の同期で届く。
        /// </summary>
        public float Coating { get; private set; }

        /// <summary>コーティングの量が変わった（今の量）。</summary>
        public event Action<float> OnCoatingChanged;

        /// <summary>HP を回復する（最大まで）。実際に増えた量を返す。壊れたコアは回復しない。結果を決めるPCで呼ぶ。</summary>
        public float Heal(float amount)
        {
            if (amount <= 0f || CurrentHealth <= 0f)
            {
                return 0f;
            }

            var before = CurrentHealth;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            if (CurrentHealth > before)
            {
                OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            }

            return CurrentHealth - before;
        }

        /// <summary>コーティングを足す（結果を決めるPCで呼ぶ）。</summary>
        public void AddCoating(float amount)
        {
            if (amount > 0f)
            {
                SetCoating(Coating + amount);
            }
        }

        /// <summary>コーティングをこの量にする（Client は Host から届いた値を入れる）。</summary>
        public void SetCoating(float amount)
        {
            amount = Mathf.Max(0f, amount);
            if (Mathf.Abs(amount - Coating) < 0.0001f)
            {
                return;
            }

            Coating = amount;
            OnCoatingChanged?.Invoke(Coating);
        }

        /// <summary>最大HPを変える（試合の始めに使う。refill なら満タンにする）。</summary>
        public void SetMaxHealth(float max, bool refill)
        {
            maxHealth = Mathf.Max(1f, max);
            CurrentHealth = refill ? maxHealth : Mathf.Min(CurrentHealth, maxHealth);
            if (refill)
            {
                _pinch.Reset();
                StopPinchLoop();
                _ignoreHealUntil = Time.time + 1.5f;
            }

            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        /// <summary>
        /// テスト用（敵ウェーブ タブの「コアを 1% に」など。2026-12-02）: HP を最大の health01 倍にする（壊さない。0 より大きく残す）。
        /// 結果を決めるPC（Host／オフライン）で呼ぶ。Client には試合の同期で届く。
        /// </summary>
        public void DebugSetHealth01(float health01)
        {
            if (CurrentHealth <= 0f)
            {
                return;
            }

            var target = Mathf.Clamp(maxHealth * Mathf.Clamp01(health01), 0.01f, maxHealth);
            if (target > CurrentHealth)
            {
                // 増やすときは回復の演出を出さない（テストの操作なので）。
                _ignoreHealUntil = Time.time + 0.2f;
            }

            CurrentHealth = target;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        private float _nextDamageEffectTime;
        private ThresholdTrigger _pinch;
        private bool _pinchSounding;
        private Handle<SeMarker> _pinchSe = Handle<SeMarker>.Invalid;

        // ピンチの音を止めるのは、HP が「ピンチ」の割合よりこれだけ上に戻ったとき。
        private const float PinchLoopStopGap = 0.03f;
        private float _lastHealth = -1f;
        private float _lastHealTime = -100f;
        private float _ignoreHealUntil;

        // この秒数より間が空いたら、別の回復として演出を出し直す（じわじわ回復をひと続きにするため）。
        private const float HealStreakGap = 0.4f;

        private void Awake()
        {
            CurrentHealth = maxHealth;
            OnHealthChanged += WatchHealth;

            // HPに応じて少しずつ汚れていく見た目（無ければ自動で付ける）。
            if (GetComponent<CoreDirtVisual>() == null)
            {
                gameObject.AddComponent<CoreDirtVisual>();
            }

            // 床の影と、コアが危ないほど画面が赤くなる演出（どちらも見た目だけ）。
            if (GetComponent<GroundContactShadow>() == null)
            {
                gameObject.AddComponent<GroundContactShadow>();
            }

            if (GetComponent<CoreDangerLook>() == null)
            {
                gameObject.AddComponent<CoreDangerLook>();
            }

            // 宝石の見た目と、ダメージの瞬間の警告の輪（どちらも見た目だけ）。
            if (GetComponent<CoreGemLook>() == null)
            {
                gameObject.AddComponent<CoreGemLook>();
            }

            if (GetComponent<CoreHitRings>() == null)
            {
                gameObject.AddComponent<CoreHitRings>();
            }

            // 見た目を3Dモデル（歯）にしているときの、汚れ・ふちの光・ひび（見た目だけ）。
            if (GetComponent<CoreToothLook>() == null && GetComponentInChildren<CoreToothModel>(true) != null)
            {
                gameObject.AddComponent<CoreToothLook>();
            }
        }

        public void TakeDamage(float amount)
        {
            amount *= damageMultiplier;
            if (CurrentHealth <= 0f || amount <= 0f)
            {
                return;
            }

            // コーティングが先に受ける。
            if (Coating > 0f)
            {
                var absorbed = Mathf.Min(Coating, amount);
                SetCoating(Coating - absorbed);
                amount -= absorbed;
                if (amount <= 0f)
                {
                    return;
                }
            }

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (CurrentHealth <= 0f)
            {
                Play(effects?.onDestroyed);
                OnCoreDestroyed?.Invoke();
            }
            else if (effects != null && !DamageEffectReplaced && Time.time >= _nextDamageEffectTime)
            {
                _nextDamageEffectTime = Time.time + effects.damageEffectInterval;
                Play(effects.onDamaged);
            }
        }

        /// <summary>
        /// ネット対戦の Client 用: Host から届いた HP を反映する（2026-10-13。今までコアの HP は Host でしか減らなかった）。
        /// 見た目（汚れ）・HUD・演出は、ふつうにダメージを受けたときと同じく変化を見て各PCで出す。
        /// </summary>
        public void ApplyReplicatedHealth(float current)
        {
            current = Mathf.Clamp(current, 0f, maxHealth);
            if (Mathf.Abs(current - CurrentHealth) < 0.001f)
            {
                return;
            }

            var before = CurrentHealth;
            CurrentHealth = current;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            if (current >= before)
            {
                return;
            }

            if (current <= 0f)
            {
                Play(effects?.onDestroyed);
                OnCoreDestroyed?.Invoke();
            }
            else if (effects != null && !DamageEffectReplaced && Time.time >= _nextDamageEffectTime)
            {
                _nextDamageEffectTime = Time.time + effects.damageEffectInterval;
                Play(effects.onDamaged);
            }
        }

        /// <summary>HP の変化を見て「ピンチ」を出す（どのPCでも、HP が変わったのを見て自分で出す）。</summary>
        private void WatchHealth(float current, float max)
        {
            if (effects == null || max <= 0f)
            {
                return;
            }

            // 壊れた瞬間は「壊れた」演出だけを出す。
            if (effects.loopPinch)
            {
                UpdatePinchLoop(current, max);
            }
            else if (current > 0f && _pinch.Update(1f - current / max, 1f - effects.pinchAt, 0.1f))
            {
                Play(effects.onPinch);
            }

            var healed = _lastHealth >= 0f && current > _lastHealth + 0.0001f && Time.time >= _ignoreHealUntil;
            _lastHealth = current;
            if (!healed)
            {
                return;
            }

            if (Time.time - _lastHealTime > HealStreakGap)
            {
                Play(effects.onHealed);
            }

            _lastHealTime = Time.time;
        }

        // ピンチの間だけ音をくり返す（HP が少し戻るまでは止めない。境目でパタパタしないように）。
        private void UpdatePinchLoop(float current, float max)
        {
            var ratio = current / max;
            var want = current > 0f && ratio < effects.pinchAt + (_pinchSounding ? PinchLoopStopGap : 0f);
            if (want == _pinchSounding)
            {
                return;
            }

            if (!want)
            {
                StopPinchLoop();
                return;
            }

            _pinchSounding = true;
            FortressEffectPlayer.SpawnVfx(effects.onPinch, transform.position, Quaternion.identity);
            _pinchSe = FortressEffectPlayer.PlaySound(effects.onPinch, transform.position);
        }

        private void StopPinchLoop()
        {
            _pinchSounding = false;
            if (_pinchSe != Handle<SeMarker>.Invalid)
            {
                if (Audio.IsBound) Audio.Stop(_pinchSe, 0.3f);
                _pinchSe = Handle<SeMarker>.Invalid;
            }
        }

        private void Update()
        {
            // 試合が終わったら（クリア・時間切れなど、コアが残ったままでも）止める。
            if (_pinchSounding && FortressMatch.InMatch && FortressMatch.HasEnded)
            {
                StopPinchLoop();
            }
        }

        private void OnDisable()
        {
            StopPinchLoop();
        }

        private void Play(FortressEffect effect)
        {
            if (effect != null && !effect.IsEmpty)
            {
                FortressEffectPlayer.PlayOnce(effect, transform.position, Quaternion.identity);
            }
        }
    }
}
