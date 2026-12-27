using InkBlade.Character;
using UnityEngine;

namespace InkBlade.Combat
{
    public sealed class WhiteboxBladeAnimator : MonoBehaviour
    {
        private const float FlashDuration = 0.24f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MoveXId = Animator.StringToHash("MoveX");
        private static readonly int MoveZId = Animator.StringToHash("MoveZ");
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int IsLockedId = Animator.StringToHash("IsLocked");
        private static readonly int IsGroundedId = Animator.StringToHash("IsGrounded");
        private static readonly int IsGuardingId = Animator.StringToHash("IsGuarding");
        private static readonly int IsDeadId = Animator.StringToHash("IsDead");

        private static readonly int StateLocomotion = Animator.StringToHash("Locomotion");
        private static readonly int StateDash = Animator.StringToHash("Dash");
        private static readonly int StateJump = Animator.StringToHash("Jump");
        private static readonly int StateLight1 = Animator.StringToHash("Light_1");
        private static readonly int StateLight2 = Animator.StringToHash("Light_2");
        private static readonly int StateLight3 = Animator.StringToHash("Light_3");
        private static readonly int StateIaiCharge = Animator.StringToHash("Iai_Charge");
        private static readonly int StateIaiDrawSlash = Animator.StringToHash("Iai_DrawSlash");
        private static readonly int StateGoldenCounter = Animator.StringToHash("Golden_Counter");
        private static readonly int StateTalismanDash = Animator.StringToHash("Talisman_Dash");
        private static readonly int StateMikiriCounter = Animator.StringToHash("Mikiri_Counter");
        private static readonly int StateHeadStompCounter = Animator.StringToHash("HeadStomp_Counter");
        private static readonly int StateDeathblowIssen = Animator.StringToHash("Deathblow_Issen");
        private static readonly int StateStagger = Animator.StringToHash("Stagger");
        private static readonly int StateDead = Animator.StringToHash("Dead");

        private static readonly int StateUpperEmpty = Animator.StringToHash("Upper_Empty");
        private static readonly int StateUpperGuard = Animator.StringToHash("Upper_Guard");
        private static readonly int StateUpperDeflect = Animator.StringToHash("Upper_DeflectImpact");

        [SerializeField] private CharacterSockets sockets;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Animator characterAnimator;
        [SerializeField] private TrailRenderer bladeTrail;
        [SerializeField] private Transform crossFlashRoot;
        [SerializeField] private Transform deflectSparkRoot;

        private Vector3 _restVisualPos;
        private Quaternion _restVisualRot;
        private Vector3 _restWeaponPos;
        private Quaternion _restWeaponRot;
        private Vector3 _restSheathPos;
        private Quaternion _restSheathRot;
        private float _flashElapsed = -1f;
        private float _deflectSparkElapsed = -1f;
        private Renderer[] _flashRenderers;
        private Renderer[] _sparkRenderers;
        private MaterialPropertyBlock _flashBlock;

        private MoveId _move;
        private MovePhase _phase;
        private int _phaseFrame;
        private int _phaseTotal = 1;
        private bool _isFullCharged;
        private bool _isHitstop;
        private bool _isGuarding;
        private Vector2 _localMove;
        private bool _isGrounded = true;
        private bool _isDashing;
        private bool _isLockedOn;
        private bool _isDead;
        private bool _isStaggered;
        private int _lastBaseStateHash;
        private int _lastUpperStateHash;
        private float _upperLayerWeight;
        private float _deflectImpactRemaining;

        private bool HasValidHumanoidAnimator =>
            characterAnimator != null &&
            characterAnimator.runtimeAnimatorController != null &&
            characterAnimator.avatar != null &&
            characterAnimator.avatar.isHuman &&
            characterAnimator.avatar.isValid;

        public void Configure(
            CharacterSockets characterSockets,
            Transform visual,
            TrailRenderer trail,
            Transform flashRoot,
            Transform sparkRoot = null,
            Animator animator = null)
        {
            sockets = characterSockets;
            visualRoot = visual;
            bladeTrail = trail;
            crossFlashRoot = flashRoot;
            deflectSparkRoot = sparkRoot;
            characterAnimator = animator;
        }

        public void SetLocomotionState(
            Vector2 localMove,
            bool isGrounded,
            bool isDashing,
            bool isLockedOn,
            bool isDead,
            bool isStaggered)
        {
            _localMove = localMove;
            _isGrounded = isGrounded;
            _isDashing = isDashing;
            _isLockedOn = isLockedOn;
            _isDead = isDead;
            _isStaggered = isStaggered;
        }

