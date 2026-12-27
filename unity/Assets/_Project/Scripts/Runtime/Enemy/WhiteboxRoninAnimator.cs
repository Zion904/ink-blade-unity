using InkBlade.Combat;
using UnityEngine;

namespace InkBlade.Enemy
{
    public sealed class WhiteboxRoninAnimator : MonoBehaviour
    {
        private const float BurstDuration = 0.36f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MoveXId = Animator.StringToHash("MoveX");
        private static readonly int MoveZId = Animator.StringToHash("MoveZ");
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int IsDeadId = Animator.StringToHash("IsDead");

        private static readonly int StateLocomotion = Animator.StringToHash("Locomotion");
        private static readonly int StateCombo1 = Animator.StringToHash("Combo_2_Hit1");
        private static readonly int StateCombo2 = Animator.StringToHash("Combo_2_Hit2");
        private static readonly int StateDelayedHeavy = Animator.StringToHash("DelayedHeavy");
        private static readonly int StatePerilousThrust = Animator.StringToHash("Perilous_Thrust");
        private static readonly int StatePerilousSweep = Animator.StringToHash("Perilous_Sweep");
        private static readonly int StateStagger = Animator.StringToHash("Stagger");
        private static readonly int StatePostureBroken = Animator.StringToHash("PostureBroken");
        private static readonly int StateDefeatedFrozen = Animator.StringToHash("DefeatedFrozen");
        private static readonly int StateDefeatedDead = Animator.StringToHash("DefeatedDead");

        [SerializeField] private Transform visualRoot;
        [SerializeField] private Animator characterAnimator;
        [SerializeField] private Transform weaponSocket;
        [SerializeField] private TrailRenderer bladeTrail;
        [SerializeField] private Transform heavyGlint;
        [SerializeField] private Transform talismanSeal;
        [SerializeField] private Transform detonateRing;
        [SerializeField] private Transform deathblowMarker;

        private Vector3 _restVisualPos;
        private Quaternion _restVisualRot;
        private Vector3 _restWeaponPos;
        private Quaternion _restWeaponRot;
        private Renderer[] _ringRenderers;
        private MaterialPropertyBlock _ringBlock;
        private float _burstElapsed = -1f;

        private RoninState _state;
        private RoninMoveId _move;
        private int _moveFrame;
        private bool _hasTalisman;
        private bool _isPostureBroken;
        private bool _isHitstop;
        private Vector2 _localMove;
        private int _lastStateHash;

        private bool HasValidHumanoidAnimator =>
            characterAnimator != null &&
            characterAnimator.runtimeAnimatorController != null &&
            characterAnimator.avatar != null &&
            characterAnimator.avatar.isHuman &&
            characterAnimator.avatar.isValid;

        public void Configure(
            Transform visual,
            Transform weapon,
            TrailRenderer trail,
            Transform glint,
            Transform seal,
            Transform ring,
            Transform deathblowDot,
            Animator animator = null)
        {
            visualRoot = visual;
            weaponSocket = weapon;
            bladeTrail = trail;
            heavyGlint = glint;
            talismanSeal = seal;
            detonateRing = ring;
            deathblowMarker = deathblowDot;
            characterAnimator = animator;
        }

        public void SetLocomotion(Vector2 localMove)
        {
            _localMove = localMove;
        }

        private void Awake()
        {
            if (visualRoot == null) visualRoot = transform.Find("Visual");
            if (characterAnimator == null && visualRoot != null)
            {
                characterAnimator = visualRoot.GetComponentInChildren<Animator>(true);
            }
            if (weaponSocket == null) weaponSocket = transform.Find("Hand_R_Weapon");

            if (visualRoot != null)
            {
                _restVisualPos = visualRoot.localPosition;
                _restVisualRot = visualRoot.localRotation;
            }

            if (weaponSocket != null)
            {
                _restWeaponPos = weaponSocket.localPosition;
                _restWeaponRot = weaponSocket.localRotation;
            }

            _ringBlock = new MaterialPropertyBlock();
            if (detonateRing != null)
            {
                _ringRenderers = detonateRing.GetComponentsInChildren<Renderer>(true);
                detonateRing.gameObject.SetActive(false);
            }

            if (heavyGlint != null) heavyGlint.gameObject.SetActive(false);
            if (talismanSeal != null) talismanSeal.gameObject.SetActive(false);
            if (deathblowMarker != null) deathblowMarker.gameObject.SetActive(false);
            if (bladeTrail != null) bladeTrail.emitting = false;
        }

