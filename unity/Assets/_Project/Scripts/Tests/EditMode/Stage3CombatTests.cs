using InkBlade.Combat;
using InkBlade.Enemy;
using InkBlade.Input;
using NUnit.Framework;

namespace InkBlade.Tests.EditMode
{
    [TestFixture]
    public class Stage3CombatTests
    {
        [Test]
        public void CombatVitalStats_InternalInjuryClampsToHpAndDetonatesForFullDamage()
        {
            var stats = new CombatVitalStats(maxHp: 100, maxPosture: 160, lockHpAtOneForDeathblow: true);
            stats.AddInternalInjury(150);
            Assert.AreEqual(100, stats.InternalInjury);

            stats.ApplyTalisman(21);
            TalismanDetonationResult res = default;
            for (var f = 1; f <= 21; f++)
            {
                stats.Tick(f, out res);
            }

            Assert.IsTrue(res.Triggered);
            Assert.AreEqual(100, res.DetonatedInternalDamage);
            Assert.AreEqual(16, res.PostureDamage);
            Assert.AreEqual(0, stats.InternalInjury);
            Assert.AreEqual(1, stats.CurrentHp); // Locked at 1 HP for deathblow!
            Assert.IsTrue(stats.IsPostureBroken);
        }

        [Test]
        public void CombatVitalStats_PostureReachesMaxTriggersPostureBroken()
        {
            var stats = CombatVitalStats.CreateRonin();
            var broke = stats.AddPostureDamage(160);
            Assert.IsTrue(broke);
            Assert.IsTrue(stats.IsPostureBroken);
            Assert.AreEqual(180, stats.PostureBreakFramesRemaining);
        }

        [Test]
        public void CombatResolver_PerfectDeflectWithin10F_NegatesDamageAddsEnemyPostureInternalAndQi()
        {
            var res = CombatResolver.ResolveIncomingEnemyHit(
                EnemyAttackKind.Normal,
                incomingHpDamage: 20,
                incomingPostureDamage: 18,
                isInPerfectDeflectWindow: true,
                isHoldingGuard: true,
                isPlayerAirborne: false,
                isPlayerInvulnerable: false);

            Assert.AreEqual(DefenseOutcome.PerfectDeflect, res.Outcome);
            Assert.AreEqual(0, res.PlayerHpDamage);
            Assert.AreEqual(26, res.EnemyPostureDamage);
            Assert.AreEqual(18, res.EnemyInternalInjury);
            Assert.AreEqual(1, res.PlayerQiGain);
            Assert.AreEqual(5, res.HitstopFrames);
            Assert.IsTrue(res.OpenGoldenCounterWindow);
        }

        [Test]
        public void CombatResolver_GuardBlockOutside10F_AppliesReducedChipAndNoGoldenCounter()
        {
            var res = CombatResolver.ResolveIncomingEnemyHit(
                EnemyAttackKind.Normal,
                incomingHpDamage: 20,
                incomingPostureDamage: 18,
                isInPerfectDeflectWindow: false,
                isHoldingGuard: true,
                isPlayerAirborne: false,
                isPlayerInvulnerable: false);

            Assert.AreEqual(DefenseOutcome.GuardBlock, res.Outcome);
            Assert.AreEqual(0, res.PlayerHpDamage);
            Assert.AreEqual(3, res.PlayerInternalInjury);
            Assert.AreEqual(20, res.PlayerPostureDamage);
            Assert.IsFalse(res.OpenGoldenCounterWindow);
        }

        [Test]
        public void CombatStateMachine_GoldenCounter_TriggersOnlyWithin15FramesAfterDeflect()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);

            fsm.NotifyDeflectSuccess();
            Assert.IsTrue(fsm.IsInGoldenCounterWindow);

            buffer.Enqueue(CombatAction.AttackLight, 1);
            fsm.Tick(1, buffer, false, false, false);
            Assert.AreEqual(MoveId.Golden_Counter, fsm.CurrentMove);

