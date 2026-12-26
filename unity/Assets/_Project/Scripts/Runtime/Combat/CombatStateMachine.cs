using System;
using InkBlade.Core;
using InkBlade.Input;

namespace InkBlade.Combat
{
    public sealed class CombatStateMachine
    {
        private static readonly float[] IaiBurstWeights =
        {
            0.20f, 0.22f, 0.20f, 0.14f, 0.10f, 0.08f, 0.06f
        };

        private readonly MoveSpec _light1;
        private readonly MoveSpec _light2;
        private readonly MoveSpec _light3;
        private readonly MoveSpec _iaiCharge;
        private readonly MoveSpec _iaiDrawSlash;

        public MoveId CurrentMove { get; private set; }
        public MovePhase CurrentPhase { get; private set; }
        public int MoveFrame { get; private set; }
        public int PhaseFrame { get; private set; }
        public int ChargeFrames { get; private set; }
        public bool IsIaiFullCharged { get; private set; }
        public bool ActiveMoveWasFullCharged { get; private set; }
        public int AttackInstanceId { get; private set; }
        public MoveSpec CurrentSpec { get; private set; }

        public bool IsBusy => CurrentMove != MoveId.None;
        public bool IsInActiveHitWindow => CurrentPhase == MovePhase.Active;

        public event Action<MoveId, bool> OnMoveStarted;
        public event Action OnIaiChargeFull;
        public event Action<MoveId, bool> OnActiveWindowStarted;
        public event Action OnDashCancelRequested;

        public CombatStateMachine(
            MoveSpec light1,
            MoveSpec light2,
            MoveSpec light3,
            MoveSpec iaiCharge,
            MoveSpec iaiDrawSlash)
        {
            _light1 = light1;
            _light2 = light2;
            _light3 = light3;
            _iaiCharge = iaiCharge;
            _iaiDrawSlash = iaiDrawSlash;
        }

        public static CombatStateMachine CreateDefault()
        {
            return new CombatStateMachine(
                new MoveSpec(MoveId.Light_1, 7, 4, 16, 6, 0.8f, 1f, 12, 6, 18, 1f, 3, 3),
                new MoveSpec(MoveId.Light_2, 6, 4, 17, 6, 0.9f, 1f, 14, 7, 20, 1f, 3, 3),
                new MoveSpec(MoveId.Light_3, 11, 5, 24, 10, 1.4f, 1f, 22, 12, 30, 1f, 5, 5),
                new MoveSpec(MoveId.Iai_Charge, 0, 30, 90, 0, 0f, 1f, 0, 0, 0, 1f, 0, 0, 30, 90),
                new MoveSpec(MoveId.Iai_DrawSlash, 6, 5, 18, 8, 4.5f, 0.6f, 42, 28, 65, 0.55f, 7, 4));
        }

        public void Tick(int currentFrame, InputBuffer buffer, bool isAttackCurrentlyHeld)
        {
            if (buffer == null)
            {
                return;
            }

            if (CurrentMove == MoveId.None)
            {
                TryEnterFromIdle(currentFrame, buffer, isAttackCurrentlyHeld);
                return;
            }

            if (CurrentMove == MoveId.Iai_Charge)
            {
                TickIaiCharge(currentFrame, buffer, isAttackCurrentlyHeld);
                return;
            }

            if (CurrentPhase == MovePhase.Recovery && PhaseFrame >= CurrentSpec.CancelFromRecoveryFrame)
            {
                if (TryCancelFromRecovery(currentFrame, buffer, isAttackCurrentlyHeld))
                {
                    return;
                }
            }

            AdvanceAttackFrame(currentFrame, buffer, isAttackCurrentlyHeld);
        }

