using System;
using InkBlade.Combat;
using InkBlade.Core;

namespace InkBlade.Enemy
{
    public sealed class RoninStateMachine
    {
        private const float EngageDistance = 4.2f;
        private const float ApproachSpeed = 3.8f;
        private const float StrafeSpeed = 1.65f;
        private const int MinWaitFrames = 35;
        private const int MaxWaitFrames = 55;

        private static readonly RoninMoveId[] MoveCycle =
        {
            RoninMoveId.Combo_2,
            RoninMoveId.DelayedHeavy,
            RoninMoveId.Perilous_Thrust,
            RoninMoveId.Combo_2,
            RoninMoveId.Perilous_Sweep,
            RoninMoveId.DelayedHeavy,
            RoninMoveId.Perilous_Thrust,
            RoninMoveId.Perilous_Sweep
        };

        private int _cycleCursor;
        private int _waitFramesRemaining = 40;
        private int _staggerFramesRemaining;
        private int _hitSeq;
        private int _activeSubHit;
        private RoninMoveId _lastMove = RoninMoveId.None;
        private int _repeatCount;

        public RoninState State { get; private set; } = RoninState.Idle;
        public RoninMoveId CurrentMove { get; private set; } = RoninMoveId.None;
        public int MoveFrame { get; private set; }
        public int CurrentHitId { get; private set; }
        public int StrafeSign { get; private set; } = 1;
        public bool IsPaused { get; set; }

        public bool IsPerilousWarningActive =>
            State == RoninState.Attack &&
            ((CurrentMove == RoninMoveId.Perilous_Thrust && MoveFrame <= 24) ||
             (CurrentMove == RoninMoveId.Perilous_Sweep && MoveFrame <= 26));

        public bool IsCounterablePerilousWindow =>
            State == RoninState.Attack &&
            ((CurrentMove == RoninMoveId.Perilous_Thrust && MoveFrame <= 30) ||
             (CurrentMove == RoninMoveId.Perilous_Sweep && MoveFrame <= 32));

        public EnemyAttackKind CurrentAttackKind
        {
            get
            {
                switch (CurrentMove)
                {
                    case RoninMoveId.Combo_2: return EnemyAttackKind.Normal;
                    case RoninMoveId.DelayedHeavy: return EnemyAttackKind.Heavy;
                    case RoninMoveId.Perilous_Thrust: return EnemyAttackKind.PerilousThrust;
                    case RoninMoveId.Perilous_Sweep: return EnemyAttackKind.PerilousSweep;
                    default: return EnemyAttackKind.Normal;
                }
            }
        }

        public event Action<RoninMoveId> OnPerilousWarningStarted;
        public event Action<RoninMoveId, int> OnMoveSwingStarted;

        public void Reset()
        {
            State = RoninState.Idle;
            CurrentMove = RoninMoveId.None;
            MoveFrame = 0;
            CurrentHitId = 0;
            _activeSubHit = 0;
            _waitFramesRemaining = 40;
            _staggerFramesRemaining = 0;
            _cycleCursor = 0;
            _lastMove = RoninMoveId.None;
            _repeatCount = 0;
            StrafeSign = 1;
        }

        public void Tick(float distanceToPlayer, bool isPostureBroken, bool isDead)
        {
            if (State == RoninState.DefeatedFrozen || State == RoninState.DefeatedDead)
            {
                return;
            }

            if (isDead)
            {
                State = RoninState.DefeatedDead;
                CurrentMove = RoninMoveId.None;
                return;
            }

            if (isPostureBroken)
            {
                State = RoninState.PostureBroken;
                CurrentMove = RoninMoveId.None;
                return;
            }

            if (State == RoninState.PostureBroken)
            {
                State = RoninState.StrafeWait;
                _waitFramesRemaining = 35;
            }

            if (State == RoninState.Staggered)
            {
                _staggerFramesRemaining--;
                if (_staggerFramesRemaining <= 0)
                {
                    State = RoninState.StrafeWait;
                    _waitFramesRemaining = 35;
                }
                return;
            }

            if (State == RoninState.Attack)
            {
                AdvanceAttack();
                return;
            }

            if (IsPaused)
            {
                State = RoninState.Idle;
                return;
            }

            if (distanceToPlayer > EngageDistance)
            {
                State = RoninState.Approach;
                _waitFramesRemaining = Math.Max(0, _waitFramesRemaining - 1);
                if (distanceToPlayer <= 6.2f && _waitFramesRemaining == 0 && (_cycleCursor % 4 == 2))
                {
                    StartMove(RoninMoveId.Perilous_Thrust);
                }
                return;
            }

            State = RoninState.StrafeWait;
            _waitFramesRemaining--;
            if (_waitFramesRemaining <= 0)
            {
                StartMove(PickNextMove());
            }
        }

