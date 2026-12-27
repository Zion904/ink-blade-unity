using System;
using InkBlade.Camera;
using InkBlade.Core;
using InkBlade.Input;
using UnityEngine;

namespace InkBlade.Character
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class SamuraiMotor : MonoBehaviour
    {
        private enum MotorState
        {
            Locomotion,
            DashStartup,
            DashActive,
            DashRecovery
        }

        private const float FreeMoveSpeed = 5.8f;
        private const float LockMoveSpeed = 4.2f;
        private const float RotationSpeedDeg = 720f;
        private const float DashDistance = 3.4f;
        private const int DashStartupFrames = 2;
        private const int DashActiveFrames = 10;
        private const int DashRecoveryFrames = 8;
        private const int DashCancelFromRecoveryFrame = 4;
        private const int DashCooldownFrames = 6;
        private const float Gravity = -26f;
        private const float JumpHeight = 1.55f;
        private const int CoyoteMaxFrames = 5;
        private const float ArenaSafeRadius = 14.5f;

        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private LockOnController lockOnController;
        [SerializeField] private CharacterSockets sockets;

        private CharacterController _controller;
        private readonly CombatClock _clock = new CombatClock();
        private readonly InputBuffer _inputBuffer = new InputBuffer(GameBootstrapMarker.InputBufferFrames);
        private readonly AttackPressTracker _attackTracker = new AttackPressTracker(GameBootstrapMarker.IaiHoldThresholdFrames);

        private MotorState _state = MotorState.Locomotion;
        private int _stateFrame;
        private int _dashCooldownFrames;
        private int _coyoteFrames;
        private Vector3 _dashDirection;
        private float _verticalVelocity;
        private string _lastAction = "None";
        private bool _isCombatOverrideActive;
        private Vector3 _combatHorizontalVelocity;
        private Vector3 _combatFacingDirection;

        public CombatClock Clock => _clock;
        public InputBuffer InputBuffer => _inputBuffer;
        public AttackPressTracker AttackTracker => _attackTracker;
        public bool IsAttackHeld => _attackTracker.IsHolding;
        public bool IsDeflectHeld => inputReader != null && inputReader.IsDeflectHeld;
        public bool IsAirborne => _controller != null && !_controller.isGrounded && _coyoteFrames == 0;
        public bool IsDashInvulnerable => _state == MotorState.DashActive;
        public int CurrentHitstopFrames => _clock.HitstopFrames;
        public string StateName => _isCombatOverrideActive ? "Combat" : _state.ToString();
        public string LastAction => _lastAction;
        public bool IsGrounded => _controller != null && _controller.isGrounded;
        public Vector2 LocalMoveSpeedNormalized { get; private set; }
        public bool IsDashing => _state == MotorState.DashStartup || _state == MotorState.DashActive;
        public bool IsLockedOn => lockOnController != null && lockOnController.IsLocked;

        public event Action<int, bool> OnCombatLogicTick;

        public void SetCombatMotionOverride(bool active, Vector3 horizontalVelocity, Vector3 facingDirection)
        {
            _isCombatOverrideActive = active;
            _combatHorizontalVelocity = horizontalVelocity;
            _combatFacingDirection = facingDirection;
        }

        public void TriggerHitstop(int frames)
        {
            _clock.TriggerHitstop(frames);
        }

        public void TriggerVerticalBounce(float height)
        {
            if (height <= 0f)
            {
                return;
            }

            _verticalVelocity = Mathf.Sqrt(2f * -Gravity * height);
            _coyoteFrames = 0;
        }

        public void ResetForDuel(Vector3 position, Quaternion rotation)
        {
            var wasEnabled = _controller != null && _controller.enabled;
            if (_controller != null) _controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            if (_controller != null) _controller.enabled = wasEnabled;

            _verticalVelocity = 0f;
            _state = MotorState.Locomotion;
            _stateFrame = 0;
            _dashCooldownFrames = 0;
            _coyoteFrames = CoyoteMaxFrames;
            _isCombatOverrideActive = false;
            _combatHorizontalVelocity = Vector3.zero;
            LocalMoveSpeedNormalized = Vector2.zero;
            _clock.Reset();
            _inputBuffer.Clear();
            _attackTracker.Reset();
            _lastAction = "DuelReset";
        }

        public void ForceStartDashFromCancel()
        {
            _isCombatOverrideActive = false;
            _combatHorizontalVelocity = Vector3.zero;
            _dashCooldownFrames = 0;
            StartDash();
            _lastAction = "Dash (Cancel)";
        }

        public void Configure(PlayerInputReader reader, LockOnController lockCtrl, CharacterSockets characterSockets)
        {
            inputReader = reader;
            lockOnController = lockCtrl;
            sockets = characterSockets;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (inputReader == null) inputReader = GetComponent<PlayerInputReader>();
            if (lockOnController == null) lockOnController = GetComponent<LockOnController>();
            if (sockets == null) sockets = GetComponent<CharacterSockets>();
        }

        private void OnEnable()
        {
            if (inputReader == null)
            {
                return;
            }

            inputReader.OnAttackPressed += HandleAttackPressed;
            inputReader.OnAttackReleased += HandleAttackReleased;
            inputReader.OnDeflectPressed += HandleDeflectPressed;
            inputReader.OnDashPressed += HandleDashPressed;
            inputReader.OnJumpPressed += HandleJumpPressed;
            inputReader.OnTalismanPressed += HandleTalismanPressed;
        }

        private void OnDisable()
        {
            if (inputReader == null)
            {
                return;
            }

            inputReader.OnAttackPressed -= HandleAttackPressed;
            inputReader.OnAttackReleased -= HandleAttackReleased;
            inputReader.OnDeflectPressed -= HandleDeflectPressed;
            inputReader.OnDashPressed -= HandleDashPressed;
            inputReader.OnJumpPressed -= HandleJumpPressed;
            inputReader.OnTalismanPressed -= HandleTalismanPressed;
        }

        private void Update()
        {
            _clock.Advance(Time.deltaTime, StepCombatLogic);
            ApplySmoothMotion(Time.deltaTime);
        }

        private void StepCombatLogic()
        {
            var frame = _clock.CurrentFrame;
            _attackTracker.Tick(frame, _inputBuffer);

            if (_controller.isGrounded)
            {
                _coyoteFrames = CoyoteMaxFrames;
            }
            else if (_coyoteFrames > 0)
            {
                _coyoteFrames--;
            }

            if (_dashCooldownFrames > 0)
            {
                _dashCooldownFrames--;
            }

            switch (_state)
            {
                case MotorState.DashStartup:
                    _stateFrame++;
                    if (_stateFrame >= DashStartupFrames)
                    {
                        _state = MotorState.DashActive;
                        _stateFrame = 0;
                    }
                    break;
                case MotorState.DashActive:
                    _stateFrame++;
                    if (_stateFrame >= DashActiveFrames)
                    {
                        _state = MotorState.DashRecovery;
                        _stateFrame = 0;
                    }
                    break;
                case MotorState.DashRecovery:
                    _stateFrame++;
                    if (_stateFrame >= DashRecoveryFrames)
                    {
                        _state = MotorState.Locomotion;
                        _stateFrame = 0;
                    }
                    break;
            }

            var allowPlayerAction =
                (_state == MotorState.Locomotion) ||
                (_state == MotorState.DashRecovery && _stateFrame >= DashCancelFromRecoveryFrame);

            // Advance world/enemy/talisman/hit logic unconditionally every 60Hz frame, even while dashing.
            OnCombatLogicTick?.Invoke(frame, allowPlayerAction);

            if (_isCombatOverrideActive && _state == MotorState.DashRecovery)
            {
                _state = MotorState.Locomotion;
                _stateFrame = 0;
            }
            else if (!_isCombatOverrideActive && allowPlayerAction && (_state == MotorState.Locomotion || _state == MotorState.DashRecovery))
            {
                TryConsumeMovementActions(frame);
            }

            if (OnCombatLogicTick == null)
            {
                // Stage 1 standalone fallback when no combat controller is attached.
                if (_inputBuffer.TryConsume(CombatAction.AttackLight, frame)) _lastAction = "AttackLight";
                else if (_inputBuffer.TryConsume(CombatAction.AttackHoldTrigger, frame)) _lastAction = "AttackHoldTrigger (12F)";
                else if (_inputBuffer.TryConsume(CombatAction.AttackRelease, frame)) _lastAction = "AttackRelease";
                else if (_inputBuffer.TryConsume(CombatAction.Deflect, frame)) _lastAction = "Deflect";
                else if (_inputBuffer.TryConsume(CombatAction.Talisman, frame)) _lastAction = "Talisman";
            }

            _inputBuffer.PruneExpired(frame);
        }

        private void TryConsumeMovementActions(int frame)
        {
            if (_dashCooldownFrames == 0 && _inputBuffer.TryConsume(CombatAction.Dash, frame))
            {
                StartDash();
                _lastAction = "Dash";
                return;
            }

            if ((_controller.isGrounded || _coyoteFrames > 0) && _inputBuffer.TryConsume(CombatAction.Jump, frame))
            {
                _verticalVelocity = Mathf.Sqrt(2f * -Gravity * JumpHeight);
                _coyoteFrames = 0;
                _state = MotorState.Locomotion;
                _stateFrame = 0;
                _lastAction = "Jump";
            }
        }

        private void StartDash()
        {
            var moveDir = GetDesiredMoveDirection();
            if (moveDir.sqrMagnitude > 1e-4f)
            {
                _dashDirection = moveDir.normalized;
            }
            else if (lockOnController != null && lockOnController.IsLocked)
            {
                var toTarget = lockOnController.CurrentTarget.LockAnchor.position - transform.position;
                toTarget.y = 0f;
                _dashDirection = toTarget.sqrMagnitude > 1e-4f ? -toTarget.normalized : -transform.forward;
            }
            else
            {
                _dashDirection = transform.forward;
            }

            _state = MotorState.DashStartup;
            _stateFrame = 0;
            _dashCooldownFrames = DashCooldownFrames;
        }

        private void ApplySmoothMotion(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            var isLocked = lockOnController != null && lockOnController.IsLocked;
            var horizontalVelocity = Vector3.zero;
            var moveDir = GetDesiredMoveDirection();

            if (_clock.HitstopFrames > 0)
            {
                // Freeze horizontal motion and airborne drop during hitstop while keeping grounded contact.
                var holdY = _controller.isGrounded ? -2f : 0f;
                _controller.Move(new Vector3(0f, holdY * dt, 0f));
                return;
            }

            if (_isCombatOverrideActive)
            {
                horizontalVelocity = _combatHorizontalVelocity;
            }
            else if (_state == MotorState.DashActive)
            {
                var dashDuration = DashActiveFrames * CombatClock.FixedStep;
                var t = Mathf.Clamp01((_stateFrame + 0.5f) / DashActiveFrames);
                // Fast-start, ease-out profile whose integral over [0, 1] equals 1.0 (exact DashDistance).
                var speedFactor = 2f * (1f - t);
                horizontalVelocity = _dashDirection * ((DashDistance / dashDuration) * speedFactor);
            }
            else if (_state == MotorState.Locomotion)
            {
                var speed = isLocked ? LockMoveSpeed : FreeMoveSpeed;
                horizontalVelocity = moveDir * speed;
            }

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            else
            {
                _verticalVelocity += Gravity * dt;
            }

            var maxSpd = isLocked ? LockMoveSpeed : FreeMoveSpeed;
            var localX = Mathf.Clamp(Vector3.Dot(horizontalVelocity, transform.right) / maxSpd, -1f, 1f);
            var localZ = Mathf.Clamp(Vector3.Dot(horizontalVelocity, transform.forward) / maxSpd, -1f, 1f);
            var animBlend = 1f - Mathf.Exp(-14f * dt);
            LocalMoveSpeedNormalized = Vector2.Lerp(LocalMoveSpeedNormalized, new Vector2(localX, localZ), animBlend);

            var horizontalDelta = ClampHorizontalDeltaToRadius(
                transform.position,
                horizontalVelocity * dt,
                ArenaSafeRadius);
            var motion = new Vector3(horizontalDelta.x, _verticalVelocity * dt, horizontalDelta.z);
            _controller.Move(motion);
            UpdateFacing(isLocked, moveDir, dt);
        }

        public static Vector3 ClampHorizontalDeltaToRadius(
            Vector3 currentPos,
            Vector3 horizontalDelta,
            float safeRadius)
        {
            var nextX = currentPos.x + horizontalDelta.x;
            var nextZ = currentPos.z + horizontalDelta.z;
            var sqrMag = nextX * nextX + nextZ * nextZ;
            if (sqrMag <= safeRadius * safeRadius)
            {
                return new Vector3(horizontalDelta.x, 0f, horizontalDelta.z);
            }

            var mag = Mathf.Sqrt(sqrMag);
            var scale = safeRadius / mag;
            return new Vector3(nextX * scale - currentPos.x, 0f, nextZ * scale - currentPos.z);
        }

        private Vector3 GetDesiredMoveDirection()
        {
            if (inputReader == null)
            {
                return Vector3.zero;
            }

            var input = inputReader.MoveInput;
            if (input.sqrMagnitude < 1e-4f)
            {
                return Vector3.zero;
            }

            Vector3 forward;
            if (lockOnController != null && lockOnController.IsLocked)
            {
                forward = lockOnController.CurrentTarget.LockAnchor.position - transform.position;
                forward.y = 0f;
            }
            else
            {
                var cam = UnityEngine.Camera.main;
                forward = cam != null ? cam.transform.forward : transform.forward;
                forward.y = 0f;
            }

            if (forward.sqrMagnitude < 1e-6f)
            {
                forward = transform.forward;
                forward.y = 0f;
            }

            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            return (forward * input.y + right * input.x).normalized;
        }

        private void UpdateFacing(bool isLocked, Vector3 moveDir, float dt)
        {
            Vector3 faceDir = Vector3.zero;
            if (_isCombatOverrideActive && _combatFacingDirection.sqrMagnitude > 1e-4f)
            {
                faceDir = _combatFacingDirection;
            }
            else if (isLocked)
            {
                faceDir = lockOnController.CurrentTarget.LockAnchor.position - transform.position;
                faceDir.y = 0f;
            }
            else if (_state == MotorState.DashActive || _state == MotorState.DashStartup)
            {
                faceDir = _dashDirection;
            }
            else if (moveDir.sqrMagnitude > 1e-4f)
            {
                faceDir = moveDir;
            }

            if (faceDir.sqrMagnitude > 1e-4f)
            {
                var targetRot = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, RotationSpeedDeg * dt);
            }
        }

        private void HandleAttackPressed() => _attackTracker.OnPressed();
        private void HandleAttackReleased() => _attackTracker.OnReleased(_clock.CurrentFrame, _inputBuffer);
        private void HandleDeflectPressed() => _inputBuffer.Enqueue(CombatAction.Deflect, _clock.CurrentFrame);
        private void HandleDashPressed() => _inputBuffer.Enqueue(CombatAction.Dash, _clock.CurrentFrame);
        private void HandleJumpPressed() => _inputBuffer.Enqueue(CombatAction.Jump, _clock.CurrentFrame);
        private void HandleTalismanPressed() => _inputBuffer.Enqueue(CombatAction.Talisman, _clock.CurrentFrame);
    }
}