        private void Awake()
        {
            if (sockets == null) sockets = GetComponent<CharacterSockets>();
            if (visualRoot == null) visualRoot = transform.Find("Visual");
            if (characterAnimator == null && visualRoot != null)
            {
                characterAnimator = visualRoot.GetComponentInChildren<Animator>(true);
            }

            if (visualRoot != null)
            {
                _restVisualPos = visualRoot.localPosition;
                _restVisualRot = visualRoot.localRotation;
            }

            if (sockets != null && sockets.HandRWeapon != null)
            {
                _restWeaponPos = sockets.HandRWeapon.localPosition;
                _restWeaponRot = sockets.HandRWeapon.localRotation;
            }

            if (sockets != null && sockets.HipLSheath != null)
            {
                _restSheathPos = sockets.HipLSheath.localPosition;
                _restSheathRot = sockets.HipLSheath.localRotation;
            }
            else
            {
                _restSheathPos = new Vector3(-0.24f, 0.92f, 0.05f);
                _restSheathRot = Quaternion.Euler(-18f, 0f, 0f);
            }

            _flashBlock = new MaterialPropertyBlock();
            if (crossFlashRoot != null)
            {
                _flashRenderers = crossFlashRoot.GetComponentsInChildren<Renderer>(true);
                crossFlashRoot.gameObject.SetActive(false);
            }

            if (deflectSparkRoot != null)
            {
                _sparkRenderers = deflectSparkRoot.GetComponentsInChildren<Renderer>(true);
                deflectSparkRoot.gameObject.SetActive(false);
            }

            if (bladeTrail != null)
            {
                bladeTrail.emitting = false;
            }
        }

        public void SetCombatPose(
            MoveId move,
            MovePhase phase,
            int phaseFrame,
            int phaseTotal,
            bool isFullCharged,
            bool isHitstop,
            bool isGuarding = false)
        {
            _move = move;
            _phase = phase;
            _phaseFrame = phaseFrame;
            _phaseTotal = phaseTotal > 0 ? phaseTotal : 1;
            _isFullCharged = isFullCharged;
            _isHitstop = isHitstop;
            _isGuarding = isGuarding;
        }

        public void TriggerIaiFullFlash()
        {
            _flashElapsed = 0f;
            if (crossFlashRoot != null)
            {
                crossFlashRoot.gameObject.SetActive(true);
            }
        }

        public void TriggerDeflectSpark(bool playUpperDeflectImpact = true)
        {
            _deflectSparkElapsed = 0f;
            if (playUpperDeflectImpact)
            {
                _deflectImpactRemaining = 0.28f;
                // Reset cached hash so rapid consecutive deflects replay Upper_DeflectImpact.
                _lastUpperStateHash = 0;
            }
            if (deflectSparkRoot != null)
            {
                deflectSparkRoot.gameObject.SetActive(true);
            }
        }

