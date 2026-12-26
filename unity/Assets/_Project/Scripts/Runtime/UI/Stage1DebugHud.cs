using InkBlade.Arena;
using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Combat;
using InkBlade.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace InkBlade.UI
{
    public sealed class Stage1DebugHud : MonoBehaviour
    {
        [SerializeField] private bool showHud = false;
        [SerializeField] private SamuraiMotor motor;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private LockOnController lockOnController;
        [SerializeField] private SamuraiCombatController combatController;

        private float _smoothedDelta = 1f / 60f;
        private GUIStyle _boxStyle;

        public void Configure(
            SamuraiMotor targetMotor,
            PlayerInputReader reader,
            LockOnController lockCtrl,
            SamuraiCombatController combatCtrl = null)
        {
            motor = targetMotor;
            inputReader = reader;
            lockOnController = lockCtrl;
            combatController = combatCtrl;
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

            var moveName = combatController != null ? combatController.CurrentMoveName : "None";
            var phaseName = combatController != null ? combatController.CurrentPhaseName : "None";
            var chargeText = combatController != null && combatController.CurrentMoveName == "Iai_Charge"
                ? $"{combatController.ChargeFrames}F{(combatController.IsIaiFullCharged ? " [FULL!]" : "")}"
                : "-";
            var hitstop = combatController != null ? combatController.HitstopFrames : 0;
            var bambooSliced = SliceableBamboo.SlicedCount;
            var bambooTotal = SliceableBamboo.AllBamboos.Count;

            var roninInfo = "None";
            if (combatController != null && combatController.Ronin != null)
            {
                var r = combatController.Ronin;
                roninInfo = $"{r.StateMachine.State}/{r.StateMachine.CurrentMove} HP={r.Vitals.CurrentHp} Int={r.Vitals.InternalInjury} Pos={r.Vitals.CurrentPosture}";
            }

            var qi = combatController != null ? combatController.PlayerVitals.CurrentQi : 0;
            var lastEvt = combatController != null ? combatController.LastCombatEvent : "-";

            var text =
                $"InkBlade Stage 3 Debug [F1 Toggle]\n" +
                $"FPS: {fps:0.0} | 60Hz Frame: {frame} | Hitstop: {hitstop}F\n" +
                $"Device: {device} | Cursor: {cursor}\n" +
                $"Lock-On: {lockedName} | State: {state}\n" +
                $"Move: {moveName} ({phaseName}) | Charge: {chargeText} | Qi: {qi}\n" +
                $"Ronin: {roninInfo}\n" +
                $"Bamboo: {bambooSliced}/{bambooTotal} | Evt: {lastEvt} | Last: {lastAction}";

            GUI.Box(new Rect(14, 140, 420, 142), text, _boxStyle);
        }
    }
}
