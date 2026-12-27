using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InkBlade.Input
{
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private InputActionMap _actionMap;
        private InputAction _moveAction;
        private InputAction _lookMouseAction;
        private InputAction _lookGamepadAction;
        private InputAction _attackAction;
        private InputAction _deflectAction;
        private InputAction _dashAction;
        private InputAction _jumpAction;
        private InputAction _talismanAction;
        private InputAction _lockOnAction;
        private InputAction _unlockCursorAction;
        private bool _suppressNextAttackRelease;
        private bool _useSyntheticInput;
        private Vector2 _syntheticMove;
        private Vector2 _syntheticMouseDelta;

        public Vector2 MoveInput { get; private set; }
        public Vector2 MouseLookDelta { get; private set; }
        public Vector2 GamepadLookInput { get; private set; }
        public bool IsUsingGamepad { get; private set; }
        public bool IsDeflectHeld { get; private set; }
        public bool IsCursorLocked => Cursor.lockState == CursorLockMode.Locked;

        public event Action OnAttackPressed;
        public event Action OnAttackReleased;
        public event Action OnDeflectPressed;
        public event Action OnDeflectReleased;
        public event Action OnDashPressed;
        public event Action OnJumpPressed;
        public event Action OnTalismanPressed;
        public event Action OnLockOnPressed;

        private void Awake()
        {
            BuildActionMap();
        }

        private void Start()
        {
            if (!Application.isBatchMode && !_useSyntheticInput)
            {
                SetCursorLock(true);
            }
        }

        private void OnEnable()
        {
            _actionMap?.Enable();
        }

        private void OnDisable()
        {
            _actionMap?.Disable();
            MoveInput = Vector2.zero;
            MouseLookDelta = Vector2.zero;
            GamepadLookInput = Vector2.zero;
            IsDeflectHeld = false;
        }

        private void OnDestroy()
        {
            if (_actionMap != null)
            {
                UnbindCallbacks();
                _actionMap.Dispose();
                _actionMap = null;
            }
        }

        private void Update()
        {
            if (_useSyntheticInput)
            {
                MoveInput = Vector2.ClampMagnitude(_syntheticMove, 1f);
                GamepadLookInput = Vector2.zero;
                MouseLookDelta = _syntheticMouseDelta;
                return;
            }

            MoveInput = Vector2.ClampMagnitude(_moveAction.ReadValue<Vector2>(), 1f);
            GamepadLookInput = _lookGamepadAction.ReadValue<Vector2>();
            MouseLookDelta = IsCursorLocked ? _lookMouseAction.ReadValue<Vector2>() : Vector2.zero;
        }

        public void SetSyntheticInputEnabled(bool enabled)
        {
            _useSyntheticInput = enabled;
            _syntheticMove = Vector2.zero;
            _syntheticMouseDelta = Vector2.zero;
            MoveInput = Vector2.zero;
            MouseLookDelta = Vector2.zero;
            GamepadLookInput = Vector2.zero;
            IsDeflectHeld = false;
            if (enabled)
            {
                SetCursorLock(false);
            }
        }

        public void SetSyntheticMove(Vector2 move) => _syntheticMove = Vector2.ClampMagnitude(move, 1f);
        public void SetSyntheticMouseDelta(Vector2 delta) => _syntheticMouseDelta = delta;

        public void RaiseSyntheticAttack(bool pressed)
        {
            if (pressed) OnAttackPressed?.Invoke();
            else OnAttackReleased?.Invoke();
        }

        public void RaiseSyntheticDeflect(bool pressed)
        {
            IsDeflectHeld = pressed;
            if (pressed) OnDeflectPressed?.Invoke();
            else OnDeflectReleased?.Invoke();
        }

        public void RaiseSyntheticDash() => OnDashPressed?.Invoke();
        public void RaiseSyntheticJump() => OnJumpPressed?.Invoke();
        public void RaiseSyntheticTalisman() => OnTalismanPressed?.Invoke();
        public void RaiseSyntheticLockOn() => OnLockOnPressed?.Invoke();

        private void BuildActionMap()
        {
            _actionMap = new InputActionMap("Gameplay");

            _moveAction = _actionMap.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _moveAction.AddBinding("<Gamepad>/leftStick");

            _lookMouseAction = _actionMap.AddAction("LookMouse", InputActionType.PassThrough, "<Mouse>/delta", expectedControlLayout: "Vector2");
            _lookGamepadAction = _actionMap.AddAction("LookGamepad", InputActionType.Value, "<Gamepad>/rightStick", expectedControlLayout: "Vector2");

            _attackAction = _actionMap.AddAction("Attack", InputActionType.Button);
            _attackAction.AddBinding("<Mouse>/leftButton");
            _attackAction.AddBinding("<Gamepad>/rightShoulder");

            _deflectAction = _actionMap.AddAction("Deflect", InputActionType.Button);
            _deflectAction.AddBinding("<Mouse>/rightButton");
            _deflectAction.AddBinding("<Gamepad>/leftShoulder");

            _dashAction = _actionMap.AddAction("Dash", InputActionType.Button);
            _dashAction.AddBinding("<Keyboard>/leftShift");
            _dashAction.AddBinding("<Gamepad>/buttonEast");

            _jumpAction = _actionMap.AddAction("Jump", InputActionType.Button);
            _jumpAction.AddBinding("<Keyboard>/space");
            _jumpAction.AddBinding("<Gamepad>/buttonSouth");

            _talismanAction = _actionMap.AddAction("Talisman", InputActionType.Button);
            _talismanAction.AddBinding("<Keyboard>/q");
            _talismanAction.AddBinding("<Gamepad>/rightTrigger");

            _lockOnAction = _actionMap.AddAction("LockOn", InputActionType.Button);
            _lockOnAction.AddBinding("<Mouse>/middleButton");
            _lockOnAction.AddBinding("<Gamepad>/rightStickPress");

            _unlockCursorAction = _actionMap.AddAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");

            _moveAction.performed += OnDeviceUsed;
            _lookMouseAction.performed += OnMouseLookUsed;
            _lookGamepadAction.performed += OnGamepadLookUsed;
            _attackAction.started += HandleAttackStarted;
            _attackAction.canceled += HandleAttackCanceled;
            _deflectAction.started += HandleDeflectStarted;
            _deflectAction.canceled += HandleDeflectCanceled;
            _dashAction.started += HandleDashStarted;
            _jumpAction.started += HandleJumpStarted;
            _talismanAction.started += HandleTalismanStarted;
            _lockOnAction.started += HandleLockOnStarted;
            _unlockCursorAction.started += HandleUnlockCursor;
        }

        private void UnbindCallbacks()
        {
            _moveAction.performed -= OnDeviceUsed;
            _lookMouseAction.performed -= OnMouseLookUsed;
            _lookGamepadAction.performed -= OnGamepadLookUsed;
            _attackAction.started -= HandleAttackStarted;
            _attackAction.canceled -= HandleAttackCanceled;
            _deflectAction.started -= HandleDeflectStarted;
            _deflectAction.canceled -= HandleDeflectCanceled;
            _dashAction.started -= HandleDashStarted;
            _jumpAction.started -= HandleJumpStarted;
            _talismanAction.started -= HandleTalismanStarted;
            _lockOnAction.started -= HandleLockOnStarted;
            _unlockCursorAction.started -= HandleUnlockCursor;
        }

        private void OnDeviceUsed(InputAction.CallbackContext ctx)
        {
            UpdateActiveDevice(ctx.control?.device);
        }

        private void OnMouseLookUsed(InputAction.CallbackContext ctx)
        {
            if (IsCursorLocked && ctx.ReadValue<Vector2>().sqrMagnitude > 0.01f)
            {
                IsUsingGamepad = false;
            }
        }

        private void OnGamepadLookUsed(InputAction.CallbackContext ctx)
        {
            if (ctx.ReadValue<Vector2>().sqrMagnitude > 0.04f)
            {
                IsUsingGamepad = true;
            }
        }

        private void UpdateActiveDevice(InputDevice device)
        {
            if (device is Gamepad)
            {
                IsUsingGamepad = true;
            }
            else if (device is Keyboard || device is Mouse)
            {
                IsUsingGamepad = false;
            }
        }

        private void HandleAttackStarted(InputAction.CallbackContext ctx)
        {
            UpdateActiveDevice(ctx.control?.device);
            if (!Application.isBatchMode && !IsCursorLocked && ctx.control?.device is Mouse)
            {
                SetCursorLock(true);
                _suppressNextAttackRelease = true;
                return;
            }

            _suppressNextAttackRelease = false;
            OnAttackPressed?.Invoke();
        }

        private void HandleAttackCanceled(InputAction.CallbackContext ctx)
        {
            if (_suppressNextAttackRelease)
            {
                _suppressNextAttackRelease = false;
                return;
            }

            OnAttackReleased?.Invoke();
        }

        private void HandleDeflectStarted(InputAction.CallbackContext ctx)
        {
            UpdateActiveDevice(ctx.control?.device);
            IsDeflectHeld = true;
            OnDeflectPressed?.Invoke();
        }

        private void HandleDeflectCanceled(InputAction.CallbackContext ctx)
        {
            IsDeflectHeld = false;
            OnDeflectReleased?.Invoke();
        }

        private void HandleDashStarted(InputAction.CallbackContext ctx)
        {
            UpdateActiveDevice(ctx.control?.device);
            OnDashPressed?.Invoke();
        }

        private void HandleJumpStarted(InputAction.CallbackContext ctx)
        {
            UpdateActiveDevice(ctx.control?.device);
            OnJumpPressed?.Invoke();
        }

        private void HandleTalismanStarted(InputAction.CallbackContext ctx)
        {
            UpdateActiveDevice(ctx.control?.device);
            OnTalismanPressed?.Invoke();
        }

        private void HandleLockOnStarted(InputAction.CallbackContext ctx)
        {
            UpdateActiveDevice(ctx.control?.device);
            OnLockOnPressed?.Invoke();
        }

        private void HandleUnlockCursor(InputAction.CallbackContext ctx)
        {
            SetCursorLock(false);
        }

        private static void SetCursorLock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