        public float GetCurrentForwardSpeed()
        {
            if (CurrentMove == MoveId.None || CurrentMove == MoveId.Iai_Charge || CurrentPhase == MovePhase.Recovery)
            {
                return 0f;
            }

            if (CurrentMove == MoveId.Iai_DrawSlash)
            {
                var burstStart = Math.Max(1, CurrentSpec.StartupFrames - 1); // last 2 Startup + all 5 Active = 7F
                var burstIndex = MoveFrame - burstStart;
                var burstEnd = CurrentSpec.StartupFrames + CurrentSpec.ActiveFrames;
                if (MoveFrame < burstStart || MoveFrame > burstEnd || burstIndex < 0 || burstIndex >= IaiBurstWeights.Length)
                {
                    return 0f;
                }

                var dist = CurrentSpec.DashDistance * (ActiveMoveWasFullCharged ? 1f : CurrentSpec.UnchargedDistanceScale);
                return (dist * IaiBurstWeights[burstIndex]) / GameBootstrapMarker.CombatFixedDeltaTime;
            }

            var lungeStart = Math.Max(1, CurrentSpec.StartupFrames - 2);
            var lungeEnd = CurrentSpec.StartupFrames + CurrentSpec.ActiveFrames;
            var lungeFrames = lungeEnd - lungeStart + 1;
            if (MoveFrame < lungeStart || MoveFrame > lungeEnd || lungeFrames <= 0)
            {
                return 0f;
            }

            return CurrentSpec.DashDistance / (lungeFrames * GameBootstrapMarker.CombatFixedDeltaTime);
        }

        public int GetCurrentPostureDamage() => ScaleDamage(CurrentSpec.PostureDamage);
        public int GetCurrentInternalInjury() => ScaleDamage(CurrentSpec.InternalInjury);
        public int GetCurrentHpDamage() => ScaleDamage(CurrentSpec.HpDamage);

        public int GetCurrentHitstopFrames()
        {
            if (CurrentMove == MoveId.Iai_DrawSlash && !ActiveMoveWasFullCharged)
            {
                return CurrentSpec.UnchargedHitstopFrames;
            }
            return CurrentSpec.HitstopFrames;
        }

        public void ForceIdle()
        {
            CurrentMove = MoveId.None;
            CurrentPhase = MovePhase.None;
            CurrentSpec = default;
            MoveFrame = 0;
            PhaseFrame = 0;
            ChargeFrames = 0;
            IsIaiFullCharged = false;
            ActiveMoveWasFullCharged = false;
        }

        private void TryEnterFromIdle(int currentFrame, InputBuffer buffer, bool isAttackCurrentlyHeld)
        {
            if (buffer.TryConsume(CombatAction.AttackHoldTrigger, currentFrame))
            {
                EnterIaiCharge(currentFrame, buffer, isAttackCurrentlyHeld);
                return;
            }

            if (buffer.TryConsume(CombatAction.AttackLight, currentFrame))
            {
                EnterAttackMove(_light1, false);
            }
        }

        private void EnterIaiCharge(int currentFrame, InputBuffer buffer, bool isAttackCurrentlyHeld)
        {
            CurrentMove = MoveId.Iai_Charge;
            CurrentPhase = MovePhase.Charging;
            CurrentSpec = _iaiCharge;
            MoveFrame = 0;
            PhaseFrame = 0;
            ChargeFrames = 0;
            IsIaiFullCharged = false;
            ActiveMoveWasFullCharged = false;
            OnMoveStarted?.Invoke(MoveId.Iai_Charge, false);

            // Prevent soft-lock if attack button was already released before entering Iai charge.
            if (!isAttackCurrentlyHeld || buffer.TryConsume(CombatAction.AttackRelease, currentFrame))
            {
                EnterAttackMove(_iaiDrawSlash, false);
            }
        }

        private void TickIaiCharge(int currentFrame, InputBuffer buffer, bool isAttackCurrentlyHeld)
        {
            if (buffer.TryConsume(CombatAction.Dash, currentFrame))
            {
                ForceIdle();
                OnDashCancelRequested?.Invoke();
                return;
            }

            if (buffer.TryConsume(CombatAction.Deflect, currentFrame))
            {
                ForceIdle();
                return;
            }

            if (buffer.TryConsume(CombatAction.AttackRelease, currentFrame) || !isAttackCurrentlyHeld)
            {
                EnterAttackMove(_iaiDrawSlash, IsIaiFullCharged);
                return;
            }

            ChargeFrames++;
            MoveFrame = ChargeFrames;
            PhaseFrame = ChargeFrames;

            if (!IsIaiFullCharged && ChargeFrames >= _iaiCharge.ChargeFullFrames)
            {
                IsIaiFullCharged = true;
                OnIaiChargeFull?.Invoke();
            }

            if (ChargeFrames >= _iaiCharge.ChargeMaxFrames)
            {
                EnterAttackMove(_iaiDrawSlash, IsIaiFullCharged);
            }
        }

