using InkBlade.Arena;
using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InkBlade.Combat
{
    public sealed class SamuraiCombatController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SamuraiMotor motor;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private LockOnController lockOnController;
        [SerializeField] private OverShoulderCameraRig cameraRig;
        [SerializeField] private WhiteboxBladeAnimator bladeAnimator;
        [SerializeField] private BladeHitDetector hitDetector;
        [SerializeField] private CombatAudioSynth audioSynth;

        [Header("Move Data Assets")]
        [SerializeField] private MoveDataSO light1Move;
        [SerializeField] private MoveDataSO light2Move;
        [SerializeField] private MoveDataSO light3Move;
        [SerializeField] private MoveDataSO iaiChargeMove;
        [SerializeField] private MoveDataSO iaiDrawSlashMove;

        private CombatStateMachine _fsm;
        private Vector3 _lockedAttackDirection = Vector3.forward;

        public string CurrentMoveName => _fsm != null ? _fsm.CurrentMove.ToString() : "None";
        public string CurrentPhaseName => _fsm != null ? _fsm.CurrentPhase.ToString() : "None";
        public int ChargeFrames => _fsm != null ? _fsm.ChargeFrames : 0;
        public bool IsIaiFullCharged => _fsm != null && _fsm.IsIaiFullCharged;
        public int HitstopFrames => motor != null ? motor.CurrentHitstopFrames : 0;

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
            MoveDataSO iaiDraw)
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
        }

        public bool HasAllMoveAssets()
        {
            return light1Move != null &&
                   light2Move != null &&
                   light3Move != null &&
                   iaiChargeMove != null &&
                   iaiDrawSlashMove != null;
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

            _fsm = HasAllMoveAssets()
                ? new CombatStateMachine(
                    light1Move.ToSpec(),
                    light2Move.ToSpec(),
                    light3Move.ToSpec(),
                    iaiChargeMove.ToSpec(),
                    iaiDrawSlashMove.ToSpec())
                : CombatStateMachine.CreateDefault();

            _fsm.OnMoveStarted += HandleMoveStarted;
            _fsm.OnIaiChargeFull += HandleIaiChargeFull;
            _fsm.OnActiveWindowStarted += HandleActiveWindowStarted;
            _fsm.OnDashCancelRequested += HandleDashCancelRequested;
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
            if (motor != null)
            {
                motor.OnCombatLogicTick -= HandleCombatLogicTick;
                motor.SetCombatMotionOverride(false, Vector3.zero, Vector3.zero);
            }
        }

        private void OnDestroy()
        {
            if (_fsm != null)
            {
                _fsm.OnMoveStarted -= HandleMoveStarted;
                _fsm.OnIaiChargeFull -= HandleIaiChargeFull;
                _fsm.OnActiveWindowStarted -= HandleActiveWindowStarted;
                _fsm.OnDashCancelRequested -= HandleDashCancelRequested;
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                SliceableBamboo.ResetAll();
            }

            if (_fsm != null && bladeAnimator != null)
            {
                var phaseTotal = GetCurrentPhaseTotalFrames();
                bladeAnimator.SetCombatPose(
                    _fsm.CurrentMove,
                    _fsm.CurrentPhase,
                    _fsm.PhaseFrame,
                    phaseTotal,
                    _fsm.CurrentMove == MoveId.Iai_Charge ? _fsm.IsIaiFullCharged : _fsm.ActiveMoveWasFullCharged,
                    motor != null && motor.CurrentHitstopFrames > 0);
            }
        }

        private void HandleCombatLogicTick(int currentFrame)
        {
            _fsm.Tick(currentFrame, motor.InputBuffer, motor.IsAttackHeld);

            if (_fsm.IsBusy)
            {
                var speed = _fsm.GetCurrentForwardSpeed();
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
        }

        private void HandleIaiChargeFull()
        {
            audioSynth?.PlayIaiDing();
            bladeAnimator?.TriggerIaiFullFlash();
            cameraRig?.TriggerShake(0.03f, 0.07f);
        }

        private void HandleActiveWindowStarted(MoveId move, bool isFullCharged)
        {
            if (move == MoveId.Light_1 || move == MoveId.Light_2 || move == MoveId.Light_3)
            {
                audioSynth?.PlayLightSwing();
                cameraRig?.TriggerShake(move == MoveId.Light_3 ? 0.06f : 0.035f, 0.08f);
            }
        }

        private void HandleDashCancelRequested()
        {
            hitDetector?.ResetSweep();
            motor?.ForceStartDashFromCancel();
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
