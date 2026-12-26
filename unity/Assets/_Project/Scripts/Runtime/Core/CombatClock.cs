using System;

namespace InkBlade.Core
{
    public sealed class CombatClock
    {
        public const float FixedStep = GameBootstrapMarker.CombatFixedDeltaTime;
        public const int MaxStepsPerFrame = 4;

        private float _accumulator;

        public int CurrentFrame { get; private set; }
        public int HitstopFrames { get; private set; }

        public void TriggerHitstop(int frames)
        {
            if (frames > HitstopFrames)
            {
                HitstopFrames = frames;
            }
        }

        public int Advance(float deltaTime, Action onLogicTick)
        {
            if (deltaTime > 0f)
            {
                _accumulator += deltaTime;
            }

            var stepsExecuted = 0;
            while (_accumulator + 1e-6f >= FixedStep && stepsExecuted < MaxStepsPerFrame)
            {
                _accumulator -= FixedStep;
                if (_accumulator < 0f)
                {
                    _accumulator = 0f;
                }

                stepsExecuted++;
                if (HitstopFrames > 0)
                {
                    HitstopFrames--;
                    continue;
                }

                CurrentFrame++;
                onLogicTick?.Invoke();
            }

            if (stepsExecuted == MaxStepsPerFrame && _accumulator > FixedStep)
            {
                _accumulator = FixedStep * 0.999f;
            }

            return stepsExecuted;
        }

        public void Reset()
        {
            _accumulator = 0f;
            CurrentFrame = 0;
            HitstopFrames = 0;
        }
    }
}
