using System.Collections.Generic;
using UnityEngine;

namespace InkBlade.Camera
{
    public readonly struct LockOnCandidate
    {
        public readonly Vector3 Position;
        public readonly bool IsTargetable;

        public LockOnCandidate(Vector3 position, bool isTargetable)
        {
            Position = position;
            IsTargetable = isTargetable;
        }
    }

    public static class LockOnSelector
    {
        public const float MaxLockDistance = 22f;
        public const float BreakLockDistance = 26f;
        public const float MaxLockAngleDeg = 75f;
        private const float AngleWeight = 0.7f;
        private const float DistanceWeight = 0.3f;
        private const float MinLateralProjection = 0.08f;

        public static int SelectBestTarget(
            Vector3 origin,
            Vector3 cameraForward,
            IReadOnlyList<LockOnCandidate> candidates)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return -1;
            }

            var flatForward = new Vector3(cameraForward.x, 0f, cameraForward.z);
            if (flatForward.sqrMagnitude < 1e-6f)
            {
                flatForward = Vector3.forward;
            }
            flatForward.Normalize();

            var bestIndex = -1;
            var bestScore = float.MaxValue;

            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (!candidate.IsTargetable)
                {
                    continue;
                }

                var toTarget = candidate.Position - origin;
                var distance = toTarget.magnitude;
                if (distance > MaxLockDistance || distance < 1e-4f)
                {
                    continue;
                }

                var flatToTarget = new Vector3(toTarget.x, 0f, toTarget.z);
                if (flatToTarget.sqrMagnitude < 1e-6f)
                {
                    continue;
                }

                var angle = Vector3.Angle(flatForward, flatToTarget.normalized);
                if (angle > MaxLockAngleDeg)
                {
                    continue;
                }

                var score = AngleWeight * (angle / MaxLockAngleDeg) + DistanceWeight * (distance / MaxLockDistance);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        public static int SelectSwitchTarget(
            Vector3 origin,
            Vector3 cameraRight,
            int currentIndex,
            float horizontalDir,
            IReadOnlyList<LockOnCandidate> candidates)
        {
            if (candidates == null || candidates.Count == 0 || Mathf.Abs(horizontalDir) < 1e-4f)
            {
                return -1;
            }

            var flatRight = new Vector3(cameraRight.x, 0f, cameraRight.z);
            if (flatRight.sqrMagnitude < 1e-6f)
            {
                flatRight = Vector3.right;
            }
            flatRight.Normalize();

            var sign = horizontalDir > 0f ? 1f : -1f;
            var bestIndex = -1;
            var bestScore = float.MaxValue;

            for (var i = 0; i < candidates.Count; i++)
            {
                if (i == currentIndex)
                {
                    continue;
                }

                var candidate = candidates[i];
                if (!candidate.IsTargetable)
                {
                    continue;
                }

                var toTarget = candidate.Position - origin;
                var distance = toTarget.magnitude;
                if (distance > MaxLockDistance || distance < 1e-4f)
                {
                    continue;
                }

                var flatDir = new Vector3(toTarget.x, 0f, toTarget.z);
                if (flatDir.sqrMagnitude < 1e-6f)
                {
                    continue;
                }

                var lateral = Vector3.Dot(flatDir.normalized, flatRight) * sign;
                if (lateral < MinLateralProjection)
                {
                    continue;
                }

                var score = lateral * 0.65f + (distance / MaxLockDistance) * 0.35f;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        public static bool ShouldBreakLock(float distance, bool isTargetable)
        {
            return !isTargetable || distance > BreakLockDistance;
        }
    }
}
