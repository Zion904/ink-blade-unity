using System.Collections.Generic;
using InkBlade.Arena;
using InkBlade.Character;
using InkBlade.Enemy;
using UnityEngine;

namespace InkBlade.Combat
{
    public sealed class BladeHitDetector : MonoBehaviour
    {
        private readonly Collider[] _overlapBuffer = new Collider[32];
        private readonly HashSet<int> _hitIds = new HashSet<int>();

        [SerializeField] private CharacterSockets sockets;

        private int _lastAttackId = -1;
        private bool _hasPrevSample;
        private bool _hasAttackStartPos;
        private Vector3 _attackStartRootPos;
        private Vector3 _prevRootPos;
        private Vector3 _prevBasePos;
        private Vector3 _prevTipPos;

        public void Configure(CharacterSockets characterSockets)
        {
            sockets = characterSockets;
        }

        private void Awake()
        {
            if (sockets == null) sockets = GetComponent<CharacterSockets>();
        }

        public void MarkAttackStart(Vector3 worldRootPos)
        {
            _attackStartRootPos = worldRootPos;
            _hasAttackStartPos = true;
        }

        public void ResetSweep()
        {
            _hasPrevSample = false;
        }

        public void DetectHits(
            CombatStateMachine fsm,
            SamuraiMotor motor,
            CombatAudioSynth audioSynth,
            InkBlade.Camera.OverShoulderCameraRig cameraRig,
            out int slicedNow,
            out int dummiesHitNow)
        {
            slicedNow = 0;
            dummiesHitNow = 0;

            if (fsm == null || !fsm.IsInActiveHitWindow || sockets == null)
            {
                _hasPrevSample = false;
                return;
            }

            if (fsm.AttackInstanceId != _lastAttackId)
            {
                _lastAttackId = fsm.AttackInstanceId;
                _hitIds.Clear();
                _hasPrevSample = false;
            }

            var isIai = fsm.CurrentMove == MoveId.Iai_DrawSlash;
            var isHeavy = isIai ||
                          fsm.CurrentMove == MoveId.Light_3 ||
                          fsm.CurrentMove == MoveId.Golden_Counter ||
                          fsm.CurrentMove == MoveId.Deathblow_Issen;
            var rootPos = transform.position + Vector3.up * 1.15f;
            var basePos = sockets.BladeBase != null ? sockets.BladeBase.position : rootPos;
            var tipPos = sockets.BladeTip != null ? sockets.BladeTip.position : rootPos + transform.forward * 1.1f;

            if (!_hasPrevSample)
            {
                _prevRootPos = _hasAttackStartPos
                    ? _attackStartRootPos + Vector3.up * 1.15f
                    : rootPos - transform.forward * (isIai ? 1.2f : 0.45f);
                _hasAttackStartPos = false;
                _prevBasePos = basePos;
                _prevTipPos = tipPos;
                _hasPrevSample = true;
            }

            // 1. Tight blade-segment sweep.
            ProcessCapsule(basePos, tipPos, isIai ? 0.50f : 0.30f, fsm, motor, audioSynth, cameraRig, isIai, isHeavy, ref slicedNow, ref dummiesHitNow);
            // 2. Tip trajectory sweep between frames.
            ProcessCapsule(_prevTipPos, tipPos, isIai ? 0.55f : 0.35f, fsm, motor, audioSynth, cameraRig, isIai, isHeavy, ref slicedNow, ref dummiesHitNow);
            // 3. Anti-tunneling forward dash envelope (covers 4.5m Iai and 6.0m Issen dashes).
            var forwardOffset = transform.forward * (isIai ? 0.95f : 0.70f);
            ProcessCapsule(
                _prevRootPos + forwardOffset * 0.4f,
                rootPos + forwardOffset,
                isIai ? 1.15f : 0.75f,
                fsm, motor, audioSynth, cameraRig, isIai, isHeavy, ref slicedNow, ref dummiesHitNow);

            _prevRootPos = rootPos;
            _prevBasePos = basePos;
            _prevTipPos = tipPos;
        }

