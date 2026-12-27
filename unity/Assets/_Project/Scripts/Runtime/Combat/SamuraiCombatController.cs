using InkBlade.Arena;
using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Enemy;
using InkBlade.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InkBlade.Combat
{
    public sealed class SamuraiCombatController : MonoBehaviour
    {
        private const float DeathblowRange = 4.6f;
        private const float MinCombatSeparation = 1.42f;
        private const float IssenDashWhiteoutDuration = 0.30f;
        private const float IssenDashWhiteoutPeak = 0.92f;
        private const float IssenBurstWhiteoutDuration = 0.20f;
        private const float IssenBurstWhiteoutPeak = 0.72f;
        private static readonly int InkIssenWhiteoutId = Shader.PropertyToID("_InkIssenWhiteout");

        [Header("References")]
        [SerializeField] private SamuraiMotor motor;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private LockOnController lockOnController;
        [SerializeField] private OverShoulderCameraRig cameraRig;
        [SerializeField] private WhiteboxBladeAnimator bladeAnimator;
        [SerializeField] private BladeHitDetector hitDetector;
        [SerializeField] private CombatAudioSynth audioSynth;
        [SerializeField] private RoninEnemy roninEnemy;

        [Header("Stage 2 Move Data Assets")]
        [SerializeField] private MoveDataSO light1Move;
        [SerializeField] private MoveDataSO light2Move;
        [SerializeField] private MoveDataSO light3Move;
        [SerializeField] private MoveDataSO iaiChargeMove;
        [SerializeField] private MoveDataSO iaiDrawSlashMove;

        [Header("Stage 3 Move Data Assets")]
        [SerializeField] private MoveDataSO goldenCounterMove;
        [SerializeField] private MoveDataSO talismanDashMove;
        [SerializeField] private MoveDataSO mikiriCounterMove;
        [SerializeField] private MoveDataSO headStompCounterMove;
        [SerializeField] private MoveDataSO deathblowIssenMove;

        private readonly CombatVitalStats _playerVitals = CombatVitalStats.CreatePlayer();
        private CombatStateMachine _fsm;
        private Vector3 _lockedAttackDirection = Vector3.forward;
        private Vector3 _spawnPos;
        private Quaternion _spawnRot;
        private int _lastProcessedEnemyHitId = -1;
        private float _playerAutoResetTimer;
        private float _issenWhiteoutDuration = IssenDashWhiteoutDuration;
        private float _issenWhiteoutPeak = IssenDashWhiteoutPeak;

        public CombatVitalStats PlayerVitals => _playerVitals;
        public RoninEnemy Ronin => roninEnemy;
        public string CurrentMoveName => _fsm != null ? _fsm.CurrentMove.ToString() : "None";
        public string CurrentPhaseName => _fsm != null ? _fsm.CurrentPhase.ToString() : "None";
        public int ChargeFrames => _fsm != null ? _fsm.ChargeFrames : 0;
        public bool IsIaiFullCharged => _fsm != null && _fsm.IsIaiFullCharged;
        public bool IsInGoldenCounterWindow => _fsm != null && _fsm.IsInGoldenCounterWindow;
        public int HitstopFrames => motor != null ? motor.CurrentHitstopFrames : 0;
        public float IssenFlashRemaining { get; private set; }
        public string LastCombatEvent { get; private set; } = "-";

        public bool CanExecuteDeathblow
        {
            get
            {
                if (roninEnemy == null || !roninEnemy.IsPostureBroken || roninEnemy.IsDead)
                {
                    return false;
                }
                var flat = roninEnemy.transform.position - transform.position;
                flat.y = 0f;
                return flat.magnitude <= DeathblowRange;
            }
        }

        public void Configure(
            SamuraiMotor targetMotor,
            PlayerInputReader reader,
            LockOnController lockCtrl,
            OverShoulderCameraRig camRig,
            WhiteboxBladeAnimator animator,
            BladeHitDetector detector,
            CombatAudioSynth synth,
            MoveDataSO l1,
            MoveDataSO l2,
            MoveDataSO l3,
            MoveDataSO iaiCharge,
            MoveDataSO iaiDraw,
            MoveDataSO goldenCounter = null,
            MoveDataSO talismanDash = null,
            MoveDataSO mikiriCounter = null,
            MoveDataSO headStompCounter = null,
            MoveDataSO deathblowIssen = null,
            RoninEnemy ronin = null)
        {
            motor = targetMotor;
            inputReader = reader;
            lockOnController = lockCtrl;
            cameraRig = camRig;
            bladeAnimator = animator;
            hitDetector = detector;
            audioSynth = synth;
            light1Move = l1;
            light2Move = l2;
            light3Move = l3;
            iaiChargeMove = iaiCharge;
            iaiDrawSlashMove = iaiDraw;
            goldenCounterMove = goldenCounter;
            talismanDashMove = talismanDash;
            mikiriCounterMove = mikiriCounter;
            headStompCounterMove = headStompCounter;
            deathblowIssenMove = deathblowIssen;
            roninEnemy = ronin;
        }

        public bool HasAllMoveAssets()
        {
            return light1Move != null &&
                   light2Move != null &&
                   light3Move != null &&
                   iaiChargeMove != null &&
                   iaiDrawSlashMove != null;
        }

        public bool HasAllStage3MoveAssets()
        {
            return HasAllMoveAssets() &&
                   goldenCounterMove != null &&
                   talismanDashMove != null &&
                   mikiriCounterMove != null &&
                   headStompCounterMove != null &&
                   deathblowIssenMove != null;
        }

        private void Awake()
        {
            if (motor == null) motor = GetComponent<SamuraiMotor>();
            if (inputReader == null) inputReader = GetComponent<PlayerInputReader>();
            if (lockOnController == null) lockOnController = GetComponent<LockOnController>();
            if (cameraRig == null) cameraRig = FindObjectOfType<OverShoulderCameraRig>();
            if (bladeAnimator == null) bladeAnimator = GetComponent<WhiteboxBladeAnimator>();
            if (hitDetector == null) hitDetector = GetComponent<BladeHitDetector>();
            if (audioSynth == null) audioSynth = GetComponent<CombatAudioSynth>();
            if (roninEnemy == null) roninEnemy = FindObjectOfType<RoninEnemy>();

            _spawnPos = transform.position;
            _spawnRot = transform.rotation;

            roninEnemy?.BindFeedback(audioSynth, cameraRig);

            if (HasAllStage3MoveAssets())
            {
                _fsm = new CombatStateMachine(
                    light1Move.ToSpec(),
                    light2Move.ToSpec(),
                    light3Move.ToSpec(),
                    iaiChargeMove.ToSpec(),
                    iaiDrawSlashMove.ToSpec(),
                    goldenCounterMove.ToSpec(),
                    talismanDashMove.ToSpec(),
                    mikiriCounterMove.ToSpec(),
                    headStompCounterMove.ToSpec(),
                    deathblowIssenMove.ToSpec());
            }
            else if (HasAllMoveAssets())
            {
                _fsm = new CombatStateMachine(
                    light1Move.ToSpec(),
                    light2Move.ToSpec(),
                    light3Move.ToSpec(),
                    iaiChargeMove.ToSpec(),
                    iaiDrawSlashMove.ToSpec());
            }
            else
            {
                _fsm = CombatStateMachine.CreateDefault();
            }

            _fsm.OnMoveStarted += HandleMoveStarted;
            _fsm.OnIaiChargeFull += HandleIaiChargeFull;
            _fsm.OnActiveWindowStarted += HandleActiveWindowStarted;
            _fsm.OnDashCancelRequested += HandleDashCancelRequested;
            _fsm.OnDeflectWindowOpened += HandleDeflectWindowOpened;
            _fsm.OnTalismanConsumedQi += HandleTalismanConsumedQi;
            _fsm.OnIssenSheathClick += HandleIssenSheathClick;
            _fsm.OnIssenDelayedBurst += HandleIssenDelayedBurst;
        }

        private void OnEnable()
        {
            if (motor != null)
            {
                motor.OnCombatLogicTick += HandleCombatLogicTick;
            }
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(InkIssenWhiteoutId, 0f);
            if (motor != null)
            {
                motor.OnCombatLogicTick -= HandleCombatLogicTick;
                motor.SetCombatMotionOverride(false, Vector3.zero, Vector3.zero);
            }
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(InkIssenWhiteoutId, 0f);
            if (_fsm != null)
            {
                _fsm.OnMoveStarted -= HandleMoveStarted;
                _fsm.OnIaiChargeFull -= HandleIaiChargeFull;
                _fsm.OnActiveWindowStarted -= HandleActiveWindowStarted;
                _fsm.OnDashCancelRequested -= HandleDashCancelRequested;
                _fsm.OnDeflectWindowOpened -= HandleDeflectWindowOpened;
                _fsm.OnTalismanConsumedQi -= HandleTalismanConsumedQi;
                _fsm.OnIssenSheathClick -= HandleIssenSheathClick;
                _fsm.OnIssenDelayedBurst -= HandleIssenDelayedBurst;
            }
        }

        private void Update()
        {
            if (IssenFlashRemaining > 0f)
            {
                IssenFlashRemaining = Mathf.Max(0f, IssenFlashRemaining - Time.unscaledDeltaTime);
            }

            float whiteout = 0f;
            if (IssenFlashRemaining > 0f)
            {
                var norm = Mathf.Clamp01(IssenFlashRemaining / Mathf.Max(0.01f, _issenWhiteoutDuration));
                // Hold near peak briefly at strike start, then ease out smoothly.
                whiteout = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, norm * 1.4f)) * _issenWhiteoutPeak;
            }
            Shader.SetGlobalFloat(InkIssenWhiteoutId, whiteout);

            if (Keyboard.current != null)
            {
                if (Keyboard.current.rKey.wasPressedThisFrame)
                {
                    SliceableBamboo.ResetAll();
                }

                if (Keyboard.current.tKey.wasPressedThisFrame)
                {
                    ResetDuel();
                }

                if (Keyboard.current.pKey.wasPressedThisFrame && roninEnemy != null)
                {
                    roninEnemy.IsAiPaused = !roninEnemy.IsAiPaused;
                    LastCombatEvent = roninEnemy.IsAiPaused ? "Ronin AI Paused" : "Ronin AI Resumed";
                }
            }

            if (_playerVitals.IsDead)
            {
                _playerAutoResetTimer += Time.deltaTime;
                if (_playerAutoResetTimer >= 2.5f)
                {
                    ResetDuel();
                }
            }

            var inHitstop = motor != null && motor.CurrentHitstopFrames > 0;
            roninEnemy?.SetHitstop(inHitstop);

            if (_fsm != null && bladeAnimator != null)
            {
                var phaseTotal = GetCurrentPhaseTotalFrames();
                var guarding = motor != null && motor.IsDeflectHeld && !_fsm.IsBusy && !_playerVitals.IsDead;
                bladeAnimator.SetLocomotionState(
                    motor != null ? motor.LocalMoveSpeedNormalized : Vector2.zero,
                    motor == null || motor.IsGrounded,
                    motor != null && motor.IsDashing,
                    motor != null && motor.IsLockedOn,
                    _playerVitals.IsDead,
                    _fsm.PlayerStaggerFrames > 0);
                bladeAnimator.SetCombatPose(
                    _fsm.CurrentMove,
                    _fsm.CurrentPhase,
                    _fsm.PhaseFrame,
                    phaseTotal,
                    _fsm.CurrentMove == MoveId.Iai_Charge ? _fsm.IsIaiFullCharged : _fsm.ActiveMoveWasFullCharged,
                    inHitstop,
                    guarding);
            }
        }

        public void ResetDuel()
        {
            _playerVitals.ResetToFull(1);
            _playerAutoResetTimer = 0f;
            _fsm?.ResetAll();
            _lastProcessedEnemyHitId = -1;
            IssenFlashRemaining = 0f;
            Shader.SetGlobalFloat(InkIssenWhiteoutId, 0f);
            LastCombatEvent = "Duel Reset";
            motor?.ResetForDuel(_spawnPos, _spawnRot);
            roninEnemy?.SetHitstop(false);
            roninEnemy?.ResetForDuel();
            SliceableBamboo.ResetAll();
            hitDetector?.ResetSweep();
        }

        private void HandleCombatLogicTick(int currentFrame, bool allowPlayerAction)
        {
            _playerVitals.Tick(currentFrame, out _);
            roninEnemy?.TickFromCombatClock(currentFrame, transform.position);

            if (_playerVitals.IsDead)
            {
                _fsm.ForceIdle();
                hitDetector?.ResetSweep();
                motor.SetCombatMotionOverride(true, Vector3.zero, _lockedAttackDirection);
                return;
            }

            if (allowPlayerAction)
            {
                TryInterceptPerilousCounter(currentFrame);

                var canUseTalisman = _playerVitals.CurrentQi >= 1;
                _fsm.Tick(currentFrame, motor.InputBuffer, motor.IsAttackHeld, CanExecuteDeathblow, canUseTalisman);

                if (_fsm.IsBusy)
                {
                    var speed = _fsm.GetCurrentForwardSpeed();
                    if (_fsm.CurrentMove != MoveId.Deathblow_Issen && speed > 0f)
                    {
                        speed = ClampSpeedToMinSeparation(speed);
                    }
                    var velocity = _lockedAttackDirection * speed;
                    motor.SetCombatMotionOverride(true, velocity, _lockedAttackDirection);

                    if (_fsm.IsInActiveHitWindow)
                    {
                        hitDetector?.DetectHits(_fsm, motor, audioSynth, cameraRig, out _, out _);
                    }
                    else
                    {
                        hitDetector?.ResetSweep();
                    }
                }
                else
                {
                    motor.SetCombatMotionOverride(false, Vector3.zero, Vector3.zero);
                    hitDetector?.ResetSweep();
                }
            }
            else
            {
                _fsm.TickPassiveTimers();
                motor.SetCombatMotionOverride(false, Vector3.zero, Vector3.zero);
                hitDetector?.ResetSweep();
            }

            EvaluateIncomingRoninAttack();
        }

        private void TryInterceptPerilousCounter(int currentFrame)
        {
            if (roninEnemy == null || roninEnemy.IsDead || roninEnemy.IsPostureBroken || roninEnemy.IsFrozenForDeathblow)
            {
                return;
            }

            var rFsm = roninEnemy.StateMachine;
            if (!rFsm.IsCounterablePerilousWindow)
            {
                return;
            }

            var flat = roninEnemy.transform.position - transform.position;
            flat.y = 0f;
            var dist = flat.magnitude;

            var dashPressed = motor.InputBuffer.HasBuffered(CombatAction.Dash, currentFrame);
            var jumpPressed = motor.InputBuffer.HasBuffered(CombatAction.Jump, currentFrame);
            var isAirborne = motor.IsAirborne || transform.position.y > 0.25f;

            var res = CombatResolver.ResolvePerilousCounter(
                rFsm.CurrentAttackKind,
                true,
                dashPressed,
                jumpPressed,
                isAirborne,
                dist);

            if (res.Outcome == PerilousCounterOutcome.Mikiri)
            {
                motor.InputBuffer.TryConsume(CombatAction.Dash, currentFrame);
                if (_fsm.TryTriggerMikiri())
                {
                    _lastProcessedEnemyHitId = rFsm.CurrentHitId;
                    roninEnemy.ReceivePerilousCounter(res);
                    _playerVitals.AddQi(res.PlayerQiGain);
                    motor.TriggerHitstop(res.HitstopFrames);
                    audioSynth?.PlayMikiriStomp();
                    bladeAnimator?.TriggerDeflectSpark(playUpperDeflectImpact: false);
                    cameraRig?.TriggerShake(0.11f, 0.14f);
                    LastCombatEvent = "MIKIRI!";
                }
            }
            else if (res.Outcome == PerilousCounterOutcome.HeadStomp)
            {
                motor.InputBuffer.TryConsume(CombatAction.Jump, currentFrame);
                if (_fsm.TryTriggerHeadStomp())
                {
                    _lastProcessedEnemyHitId = rFsm.CurrentHitId;
                    roninEnemy.ReceivePerilousCounter(res);
                    motor.TriggerVerticalBounce(1.5f);
                    _playerVitals.AddQi(res.PlayerQiGain);
                    motor.TriggerHitstop(res.HitstopFrames);
                    audioSynth?.PlayMikiriStomp();
                    cameraRig?.TriggerShake(0.10f, 0.12f);
                    LastCombatEvent = "HEAD STOMP!";
                }
            }
        }

        private void EvaluateIncomingRoninAttack()
        {
            if (roninEnemy == null || roninEnemy.IsDead || roninEnemy.IsFrozenForDeathblow)
            {
                return;
            }

            if (!roninEnemy.TryGetActiveAttackHit(out var hit) || hit.HitId == _lastProcessedEnemyHitId)
            {
                return;
            }

            var toPlayer = transform.position - roninEnemy.transform.position;
            toPlayer.y = 0f;
            var dist = toPlayer.magnitude;
            if (dist > hit.Reach)
            {
                return;
            }

            var enemyForward = roninEnemy.transform.forward;
            enemyForward.y = 0f;
            if (dist > 0.35f && enemyForward.sqrMagnitude > 1e-4f)
            {
                var angle = Vector3.Angle(enemyForward.normalized, toPlayer.normalized);
                if (angle > hit.HalfAngleDeg)
                {
                    return;
                }
            }

            _lastProcessedEnemyHitId = hit.HitId;
            var isAirborne = motor.IsAirborne || transform.position.y > 0.45f;
            var isInvulnerable = _fsm.IsInvulnerable || (motor != null && motor.IsDashInvulnerable);
            var res = CombatResolver.ResolveIncomingEnemyHit(
                hit.AttackKind,
                hit.HpDamage,
                hit.PostureDamage,
                _fsm.IsInPerfectDeflectWindow,
                motor.IsDeflectHeld,
                isAirborne,
                isInvulnerable);

            switch (res.Outcome)
            {
                case DefenseOutcome.PerfectDeflect:
                    _fsm.NotifyDeflectSuccess();
                    roninEnemy.ReceiveDeflectResult(res);
                    _playerVitals.AddQi(res.PlayerQiGain);
                    motor.TriggerHitstop(res.HitstopFrames);
                    audioSynth?.PlayDeflectClang();
                    bladeAnimator?.TriggerDeflectSpark();
                    cameraRig?.TriggerShake(0.08f, 0.10f);
                    LastCombatEvent = "DEFLECT!";
                    break;
                case DefenseOutcome.GuardBlock:
                    _playerVitals.AddInternalInjury(res.PlayerInternalInjury);
                    var guardBroken = _playerVitals.AddPostureDamage(res.PlayerPostureDamage);
                    if (guardBroken) _fsm.ApplyPlayerStagger(24);
                    motor.TriggerHitstop(res.HitstopFrames);
                    audioSynth?.PlayBlockThud();
                    cameraRig?.TriggerShake(0.05f, 0.08f);
                    LastCombatEvent = guardBroken ? "GUARD BROKEN" : "BLOCK";
                    break;
                case DefenseOutcome.PlayerHit:
                    _playerVitals.AddHpDamage(res.PlayerHpDamage);
                    _playerVitals.AddPostureDamage(res.PlayerPostureDamage);
                    _fsm.ApplyPlayerStagger(res.PlayerStaggerFrames);
                    motor.TriggerHitstop(res.HitstopFrames);
                    audioSynth?.PlayDummyHit(true);
                    cameraRig?.TriggerShake(0.11f, 0.14f);
                    LastCombatEvent = _playerVitals.IsDead ? "DEFEATED" : "HIT";
                    break;
                case DefenseOutcome.AvoidedByJump:
                    LastCombatEvent = "JUMPED SWEEP";
                    break;
            }
        }

        private void HandleMoveStarted(MoveId move, bool isFullCharged)
        {
            _lockedAttackDirection = ResolveAttackFacingDirection();
            if (move != MoveId.Iai_Charge && move != MoveId.None)
            {
                hitDetector?.MarkAttackStart(transform.position);
            }

            if (move == MoveId.Iai_DrawSlash)
            {
                audioSynth?.PlayIaiChua(isFullCharged);
                cameraRig?.TriggerShake(isFullCharged ? 0.12f : 0.06f, isFullCharged ? 0.16f : 0.10f);
            }
            else if (move == MoveId.Deathblow_Issen && roninEnemy != null)
            {
                roninEnemy.BeginDeathblowFreeze();
                audioSynth?.PlayIaiChua(true);
                cameraRig?.TriggerShake(0.14f, 0.18f);
                LastCombatEvent = "ISSEN!";
            }
            else if (move == MoveId.Talisman_Dash)
            {
                LastCombatEvent = "TALISMAN DASH";
            }
        }

        private void HandleIaiChargeFull()
        {
            audioSynth?.PlayIaiDing();
            bladeAnimator?.TriggerIaiFullFlash();
            cameraRig?.TriggerShake(0.03f, 0.07f);
        }

        private void HandleActiveWindowStarted(MoveId move, bool isFullCharged)
        {
            if (move == MoveId.Deathblow_Issen)
            {
                TriggerIssenWhiteout(IssenDashWhiteoutDuration, IssenDashWhiteoutPeak);
                return;
            }

            if (move == MoveId.Light_1 || move == MoveId.Light_2 || move == MoveId.Light_3 || move == MoveId.Golden_Counter)
            {
                audioSynth?.PlayLightSwing();
                var shake = move == MoveId.Golden_Counter ? 0.08f : (move == MoveId.Light_3 ? 0.06f : 0.035f);
                cameraRig?.TriggerShake(shake, 0.08f);
            }
        }

        private void TriggerIssenWhiteout(float duration, float peak)
        {
            _issenWhiteoutDuration = Mathf.Max(0.01f, duration);
            _issenWhiteoutPeak = peak;
            IssenFlashRemaining = _issenWhiteoutDuration;
        }

        private float ClampSpeedToMinSeparation(float speed)
        {
            Transform target = null;
            if (roninEnemy != null && !roninEnemy.IsDead && !roninEnemy.IsFrozenForDeathblow)
            {
                target = roninEnemy.transform;
            }
            else if (lockOnController != null && lockOnController.IsLocked && lockOnController.CurrentTarget != null)
            {
                target = lockOnController.CurrentTarget.transform;
            }

            if (target == null)
            {
                return speed;
            }

            var toTarget = target.position - transform.position;
            toTarget.y = 0f;
            var dist = toTarget.magnitude;
            if (dist <= 1e-4f || Vector3.Dot(_lockedAttackDirection, toTarget / dist) <= 0.2f)
            {
                return speed;
            }

            var maxAllowed = Mathf.Max(0f, (dist - MinCombatSeparation) / InkBlade.Core.GameBootstrapMarker.CombatFixedDeltaTime);
            return Mathf.Min(speed, maxAllowed);
        }

        private void HandleDashCancelRequested()
        {
            hitDetector?.ResetSweep();
            motor?.ForceStartDashFromCancel();
        }

        private void HandleDeflectWindowOpened()
        {
            LastCombatEvent = "PARRY STANCE";
        }

        private void HandleTalismanConsumedQi()
        {
            _playerVitals.TryConsumeQi(1);
        }

        private void HandleIssenSheathClick()
        {
            audioSynth?.PlayIssenSheathClick();
            bladeAnimator?.TriggerIaiFullFlash();
        }

        private void HandleIssenDelayedBurst()
        {
            roninEnemy?.TriggerDeathblowBurst();
            TriggerIssenWhiteout(IssenBurstWhiteoutDuration, IssenBurstWhiteoutPeak);
            audioSynth?.PlayIssenBurst();
            cameraRig?.TriggerShake(0.18f, 0.24f);
            LastCombatEvent = "DEATHBLOW!";
        }

        private Vector3 ResolveAttackFacingDirection()
        {
            if (lockOnController != null && lockOnController.IsLocked)
            {
                var toTarget = lockOnController.CurrentTarget.LockAnchor.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 1e-4f)
                {
                    return toTarget.normalized;
                }
            }

            if (CanExecuteDeathblow && roninEnemy != null)
            {
                var toRonin = roninEnemy.transform.position - transform.position;
                toRonin.y = 0f;
                if (toRonin.sqrMagnitude > 1e-4f)
                {
                    return toRonin.normalized;
                }
            }

            if (inputReader != null && inputReader.MoveInput.sqrMagnitude > 1e-4f)
            {
                var cam = UnityEngine.Camera.main;
                var forward = cam != null ? cam.transform.forward : transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > 1e-4f)
                {
                    forward.Normalize();
                    var right = Vector3.Cross(Vector3.up, forward).normalized;
                    return (forward * inputReader.MoveInput.y + right * inputReader.MoveInput.x).normalized;
                }
            }

            var selfForward = transform.forward;
            selfForward.y = 0f;
            return selfForward.sqrMagnitude > 1e-4f ? selfForward.normalized : Vector3.forward;
        }

        private int GetCurrentPhaseTotalFrames()
        {
            switch (_fsm.CurrentPhase)
            {
                case MovePhase.Startup: return Mathf.Max(1, _fsm.CurrentSpec.StartupFrames);
                case MovePhase.Active: return Mathf.Max(1, _fsm.CurrentSpec.ActiveFrames);
                case MovePhase.Recovery: return Mathf.Max(1, _fsm.CurrentSpec.RecoveryFrames);
                case MovePhase.Charging: return Mathf.Max(1, _fsm.CurrentSpec.ChargeFullFrames);
                default: return 1;
            }
        }
    }
}