        private bool TryCancelFromRecovery(int currentFrame, InputBuffer buffer, bool isAttackCurrentlyHeld)
        {
            if (buffer.TryConsume(CombatAction.Dash, currentFrame))
            {
                ForceIdle();
                OnDashCancelRequested?.Invoke();
                return true;
            }

            if (buffer.TryConsume(CombatAction.Deflect, currentFrame))
            {
                ForceIdle();
                return true;
            }

            if (CurrentMove != MoveId.Iai_DrawSlash && buffer.TryConsume(CombatAction.AttackHoldTrigger, currentFrame))
            {
                EnterIaiCharge(currentFrame, buffer, isAttackCurrentlyHeld);
                return true;
            }

            if (CurrentMove == MoveId.Light_1 && buffer.TryConsume(CombatAction.AttackLight, currentFrame))
            {
                EnterAttackMove(_light2, false);
                return true;
            }

            if (CurrentMove == MoveId.Light_2 && buffer.TryConsume(CombatAction.AttackLight, currentFrame))
            {
                EnterAttackMove(_light3, false);
                return true;
            }

            return false;
        }

        private void AdvanceAttackFrame(int currentFrame, InputBuffer buffer, bool isAttackCurrentlyHeld)
        {
            MoveFrame++;
            var prevPhase = CurrentPhase;

            if (MoveFrame <= CurrentSpec.StartupFrames)
            {
                CurrentPhase = MovePhase.Startup;
                PhaseFrame = MoveFrame;
            }
            else if (MoveFrame <= CurrentSpec.StartupFrames + CurrentSpec.ActiveFrames)
            {
                CurrentPhase = MovePhase.Active;
                PhaseFrame = MoveFrame - CurrentSpec.StartupFrames;
                if (prevPhase != MovePhase.Active)
                {
                    OnActiveWindowStarted?.Invoke(CurrentMove, ActiveMoveWasFullCharged);
                }
            }
            else if (MoveFrame <= CurrentSpec.TotalFrames)
            {
                CurrentPhase = MovePhase.Recovery;
                PhaseFrame = MoveFrame - CurrentSpec.StartupFrames - CurrentSpec.ActiveFrames;
                if (PhaseFrame >= CurrentSpec.CancelFromRecoveryFrame)
                {
                    TryCancelFromRecovery(currentFrame, buffer, isAttackCurrentlyHeld);
                }
            }
            else
            {
                ForceIdle();
                TryEnterFromIdle(currentFrame, buffer, isAttackCurrentlyHeld);
            }
        }

        private void EnterAttackMove(MoveSpec spec, bool isFullCharged)
        {
            CurrentMove = spec.Id;
            CurrentSpec = spec;
            MoveFrame = 1;
            PhaseFrame = 1;
            ChargeFrames = 0;
            IsIaiFullCharged = false;
            ActiveMoveWasFullCharged = isFullCharged;
            AttackInstanceId++;

            if (spec.StartupFrames > 0)
            {
                CurrentPhase = MovePhase.Startup;
                OnMoveStarted?.Invoke(spec.Id, isFullCharged);
            }
            else
            {
                CurrentPhase = MovePhase.Active;
                OnMoveStarted?.Invoke(spec.Id, isFullCharged);
                OnActiveWindowStarted?.Invoke(spec.Id, isFullCharged);
            }
        }

        private int ScaleDamage(int baseValue)
        {
            if (CurrentMove == MoveId.Iai_DrawSlash && !ActiveMoveWasFullCharged)
            {
                return (int)Math.Round(baseValue * CurrentSpec.UnchargedDamageScale);
            }
            return baseValue;
        }
    }
}