        private void ProcessCapsule(
            Vector3 p0,
            Vector3 p1,
            float radius,
            CombatStateMachine fsm,
            SamuraiMotor motor,
            CombatAudioSynth audioSynth,
            InkBlade.Camera.OverShoulderCameraRig cameraRig,
            bool isIai,
            bool isHeavy,
            ref int slicedNow,
            ref int dummiesHitNow)
        {
            var count = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, _overlapBuffer, ~0, QueryTriggerInteraction.Collide);
            var slashDir = transform.right * (fsm.CurrentMove == MoveId.Light_2 ? -1f : 1f) + transform.forward * 0.35f;
            if (isIai)
            {
                slashDir = transform.right + transform.forward * 0.25f;
            }

            for (var i = 0; i < count; i++)
            {
                var col = _overlapBuffer[i];
                if (col == null || col.transform.IsChildOf(transform) || col.transform == transform)
                {
                    continue;
                }

                var bamboo = col.GetComponentInParent<SliceableBamboo>();
                if (bamboo != null && _hitIds.Add(bamboo.GetInstanceID()))
                {
                    var hitPos = new Vector3(bamboo.transform.position.x, Mathf.Clamp(p1.y, 0.75f, 1.75f), bamboo.transform.position.z);
                    if (bamboo.Slice(hitPos, slashDir, isIai))
                    {
                        slicedNow++;
                        motor?.TriggerHitstop(isIai ? 3 : 2);
                        audioSynth?.PlayBambooSlice();
                        cameraRig?.TriggerShake(isIai ? 0.08f : 0.04f, 0.10f);
                    }
                    continue;
                }

                var ronin = col.GetComponentInParent<RoninEnemy>();
                if (ronin != null && _hitIds.Add(ronin.GetInstanceID()))
                {
                    if (fsm.CurrentMove == MoveId.Deathblow_Issen)
                    {
                        // Deathblow lethal damage executes cleanly at 36F delayed sheath burst.
                        continue;
                    }

                    if (fsm.CurrentMove == MoveId.Talisman_Dash)
                    {
                        ronin.ReceiveTalismanHit(fsm.GetCurrentHpDamage(), fsm.GetCurrentPostureDamage());
                        fsm.NotifyTalismanAffixed();
                        motor?.TriggerHitstop(fsm.GetCurrentHitstopFrames());
                        cameraRig?.TriggerShake(0.07f, 0.10f);
                    }
                    else if (fsm.CurrentMove != MoveId.Mikiri_Counter && fsm.CurrentMove != MoveId.HeadStomp_Counter)
                    {
                        ronin.ReceiveAttackHit(
                            fsm.GetCurrentHpDamage(),
                            fsm.GetCurrentPostureDamage(),
                            fsm.GetCurrentInternalInjury(),
                            isHeavy);
                        motor?.TriggerHitstop(fsm.GetCurrentHitstopFrames());
                        audioSynth?.PlayDummyHit(isHeavy);
                        cameraRig?.TriggerShake(isIai ? 0.12f : 0.06f, isIai ? 0.16f : 0.09f);
                    }
                    dummiesHitNow++;
                    continue;
                }

                var dummy = col.GetComponentInParent<CombatDummy>();
                if (dummy != null && _hitIds.Add(dummy.GetInstanceID()))
                {
                    dummiesHitNow++;
                    dummy.ReceiveHit(
                        fsm.GetCurrentHpDamage(),
                        fsm.GetCurrentPostureDamage(),
                        fsm.GetCurrentInternalInjury(),
                        transform.forward,
                        isHeavy);
                    motor?.TriggerHitstop(fsm.GetCurrentHitstopFrames());
                    audioSynth?.PlayDummyHit(isHeavy);
                    cameraRig?.TriggerShake(isIai ? 0.12f : 0.06f, isIai ? 0.16f : 0.09f);
                }
            }
        }
    }
}
