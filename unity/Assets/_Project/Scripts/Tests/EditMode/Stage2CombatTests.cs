using InkBlade.Arena;
using InkBlade.Combat;
using InkBlade.Input;
using NUnit.Framework;

namespace InkBlade.Tests.EditMode
{
    [TestFixture]
    public class Stage2CombatTests
    {
        [Test]
        public void LightCombo_ChainsThreeHitsWithinCancelWindow()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);
            var frame = 1;

            buffer.Enqueue(CombatAction.AttackLight, frame);
            fsm.Tick(frame, buffer, false);
            Assert.AreEqual(MoveId.Light_1, fsm.CurrentMove);

            // Buffer Light_2 right before cancel opens (Light_1: 7S + 4A + 6R = 17F).
            while (fsm.CurrentMove == MoveId.Light_1 && fsm.MoveFrame < 14)
            {
                frame++;
                fsm.Tick(frame, buffer, false);
            }
            buffer.Enqueue(CombatAction.AttackLight, frame);

            for (var i = 0; i < 6 && fsm.CurrentMove == MoveId.Light_1; i++)
            {
                frame++;
                fsm.Tick(frame, buffer, false);
            }
            Assert.AreEqual(MoveId.Light_2, fsm.CurrentMove);

            // Buffer Light_3 during Light_2 recovery window (6S + 4A + 6R = 16F).
            while (fsm.CurrentMove == MoveId.Light_2 && fsm.MoveFrame < 13)
            {
                frame++;
                fsm.Tick(frame, buffer, false);
            }
            buffer.Enqueue(CombatAction.AttackLight, frame);

            for (var i = 0; i < 6 && fsm.CurrentMove == MoveId.Light_2; i++)
            {
                frame++;
                fsm.Tick(frame, buffer, false);
            }
            Assert.AreEqual(MoveId.Light_3, fsm.CurrentMove);
        }

        [Test]
        public void IaiCharge_TriggersFullSignalOnceAt30F_AndReleasesFullDrawSlash()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);
            var fullCount = 0;
            fsm.OnIaiChargeFull += () => fullCount++;

            var frame = 1;
            buffer.Enqueue(CombatAction.AttackHoldTrigger, frame);
            fsm.Tick(frame, buffer, true);
            Assert.AreEqual(MoveId.Iai_Charge, fsm.CurrentMove);

            for (var i = 0; i < 35; i++)
            {
                frame++;
                fsm.Tick(frame, buffer, true);
            }
            Assert.AreEqual(1, fullCount);
            Assert.IsTrue(fsm.IsIaiFullCharged);

            buffer.Enqueue(CombatAction.AttackRelease, frame + 1);
            fsm.Tick(frame + 1, buffer, false);
            Assert.AreEqual(MoveId.Iai_DrawSlash, fsm.CurrentMove);
            Assert.IsTrue(fsm.ActiveMoveWasFullCharged);
            Assert.AreEqual(7, fsm.GetCurrentHitstopFrames());
            Assert.AreEqual(65, fsm.GetCurrentHpDamage());
        }

        [Test]
        public void IaiCharge_EarlyReleaseBefore30F_ExecutesUnchargedDrawSlashWithoutFullSignal()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);
            var fullCount = 0;
            fsm.OnIaiChargeFull += () => fullCount++;

            var frame = 1;
            buffer.Enqueue(CombatAction.AttackHoldTrigger, frame);
            fsm.Tick(frame, buffer, true);

            for (var i = 0; i < 15; i++)
            {
                frame++;
                fsm.Tick(frame, buffer, true);
            }
            Assert.AreEqual(0, fullCount);

            buffer.Enqueue(CombatAction.AttackRelease, frame + 1);
            fsm.Tick(frame + 1, buffer, false);
            Assert.AreEqual(MoveId.Iai_DrawSlash, fsm.CurrentMove);
            Assert.IsFalse(fsm.ActiveMoveWasFullCharged);
            Assert.AreEqual(4, fsm.GetCurrentHitstopFrames());
            Assert.AreEqual(36, fsm.GetCurrentHpDamage()); // Round(65 * 0.55) = 36
        }

        [Test]
        public void IaiCharge_CanceledImmediatelyByDashOrDeflect()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);
            var dashRequested = 0;
            fsm.OnDashCancelRequested += () => dashRequested++;

            buffer.Enqueue(CombatAction.AttackHoldTrigger, 1);
            fsm.Tick(1, buffer, true);
            buffer.Enqueue(CombatAction.Dash, 2);
            fsm.Tick(2, buffer, true);
            Assert.AreEqual(MoveId.None, fsm.CurrentMove);
            Assert.AreEqual(1, dashRequested);

            buffer.Enqueue(CombatAction.AttackHoldTrigger, 10);
            fsm.Tick(10, buffer, true);
            buffer.Enqueue(CombatAction.Deflect, 11);
            fsm.Tick(11, buffer, true);
            Assert.AreEqual(MoveId.None, fsm.CurrentMove);
            Assert.AreEqual(1, dashRequested);
        }

        [Test]
        public void IaiCharge_AutoReleasesAtMax90Frames()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);

            buffer.Enqueue(CombatAction.AttackHoldTrigger, 1);
            fsm.Tick(1, buffer, true);
            Assert.AreEqual(MoveId.Iai_Charge, fsm.CurrentMove);

            for (var f = 2; f <= 91; f++)
            {
                fsm.Tick(f, buffer, true);
            }

            Assert.AreEqual(MoveId.Iai_DrawSlash, fsm.CurrentMove);
            Assert.IsTrue(fsm.ActiveMoveWasFullCharged);
        }

        [Test]
        public void IaiCharge_DoesNotSoftLockIfButtonAlreadyReleasedOnEntry()
        {
            var fsm = CombatStateMachine.CreateDefault();
            var buffer = new InputBuffer(9);

            buffer.Enqueue(CombatAction.AttackHoldTrigger, 1);
            fsm.Tick(1, buffer, false);

            Assert.AreEqual(MoveId.Iai_DrawSlash, fsm.CurrentMove);
            Assert.IsFalse(fsm.ActiveMoveWasFullCharged);
        }

        [Test]
        public void SliceableBamboo_ComputeSplitHeights_ClampsAndConservesTotalHeight()
        {
            SliceableBamboo.ComputeSplitHeights(6.0f, 0.2f, 0.75f, 1.75f, out var lowA, out var upA);
            Assert.AreEqual(0.75f, lowA, 1e-5f);
            Assert.AreEqual(6.0f, lowA + upA, 1e-5f);

            SliceableBamboo.ComputeSplitHeights(6.0f, 3.8f, 0.75f, 1.75f, out var lowB, out var upB);
            Assert.AreEqual(1.75f, lowB, 1e-5f);
            Assert.AreEqual(6.0f, lowB + upB, 1e-5f);

            SliceableBamboo.ComputeSplitHeights(5.5f, 1.2f, 0.75f, 1.75f, out var lowC, out var upC);
            Assert.AreEqual(1.2f, lowC, 1e-5f);
            Assert.AreEqual(5.5f, lowC + upC, 1e-5f);
        }
    }
}