        public void SetPose(RoninState state, RoninMoveId move, int moveFrame, bool hasTalisman, bool isPostureBroken, bool isHitstop = false)
        {
            _state = state;
            _move = move;
            _moveFrame = moveFrame;
            _hasTalisman = hasTalisman;
            _isPostureBroken = isPostureBroken;
            _isHitstop = isHitstop;
        }

        public void TriggerInkDetonateBurst()
        {
            _burstElapsed = 0f;
            if (detonateRing != null)
            {
                detonateRing.gameObject.SetActive(true);
            }
        }

        private void LateUpdate()
        {
            UpdateBurstRing(Time.unscaledDeltaTime);
            UpdateMarkers();

            if (HasValidHumanoidAnimator)
            {
                UpdateHumanoidAnimator();
                return;
            }

            if (_isHitstop)
            {
                return;
            }

            var visPos = _restVisualPos;
            var visRot = _restVisualRot;
            var wepPos = _restWeaponPos;
            var wepRot = _restWeaponRot;
            var trailActive = false;
            var glintActive = false;
            var sharpness = 16f;

            switch (_state)
            {
                case RoninState.Attack:
                    EvaluateAttackPose(ref visPos, ref visRot, ref wepPos, ref wepRot, out trailActive, out glintActive, out sharpness);
                    break;
                case RoninState.Staggered:
                    visPos = _restVisualPos + new Vector3(0f, -0.05f, -0.18f);
                    visRot = _restVisualRot * Quaternion.Euler(-16f, 10f, 0f);
                    wepPos = _restWeaponPos + new Vector3(0.18f, 0.08f, -0.14f);
                    wepRot = Quaternion.Euler(-28f, 40f, 35f);
                    sharpness = 22f;
                    break;
                case RoninState.PostureBroken:
                    // Kneeling posture exposing the pulsing cinnabar deathblow marker.
                    visPos = _restVisualPos + new Vector3(0f, -0.34f, 0.08f);
                    visRot = _restVisualRot * Quaternion.Euler(22f, 0f, 0f);
                    wepPos = _restWeaponPos + new Vector3(0.16f, -0.26f, -0.12f);
                    wepRot = Quaternion.Euler(48f, 18f, 12f);
                    sharpness = 12f;
                    break;
                case RoninState.DefeatedFrozen:
                    // Upright breathless freeze awaiting delayed sheath burst.
                    visPos = _restVisualPos;
                    visRot = _restVisualRot * Quaternion.Euler(6f, 0f, 0f);
                    wepPos = _restWeaponPos + new Vector3(0.08f, -0.08f, 0f);
                    wepRot = _restWeaponRot;
                    sharpness = 30f;
                    break;
                case RoninState.DefeatedDead:
                    visPos = _restVisualPos + new Vector3(0f, -0.78f, -0.35f);
                    visRot = _restVisualRot * Quaternion.Euler(-84f, 18f, 0f);
                    wepPos = _restWeaponPos + new Vector3(0.32f, -0.60f, -0.20f);
                    wepRot = Quaternion.Euler(65f, 35f, 80f);
                    sharpness = 10f;
                    break;
            }

            if (heavyGlint != null && heavyGlint.gameObject.activeSelf != glintActive)
            {
                heavyGlint.gameObject.SetActive(glintActive);
            }

            var blend = 1f - Mathf.Exp(-sharpness * Time.deltaTime);
            if (visualRoot != null)
            {
                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, visPos, blend);
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, visRot, blend);
            }

            if (weaponSocket != null)
            {
                weaponSocket.localPosition = Vector3.Lerp(weaponSocket.localPosition, wepPos, blend);
                weaponSocket.localRotation = Quaternion.Slerp(weaponSocket.localRotation, wepRot, blend);
            }

