using System.Collections.Generic;
using InkBlade.Arena;
using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Enemy;
using InkBlade.Input;
using UnityEngine;

namespace InkBlade.Combat
{
    /// <summary>
    /// Dynamically attached showcase driver that feeds real synthetic inputs to showcase all combat mechanics.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class CombatDemoDriver : MonoBehaviour
    {
        private enum Step
        {
            Act1Setup,
            Act1HoldIai,
            Act1WaitBamboo,
            Act2Setup,
            Act2WaitBlend,
            Act2Light1,
            Act2Light2,
            Act2Light3,
            Act2ApproachTalisman,
            Act2TalismanWait,
            Act2AdjustMikiri,
            Act2MikiriTrigger,
            Act2MikiriWait,
            Act3Setup,
            Act3WaitBlend,
            Act3Combo2Trigger,
            Act3GoldenCounter,
            Act3AdjustSweep,
            Act3SweepTrigger,
            Act3SweepWait,
            Act3ApproachIai,
            Act3IaiHold,
            Act3IaiWaitBreak,
            Act3HoldDeathblowPrompt,
            Act3IssenWaitBurst,
            Act3ZanshinHold,
            Done
        }

        private SamuraiCombatController _combat;
        private SamuraiMotor _motor;
        private PlayerInputReader _input;
        private LockOnController _lockOn;
        private OverShoulderCameraRig _cameraRig;
        private RoninEnemy _ronin;

        private Step _step = Step.Act1Setup;
        private int _tick;
        private bool _subFlagA;
        private bool _subFlagB;
        private bool _subFlagC;
        private int _attackReleaseTick = -1;
        private int _deflectReleaseTick = -1;
        private bool _started;
        private bool _pendingAttackDown;
        private bool _pendingAttackUp;
        private bool _pendingDeflectDown;
        private bool _pendingDeflectUp;
        private bool _pendingDash;
        private bool _pendingJump;
        private bool _pendingTalisman;
        private bool _pendingLockOn;

        public bool IsFinished => _step == Step.Done;
        public string CurrentStepName => _step.ToString();
        public int TotalTicks { get; private set; }

        private void Awake()
        {
            _combat = GetComponent<SamuraiCombatController>();
            _motor = GetComponent<SamuraiMotor>();
            _input = GetComponent<PlayerInputReader>();
            _lockOn = GetComponent<LockOnController>();
            _cameraRig = FindObjectOfType<OverShoulderCameraRig>();
            _ronin = _combat != null && _combat.Ronin != null ? _combat.Ronin : FindObjectOfType<RoninEnemy>();
        }

        private void OnEnable()
        {
            if (_motor != null)
            {
                _motor.OnCombatLogicTick += HandleCombatTick;
            }
        }

        private void OnDisable()
        {
            if (_motor != null)
            {
                _motor.OnCombatLogicTick -= HandleCombatTick;
            }

            if (_input != null)
            {
                _input.SetSyntheticInputEnabled(false);
            }
        }

        private void Start()
        {
            if (_input == null || _motor == null || _combat == null || _ronin == null)
            {
                Debug.LogError("[CombatDemoDriver] Missing required combat references.");
                _step = Step.Done;
                return;
            }

            _input.SetSyntheticInputEnabled(true);
            _started = true;
            AdvanceTo(Step.Act1Setup);
        }

        private void Update()
        {
            // Flush button events before SamuraiMotor.Update() so combat interception sees them first, matching hardware input timing.
            if (!_started || _input == null)
            {
                return;
            }

            if (_pendingLockOn) { _pendingLockOn = false; _input.RaiseSyntheticLockOn(); }
            if (_pendingDeflectDown) { _pendingDeflectDown = false; _input.RaiseSyntheticDeflect(true); }
            if (_pendingDeflectUp) { _pendingDeflectUp = false; _input.RaiseSyntheticDeflect(false); }
            if (_pendingDash) { _pendingDash = false; _input.RaiseSyntheticDash(); }
            if (_pendingJump) { _pendingJump = false; _input.RaiseSyntheticJump(); }
            if (_pendingTalisman) { _pendingTalisman = false; _input.RaiseSyntheticTalisman(); }
            if (_pendingAttackDown) { _pendingAttackDown = false; _input.RaiseSyntheticAttack(true); }
            if (_pendingAttackUp) { _pendingAttackUp = false; _input.RaiseSyntheticAttack(false); }
        }

        private void HandleCombatTick(int frame, bool allowPlayerAction)
        {
            if (!_started || _step == Step.Done)
            {
                return;
            }

            TotalTicks++;
            _tick++;

            if (_attackReleaseTick >= 0 && TotalTicks >= _attackReleaseTick)
            {
                _attackReleaseTick = -1;
                _pendingAttackUp = true;
            }

            if (_deflectReleaseTick >= 0 && TotalTicks >= _deflectReleaseTick)
            {
                _deflectReleaseTick = -1;
                _pendingDeflectUp = true;
            }

            switch (_step)
            {
                case Step.Act1Setup:
                    SetupAct1Bamboo();
                    AdvanceTo(Step.Act1HoldIai);
                    break;

                case Step.Act1HoldIai:
                    if (_tick == 36)
                    {
                        _pendingAttackDown = true;
                    }
                    else if (_tick == 90)
                    {
                        _pendingAttackUp = true;
                        AdvanceTo(Step.Act1WaitBamboo);
                    }
                    break;

                case Step.Act1WaitBamboo:
                    if (_tick >= 92)
                    {
                        Debug.Log($"[CombatDemoDriver] Act 1 complete. Bamboo sliced={SliceableBamboo.SlicedCount}/{SliceableBamboo.AllBamboos.Count}");
                        AdvanceTo(Step.Act2Setup);
                    }
                    break;

                case Step.Act2Setup:
                    SetupDuelBout(2.35f, false);
                    AdvanceTo(Step.Act2WaitBlend);
                    break;

                case Step.Act2WaitBlend:
                    if (_tick >= 30)
                    {
                        AdvanceTo(Step.Act2Light1);
                    }
                    break;

                case Step.Act2Light1:
                    if (_tick == 1) TapAttack();
                    if (_tick >= 19) AdvanceTo(Step.Act2Light2);
                    break;

                case Step.Act2Light2:
                    if (_tick == 1) TapAttack();
                    if (_tick >= 19) AdvanceTo(Step.Act2Light3);
                    break;

                case Step.Act2Light3:
                    if (_tick == 1) TapAttack();
                    if (_tick >= 44)
                    {
                        Debug.Log($"[CombatDemoDriver] Post-Combo3: dist={FlatDistToRonin():F2}m, HP={_ronin.Vitals.CurrentHp}, Pos={_ronin.Vitals.CurrentPosture}, Int={_ronin.Vitals.InternalInjury}");
                        AdvanceTo(Step.Act2ApproachTalisman);
                    }
                    break;

                case Step.Act2ApproachTalisman:
                    if (MoveToDistanceBand(0f, 2.8f) || _tick >= 45)
                    {
                        _input.SetSyntheticMove(Vector2.zero);
                        if (_combat.PlayerVitals.CurrentQi < 1)
                        {
                            _combat.PlayerVitals.AddQi(1);
                        }
                        _pendingTalisman = true;
                        AdvanceTo(Step.Act2TalismanWait);
                    }
                    break;

                case Step.Act2TalismanWait:
                    if (_tick >= 62)
                    {
                        Debug.Log($"[CombatDemoDriver] Post-Talisman: dist={FlatDistToRonin():F2}m, HP={_ronin.Vitals.CurrentHp}, Pos={_ronin.Vitals.CurrentPosture}, Int={_ronin.Vitals.InternalInjury}, Event={_combat.LastCombatEvent}");
                        AdvanceTo(Step.Act2AdjustMikiri);
                    }
                    break;

                case Step.Act2AdjustMikiri:
                    if (MoveToDistanceBand(2.7f, 3.6f) || _tick >= 50)
                    {
                        _input.SetSyntheticMove(Vector2.zero);
                        _ronin.StateMachine.ForceStartMove(RoninMoveId.Perilous_Thrust);
                        Debug.Log($"[CombatDemoDriver] Thrust started at dist={FlatDistToRonin():F2}m");
                        AdvanceTo(Step.Act2MikiriTrigger);
                    }
                    break;

                case Step.Act2MikiriTrigger:
                    if (!_subFlagA && _ronin.StateMachine.MoveFrame >= 15)
                    {
                        _subFlagA = true;
                        _pendingDash = true;
                        Debug.Log($"[CombatDemoDriver] Mikiri dash queued at mf={_ronin.StateMachine.MoveFrame}, dist={FlatDistToRonin():F2}m");
                        AdvanceTo(Step.Act2MikiriWait);
                    }
                    else if (_tick >= 60)
                    {
                        AdvanceTo(Step.Act2MikiriWait);
                    }
                    break;

                case Step.Act2MikiriWait:
                    if (_tick >= 68)
                    {
                        Debug.Log($"[CombatDemoDriver] Act 2 complete. RoninHP={_ronin.Vitals.CurrentHp}, Posture={_ronin.Vitals.CurrentPosture}, Qi={_combat.PlayerVitals.CurrentQi}, LastEvent={_combat.LastCombatEvent}");
                        AdvanceTo(Step.Act3Setup);
                    }
                    break;

                case Step.Act3Setup:
                    SetupDuelBout(2.45f, true);
                    AdvanceTo(Step.Act3WaitBlend);
                    break;

                case Step.Act3WaitBlend:
                    if (_tick >= 30)
                    {
                        _ronin.StateMachine.ForceStartMove(RoninMoveId.Combo_2);
                        AdvanceTo(Step.Act3Combo2Trigger);
                    }
                    break;

                case Step.Act3Combo2Trigger:
                    var mf = _ronin.StateMachine.MoveFrame;
                    if (!_subFlagA && mf >= 16)
                    {
                        _subFlagA = true;
                        TapDeflect();
                    }
                    else if (!_subFlagB && mf >= 34)
                    {
                        _subFlagB = true;
                        TapDeflect();
                    }
                    else if (_subFlagB && !_subFlagC && _combat.IsInGoldenCounterWindow && _ronin.StateMachine.State == RoninState.Staggered)
                    {
                        _subFlagC = true;
                        TapAttack();
                        AdvanceTo(Step.Act3GoldenCounter);
                    }
                    else if (_tick >= 90)
                    {
                        AdvanceTo(Step.Act3GoldenCounter);
                    }
                    break;

                case Step.Act3GoldenCounter:
                    if (_tick >= 46)
                    {
                        Debug.Log($"[CombatDemoDriver] Post-GoldenCounter: dist={FlatDistToRonin():F2}m, HP={_ronin.Vitals.CurrentHp}, Pos={_ronin.Vitals.CurrentPosture}, Event={_combat.LastCombatEvent}");
                        AdvanceTo(Step.Act3AdjustSweep);
                    }
                    break;

                case Step.Act3AdjustSweep:
                    if (MoveToDistanceBand(1.9f, 2.95f) || _tick >= 45)
                    {
                        _input.SetSyntheticMove(Vector2.zero);
                        _ronin.StateMachine.ForceStartMove(RoninMoveId.Perilous_Sweep);
                        AdvanceTo(Step.Act3SweepTrigger);
                    }
                    break;

                case Step.Act3SweepTrigger:
                    var smf = _ronin.StateMachine.MoveFrame;
                    if (!_subFlagA && smf >= 10)
                    {
                        _subFlagA = true;
                        _pendingJump = true;
                    }
                    else if (_subFlagA && !_subFlagB && smf >= 19)
                    {
                        _subFlagB = true;
                        _pendingJump = true;
                        AdvanceTo(Step.Act3SweepWait);
                    }
                    else if (_tick >= 60)
                    {
                        AdvanceTo(Step.Act3SweepWait);
                    }
                    break;

                case Step.Act3SweepWait:
                    if ((_tick >= 68 && _motor.IsGrounded) || _tick >= 96)
                    {
                        Debug.Log($"[CombatDemoDriver] Post-HeadStomp: dist={FlatDistToRonin():F2}m, HP={_ronin.Vitals.CurrentHp}, Pos={_ronin.Vitals.CurrentPosture}, Event={_combat.LastCombatEvent}");
                        AdvanceTo(Step.Act3ApproachIai);
                    }
                    break;

                case Step.Act3ApproachIai:
                    if (MoveToDistanceBand(2.0f, 3.6f) || _tick >= 45)
                    {
                        _input.SetSyntheticMove(Vector2.zero);
                        Debug.Log($"[CombatDemoDriver] Starting Act 3 Iai at dist={FlatDistToRonin():F2}m, move={_combat.CurrentMoveName}, pPos={transform.position}, rPos={_ronin.transform.position}");
                        AdvanceTo(Step.Act3IaiHold);
                    }
                    break;

                case Step.Act3IaiHold:
                    if (_tick == 1)
                    {
                        _pendingAttackDown = true;
                    }
                    else if (_tick == 54)
                    {
                        _pendingAttackUp = true;
                        Debug.Log($"[CombatDemoDriver] Releasing Act 3 Iai: fullCharged={_combat.IsIaiFullCharged}, move={_combat.CurrentMoveName}, dist={FlatDistToRonin():F2}m");
                        AdvanceTo(Step.Act3IaiWaitBreak);
                    }
                    break;

                case Step.Act3IaiWaitBreak:
                    if (_ronin.IsPostureBroken && _tick >= 20)
                    {
                        AdvanceTo(Step.Act3HoldDeathblowPrompt);
                    }
                    else if (_tick >= 44)
                    {
                        if (!_ronin.IsPostureBroken && !_ronin.IsDead)
                        {
                            Debug.LogWarning($"[CombatDemoDriver] Fallback posture break triggered (pos={_ronin.Vitals.CurrentPosture}/{_ronin.Vitals.MaxPosture}).");
                            _ronin.Vitals.TriggerPostureBreak();
                            _ronin.StateMachine.NotifyPostureBroken();
                        }
                        AdvanceTo(Step.Act3HoldDeathblowPrompt);
                    }
                    break;

                case Step.Act3HoldDeathblowPrompt:
                    if (_tick == 46)
                    {
                        TapAttack();
                        AdvanceTo(Step.Act3IssenWaitBurst);
                    }
                    break;

                case Step.Act3IssenWaitBurst:
                    if (_ronin.IsDead || _tick >= 120)
                    {
                        Debug.Log($"[CombatDemoDriver] Act 3 Deathblow complete. RoninDead={_ronin.IsDead}, LastEvent={_combat.LastCombatEvent}");
                        AdvanceTo(Step.Act3ZanshinHold);
                    }
                    break;

                case Step.Act3ZanshinHold:
                    if (_tick >= 105)
                    {
                        _input.SetSyntheticMove(Vector2.zero);
                        Debug.Log($"[CombatDemoDriver] FINISHED at tick={TotalTicks} ({TotalTicks / 60f:F2}s).");
                        AdvanceTo(Step.Done);
                    }
                    break;
            }
        }

        private void SetupAct1Bamboo()
        {
            _ronin.IsAiPaused = true;
            SliceableBamboo.ResetAll();
            _lockOn?.ClearLock();

            var west = new List<SliceableBamboo>();
            for (var i = 0; i < SliceableBamboo.AllBamboos.Count; i++)
            {
                var b = SliceableBamboo.AllBamboos[i];
                if (b != null && b.transform.position.x < -2.0f)
                {
                    west.Add(b);
                }
            }
            west.Sort((a, b) => a.transform.position.z.CompareTo(b.transform.position.z));

            Vector3 spawnPos;
            Vector3 dir;
            if (west.Count >= 2)
            {
                var first = west[0].transform.position;
                var last = west[west.Count - 1].transform.position;
                dir = last - first;
                dir.y = 0f;
                dir.Normalize();
                spawnPos = new Vector3(first.x, 0f, first.z) - dir * 1.15f;
            }
            else
            {
                dir = Vector3.forward;
                spawnPos = new Vector3(-4.2f, 0f, -2.2f);
            }

            var rot = Quaternion.LookRotation(dir, Vector3.up);
            _motor.ResetForDuel(spawnPos, rot);
            _cameraRig?.SnapFreeLookAngles(rot.eulerAngles.y - 8f, 11f);
            Debug.Log($"[CombatDemoDriver] Act 1 Bamboo setup at {spawnPos}, westCount={west.Count}.");
        }

        private void SetupDuelBout(float distanceFromRonin, bool resetRonin)
        {
            _ronin.IsAiPaused = true;
            if (resetRonin)
            {
                _ronin.ResetForDuel();
                _ronin.IsAiPaused = true;
            }

            var roninPos = _ronin.transform.position;
            var playerPos = new Vector3(roninPos.x, 0f, roninPos.z - distanceFromRonin);
            var toRonin = roninPos - playerPos;
            toRonin.y = 0f;
            var dir = toRonin.sqrMagnitude > 1e-4f ? toRonin.normalized : Vector3.forward;
            var rot = Quaternion.LookRotation(dir, Vector3.up);

            _motor.ResetForDuel(playerPos, rot);
            _cameraRig?.SnapFreeLookAngles(rot.eulerAngles.y, 12f);

            if (_lockOn != null && !_lockOn.IsLocked)
            {
                _pendingLockOn = true;
            }

            Debug.Log($"[CombatDemoDriver] Duel bout setup (resetRonin={resetRonin}, dist={distanceFromRonin:F2}m).");
        }

        private float FlatDistToRonin()
        {
            var flat = _ronin.transform.position - transform.position;
            flat.y = 0f;
            return flat.magnitude;
        }

        private bool MoveToDistanceBand(float minDist, float maxDist)
        {
            var dist = FlatDistToRonin();
            if (dist < minDist)
            {
                _input.SetSyntheticMove(Vector2.down);
                return false;
            }
            if (dist > maxDist)
            {
                _input.SetSyntheticMove(Vector2.up);
                return false;
            }
            _input.SetSyntheticMove(Vector2.zero);
            return true;
        }

        private void TapAttack()
        {
            _pendingAttackDown = true;
            _attackReleaseTick = TotalTicks + 2;
        }

        private void TapDeflect()
        {
            _pendingDeflectDown = true;
            _deflectReleaseTick = TotalTicks + 3;
        }

        private void AdvanceTo(Step next)
        {
            _step = next;
            _tick = 0;
            _subFlagA = false;
            _subFlagB = false;
            _subFlagC = false;
        }
    }
}
