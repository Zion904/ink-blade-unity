using System;
using InkBlade.Core;

namespace InkBlade.Input
{
    public sealed class InputBuffer
    {
        private readonly int[] _bufferedFrames;

        public int WindowFrames { get; }

        public InputBuffer(int windowFrames = GameBootstrapMarker.InputBufferFrames)
        {
            WindowFrames = windowFrames > 0 ? windowFrames : 1;
            _bufferedFrames = new int[Enum.GetValues(typeof(CombatAction)).Length];
            Clear();
        }

        public void Enqueue(CombatAction action, int currentFrame)
        {
            _bufferedFrames[(int)action] = currentFrame;
        }

        public bool HasBuffered(CombatAction action, int currentFrame)
        {
            var stamp = _bufferedFrames[(int)action];
            return stamp >= 0 && currentFrame - stamp >= 0 && currentFrame - stamp <= WindowFrames;
        }

        public bool TryConsume(CombatAction action, int currentFrame)
        {
            if (!HasBuffered(action, currentFrame))
            {
                return false;
            }

            _bufferedFrames[(int)action] = -1;
            return true;
        }

        public void PruneExpired(int currentFrame)
        {
            for (var i = 0; i < _bufferedFrames.Length; i++)
            {
                var stamp = _bufferedFrames[i];
                if (stamp >= 0 && (currentFrame - stamp > WindowFrames || currentFrame < stamp))
                {
                    _bufferedFrames[i] = -1;
                }
            }
        }

        public void Clear()
        {
            for (var i = 0; i < _bufferedFrames.Length; i++)
            {
                _bufferedFrames[i] = -1;
            }
        }
    }
}