        private void LateUpdate()
        {
            UpdateBillboardFlash(ref _flashElapsed, crossFlashRoot, _flashRenderers, FlashDuration, 0.15f, 1.35f, Time.unscaledDeltaTime);
            UpdateBillboardFlash(ref _deflectSparkElapsed, deflectSparkRoot, _sparkRenderers, 0.18f, 0.25f, 1.45f, Time.unscaledDeltaTime);

            if (HasValidHumanoidAnimator)
            {
                UpdateHumanoidAnimator(Time.deltaTime);
                return;
            }

            if (_isHitstop)
            {
                return;
            }

            var dt = Time.deltaTime;
            var targetVisPos = _restVisualPos;
            var targetVisRot = _restVisualRot;
            var targetWepPos = _restWeaponPos;
            var targetWepRot = _restWeaponRot;
            var targetSheathPos = _restSheathPos;
            var trailActive = false;
            var sharpness = 18f;
            var t = Mathf.Clamp01((float)_phaseFrame / _phaseTotal);
            var sheathMouthOffset = (_restSheathRot * Vector3.forward) * 0.12f;
            var sheathedWeaponRot = _restSheathRot * Quaternion.Euler(0f, 180f, 0f);

            switch (_move)
            {
                case MoveId.Light_1:
                    EvaluateLight1(t, ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot, out trailActive);
                    sharpness = 26f;
                    break;
                case MoveId.Light_2:
                    EvaluateLight2(t, ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot, out trailActive);
                    sharpness = 26f;
                    break;
                case MoveId.Light_3:
                    EvaluateLight3(t, ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot, out trailActive);
                    sharpness = 24f;
                    break;
                case MoveId.Iai_Charge:
                    targetSheathPos = _restSheathPos + new Vector3(0f, -0.24f, 0.04f);
                    targetVisPos = _restVisualPos + new Vector3(0f, -0.26f, 0.04f);
                    targetVisRot = _restVisualRot * Quaternion.Euler(14f, -18f, 0f);
                    targetWepPos = targetSheathPos + sheathMouthOffset;
                    targetWepRot = sheathedWeaponRot;
                    sharpness = 16f;
                    break;
                case MoveId.Iai_DrawSlash:
                    EvaluateIaiDraw(t, ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot, ref targetSheathPos, sheathMouthOffset, sheathedWeaponRot, out trailActive, out sharpness);
                    break;
                case MoveId.Golden_Counter:
                    EvaluateGoldenCounter(t, ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot, out trailActive, out sharpness);
                    break;
                case MoveId.Talisman_Dash:
                    visOrTalisman(t, ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot, out sharpness);
                    break;
                case MoveId.Mikiri_Counter:
                    visOrMikiri(t, ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot, out trailActive, out sharpness);
                    break;
                case MoveId.HeadStomp_Counter:
                    visOrHeadStomp(t, ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot, out sharpness);
                    break;
                case MoveId.Deathblow_Issen:
                    EvaluateDeathblowIssen(t, ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot, ref targetSheathPos, sheathMouthOffset, sheathedWeaponRot, out trailActive, out sharpness);
                    break;
                default:
                    if (_isGuarding)
                    {
                        visPosGuard(ref targetVisPos, ref targetVisRot, ref targetWepPos, ref targetWepRot);
                        sharpness = 28f;
                    }
                    break;
            }

            var blend = 1f - Mathf.Exp(-sharpness * dt);
            if (visualRoot != null)
            {
                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, targetVisPos, blend);
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, targetVisRot, blend);
            }

            if (sockets != null && sockets.HipLSheath != null)
            {
                sockets.HipLSheath.localPosition = Vector3.Lerp(sockets.HipLSheath.localPosition, targetSheathPos, blend);
            }

            if (sockets != null && sockets.HandRWeapon != null)
            {
                sockets.HandRWeapon.localPosition = Vector3.Lerp(sockets.HandRWeapon.localPosition, targetWepPos, blend);
                sockets.HandRWeapon.localRotation = Quaternion.Slerp(sockets.HandRWeapon.localRotation, targetWepRot, blend);
            }