        public bool TryGetActiveHitInfo(out RoninAttackHitInfo info)
        {
            info = default;
            if (State != RoninState.Attack)
            {
                return false;
            }

            switch (CurrentMove)
            {
                case RoninMoveId.Combo_2:
                    if (MoveFrame >= 19 && MoveFrame <= 22)
                    {
                        info = new RoninAttackHitInfo(CurrentMove, EnemyAttackKind.Normal, CurrentHitId, 18, 16, 2.8f, 62f);
                        return true;
                    }
                    if (MoveFrame >= 37 && MoveFrame <= 40)
                    {
                        info = new RoninAttackHitInfo(CurrentMove, EnemyAttackKind.Normal, CurrentHitId, 20, 18, 2.8f, 62f);
                        return true;
                    }
                    return false;
                case RoninMoveId.DelayedHeavy:
                    if (MoveFrame >= 39 && MoveFrame <= 43)
                    {
                        info = new RoninAttackHitInfo(CurrentMove, EnemyAttackKind.Heavy, CurrentHitId, 34, 28, 3.1f, 55f);
                        return true;
                    }
                    return false;
                case RoninMoveId.Perilous_Thrust:
                    if (MoveFrame >= 25 && MoveFrame <= 30)
                    {
                        info = new RoninAttackHitInfo(CurrentMove, EnemyAttackKind.PerilousThrust, CurrentHitId, 36, 30, 3.4f, 32f);
                        return true;
                    }
                    return false;
                case RoninMoveId.Perilous_Sweep:
                    if (MoveFrame >= 27 && MoveFrame <= 32)
                    {
                        info = new RoninAttackHitInfo(CurrentMove, EnemyAttackKind.PerilousSweep, CurrentHitId, 30, 26, 3.3f, 105f);
                        return true;
                    }
                    return false;
                default:
                    return false;
            }
        }

        public float GetForwardSpeed()
        {
            if (State == RoninState.Approach)
            {
                return ApproachSpeed;
            }

            if (State != RoninState.Attack)
            {
                return 0f;
            }

            var dt = GameBootstrapMarker.CombatFixedDeltaTime;
            switch (CurrentMove)
            {
                case RoninMoveId.Combo_2:
                    if (MoveFrame >= 16 && MoveFrame <= 22) return 1.2f / (7f * dt);
                    if (MoveFrame >= 34 && MoveFrame <= 40) return 1.0f / (7f * dt);
                    return 0f;
                case RoninMoveId.DelayedHeavy:
                    if (MoveFrame >= 36 && MoveFrame <= 43) return 1.5f / (8f * dt);
                    return 0f;
                case RoninMoveId.Perilous_Thrust:
                    if (MoveFrame >= 22 && MoveFrame <= 30) return 3.8f / (9f * dt);
                    return 0f;
                case RoninMoveId.Perilous_Sweep:
                    if (MoveFrame >= 25 && MoveFrame <= 32) return 1.6f / (8f * dt);
                    return 0f;
                default:
                    return 0f;
            }
        }

        public float GetStrafeSpeed()
        {
            return State == RoninState.StrafeWait ? StrafeSpeed * StrafeSign : 0f;
        }

        public void ForceStartMove(RoninMoveId move)
        {
            StartMove(move);
        }

        public void NotifyDeflected(bool isFinalHitOfMove)
        {
            if (State != RoninState.Attack)
            {
                return;
            }

            // First hit of Combo_2 continues into the second hit for crisp double-deflect rhythm.
            if (CurrentMove == RoninMoveId.Combo_2 && !isFinalHitOfMove)
            {
                return;
            }

            EnterStagger(22);
        }