            if (bladeTrail != null && bladeTrail.emitting != trailActive)
            {
                bladeTrail.emitting = trailActive;
            }
        }

        private void UpdateHumanoidAnimator()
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
            characterAnimator.SetFloat(MoveXId, _localMove.x);
            characterAnimator.SetFloat(MoveZId, _localMove.y);
            characterAnimator.SetFloat(SpeedId, _localMove.magnitude);
            characterAnimator.SetBool(IsDeadId, _state == RoninState.DefeatedDead);

            var targetHash = ResolveRoninStateHash();
            if (targetHash != _lastStateHash)
            {
                characterAnimator.CrossFadeInFixedTime(targetHash, 0.06f, 0, 0f);
                _lastStateHash = targetHash;
            }

            var glintActive = _state == RoninState.Attack && _move == RoninMoveId.DelayedHeavy && _moveFrame >= 24 && _moveFrame <= 38;
            if (heavyGlint != null && heavyGlint.gameObject.activeSelf != glintActive)
            {
                heavyGlint.gameObject.SetActive(glintActive);
            }

            var trailActive = _state == RoninState.Attack && (
                (_move == RoninMoveId.Combo_2 && ((_moveFrame >= 17 && _moveFrame <= 24) || (_moveFrame >= 35 && _moveFrame <= 42))) ||
                (_move == RoninMoveId.DelayedHeavy && _moveFrame >= 37 && _moveFrame <= 45) ||
                (_move == RoninMoveId.Perilous_Thrust && _moveFrame >= 23 && _moveFrame <= 32) ||
                (_move == RoninMoveId.Perilous_Sweep && _moveFrame >= 25 && _moveFrame <= 34));
            if (bladeTrail != null && bladeTrail.emitting != trailActive)
            {
                bladeTrail.emitting = trailActive;
            }
        }

        private int ResolveRoninStateHash()
        {
            switch (_state)
            {
                case RoninState.DefeatedDead: return StateDefeatedDead;
                case RoninState.DefeatedFrozen: return StateDefeatedFrozen;
                case RoninState.PostureBroken: return StatePostureBroken;
                case RoninState.Staggered: return StateStagger;
                case RoninState.Attack:
                    switch (_move)
                    {
                        case RoninMoveId.Combo_2: return _moveFrame <= 22 ? StateCombo1 : StateCombo2;
                        case RoninMoveId.DelayedHeavy: return StateDelayedHeavy;
                        case RoninMoveId.Perilous_Thrust: return StatePerilousThrust;
                        case RoninMoveId.Perilous_Sweep: return StatePerilousSweep;
                    }
                    break;
            }
            return StateLocomotion;
        }

        private void EvaluateAttackPose(
            ref Vector3 visPos,
            ref Quaternion visRot,
            ref Vector3 wepPos,
            ref Quaternion wepRot,
            out bool trail,
            out bool glint,
            out float sharpness)
        {
            trail = false;
            glint = false;
            sharpness = 24f;

            switch (_move)
            {
                case RoninMoveId.Combo_2:
                    if (_moveFrame <= 18)
                    {
                        visRot = _restVisualRot * Quaternion.Euler(4f, -18f, 0f);
                        wepPos = _restWeaponPos + new Vector3(0.18f, 0.22f, -0.10f);
                        wepRot = Quaternion.Euler(-14f, -62f, 18f);
                    }
                    else if (_moveFrame <= 22)
                    {
                        trail = true;
                        var t = (_moveFrame - 18f) / 4f;
                        visPos = _restVisualPos + new Vector3(0f, -0.05f, 0.16f);
                        visRot = _restVisualRot * Quaternion.Euler(8f, 20f, 0f);
                        wepRot = Quaternion.Euler(8f, Mathf.Lerp(-62f, 70f, t), 18f);
                        sharpness = 35f;
                    }
                    else if (_moveFrame <= 36)
                    {
                        visRot = _restVisualRot * Quaternion.Euler(4f, 18f, 0f);
                        wepPos = _restWeaponPos + new Vector3(-0.20f, 0.14f, -0.08f);
                        wepRot = Quaternion.Euler(6f, 72f, -18f);
                    }
                    else if (_moveFrame <= 40)
                    {
                        trail = true;
                        var t = (_moveFrame - 36f) / 4f;
                        visPos = _restVisualPos + new Vector3(0f, -0.05f, 0.18f);
                        visRot = _restVisualRot * Quaternion.Euler(8f, -20f, 0f);
                        wepRot = Quaternion.Euler(-6f, Mathf.Lerp(72f, -68f, t), -18f);
                        sharpness = 35f;
                    }
                    break;

                case RoninMoveId.DelayedHeavy:
                    if (_moveFrame <= 38)
                    {
                        glint = _moveFrame >= 24 && _moveFrame <= 38;
                        visPos = _restVisualPos + new Vector3(0f, 0.04f, -0.08f);
                        visRot = _restVisualRot * Quaternion.Euler(-10f, 0f, 0f);
                        wepPos = _restWeaponPos + new Vector3(-0.08f, 0.62f, -0.10f);
                        wepRot = Quaternion.Euler(-85f, 0f, 0f);
                        sharpness = 14f;
                    }
                    else if (_moveFrame <= 43)
                    {
                        trail = true;
                        var t = (_moveFrame - 38f) / 5f;
                        visPos = _restVisualPos + new Vector3(0f, -0.12f, 0.24f);
                        visRot = _restVisualRot * Quaternion.Euler(16f, 0f, 0f);
                        wepPos = _restWeaponPos + new Vector3(-0.04f, Mathf.Lerp(0.55f, -0.12f, t), 0.26f);
                        wepRot = Quaternion.Euler(Mathf.Lerp(-85f, 38f, t), 0f, 0f);
                        sharpness = 42f;
                    }
                    break;

                case RoninMoveId.Perilous_Thrust:
                    if (_moveFrame <= 24)
                    {
                        // Deep rear pull-back aiming straight at the player.
                        visPos = _restVisualPos + new Vector3(0f, -0.16f, -0.14f);
                        visRot = _restVisualRot * Quaternion.Euler(14f, -12f, 0f);
                        wepPos = _restWeaponPos + new Vector3(0.12f, -0.06f, -0.45f);
                        wepRot = Quaternion.Euler(0f, 0f, 0f);
                    }
                    else if (_moveFrame <= 30)
                    {
                        trail = true;
                        visPos = _restVisualPos + new Vector3(0f, -0.14f, 0.34f);
                        visRot = _restVisualRot * Quaternion.Euler(18f, 0f, 0f);
                        wepPos = _restWeaponPos + new Vector3(0.02f, -0.04f, 0.56f);
                        wepRot = Quaternion.Euler(0f, 0f, 0f);
                        sharpness = 45f;
                    }
                    break;

                case RoninMoveId.Perilous_Sweep:
                    if (_moveFrame <= 26)
                    {
                        // Low crouch coiled right preparing ground-hugging 200 deg sweep.
                        visPos = _restVisualPos + new Vector3(0f, -0.34f, -0.04f);
                        visRot = _restVisualRot * Quaternion.Euler(20f, -30f, 0f);
                        wepPos = _restWeaponPos + new Vector3(0.28f, -0.46f, -0.14f);
                        wepRot = Quaternion.Euler(6f, -108f, 0f);
                    }
                    else if (_moveFrame <= 32)
                    {
                        trail = true;
                        var t = (_moveFrame - 26f) / 6f;
                        visPos = _restVisualPos + new Vector3(0f, -0.30f, 0.16f);
                        visRot = _restVisualRot * Quaternion.Euler(18f, Mathf.Lerp(-30f, 45f, t), 0f);
                        wepPos = _restWeaponPos + new Vector3(Mathf.Lerp(0.28f, -0.28f, t), -0.44f, 0.24f);
                        wepRot = Quaternion.Euler(6f, Mathf.Lerp(-108f, 96f, t), 0f);
                        sharpness = 45f;
                    }
                    break;
            }
        }

        private void UpdateMarkers()
        {
            var cam = UnityEngine.Camera.main;
            if (talismanSeal != null)
            {
                if (talismanSeal.gameObject.activeSelf != _hasTalisman)
                {
                    talismanSeal.gameObject.SetActive(_hasTalisman);
                }
                if (_hasTalisman)
                {
                    var pulse = 1f + Mathf.Sin(Time.unscaledTime * 28f) * 0.18f;
                    talismanSeal.localScale = new Vector3(0.24f * pulse, 0.36f * pulse, 0.03f);
                    if (cam != null)
                    {
                        talismanSeal.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
                    }
                }
            }

            if (deathblowMarker != null)
            {
                if (deathblowMarker.gameObject.activeSelf != _isPostureBroken)
                {
                    deathblowMarker.gameObject.SetActive(_isPostureBroken);
                }
                if (_isPostureBroken)
                {
                    var pulse = 0.28f + Mathf.Sin(Time.unscaledTime * 16f) * 0.08f;
                    deathblowMarker.localScale = Vector3.one * pulse;
                    if (cam != null)
                    {
                        deathblowMarker.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up) * Quaternion.Euler(0f, 0f, 45f);
                    }
                }
            }
        }

        private void UpdateBurstRing(float dt)
        {
            if (_burstElapsed < 0f || detonateRing == null)
            {
                return;
            }

            _burstElapsed += dt;
            if (_burstElapsed >= BurstDuration)
            {
                _burstElapsed = -1f;
                detonateRing.gameObject.SetActive(false);
                return;
            }

            var norm = _burstElapsed / BurstDuration;
            var ease = 1f - (1f - norm) * (1f - norm);
            var scale = Mathf.Lerp(0.6f, 4.2f, ease);
            var alpha = 1f - norm * norm;
            detonateRing.localScale = new Vector3(scale, scale, 1f);

            if (_ringRenderers != null)
            {
                var c = Color.Lerp(new Color(0.82f, 0.24f, 0.16f, alpha), new Color(0.11f, 0.12f, 0.14f, alpha * 0.85f), norm * 0.65f);
                _ringBlock.SetColor(BaseColorId, c);
                _ringBlock.SetColor(ColorId, c);
                for (var i = 0; i < _ringRenderers.Length; i++)
                {
                    _ringRenderers[i].SetPropertyBlock(_ringBlock);
                }
            }
        }
    }
}