            UpdateTrail(trailActive);
        }

        private void UpdateHumanoidAnimator(float dt)
        {
            if (visualRoot != null)
            {
                visualRoot.localPosition = _restVisualPos;
                visualRoot.localRotation = _restVisualRot;
            }

            if (_isHitstop)
            {
                characterAnimator.speed = 0f;
                return;
            }

            characterAnimator.speed = 1f;
            if (_deflectImpactRemaining > 0f)
            {
                _deflectImpactRemaining = Mathf.Max(0f, _deflectImpactRemaining - dt);
            }

            characterAnimator.SetFloat(MoveXId, _localMove.x);
            characterAnimator.SetFloat(MoveZId, _localMove.y);
            characterAnimator.SetFloat(SpeedId, _localMove.magnitude);
            characterAnimator.SetBool(IsLockedId, _isLockedOn);
            characterAnimator.SetBool(IsGroundedId, _isGrounded);
            characterAnimator.SetBool(IsGuardingId, _isGuarding && !_isDead);
            characterAnimator.SetBool(IsDeadId, _isDead);

            var targetBase = ResolvePlayerBaseStateHash();
            if (targetBase != _lastBaseStateHash)
            {
                characterAnimator.CrossFadeInFixedTime(targetBase, 0.06f, 0, 0f);
                _lastBaseStateHash = targetBase;
            }

            if (_move != MoveId.None)
            {
                _deflectImpactRemaining = 0f;
            }

            if (characterAnimator.layerCount > 1)
            {
                var wantUpper = !_isDead && _move == MoveId.None && (_isGuarding || _deflectImpactRemaining > 0f);
                _upperLayerWeight = _move != MoveId.None
                    ? 0f
                    : Mathf.MoveTowards(_upperLayerWeight, wantUpper ? 1f : 0f, 10f * dt);
                characterAnimator.SetLayerWeight(1, _upperLayerWeight);

                var targetUpper = wantUpper
                    ? (_deflectImpactRemaining > 0f ? StateUpperDeflect : StateUpperGuard)
                    : StateUpperEmpty;
                if (targetUpper != _lastUpperStateHash)
                {
                    characterAnimator.CrossFadeInFixedTime(targetUpper, 0.06f, 1, 0f);
                    _lastUpperStateHash = targetUpper;
                }
            }

            UpdateWeaponSheathAttachment(dt);

            var isSlashMove =
                _move == MoveId.Light_1 ||
                _move == MoveId.Light_2 ||
                _move == MoveId.Light_3 ||
                _move == MoveId.Iai_DrawSlash ||
                _move == MoveId.Golden_Counter ||
                _move == MoveId.Deathblow_Issen;
            var trailActive =
                (_move == MoveId.Mikiri_Counter && _phase == MovePhase.Active) ||
                (isSlashMove && (
                    _phase == MovePhase.Active ||
                    (_phase == MovePhase.Startup && _phaseFrame >= Mathf.Max(1, _phaseTotal - 2)) ||
                    (_phase == MovePhase.Recovery && _phaseFrame <= 3)));
            UpdateTrail(trailActive);
        }

        private int ResolvePlayerBaseStateHash()
        {
            if (_isDead) return StateDead;
            switch (_move)
            {
                case MoveId.Light_1: return StateLight1;
                case MoveId.Light_2: return StateLight2;
                case MoveId.Light_3: return StateLight3;
                case MoveId.Iai_Charge: return StateIaiCharge;
                case MoveId.Iai_DrawSlash: return StateIaiDrawSlash;
                case MoveId.Golden_Counter: return StateGoldenCounter;
                case MoveId.Talisman_Dash: return StateTalismanDash;
                case MoveId.Mikiri_Counter: return StateMikiriCounter;
                case MoveId.HeadStomp_Counter: return StateHeadStompCounter;
                case MoveId.Deathblow_Issen: return StateDeathblowIssen;
            }

            if (_isStaggered) return StateStagger;
            if (_isDashing) return StateDash;
            if (!_isGrounded) return StateJump;
            return StateLocomotion;
        }

        private void UpdateWeaponSheathAttachment(float dt)
        {
            if (sockets == null || sockets.HandRWeapon == null)
            {
                return;
            }

            var shouldSheathe =
                _move == MoveId.Iai_Charge ||
                (_move == MoveId.Iai_DrawSlash && _phase == MovePhase.Startup) ||
                (_move == MoveId.Deathblow_Issen && (_phase == MovePhase.Startup || (_phase == MovePhase.Recovery && _phaseFrame >= 24)));

            var wep = sockets.HandRWeapon;
            if (shouldSheathe && sockets.HipLSheath != null)
            {
                var sheath = sockets.HipLSheath;
                var targetPos = sheath.TransformPoint(new Vector3(0f, 0f, 0.03f));
                var targetRot = sheath.rotation * Quaternion.Euler(0f, 180f, 0f);
                var blend = 1f - Mathf.Exp(-24f * dt);
                wep.position = Vector3.Lerp(wep.position, targetPos, blend);
                wep.rotation = Quaternion.Slerp(wep.rotation, targetRot, blend);
            }
            else
            {
                var blend = 1f - Mathf.Exp(-30f * dt);
                wep.localPosition = Vector3.Lerp(wep.localPosition, _restWeaponPos, blend);
                wep.localRotation = Quaternion.Slerp(wep.localRotation, _restWeaponRot, blend);
            }
        }

        private void visPosGuard(ref Vector3 visPos, ref Quaternion visRot, ref Vector3 wepPos, ref Quaternion wepRot)
        {
            visPos = _restVisualPos + new Vector3(0f, -0.06f, 0f);
            visRot = _restVisualRot * Quaternion.Euler(4f, -12f, 0f);
            wepPos = _restWeaponPos + new Vector3(-0.22f, 0.24f, 0.22f);
            wepRot = Quaternion.Euler(-22f, -38f, 52f);
        }

        private void EvaluateGoldenCounter(float t, ref Vector3 visPos, ref Quaternion visRot, ref Vector3 wepPos, ref Quaternion wepRot, out bool trail, out float sharpness)
        {
            trail = _phase == MovePhase.Active;
            sharpness = 34f;
            if (_phase == MovePhase.Startup)
            {
                visRot = _restVisualRot * Quaternion.Euler(6f, -20f, 0f);
                wepPos = _restWeaponPos + new Vector3(0.20f, 0.16f, -0.08f);
                wepRot = Quaternion.Euler(-12f, -72f, 18f);
            }
            else if (_phase == MovePhase.Active)
            {
                visPos = _restVisualPos + new Vector3(0f, -0.08f, 0.22f);
                visRot = _restVisualRot * Quaternion.Euler(10f, 24f, 0f);
                wepPos = _restWeaponPos + new Vector3(Mathf.Lerp(0.18f, -0.18f, t), 0.12f, 0.26f);
                wepRot = Quaternion.Euler(8f, Mathf.Lerp(-72f, 76f, t), 18f);
            }
            else
            {
                visPos = Vector3.Lerp(_restVisualPos + new Vector3(0f, -0.08f, 0.18f), _restVisualPos, t);
                visRot = Quaternion.Slerp(_restVisualRot * Quaternion.Euler(10f, 24f, 0f), _restVisualRot, t);
                wepPos = Vector3.Lerp(_restWeaponPos + new Vector3(-0.18f, 0.10f, 0.20f), _restWeaponPos, t);
                wepRot = Quaternion.Slerp(Quaternion.Euler(8f, 76f, 18f), _restWeaponRot, t);
            }
        }

        private void visOrTalisman(float t, ref Vector3 visPos, ref Quaternion visRot, ref Vector3 wepPos, ref Quaternion wepRot, out float sharpness)
        {
            sharpness = 28f;
            if (_phase == MovePhase.Startup || _phase == MovePhase.Active)
            {
                visPos = _restVisualPos + new Vector3(0f, -0.12f, 0.26f);
                visRot = _restVisualRot * Quaternion.Euler(18f, 0f, 0f);
                wepPos = _restWeaponPos + new Vector3(0.16f, -0.08f, -0.22f);
                wepRot = Quaternion.Euler(18f, 25f, 0f);
            }
            else
            {
                visPos = Vector3.Lerp(_restVisualPos + new Vector3(0f, -0.10f, 0.16f), _restVisualPos, t);
                visRot = Quaternion.Slerp(_restVisualRot * Quaternion.Euler(12f, 0f, 0f), _restVisualRot, t);
                wepPos = Vector3.Lerp(_restWeaponPos + new Vector3(0.10f, -0.04f, -0.10f), _restWeaponPos, t);
                wepRot = Quaternion.Slerp(Quaternion.Euler(10f, 12f, 0f), _restWeaponRot, t);
            }
        }

        private void visOrMikiri(float t, ref Vector3 visPos, ref Quaternion visRot, ref Vector3 wepPos, ref Quaternion wepRot, out bool trail, out float sharpness)
        {
            trail = _phase == MovePhase.Active;
            sharpness = 34f;
            if (_phase == MovePhase.Startup || _phase == MovePhase.Active)
            {
                visPos = _restVisualPos + new Vector3(0f, -0.26f, 0.22f);
                visRot = _restVisualRot * Quaternion.Euler(20f, -14f, 0f);
                wepPos = _restWeaponPos + new Vector3(0.08f, -0.16f, 0.16f);
                wepRot = Quaternion.Euler(22f, -20f, 16f);
            }
            else
            {
                visPos = Vector3.Lerp(_restVisualPos + new Vector3(0f, -0.18f, 0.12f), _restVisualPos, t);
                visRot = Quaternion.Slerp(_restVisualRot * Quaternion.Euler(12f, -8f, 0f), _restVisualRot, t);
                wepPos = Vector3.Lerp(_restWeaponPos, _restWeaponPos, t);
                wepRot = Quaternion.Slerp(Quaternion.Euler(12f, -10f, 8f), _restWeaponRot, t);
            }
        }

        private void visOrHeadStomp(float t, ref Vector3 visPos, ref Quaternion visRot, ref Vector3 wepPos, ref Quaternion wepRot, out float sharpness)
        {
            sharpness = 30f;
            if (_phase == MovePhase.Startup || _phase == MovePhase.Active)
            {
                visRot = _restVisualRot * Quaternion.Euler(Mathf.Lerp(0f, -28f, t), 0f, 0f);
                wepPos = _restWeaponPos + new Vector3(0.14f, 0.24f, -0.10f);
                wepRot = Quaternion.Euler(-40f, 20f, 0f);
            }
            else
            {
                visRot = Quaternion.Slerp(_restVisualRot * Quaternion.Euler(-16f, 0f, 0f), _restVisualRot, t);
            }
        }

        private void EvaluateDeathblowIssen(
            float t,
            ref Vector3 visPos,
            ref Quaternion visRot,
            ref Vector3 wepPos,
            ref Quaternion wepRot,
            ref Vector3 sheathPos,
            Vector3 sheathMouthOffset,
            Quaternion sheathedWeaponRot,
            out bool trail,
            out float sharpness)
        {
            trail = false;
            var activeSheathPos = _restSheathPos + new Vector3(0f, -0.16f, 0.14f);
            if (_phase == MovePhase.Startup)
            {
                sheathPos = _restSheathPos + new Vector3(0f, -0.28f, 0.06f);
                visPos = _restVisualPos + new Vector3(0f, -0.32f, 0.08f);
                visRot = _restVisualRot * Quaternion.Euler(22f, -26f, 0f);
                wepPos = sheathPos + sheathMouthOffset;
                wepRot = sheathedWeaponRot;
                sharpness = 38f;
            }
            else if (_phase == MovePhase.Active)
            {
                trail = true;
                sheathPos = activeSheathPos;
                visPos = _restVisualPos + new Vector3(0f, -0.18f, 0.28f);
                visRot = _restVisualRot * Quaternion.Euler(14f, Mathf.Lerp(-26f, 38f, t), 0f);
                wepPos = Vector3.Lerp(activeSheathPos + sheathMouthOffset, _restWeaponPos + new Vector3(0.24f, 0.02f, 0.18f), t);
                wepRot = Quaternion.Euler(2f, Mathf.Lerp(-110f, 95f, t), 0f);
                sharpness = 65f;
            }
            else
            {
                // Motionless post-slash zanshin, then crisp snap into sheath at Recovery frame 30/36.
                var sheathSnap = Mathf.Clamp01((_phaseFrame - 24f) / 6f);
                sheathPos = Vector3.Lerp(activeSheathPos, _restSheathPos, sheathSnap);
                visPos = Vector3.Lerp(_restVisualPos + new Vector3(0f, -0.18f, 0.18f), _restVisualPos, sheathSnap);
                visRot = Quaternion.Slerp(_restVisualRot * Quaternion.Euler(10f, 38f, 0f), _restVisualRot * Quaternion.Euler(4f, -12f, 0f), sheathSnap);
                wepPos = Vector3.Lerp(_restWeaponPos + new Vector3(0.24f, 0.02f, 0.18f), sheathPos + sheathMouthOffset, sheathSnap);
                wepRot = Quaternion.Slerp(Quaternion.Euler(2f, 95f, 0f), sheathedWeaponRot, sheathSnap);
                sharpness = sheathSnap > 0.01f ? 42f : 18f;
            }
        }

        private void EvaluateLight1(float t, ref Vector3 visPos, ref Quaternion visRot, ref Vector3 wepPos, ref Quaternion wepRot, out bool trail)
        {
            trail = false;
            if (_phase == MovePhase.Startup)
            {
                visRot = _restVisualRot * Quaternion.Euler(4f, -14f, 0f);
                wepPos = _restWeaponPos + new Vector3(0.14f, 0.24f, -0.10f);
                wepRot = Quaternion.Euler(-22f, -55f, 25f);
            }
            else if (_phase == MovePhase.Active)
            {
                trail = true;
                visPos = _restVisualPos + new Vector3(0f, -0.04f, 0.12f);
                visRot = _restVisualRot * Quaternion.Euler(8f, 16f, 0f);
                var yaw = Mathf.Lerp(-55f, 65f, t);
                wepPos = _restWeaponPos + new Vector3(Mathf.Lerp(0.12f, -0.16f, t), 0.10f, 0.18f);
                wepRot = Quaternion.Euler(14f, yaw, 25f);
            }
            else
            {
                visPos = _restVisualPos + new Vector3(0f, -0.02f, Mathf.Lerp(0.10f, 0f, t));
                visRot = _restVisualRot * Quaternion.Euler(Mathf.Lerp(8f, 0f, t), Mathf.Lerp(16f, 0f, t), 0f);
                wepPos = Vector3.Lerp(_restWeaponPos + new Vector3(-0.16f, 0.08f, 0.16f), _restWeaponPos, t);
                wepRot = Quaternion.Slerp(Quaternion.Euler(14f, 65f, 25f), _restWeaponRot, t);
            }
        }

        private void EvaluateLight2(float t, ref Vector3 visPos, ref Quaternion visRot, ref Vector3 wepPos, ref Quaternion wepRot, out bool trail)
        {
            trail = false;
            if (_phase == MovePhase.Startup)
            {
                visRot = _restVisualRot * Quaternion.Euler(4f, 16f, 0f);
                wepPos = _restWeaponPos + new Vector3(-0.18f, -0.08f, -0.06f);
                wepRot = Quaternion.Euler(18f, 65f, -20f);
            }
            else if (_phase == MovePhase.Active)
            {
                trail = true;
                visPos = _restVisualPos + new Vector3(0f, -0.03f, 0.14f);
                visRot = _restVisualRot * Quaternion.Euler(6f, -18f, 0f);
                var yaw = Mathf.Lerp(65f, -60f, t);
                wepPos = _restWeaponPos + new Vector3(Mathf.Lerp(-0.18f, 0.16f, t), Mathf.Lerp(-0.04f, 0.22f, t), 0.18f);
                wepRot = Quaternion.Euler(-16f, yaw, -20f);
            }
            else
            {
                visPos = _restVisualPos + new Vector3(0f, -0.02f, Mathf.Lerp(0.12f, 0f, t));
                visRot = _restVisualRot * Quaternion.Euler(Mathf.Lerp(6f, 0f, t), Mathf.Lerp(-18f, 0f, t), 0f);
                wepPos = Vector3.Lerp(_restWeaponPos + new Vector3(0.16f, 0.20f, 0.14f), _restWeaponPos, t);
                wepRot = Quaternion.Slerp(Quaternion.Euler(-16f, -60f, -20f), _restWeaponRot, t);
            }
        }

        private void EvaluateLight3(float t, ref Vector3 visPos, ref Quaternion visRot, ref Vector3 wepPos, ref Quaternion wepRot, out bool trail)
        {
            trail = false;
            if (_phase == MovePhase.Startup)
            {
                visPos = _restVisualPos + new Vector3(0f, 0.04f, -0.06f);
                visRot = _restVisualRot * Quaternion.Euler(-8f, 0f, 0f);
                wepPos = _restWeaponPos + new Vector3(-0.06f, 0.48f, -0.08f);
                wepRot = Quaternion.Euler(-78f, 0f, 0f);
            }
            else if (_phase == MovePhase.Active)
            {
                trail = true;
                visPos = _restVisualPos + new Vector3(0f, -0.10f, 0.20f);
                visRot = _restVisualRot * Quaternion.Euler(14f, 0f, 0f);
                var pitch = Mathf.Lerp(-78f, 36f, t);
                wepPos = _restWeaponPos + new Vector3(-0.04f, Mathf.Lerp(0.45f, -0.08f, t), 0.24f);
                wepRot = Quaternion.Euler(pitch, 0f, 0f);
            }
            else
            {
                visPos = Vector3.Lerp(_restVisualPos + new Vector3(0f, -0.10f, 0.18f), _restVisualPos, t);
                visRot = Quaternion.Slerp(_restVisualRot * Quaternion.Euler(14f, 0f, 0f), _restVisualRot, t);
                wepPos = Vector3.Lerp(_restWeaponPos + new Vector3(-0.04f, -0.08f, 0.22f), _restWeaponPos, t);
                wepRot = Quaternion.Slerp(Quaternion.Euler(36f, 0f, 0f), _restWeaponRot, t);
            }
        }

        private void EvaluateIaiDraw(
            float t,
            ref Vector3 visPos,
            ref Quaternion visRot,
            ref Vector3 wepPos,
            ref Quaternion wepRot,
            ref Vector3 sheathPos,
            Vector3 sheathMouthOffset,
            Quaternion sheathedWeaponRot,
            out bool trail,
            out float sharpness)
        {
            trail = false;
            var activeSheathPos = _restSheathPos + new Vector3(0f, -0.18f, 0.16f);
            if (_phase == MovePhase.Startup)
            {
                sheathPos = _restSheathPos + new Vector3(0f, -0.27f, 0.06f);
                visPos = _restVisualPos + new Vector3(0f, -0.30f, 0.06f);
                visRot = _restVisualRot * Quaternion.Euler(18f, -24f, 0f);
                wepPos = sheathPos + sheathMouthOffset;
                wepRot = sheathedWeaponRot;
                sharpness = 30f;
            }
            else if (_phase == MovePhase.Active)
            {
                trail = true;
                sheathPos = activeSheathPos;
                visPos = _restVisualPos + new Vector3(0f, -0.20f, 0.24f);
                visRot = _restVisualRot * Quaternion.Euler(12f, Mathf.Lerp(-24f, 34f, t), 0f);
                var yaw = Mathf.Lerp(-105f, 85f, t);
                wepPos = Vector3.Lerp(activeSheathPos + sheathMouthOffset, _restWeaponPos + new Vector3(0.18f, 0.02f, 0.16f), t);
                wepRot = Quaternion.Euler(4f, yaw, 0f);
                sharpness = 55f;
            }
            else
            {
                var returnT = Mathf.Clamp01((t - 0.45f) / 0.55f);
                sheathPos = Vector3.Lerp(activeSheathPos, _restSheathPos, returnT);
                visPos = Vector3.Lerp(_restVisualPos + new Vector3(0f, -0.20f, 0.20f), _restVisualPos, returnT);
                visRot = Quaternion.Slerp(_restVisualRot * Quaternion.Euler(12f, 34f, 0f), _restVisualRot, returnT);
                wepPos = Vector3.Lerp(_restWeaponPos + new Vector3(0.18f, 0.02f, 0.16f), _restWeaponPos, returnT);
                wepRot = Quaternion.Slerp(Quaternion.Euler(4f, 85f, 0f), _restWeaponRot, returnT);
                sharpness = 14f;
            }
        }

        private void UpdateTrail(bool active)
        {
            if (bladeTrail == null)
            {
                return;
            }

            if (active && !bladeTrail.emitting)
            {
                var isGold = _move == MoveId.Golden_Counter || _move == MoveId.Deathblow_Issen || (_move == MoveId.Iai_DrawSlash && _isFullCharged);
                float width;
                float duration;
                if (_move == MoveId.Deathblow_Issen)
                {
                    width = 1.95f;
                    duration = 0.28f;
                }
                else if (isGold)
                {
                    width = 1.75f;
                    duration = 0.24f;
                }
                else if (_move == MoveId.Iai_DrawSlash)
                {
                    width = 1.35f;
                    duration = 0.21f;
                }
                else
                {
                    width = 1.15f;
                    duration = 0.20f;
                }

                bladeTrail.widthMultiplier = width;
                bladeTrail.time = duration;
                var startCol = isGold
                    ? new Color(1.0f, 0.965f, 0.84f, 0.98f)
                    : new Color(0.94f, 0.91f, 0.85f, 0.92f);
                var midCol = new Color(0.08f, 0.09f, 0.11f, 0.95f);
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(startCol, 0f),
                        new GradientColorKey(midCol, 0.20f),
                        new GradientColorKey(midCol, 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(startCol.a, 0f),
                        new GradientAlphaKey(0.92f, 0.35f),
                        new GradientAlphaKey(0f, 1f)
                    });
                bladeTrail.colorGradient = grad;
                bladeTrail.emitting = true;
            }
            else if (!active && bladeTrail.emitting)
            {
                bladeTrail.emitting = false;
            }
        }

        private void UpdateBillboardFlash(
            ref float elapsed,
            Transform root,
            Renderer[] renderers,
            float duration,
            float minScale,
            float maxScale,
            float dt)
        {
            if (elapsed < 0f || root == null)
            {
                return;
            }

            elapsed += dt;
            if (elapsed >= duration)
            {
                elapsed = -1f;
                root.gameObject.SetActive(false);
                return;
            }

            var norm = elapsed / duration;
            var ease = 1f - (1f - norm) * (1f - norm);
            var scale = Mathf.Lerp(minScale, maxScale, ease);
            var alpha = 1f - norm * norm;

            var cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                root.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
            }

            root.localScale = new Vector3(scale, scale, 1f);
            if (renderers != null)
            {
                var c = Color.Lerp(new Color(1f, 0.965f, 0.84f, alpha), new Color(0.95f, 0.788f, 0.42f, alpha), norm * 0.5f);
                _flashBlock.SetColor(BaseColorId, c);
                _flashBlock.SetColor(ColorId, c);
                for (var i = 0; i < renderers.Length; i++)
                {
                    renderers[i].SetPropertyBlock(_flashBlock);
                }
            }
        }
    }
}