        public void NotifyPerilousCountered(int staggerFrames = 42)
        {
            if (State == RoninState.DefeatedFrozen || State == RoninState.DefeatedDead)
            {
                return;
            }

            EnterStagger(staggerFrames);
        }

        public void NotifyPostureBroken()
        {
            if (State == RoninState.DefeatedFrozen || State == RoninState.DefeatedDead)
            {
                return;
            }

            State = RoninState.PostureBroken;
            CurrentMove = RoninMoveId.None;
        }

        public void NotifyDeathblowStarted()
        {
            State = RoninState.DefeatedFrozen;
            CurrentMove = RoninMoveId.None;
        }

        public void NotifyDeathblowBurst()
        {
            State = RoninState.DefeatedDead;
            CurrentMove = RoninMoveId.None;
        }

        public void EnterStagger(int frames)
        {
            State = RoninState.Staggered;
            CurrentMove = RoninMoveId.None;
            MoveFrame = 0;
            _staggerFramesRemaining = Math.Max(1, frames);
        }

        private void StartMove(RoninMoveId move)
        {
            CurrentMove = move;
            State = RoninState.Attack;
            MoveFrame = 0;
            _activeSubHit = 1;
            CurrentHitId = ++_hitSeq;
            StrafeSign = -StrafeSign;

            if (move == _lastMove)
            {
                _repeatCount++;
            }
            else
            {
                _lastMove = move;
                _repeatCount = 1;
            }

            if (move == RoninMoveId.Perilous_Thrust || move == RoninMoveId.Perilous_Sweep)
            {
                OnPerilousWarningStarted?.Invoke(move);
            }
        }

        private void AdvanceAttack()
        {
            MoveFrame++;
            var total = GetMoveTotalFrames(CurrentMove);

            if (CurrentMove == RoninMoveId.Combo_2)
            {
                if (MoveFrame == 19) OnMoveSwingStarted?.Invoke(CurrentMove, 1);
                if (MoveFrame == 37)
                {
                    _activeSubHit = 2;
                    CurrentHitId = ++_hitSeq;
                    OnMoveSwingStarted?.Invoke(CurrentMove, 2);
                }
            }
            else if (CurrentMove == RoninMoveId.DelayedHeavy && MoveFrame == 39)
            {
                OnMoveSwingStarted?.Invoke(CurrentMove, 1);
            }
            else if (CurrentMove == RoninMoveId.Perilous_Thrust && MoveFrame == 25)
            {
                OnMoveSwingStarted?.Invoke(CurrentMove, 1);
            }
            else if (CurrentMove == RoninMoveId.Perilous_Sweep && MoveFrame == 27)
            {
                OnMoveSwingStarted?.Invoke(CurrentMove, 1);
            }

            if (MoveFrame >= total)
            {
                CurrentMove = RoninMoveId.None;
                MoveFrame = 0;
                State = RoninState.StrafeWait;
                _waitFramesRemaining = MinWaitFrames + ((_cycleCursor * 7) % (MaxWaitFrames - MinWaitFrames + 1));
            }
        }

        private RoninMoveId PickNextMove()
        {
            var next = MoveCycle[_cycleCursor % MoveCycle.Length];
            _cycleCursor++;
            if (next == _lastMove && _repeatCount >= 2)
            {
                next = MoveCycle[_cycleCursor % MoveCycle.Length];
                _cycleCursor++;
            }
            return next;
        }

        public bool IsFinalHitOfCurrentMove()
        {
            if (CurrentMove == RoninMoveId.Combo_2)
            {
                return _activeSubHit >= 2;
            }
            return true;
        }

        private static int GetMoveTotalFrames(RoninMoveId move)
        {
            switch (move)
            {
                case RoninMoveId.Combo_2: return 66;         // 18+4 + 14+4 + 26
                case RoninMoveId.DelayedHeavy: return 75;    // 38 + 5 + 32
                case RoninMoveId.Perilous_Thrust: return 60; // 24 + 6 + 30
                case RoninMoveId.Perilous_Sweep: return 62;  // 26 + 6 + 30
                default: return 1;
            }
        }
    }
}
