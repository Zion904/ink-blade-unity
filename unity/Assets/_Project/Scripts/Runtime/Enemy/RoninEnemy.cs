using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Combat;
using UnityEngine;

namespace InkBlade.Enemy
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class RoninEnemy : MonoBehaviour
    {
        private const float ArenaSafeRadius = 14.5f;
        private const float AutoResetSeconds = 3.0f;

        [SerializeField] private WhiteboxRoninAnimator animatorView;
        [SerializeField] private LockOnTarget lockOnTarget;
        [SerializeField] private Transform chestTalisman;
        [SerializeField] private Transform cameraLockAnchor;

        private CharacterController _controller;
        private readonly CombatVitalStats _vitals = CombatVitalStats.CreateRonin();
        private readonly RoninStateMachine _fsm = new RoninStateMachine();
        private Vector3 _spawnPos;
        private Quaternion _spawnRot;
        private Vector3 _desiredHorizontalVelocity;
        private Vector3 _faceDirection = Vector3.back;
        private float _deadTimer;
        private bool _isHitstop;
        private CombatAudioSynth _audioSynth;
        private OverShoulderCameraRig _cameraRig;

        public void SetHitstop(bool active)
        {
            _isHitstop = active;
        }

        public CombatVitalStats Vitals => _vitals;
        public RoninStateMachine StateMachine => _fsm;
        public Transform ChestTalisman => chestTalisman;
        public Transform CameraLockAnchor => cameraLockAnchor;
        public bool IsPostureBroken => _vitals.IsPostureBroken;
        public bool IsDead => _vitals.IsDead || _fsm.State == RoninState.DefeatedDead;
        public bool IsFrozenForDeathblow => _fsm.State == RoninState.DefeatedFrozen;
        public Vector2 LocalMoveSpeedNormalized { get; private set; }

        public bool IsAiPaused
        {
            get => _fsm.IsPaused;
            set => _fsm.IsPaused = value;
        }

        public void Configure(
            WhiteboxRoninAnimator anim,
            LockOnTarget target,
            Transform talismanSocket,
            Transform lockAnchorSocket)
        {
            animatorView = anim;
            lockOnTarget = target;
            chestTalisman = talismanSocket;
            cameraLockAnchor = lockAnchorSocket;
        }

        public void BindFeedback(CombatAudioSynth audioSynth, OverShoulderCameraRig cameraRig)
        {
            _audioSynth = audioSynth;
            _cameraRig = cameraRig;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (animatorView == null) animatorView = GetComponent<WhiteboxRoninAnimator>();
            if (lockOnTarget == null) lockOnTarget = GetComponent<LockOnTarget>();
            if (chestTalisman == null) chestTalisman = transform.Find("Chest_Talisman");
            if (cameraLockAnchor == null) cameraLockAnchor = transform.Find("Camera_LockAnchor");
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;

            _fsm.OnPerilousWarningStarted += HandlePerilousWarning;
        }

        private void OnDestroy()
        {
            _fsm.OnPerilousWarningStarted -= HandlePerilousWarning;
        }

        public void TickFromCombatClock(int currentFrame, Vector3 playerPosition)
        {
            if (_fsm.State == RoninState.DefeatedDead)
            {
                return;
            }

            _vitals.Tick(currentFrame, out var detonation);
            if (detonation.Triggered)
            {
                animatorView?.TriggerInkDetonateBurst();
                _audioSynth?.PlayTalismanDetonate();
                _cameraRig?.TriggerShake(0.14f, 0.20f);
                if (detonation.CausedPostureBreak)
                {
                    _fsm.NotifyPostureBroken();
                }
            }

            var toPlayer = playerPosition - transform.position;
            toPlayer.y = 0f;
            var distance = toPlayer.magnitude;
            if (distance > 1e-4f && _fsm.State != RoninState.DefeatedFrozen && _fsm.State != RoninState.PostureBroken)
            {
                _faceDirection = toPlayer / distance;
            }

            _fsm.Tick(distance, _vitals.IsPostureBroken, _vitals.IsDead);

            // Disable CharacterController while frozen/dead so player 6.0m Deathblow_Issen slices straight through without capsule blocking.
            var solid = _fsm.State != RoninState.DefeatedFrozen && _fsm.State != RoninState.DefeatedDead;
            if (_controller != null && _controller.enabled != solid)
            {
                _controller.enabled = solid;
            }
            if (_controller != null && _controller.detectCollisions != solid)
            {
                _controller.detectCollisions = solid;
            }

            if (lockOnTarget != null)
            {
                lockOnTarget.IsTargetable = solid;
            }

            var forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.back;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            _desiredHorizontalVelocity = forward * _fsm.GetForwardSpeed() + right * _fsm.GetStrafeSpeed();
        }

        private void Update()
        {
            if (_isHitstop)
            {
                animatorView?.SetPose(
                    _fsm.State,
                    _fsm.CurrentMove,
                    _fsm.MoveFrame,
                    _vitals.HasActiveTalisman,
                    _vitals.IsPostureBroken,
                    true);
                return;
            }

            if (_fsm.State == RoninState.DefeatedFrozen || _fsm.State == RoninState.DefeatedDead)
            {
                if (_fsm.State == RoninState.DefeatedDead)
                {
                    _deadTimer += Time.deltaTime;
                    if (_deadTimer >= AutoResetSeconds)
                    {
                        ResetForDuel();
                    }
                }

                // Skip CharacterController.Move and rotation while detectCollisions is false so Ronin never falls through ground.
                LocalMoveSpeedNormalized = Vector2.zero;
                animatorView?.SetLocomotion(LocalMoveSpeedNormalized);
                animatorView?.SetPose(
                    _fsm.State,
                    _fsm.CurrentMove,
                    _fsm.MoveFrame,
                    _vitals.HasActiveTalisman,
                    _vitals.IsPostureBroken,
                    false);
                return;
            }

            var dt = Time.deltaTime;
            var targetLocal = _fsm.State == RoninState.PostureBroken
                ? Vector2.zero
                : new Vector2(
                    Mathf.Clamp(Vector3.Dot(_desiredHorizontalVelocity, transform.right) / 1.65f, -1f, 1f),
                    Mathf.Clamp(Vector3.Dot(_desiredHorizontalVelocity, transform.forward) / 3.8f, -1f, 1f));
            LocalMoveSpeedNormalized = Vector2.Lerp(LocalMoveSpeedNormalized, targetLocal, 1f - Mathf.Exp(-12f * dt));

            var horizontalDelta = SamuraiMotor.ClampHorizontalDeltaToRadius(
                transform.position,
                _desiredHorizontalVelocity * dt,
                ArenaSafeRadius);
            var verticalDelta = (_controller.isGrounded ? -2f : -20f) * dt;
            _controller.Move(new Vector3(horizontalDelta.x, verticalDelta, horizontalDelta.z));

            if (_fsm.State != RoninState.PostureBroken && _faceDirection.sqrMagnitude > 1e-4f)
            {
                var turnRate = _fsm.State == RoninState.Attack ? 240f : 420f;
                var targetRot = Quaternion.LookRotation(_faceDirection.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnRate * dt);
            }

            animatorView?.SetLocomotion(LocalMoveSpeedNormalized);
            animatorView?.SetPose(
                _fsm.State,
                _fsm.CurrentMove,
                _fsm.MoveFrame,
                _vitals.HasActiveTalisman,
                _vitals.IsPostureBroken,
                false);
        }

        public bool TryGetActiveAttackHit(out RoninAttackHitInfo info)
        {
            return _fsm.TryGetActiveHitInfo(out info);
        }

        public void ReceiveAttackHit(int hpDamage, int postureDamage, int internalInjury, bool isHeavy)
        {
            if (_fsm.State == RoninState.DefeatedFrozen || _fsm.State == RoninState.DefeatedDead)
            {
                return;
            }

            var hpBroke = _vitals.AddHpDamage(hpDamage);
            _vitals.AddInternalInjury(internalInjury);
            var postureBroke = _vitals.AddPostureDamage(postureDamage);

            if (hpBroke || postureBroke)
            {
                _fsm.NotifyPostureBroken();
            }
            else if (isHeavy && _fsm.State != RoninState.Attack && !_vitals.IsPostureBroken)
            {
                _fsm.EnterStagger(12);
            }
        }

        public void ReceiveTalismanHit(int baseHpDamage, int postureDamage)
        {
            if (_fsm.State == RoninState.DefeatedFrozen || _fsm.State == RoninState.DefeatedDead)
            {
                return;
            }

            _vitals.AddHpDamage(baseHpDamage);
            _vitals.AddPostureDamage(postureDamage);
            _vitals.ApplyTalisman(CombatVitalStats.DefaultTalismanDelayFrames);
            _audioSynth?.PlayTalismanStick();
        }

        public void ReceiveDeflectResult(DefenseResolution resolution)
        {
            var broke = _vitals.AddPostureDamage(resolution.EnemyPostureDamage);
            _vitals.AddInternalInjury(resolution.EnemyInternalInjury);
            if (broke)
            {
                _fsm.NotifyPostureBroken();
            }
            else
            {
                _fsm.NotifyDeflected(_fsm.IsFinalHitOfCurrentMove());
            }
        }

        public void ReceivePerilousCounter(PerilousCounterResolution resolution)
        {
            var hpBroke = _vitals.AddHpDamage(resolution.EnemyHpDamage);
            _vitals.AddInternalInjury(resolution.EnemyInternalInjury);
            var postureBroke = _vitals.AddPostureDamage(resolution.EnemyPostureDamage);
            if (hpBroke || postureBroke)
            {
                _fsm.NotifyPostureBroken();
            }
            else
            {
                _fsm.NotifyPerilousCountered(resolution.EnemyStaggerFrames);
            }
        }

        public void BeginDeathblowFreeze()
        {
            _fsm.NotifyDeathblowStarted();
            _desiredHorizontalVelocity = Vector3.zero;
        }

        public void TriggerDeathblowBurst()
        {
            _vitals.ExecuteLethalDeathblow();
            _fsm.NotifyDeathblowBurst();
            _deadTimer = 0f;
            animatorView?.TriggerInkDetonateBurst();
        }

        public void ResetForDuel()
        {
            var wasEnabled = _controller != null && _controller.enabled;
            if (_controller != null)
            {
                _controller.enabled = false;
                _controller.detectCollisions = true;
            }
            transform.SetPositionAndRotation(_spawnPos, _spawnRot);
            if (_controller != null)
            {
                _controller.enabled = wasEnabled;
            }

            _vitals.ResetToFull(0);
            _fsm.Reset();
            _desiredHorizontalVelocity = Vector3.zero;
            LocalMoveSpeedNormalized = Vector2.zero;
            _deadTimer = 0f;
            if (lockOnTarget != null)
            {
                lockOnTarget.IsTargetable = true;
            }
        }

        private void HandlePerilousWarning(RoninMoveId move)
        {
            _audioSynth?.PlayPerilousWarning();
        }
    }
}
