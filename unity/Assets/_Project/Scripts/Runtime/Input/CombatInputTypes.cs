using InkBlade.Core;

namespace InkBlade.Input
{
    public enum CombatAction
    {
        AttackLight = 0,
        AttackHoldTrigger = 1,
        AttackRelease = 2,
        Deflect = 3,
        Dash = 4,
        Jump = 5,
        Talisman = 6,
        LockOn = 7
    }

    public sealed class AttackPressTracker
    {
        private readonly int _holdThresholdFrames;

        public bool IsHolding { get; private set; }
        public int HoldFrames { get; private set; }
        public bool HoldTriggered { get; private set; }

        public AttackPressTracker(int holdThresholdFrames = GameBootstrapMarker.IaiHoldThresholdFrames)
        {
            _holdThresholdFrames = holdThresholdFrames > 0 ? holdThresholdFrames : 1;
        }

        public void OnPressed()
        {
            IsHolding = true;
            HoldFrames = 0;
            HoldTriggered = false;
        }

        public void Tick(int currentFrame, InputBuffer buffer)
        {
            if (!IsHolding)
            {
                return;
            }

            HoldFrames++;
            if (!HoldTriggered && HoldFrames >= _holdThresholdFrames)
            {
                HoldTriggered = true;
                buffer?.Enqueue(CombatAction.AttackHoldTrigger, currentFrame);
            }
        }

        public void OnReleased(int currentFrame, InputBuffer buffer)
        {
            if (!IsHolding)
            {
                return;
            }

            var isHoldRelease = HoldTriggered || HoldFrames >= _holdThresholdFrames;
            IsHolding = false;
            HoldFrames = 0;
            HoldTriggered = false;
            buffer?.Enqueue(isHoldRelease ? CombatAction.AttackRelease : CombatAction.AttackLight, currentFrame);
        }

        public void Reset()
        {
            IsHolding = false;
            HoldFrames = 0;
            HoldTriggered = false;
        }
    }
}
