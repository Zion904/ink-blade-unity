using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InkBlade.UI
{
    public sealed class Stage1DebugHud : MonoBehaviour
    {
        [SerializeField] private bool showHud = true;
        [SerializeField] private SamuraiMotor motor;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private LockOnController lockOnController;

        private float _smoothedDelta = 1f / 60f;
        private GUIStyle _boxStyle;

        public void Configure(SamuraiMotor targetMotor, PlayerInputReader reader, LockOnController lockCtrl)
        {
            motor = targetMotor;
            inputReader = reader;
            lockOnController = lockCtrl;
        }

        private void Update()
        {
            _smoothedDelta = Mathf.Lerp(_smoothedDelta, Time.unscaledDeltaTime, 0.1f);
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                showHud = !showHud;
            }
        }

        private void OnGUI()
        {
            if (!showHud)
            {
                return;
            }

            if (_boxStyle == null)
            {
                _boxStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 13,
                    padding = new RectOffset(10, 10, 8, 8)
                };
                _boxStyle.normal.textColor = new Color(0.95f, 0.93f, 0.89f, 1f);
            }

            var fps = _smoothedDelta > 1e-4f ? 1f / _smoothedDelta : 0f;
            var device = inputReader != null && inputReader.IsUsingGamepad ? "Gamepad" : "KB+M";
            var lockedName = lockOnController != null && lockOnController.IsLocked
                ? lockOnController.CurrentTarget.name
                : "Unlocked";
            var state = motor != null ? motor.StateName : "N/A";
            var frame = motor != null ? motor.Clock.CurrentFrame : 0;
            var lastAction = motor != null ? motor.LastAction : "None";
            var cursor = inputReader != null && inputReader.IsCursorLocked ? "Locked (Esc free)" : "Free (LMB lock)";

            var text =
                $"InkBlade Stage 1 [F1 Toggle]\n" +
                $"FPS: {fps:0.0} | 60Hz Frame: {frame}\n" +
                $"Device: {device} | Cursor: {cursor}\n" +
                $"Lock-On: {lockedName}\n" +
                $"State: {state} | Last Action: {lastAction}";

            GUI.Box(new Rect(14, 14, 340, 108), text, _boxStyle);
        }
    }
}