            // Expired after 15 ticks falls back to Light_1.
            var fsm2 = CombatStateMachine.CreateDefault();
            var buffer2 = new InputBuffer(9);
            fsm2.NotifyDeflectSuccess();
            for (var f = 1; f <= 15; f++)
            {
                fsm2.Tick(f, buffer2, false, false, false);
            }
            Assert.IsFalse(fsm2.IsInGoldenCounterWindow);
            buffer2.Enqueue(CombatAction.AttackLight, 16);
            fsm2.Tick(16, buffer2, false, false, false);
            Assert.AreEqual(MoveId.Light_1, fsm2.CurrentMove);
        }

        [Test]
        public void CombatStateMachine_TalismanDash_ConsumesQiAndAutoDetonatesAfter21Frames()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);
            var playerVitals = CombatVitalStats.CreatePlayer();
            var roninVitals = CombatVitalStats.CreateRonin();
            fsm.OnTalismanConsumedQi += () => playerVitals.TryConsumeQi(1);

            Assert.AreEqual(1, playerVitals.CurrentQi);
            buffer.Enqueue(CombatAction.Talisman, 1);
            fsm.Tick(1, buffer, false, false, playerVitals.CurrentQi >= 1);
            Assert.AreEqual(MoveId.Talisman_Dash, fsm.CurrentMove);
            Assert.AreEqual(0, playerVitals.CurrentQi);

            roninVitals.AddInternalInjury(60);
            roninVitals.ApplyTalisman(21);
            TalismanDetonationResult det = default;
            for (var f = 1; f <= 21; f++)
            {
                roninVitals.Tick(f, out det);
            }
            Assert.IsTrue(det.Triggered);
            Assert.AreEqual(60, det.DetonatedInternalDamage);
            Assert.AreEqual(260, roninVitals.CurrentHp);
        }

        [Test]
        public void CombatStateMachine_TalismanDash_CancelableIntoDashOrDeflectAfter8Frames()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);
            var dashCancelled = false;
            fsm.OnDashCancelRequested += () => dashCancelled = true;

            buffer.Enqueue(CombatAction.Talisman, 1);
            var frame = 1;
            fsm.Tick(frame, buffer, false, false, true);

            // Talisman_Dash: 8S + 4A + 8R = 20F cancel frame.
            while (fsm.CurrentMove == MoveId.Talisman_Dash && !(fsm.CurrentPhase == MovePhase.Recovery && fsm.PhaseFrame >= 8))
            {
                frame++;
                fsm.Tick(frame, buffer, false, false, true);
            }

            buffer.Enqueue(CombatAction.Dash, frame + 1);
            fsm.Tick(frame + 1, buffer, false, false, true);
            Assert.IsTrue(dashCancelled);
            Assert.AreEqual(MoveId.None, fsm.CurrentMove);

            // Verify deflect cancel path too.
            var fsm2 = CombatStateMachine.CreateDefault();
            var buffer2 = new InputBuffer(9);
            var f2 = 1;
            buffer2.Enqueue(CombatAction.Talisman, f2);
            fsm2.Tick(f2, buffer2, false, false, true);
            while (fsm2.CurrentMove == MoveId.Talisman_Dash && !(fsm2.CurrentPhase == MovePhase.Recovery && fsm2.PhaseFrame >= 8))
            {
                f2++;
                fsm2.Tick(f2, buffer2, false, false, true);
            }
            buffer2.Enqueue(CombatAction.Deflect, f2 + 1);
            fsm2.Tick(f2 + 1, buffer2, false, false, true);
            Assert.AreEqual(MoveId.None, fsm2.CurrentMove);
            Assert.IsTrue(fsm2.IsInPerfectDeflectWindow);
        }

        [Test]
        public void CombatResolver_MikiriCounter_InterceptsPerilousThrustAndStaggersRonin()
        {
            var res = CombatResolver.ResolvePerilousCounter(
                EnemyAttackKind.PerilousThrust,
                isEnemyCounterableWindow: true,
                playerPressedDash: true,
                playerPressedJump: false,
                isPlayerAirborne: false,
                distance: 3.8f);

            Assert.AreEqual(PerilousCounterOutcome.Mikiri, res.Outcome);
            Assert.AreEqual(48, res.EnemyPostureDamage);
            Assert.AreEqual(22, res.EnemyInternalInjury);
            Assert.AreEqual(24, res.EnemyHpDamage);
            Assert.AreEqual(42, res.EnemyStaggerFrames);
            Assert.AreEqual(1, res.PlayerQiGain);
        }

        [Test]
        public void CombatResolver_HeadStompCounter_InterceptsPerilousSweepAndStaggersRonin()
        {
            var res = CombatResolver.ResolvePerilousCounter(
                EnemyAttackKind.PerilousSweep,
                isEnemyCounterableWindow: true,
                playerPressedDash: false,
                playerPressedJump: true,
                isPlayerAirborne: true,
                distance: 2.8f);

            Assert.AreEqual(PerilousCounterOutcome.HeadStomp, res.Outcome);
            Assert.AreEqual(45, res.EnemyPostureDamage);
            Assert.AreEqual(16, res.EnemyInternalInjury);
            Assert.AreEqual(15, res.EnemyHpDamage);
            Assert.AreEqual(42, res.EnemyStaggerFrames);
            Assert.AreEqual(1, res.PlayerQiGain);
        }

        [Test]
        public void CombatStateMachine_DeathblowIssen_FiresSheathClickAt30FAndLethalBurstAt36F()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);
            var sheathClickFrame = -1;
            var burstFrame = -1;

            fsm.OnIssenSheathClick += () => sheathClickFrame = fsm.PhaseFrame;
            fsm.OnIssenDelayedBurst += () => burstFrame = fsm.PhaseFrame;

            var f = 1;
            buffer.Enqueue(CombatAction.AttackLight, f);
            fsm.Tick(f, buffer, false, canExecuteDeathblow: true, canUseTalisman: false);
            Assert.AreEqual(MoveId.Deathblow_Issen, fsm.CurrentMove);
            Assert.IsTrue(fsm.IsInvulnerable);

            for (var step = 0; step < 60 && fsm.CurrentMove == MoveId.Deathblow_Issen; step++)
            {
                f++;
                fsm.Tick(f, buffer, false, canExecuteDeathblow: true, canUseTalisman: false);
            }

            Assert.AreEqual(30, sheathClickFrame);
            Assert.AreEqual(36, burstFrame);
        }

        [Test]
        public void RoninStateMachine_ExecutesAllFourMovesAndRespectsStaggerAndPostureBreak()
        {
            var fsm = new RoninStateMachine();
            var moves = new[]
            {
                RoninMoveId.Combo_2,
                RoninMoveId.DelayedHeavy,
                RoninMoveId.Perilous_Thrust,
                RoninMoveId.Perilous_Sweep
            };

            foreach (var m in moves)
            {
                fsm.ForceStartMove(m);
                Assert.AreEqual(RoninState.Attack, fsm.State);
                Assert.AreEqual(m, fsm.CurrentMove);
                var sawHit = false;
                for (var i = 0; i < 80 && fsm.State == RoninState.Attack; i++)
                {
                    fsm.Tick(3.0f, false, false);
                    if (fsm.TryGetActiveAttackHitInfoOrFallback()) sawHit = true;
                }
                Assert.IsTrue(sawHit, $"Expected active hit frames for {m}");
            }

            // Deflecting Combo_2 hit 1 continues; hit 2 staggers.
            fsm.ForceStartMove(RoninMoveId.Combo_2);
            for (var i = 0; i < 20; i++) fsm.Tick(3.0f, false, false);
            fsm.NotifyDeflected(isFinalHitOfMove: false);
            Assert.AreEqual(RoninState.Attack, fsm.State);
            fsm.NotifyDeflected(isFinalHitOfMove: true);
            Assert.AreEqual(RoninState.Staggered, fsm.State);

            // Perilous counter stagger and posture break override.
            fsm.ForceStartMove(RoninMoveId.Perilous_Thrust);
            fsm.NotifyPerilousCountered(42);
            Assert.AreEqual(RoninState.Staggered, fsm.State);

            fsm.NotifyPostureBroken();
            Assert.AreEqual(RoninState.PostureBroken, fsm.State);
        }

        [Test]
        public void CombatStateMachine_TickPassiveTimers_DecrementsWindowsWithoutConsumingBufferedAttacks()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);

            fsm.NotifyDeflectSuccess();
            fsm.ApplyPlayerStagger(3);
            buffer.Enqueue(CombatAction.AttackLight, 1);

            Assert.AreEqual(15, fsm.GoldenCounterWindowRemaining);
            Assert.AreEqual(3, fsm.PlayerStaggerFrames);

            fsm.TickPassiveTimers();

            Assert.AreEqual(14, fsm.GoldenCounterWindowRemaining);
            Assert.AreEqual(2, fsm.PlayerStaggerFrames);
            Assert.AreEqual(MoveId.None, fsm.CurrentMove);
            Assert.IsTrue(buffer.HasBuffered(CombatAction.AttackLight, 2));
        }
    }

    internal static class RoninTestExtensions
    {
        public static bool TryGetActiveAttackHitInfoOrFallback(this RoninStateMachine fsm)
        {
            return fsm.TryGetActiveHitInfo(out _);
        }
    }
}
