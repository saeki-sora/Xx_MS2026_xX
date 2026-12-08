using System;
using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// 握力を太さ・熱に変換し、自動で360度回転する砲台の本体ロジック。見た目は持たず、状態だけを管理する
    /// （見た目は子オブジェクトの絵と<see cref="LaserBeamVisual"/>などが担当し、後から差し替え可能にする）。
    /// 向きは「このGameObjectの上方向(transform.up)」。レーザーの発射位置は muzzle（未設定なら自分の位置）。
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    public sealed class LaserTurret : MonoBehaviour
    {
        [Tooltip("0-3。GripInputBridgeが返す握力値のプレイヤー番号に対応する。")]
        [Range(0, 3)]
        public int playerIndex;

        [Tooltip("この砲台の太さ・熱・回転・射程などのチューニングデータ。")]
        public LaserTuningConfig tuning;

        [Header("回転")]
        [Tooltip("ONなら自動で回り続ける。OFFなら初期の向きのまま固定。")]
        public bool autoRotate = true;

        [Tooltip("回る向き。砲台ごとに変えられる。")]
        public TurretRotationDirection rotationDirection = TurretRotationDirection.Clockwise;

        [Tooltip("この砲台だけの回転速度の倍率（共有チューニングの回転速度に掛ける）。")]
        [Min(0f)]
        public float rotationSpeedScale = 1f;

        [Header("見た目との接続（絵を差し替えるときの目印）")]
        [Tooltip("レーザーの発射位置。砲身の先端に置いた空のGameObjectを指定する。未設定なら砲台の中心から出る。")]
        public Transform muzzle;

        /// <summary>状態(Idle/Charging/Firing/Overheated)が変化した際に発火する。</summary>
        public event Action<TurretState> OnStateChanged;

        public TurretState State { get; private set; } = TurretState.Idle;

        /// <summary>現在の蓄積熱量。</summary>
        public float Heat { get; private set; }

        /// <summary>0-1に正規化した熱量。UI表示（熱ゲージ）に使う。</summary>
        public float HeatRatio01 => tuning != null && tuning.overheatThreshold > 0f
            ? Mathf.Clamp01(Heat / tuning.overheatThreshold)
            : 0f;

        public float CurrentThickness01 { get; private set; }
        public float CurrentThicknessMeters { get; private set; }
        public bool IsFiring => State == TurretState.Firing;

        /// <summary>チャージの進み具合(0-1)。発射中は常に1。UI表示（チャージゲージ）に使う。</summary>
        public float ChargeProgress01 { get; private set; }

        /// <summary>現在の回転速度の倍率（射出中の強さなどで下がる）。滑らかに追従した後の値。</summary>
        public float CurrentRotationMultiplier { get; private set; } = 1f;

        /// <summary>現在の回転速度(度/秒)。</summary>
        public float CurrentRotationSpeed { get; private set; }

        /// <summary>レーザーの発射位置（ワールド座標）。</summary>
        public Vector3 MuzzlePosition => muzzle != null ? muzzle.position : transform.position;

        /// <summary>砲台が向いている方向（ワールド座標の単位ベクトル）。</summary>
        public Vector2 AimDirection => transform.up;

        /// <summary>砲台の向き。0度で真上、反時計回りが正。</summary>
        public float AimAngleDegrees => transform.eulerAngles.z;

        /// <summary>
        /// 握力の入力元の差し替え口。nullならGripInputBridgeを直接読む(オフライン)。
        /// ネット対戦のHostではTurretNetworkHubが自分を設定し、他プレイヤーの握力をClientから届いた値で返す。
        /// </summary>
        public ITurretGripSource GripSourceOverride { get; set; }

        /// <summary>
        /// true の間、全部の砲台が「握っていない」扱いになり、回転も止まる（ウェーブの合間＝歯みがきタイムなど。2026-10-24）。
        /// 撃てないので熱は冷える。全員のPCで同じ値にする（Host の砲台の状態が Client に届くので、Client で外れていても見た目は合う）。
        /// </summary>
        public static bool InputLocked { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInputLock()
        {
            InputLocked = false;
        }

        /// <summary>
        /// true の間、この砲台は回らず、握っていても熱が上がらない（スキルのカットイン中、スキル本体が始まるのを待っている間。2026-11-02）。
        /// 撃っている状態（Firing）や太さはそのまま。スキル欄（MS2026.Skills.PlayerSkillSlot）が各PCで入れる。
        /// Host の砲台が止まれば Client にも届くが、Client でも自分で止めて、届くまでの遅れの間に回って見えないようにする。
        /// </summary>
        public bool HoldForSkill { get; set; }

        /// <summary>
        /// 入っている間は 360 度回らず、決まった扇形の中を行ったり来たりする（ボス戦。2026-11-15 ユーザー決定「右向きの扇形を往復」）。
        /// 回る速さは今までと同じ（太く撃つほど遅くなる）。全員のPCで同じ値を入れる（Client の見た目は Host の向きに追いつく）。
        /// </summary>
        public TurretSweep Sweep
        {
            get => _sweep;
            set
            {
                if (!_sweep.enabled && value.enabled)
                {
                    _sweepSign = 1f;
                }

                _sweep = value;
            }
        }

        private TurretSweep _sweep;
        private float _sweepSign = 1f;
        private float _signedSpeed;

        /// <summary>
        /// trueの間は自分で計算せず、<see cref="ApplySnapshot"/>で受け取った状態をそのまま見せる(ネット対戦のClient側)。
        /// </summary>
        public bool IsReplica { get; private set; }

        // 受け取った向きへ追いつく速さ(大きいほど素早く補正する)。値が届く間隔(既定30Hz)より十分速くしておく。
        private const float ReplicaAngleCorrection = 12f;

        private float _silenceRemaining;
        private float _heatAtOverheat;
        private float _overheatFreeze;
        private float _chargeTimer;
        private bool _hasChargedThisGrip;
        private float _lastGrip01; // 回転の速さを決めるための、今の握力（弱く握っている間は速く回る）

        private bool _hasReplicaPose;
        private float _replicaTargetAngle;
        private float _replicaSignedSpeed;

        /// <summary>レプリカ表示を始める。以後は<see cref="ApplySnapshot"/>で届いた状態だけを見せる。</summary>
        public void BeginReplica()
        {
            IsReplica = true;
            _hasReplicaPose = false;
        }

        /// <summary>レプリカ表示をやめ、自分で計算する通常動作に戻す(切断時など)。</summary>
        public void EndReplica()
        {
            IsReplica = false;
            _silenceRemaining = State == TurretState.Overheated && tuning != null ? tuning.overheatSilenceDuration : 0f;
            _heatAtOverheat = Heat;
            _chargeTimer = 0f;
            _hasChargedThisGrip = false;
        }

        /// <summary>今の状態を<see cref="TurretSnapshot"/>にまとめる(Hostが配信する値)。</summary>
        public TurretSnapshot CaptureSnapshot()
        {
            var sign = rotationDirection == TurretRotationDirection.Clockwise ? -1f : 1f;
            if (_sweep.enabled)
            {
                sign = CurrentRotationSpeed > 1e-4f ? Mathf.Sign(_signedSpeed) : sign;
            }

            return new TurretSnapshot
            {
                State = (byte)State,
                Heat = Heat,
                Thickness01 = CurrentThickness01,
                ThicknessMeters = CurrentThicknessMeters,
                ChargeProgress01 = ChargeProgress01,
                AngleDegrees = transform.eulerAngles.z,
                SignedRotationSpeed = sign * CurrentRotationSpeed
            };
        }

        /// <summary>Hostから届いた状態を反映する(レプリカ表示中のみ意味がある)。状態が変わればOnStateChangedも発火する。</summary>
        public void ApplySnapshot(in TurretSnapshot snapshot)
        {
            Heat = snapshot.Heat;
            CurrentThickness01 = snapshot.Thickness01;
            CurrentThicknessMeters = snapshot.ThicknessMeters;
            ChargeProgress01 = snapshot.ChargeProgress01;
            CurrentRotationSpeed = Mathf.Abs(snapshot.SignedRotationSpeed);

            var baseSpeed = tuning != null ? tuning.rotationSpeedDegPerSec * rotationSpeedScale : 0f;
            CurrentRotationMultiplier = baseSpeed > 0f ? CurrentRotationSpeed / baseSpeed : 0f;

            _replicaSignedSpeed = snapshot.SignedRotationSpeed;
            _replicaTargetAngle = snapshot.AngleDegrees;
            if (!_hasReplicaPose)
            {
                // 最初の1回は補間せずに合わせる(初期の向きが大きくずれていても一瞬で揃える)。
                transform.Rotate(0f, 0f, Mathf.DeltaAngle(transform.eulerAngles.z, _replicaTargetAngle));
                _hasReplicaPose = true;
            }

            SetState((TurretState)snapshot.State);
        }

        private void Awake()
        {
            // 演出（発射口・着弾点・群衆ヒット）を鳴らす係。シーンに手で付けなくても動くよう、無ければここで付ける。
            if (GetComponent<LaserTurretEffects>() == null)
            {
                gameObject.AddComponent<LaserTurretEffects>();
            }

            // 歯磨き粉ビームの見た目（表面の流れ）を動かす係も同じく自動で付ける。
            if (GetComponent<LaserTurretLook>() == null)
            {
                gameObject.AddComponent<LaserTurretLook>();
            }

            // ビームがまわりを照らす光と、砲台の下の影も同じく自動で付ける。
            if (GetComponent<LaserBeamLight>() == null)
            {
                gameObject.AddComponent<LaserBeamLight>();
            }

            if (GetComponent<GroundContactShadow>() == null)
            {
                gameObject.AddComponent<GroundContactShadow>();
            }
        }

        private void Update()
        {
            if (FortressMatch.NewResultEnded)
            {
                CurrentThickness01 = 0f;
                CurrentThicknessMeters = 0f;
                ChargeProgress01 = 0f;
                SetState(TurretState.Idle);
                return;
            }
            if (IsReplica)
            {
                TickReplica(Time.deltaTime);
                return;
            }

            if (tuning == null)
            {
                return;
            }

            var dt = Time.deltaTime;

            if (State == TurretState.Overheated)
            {
                TickOverheated(dt);
            }
            else
            {
                UpdateGripState(dt);
            }

            UpdateRotation(dt);
        }

        /// <summary>
        /// このプレイヤーの今の握り（<see cref="InputLocked"/> に関係なく、入力元そのままの値）。
        /// ボスの「全員で握れ！」のように、撃たずに握りだけを使うときに読む（Host では Client から届いた値）。
        /// </summary>
        /// <summary>
        /// 熱をこの割合（オーバーヒートする熱に対して 0〜1）まで下げる。ボス戦の綱引きの前触れで使う（2026-11-30）。
        /// Host・オフラインだけ（Client は届く熱を写す）。オーバーヒートで止まっている間は触らない（止まっている間に熱は 0 へ戻る）。
        /// </summary>
        public void CoolTo01(float heat01)
        {
            if (IsReplica || tuning == null || State == TurretState.Overheated)
            {
                return;
            }

            Heat = Mathf.Min(Heat, tuning.overheatThreshold * Mathf.Clamp01(heat01));
        }

        /// <summary>試し用（要塞デザイナーの「焼けを試す」ボタン）。熱をこの割合にする。Host・オフラインだけ。オーバーヒート中は触らない。</summary>
        public void DebugSetHeat01(float heat01)
        {
            if (IsReplica || tuning == null || State == TurretState.Overheated)
            {
                return;
            }

            Heat = tuning.overheatThreshold * Mathf.Clamp01(heat01);
        }

        /// <summary>試し用（要塞デザイナーの「焼けを試す」ボタン）。今すぐオーバーヒートさせる。Host・オフラインだけ。</summary>
        public void DebugOverheat()
        {
            if (IsReplica || tuning == null || State == TurretState.Overheated)
            {
                return;
            }

            Heat = tuning.overheatThreshold;
            EnterOverheated();
        }

        public void ReadGrip(out bool isGripping, out float grip)
        {
            if (GripSourceOverride != null)
            {
                GripSourceOverride.GetGrip(playerIndex, out isGripping, out grip);
                return;
            }

            var provider = global::MS2026.GripInputBridge.GripInputBridge.Provider;
            isGripping = provider.IsGripping(playerIndex);
            grip = provider.GetGripValue(playerIndex);
        }

        private void UpdateGripState(float dt)
        {
            ReadGrip(out var isGripping, out var grip);

            if (InputLocked)
            {
                isGripping = false;
                grip = 0f;
            }

            _lastGrip01 = grip;

            if (!isGripping)
            {
                Heat = Mathf.Max(0f, Heat - tuning.heatCoolingPerSecond * dt);
                CurrentThickness01 = 0f;
                CurrentThicknessMeters = 0f;
                ChargeProgress01 = 0f;
                _chargeTimer = 0f;
                _hasChargedThisGrip = false;
                SetState(TurretState.Idle);
                return;
            }

            var chargeRequired = tuning.chargeToFireEnabled && tuning.chargeToFireSeconds > 0f;
            if (!chargeRequired)
            {
                // チャージ発射がOFFなら、握った瞬間から発射する（握力に応じて太さが変わる）。
                _hasChargedThisGrip = true;
            }
            else if (!_hasChargedThisGrip)
            {
                _chargeTimer = grip >= tuning.chargeGripThreshold01 ? _chargeTimer + dt : 0f;
                ChargeProgress01 = tuning.chargeToFireSeconds > 0f
                    ? Mathf.Clamp01(_chargeTimer / tuning.chargeToFireSeconds)
                    : 1f;

                if (_chargeTimer >= tuning.chargeToFireSeconds)
                {
                    _hasChargedThisGrip = true;
                }
            }

            if (_hasChargedThisGrip)
            {
                ChargeProgress01 = 1f;
                if (!HoldForSkill)
                {
                    var power = tuning.EvaluatePower01(grip); // 最大出力の握力（fullPowerGrip01）で熱も最大
                    Heat += power * power * tuning.heatGainPerSecond * dt;
                }

                CurrentThickness01 = tuning.EvaluateThickness01(grip);
                CurrentThicknessMeters = tuning.EvaluateThicknessMeters(grip);
                SetState(TurretState.Firing);
            }
            else
            {
                CurrentThickness01 = 0f;
                CurrentThicknessMeters = 0f;
                SetState(TurretState.Charging);
            }

            if (Heat >= tuning.overheatThreshold)
            {
                EnterOverheated();
            }
        }

        /// <summary>状態と、射出中のレーザーの強さに応じた倍率へ滑らかに追従しながら、砲台を回転させる。</summary>
        private void UpdateRotation(float dt)
        {
            if (HoldForSkill)
            {
                // スキルのカットイン中はその場でぴたっと止める（なめらかに止めると、止まるまでに少し回ってしまう）。
                CurrentRotationMultiplier = 0f;
                CurrentRotationSpeed = 0f;
                return;
            }

            if (_overheatFreeze > 0f)
            {
                // オーバーヒートした瞬間、この砲台だけ少しの間ぴたっと止める（2026-12-04 案1「白く光って止まってからボフッ」）。
                // 倍率はそのまま残すので、止めが終わると前の速さからなめらかに回り出す。Client には回転速度 0 が届くので一緒に止まる。
                _overheatFreeze -= dt;
                CurrentRotationSpeed = 0f;
                _signedSpeed = 0f;
                return;
            }

            var targetMultiplier = autoRotate && !InputLocked ? ResolveTargetRotationMultiplier() : 0f;
            var blend = tuning.rotationResponse <= 0f ? 1f : 1f - Mathf.Exp(-tuning.rotationResponse * dt);
            CurrentRotationMultiplier = Mathf.Lerp(CurrentRotationMultiplier, targetMultiplier, blend);
            CurrentRotationSpeed = tuning.rotationSpeedDegPerSec * rotationSpeedScale * CurrentRotationMultiplier;

            if (_sweep.enabled)
            {
                CurrentRotationSpeed = _sweep.fixedDegreesPerSecond > 0f
                    ? _sweep.fixedDegreesPerSecond
                    : CurrentRotationSpeed * Mathf.Max(0f, _sweep.speedMultiplier);
                RotateInSweep(dt);
                return;
            }

            // Unityの回転は反時計回りが正。時計回りは負の向きに回す。
            var sign = rotationDirection == TurretRotationDirection.Clockwise ? -1f : 1f;
            _signedSpeed = sign * CurrentRotationSpeed;
            transform.Rotate(0f, 0f, _signedSpeed * dt);
        }

        // 扇形の端で向きを変えて往復する。扇形の外にいる（入った直前）なら、近い端へ向かって回り込む。
        private void RotateInSweep(float dt)
        {
            var half = Mathf.Max(0f, _sweep.halfAngleDegrees);
            var offset = Mathf.DeltaAngle(_sweep.centerDegrees, transform.eulerAngles.z);
            var step = CurrentRotationSpeed * dt;
            float next;
            if (Mathf.Abs(offset) > half + 0.01f)
            {
                _sweepSign = offset > 0f ? -1f : 1f;
                next = Mathf.MoveTowards(offset, offset > 0f ? half : -half, Mathf.Max(step, 0f));
            }
            else
            {
                next = offset + _sweepSign * step;
                if (next >= half)
                {
                    next = half - (next - half);
                    _sweepSign = -1f;
                }
                else if (next <= -half)
                {
                    next = -half + (-half - next);
                    _sweepSign = 1f;
                }

                next = Mathf.Clamp(next, -half, half);
            }

            _signedSpeed = _sweepSign * CurrentRotationSpeed;
            var euler = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(euler.x, euler.y, _sweep.centerDegrees + next);
        }

        /// <summary>
        /// 次の値が届くまでは最後に届いた回転速度で回し続け、届いた向きとのズレは滑らかに詰める
        /// (値は30Hz程度でしか届かないため、そのまま当てはめるとカクつく)。
        /// </summary>
        private void TickReplica(float dt)
        {
            if (!_hasReplicaPose || HoldForSkill)
            {
                // カットイン中は止めておく（Host から「止まった」が届くまでの間も回らないように）。終われば届いた向きへ追いつく。
                return;
            }

            _replicaTargetAngle += _replicaSignedSpeed * dt;
            var predicted = transform.eulerAngles.z + _replicaSignedSpeed * dt;
            var correction = Mathf.DeltaAngle(predicted, _replicaTargetAngle) * (1f - Mathf.Exp(-ReplicaAngleCorrection * dt));
            transform.Rotate(0f, 0f, _replicaSignedSpeed * dt + correction);
        }

        private float ResolveTargetRotationMultiplier()
        {
            switch (State)
            {
                case TurretState.Firing:
                    return tuning.EvaluateFiringRotationMultiplier(CurrentThickness01, _lastGrip01);
                case TurretState.Charging:
                    return tuning.chargingRotationMultiplier;
                case TurretState.Overheated:
                    return tuning.overheatedRotationMultiplier;
                default:
                    return 1f;
            }
        }

        // オーバーヒートで止まっている間は、止まる時間が終わるまでに熱が0まで下がるようにする（2026-11-27）。
        // 前はふだんの冷え方（毎秒 heatCoolingPerSecond）だけだったので、3秒止まっても熱は 100%→82% にしか下がらず、
        // 握ったまま待つと戻った直後の約2秒でまたオーバーヒートしていた（「冷めたのにオーバーヒート直前」に見えるバグ）。
        private void TickOverheated(float dt)
        {
            _silenceRemaining -= dt;
            var duration = tuning.overheatSilenceDuration;
            var linear = duration > 0f ? _heatAtOverheat * Mathf.Clamp01(_silenceRemaining / duration) : 0f;
            Heat = Mathf.Max(0f, Mathf.Min(Heat - tuning.heatCoolingPerSecond * dt, linear));
            CurrentThickness01 = 0f;
            CurrentThicknessMeters = 0f;

            if (_silenceRemaining <= 0f)
            {
                Heat = 0f;
                SetState(TurretState.Idle);
            }
        }

        private void EnterOverheated()
        {
            _heatAtOverheat = Heat;
            _silenceRemaining = tuning.overheatSilenceDuration;
            _overheatFreeze = LaserHeatLookMath.FreezeSeconds(tuning.heatLook);
            CurrentThickness01 = 0f;
            CurrentThicknessMeters = 0f;
            ChargeProgress01 = 0f;
            _chargeTimer = 0f;
            _hasChargedThisGrip = false;
            SetState(TurretState.Overheated);
        }

        private void SetState(TurretState next)
        {
            if (State == next)
            {
                return;
            }

            State = next;
            OnStateChanged?.Invoke(State);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = FortressColors.PlayerColor(playerIndex);
            var origin = MuzzlePosition;
            Gizmos.DrawWireSphere(transform.position, 0.3f);
            var range = tuning != null ? tuning.range : 5f;
            Gizmos.DrawLine(origin, origin + transform.up * range);
        }
    }
}
