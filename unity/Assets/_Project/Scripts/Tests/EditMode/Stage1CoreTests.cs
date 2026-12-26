using InkBlade.Camera;
using InkBlade.Character;
using InkBlade.Core;
using InkBlade.Input;
using NUnit.Framework;
using UnityEngine;

namespace InkBlade.Tests.EditMode
{
    [TestFixture]
    public class Stage1CoreTests
    {
        [Test]
        public void CombatClock_Accumulates60HzRemainderAcrossFrames()
        {
            var clock = new CombatClock();
            var ticks = 0;

            // 120Hz frames: 2 frames = 1 logic tick.
            clock.Advance(1f / 120f, () => ticks++);
            Assert.AreEqual(0, ticks);
            clock.Advance(1f / 120f, () => ticks++);
            Assert.AreEqual(1, ticks);
            Assert.AreEqual(1, clock.CurrentFrame);
        }

        [Test]
        public void CombatClock_CapsStepsPerFrameAtMax()
        {
            var clock = new CombatClock();
            var ticks = 0;

            var steps = clock.Advance(1f, () => ticks++);
            Assert.AreEqual(CombatClock.MaxStepsPerFrame, steps);
            Assert.AreEqual(CombatClock.MaxStepsPerFrame, ticks);
        }

        [Test]
        public void CombatClock_HitstopFreezesLogicTicksAndCurrentFrame()
        {
            var clock = new CombatClock();
            var ticks = 0;

            clock.TriggerHitstop(3);
            clock.Advance(CombatClock.FixedStep * 2f, () => ticks++);
            Assert.AreEqual(0, ticks);
            Assert.AreEqual(0, clock.CurrentFrame);
            Assert.AreEqual(1, clock.HitstopFrames);

            clock.Advance(CombatClock.FixedStep * 2f, () => ticks++);
            Assert.AreEqual(1, ticks);
            Assert.AreEqual(1, clock.CurrentFrame);
            Assert.AreEqual(0, clock.HitstopFrames);
        }

        [Test]
        public void InputBuffer_ConsumesWithin9FramesAndNeverDuplicates()
        {
            var buffer = new InputBuffer(GameBootstrapMarker.InputBufferFrames);
            buffer.Enqueue(CombatAction.Dash, 10);

            Assert.IsTrue(buffer.HasBuffered(CombatAction.Dash, 19));
            Assert.IsTrue(buffer.TryConsume(CombatAction.Dash, 19));
            Assert.IsFalse(buffer.TryConsume(CombatAction.Dash, 19));
        }

        [Test]
        public void InputBuffer_ExpiresAfterWindow()
        {
            var buffer = new InputBuffer(GameBootstrapMarker.InputBufferFrames);
            buffer.Enqueue(CombatAction.Jump, 10);

            Assert.IsFalse(buffer.HasBuffered(CombatAction.Jump, 20));
            buffer.PruneExpired(20);
            Assert.IsFalse(buffer.TryConsume(CombatAction.Jump, 20));
        }

        [Test]
        public void AttackPressTracker_TapBefore12FEnqueuesOnlyLightAttack()
        {
            var buffer = new InputBuffer();
            var tracker = new AttackPressTracker(GameBootstrapMarker.IaiHoldThresholdFrames);

            tracker.OnPressed();
            for (var f = 1; f <= 11; f++)
            {
                tracker.Tick(f, buffer);
            }
            Assert.IsFalse(buffer.HasBuffered(CombatAction.AttackHoldTrigger, 11));

            tracker.OnReleased(11, buffer);
            Assert.IsTrue(buffer.TryConsume(CombatAction.AttackLight, 11));
            Assert.IsFalse(buffer.HasBuffered(CombatAction.AttackRelease, 11));
        }

        [Test]
        public void AttackPressTracker_Hold12FTriggersHoldAndReleaseWithoutLight()
        {
            var buffer = new InputBuffer();
            var tracker = new AttackPressTracker(GameBootstrapMarker.IaiHoldThresholdFrames);

            tracker.OnPressed();
            for (var f = 1; f <= 12; f++)
            {
                tracker.Tick(f, buffer);
            }
            Assert.IsTrue(buffer.TryConsume(CombatAction.AttackHoldTrigger, 12));

            tracker.OnReleased(15, buffer);
            Assert.IsTrue(buffer.TryConsume(CombatAction.AttackRelease, 15));
            Assert.IsFalse(buffer.HasBuffered(CombatAction.AttackLight, 15));
        }

        [Test]
        public void LockOnSelector_HandlesSelectionSwitchAndBreakRules()
        {
            var candidates = new[]
            {
                new LockOnCandidate(new Vector3(0f, 1.35f, 8f), true),     // 0: centered, close
                new LockOnCandidate(new Vector3(6f, 1.35f, 6f), true),     // 1: right
                new LockOnCandidate(new Vector3(-6f, 1.35f, 6f), true),    // 2: left
                new LockOnCandidate(new Vector3(0f, 1.35f, -5f), true),    // 3: behind
                new LockOnCandidate(new Vector3(0f, 1.35f, 24f), true)     // 4: > 22m
            };

            Assert.AreEqual(0, LockOnSelector.SelectBestTarget(Vector3.zero, Vector3.forward, candidates));
            Assert.AreEqual(1, LockOnSelector.SelectSwitchTarget(Vector3.zero, Vector3.right, 0, 1f, candidates));
            Assert.AreEqual(2, LockOnSelector.SelectSwitchTarget(Vector3.zero, Vector3.right, 0, -1f, candidates));

            Assert.IsFalse(LockOnSelector.ShouldBreakLock(25f, true));
            Assert.IsTrue(LockOnSelector.ShouldBreakLock(26.1f, true));
            Assert.IsTrue(LockOnSelector.ShouldBreakLock(5f, false));
        }

        [Test]
        public void SamuraiMotor_ClampHorizontalDeltaToRadius_ClampsOutsideAndPreservesInside()
        {
            const float safeRadius = 14.5f;

            var insideDelta = SamuraiMotor.ClampHorizontalDeltaToRadius(
                new Vector3(1f, 0f, 2f),
                new Vector3(0.5f, 0f, -0.25f),
                safeRadius);
            Assert.AreEqual(0.5f, insideDelta.x, 1e-5f);
            Assert.AreEqual(0f, insideDelta.y, 1e-5f);
            Assert.AreEqual(-0.25f, insideDelta.z, 1e-5f);

            var current = new Vector3(14f, 0f, 0f);
            var clampedX = SamuraiMotor.ClampHorizontalDeltaToRadius(current, new Vector3(2f, 0f, 0f), safeRadius);
            Assert.AreEqual(0.5f, clampedX.x, 1e-5f);
            Assert.AreEqual(0f, clampedX.z, 1e-5f);

            var diagStart = new Vector3(10f, 0f, 10f);
            var diagDelta = SamuraiMotor.ClampHorizontalDeltaToRadius(diagStart, new Vector3(3f, 0f, 3f), safeRadius);
            var endPos = diagStart + diagDelta;
            var endRadius = Mathf.Sqrt(endPos.x * endPos.x + endPos.z * endPos.z);
            Assert.AreEqual(safeRadius, endRadius, 1e-4f);
            Assert.AreEqual(0f, diagDelta.y, 1e-5f);
        }
    }
}
