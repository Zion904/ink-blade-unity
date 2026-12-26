using System;
using InkBlade.Core;
using InkBlade.Input;

namespace InkBlade.Combat
{
    public sealed class CombatStateMachine
    {
        public const int GoldenCounterWindowFrames = 15;
        public const int IssenSheathClickRecoveryFrame = 30;
        public const int IssenBurstRecoveryFrame = 36;

        private static readonly float[] IaiBurstWeights =
        {
            0.20f, 0.22f, 0.20f, 0.14f, 0.10f, 0.08f, 0.06f
        };

        private readonly MoveSpec _light1;
        private readonly MoveSpec _light2;
        private readonly MoveSpec _light3;
        private readonly MoveSpec _iaiCharge;
        private readonly MoveSpec _iaiDrawSlash;
        private readonly MoveSpec _goldenCounter;
        private readonly MoveSpec _talismanDash;
        private readonly MoveSpec _mikiriCounter;
        private readonly MoveSpec _headStompCounter;
        private readonly MoveSpec _deathblowIssen;

        private bool _issenSheathFired;
        private bool _issenBurstFired;
        private bool _talismanHitCancelUnlocked;

        public MoveId CurrentMove { get; private set; }
        public MovePhase CurrentPhase { get; private set; }
        public int MoveFrame { get; private set; }
        public int PhaseFrame { get; private set; }
        public int ChargeFrames { get; private set; }
        public bool IsIaiFullCharged { get; private set; }
        public bool ActiveMoveWasFullCharged { get; private set; }
        public int AttackInstanceId { get; private set; }
        public MoveSpec CurrentSpec { get; private set; }

        public int DeflectWindowRemaining { get; private set; }
        public bool IsInPerfectDeflectWindow => DeflectWindowRemaining > 0;
        public int GoldenCounterWindowRemaining { get; private set; }
        public bool IsInGoldenCounterWindow => GoldenCounterWindowRemaining > 0;
        public int PlayerStaggerFrames { get; private set; }
        public bool IsStaggered => PlayerStaggerFrames > 0;

        public bool IsInvulnerable =>
            CurrentMove == MoveId.Mikiri_Counter ||
            CurrentMove == MoveId.HeadStomp_Counter ||
            CurrentMove == MoveId.Deathblow_Issen;

        public bool IsBusy => CurrentMove != MoveId.None || PlayerStaggerFrames > 0;
        public bool IsInActiveHitWindow => CurrentPhase == MovePhase.Active;

        public event Action<MoveId, bool> OnMoveStarted;
        public event Action OnIaiChargeFull;
        public event Action<MoveId, bool> OnActiveWindowStarted;
        public event Action OnDashCancelRequested;
        public event Action OnDeflectWindowOpened;
        public event Action OnTalismanConsumedQi;
        public event Action OnIssenSheathClick;
        public event Action OnIssenDelayedBurst;

        // Backward-compatible Stage 2 constructor (populates Stage 3 moves with defaults).
        public CombatStateMachine(
            MoveSpec light1,
            MoveSpec light2,
            MoveSpec light3,
            MoveSpec iaiCharge,
            MoveSpec iaiDrawSlash)
            : this(
                light1,
                light2,
                light3,
                iaiCharge,
                iaiDrawSlash,
                DefaultGoldenCounter(),
                DefaultTalismanDash(),
                DefaultMikiriCounter(),
                DefaultHeadStompCounter(),
                DefaultDeathblowIssen())
        {
        }

        public CombatStateMachine(
            MoveSpec light1,
            MoveSpec light2,
            MoveSpec light3,
            MoveSpec iaiCharge,
            MoveSpec iaiDrawSlash,
            MoveSpec goldenCounter,
            MoveSpec talismanDash,
            MoveSpec mikiriCounter,
            MoveSpec headStompCounter,
            MoveSpec deathblowIssen)
        {
            _light1 = light1;
            _light2 = light2;
            _light3 = light3;
            _iaiCharge = iaiCharge;
            _iaiDrawSlash = iaiDrawSlash;
            _goldenCounter = goldenCounter;
            _talismanDash = talismanDash;
            _mikiriCounter = mikiriCounter;
            _headStompCounter = headStompCounter;
            _deathblowIssen = deathblowIssen;
        }

        public static CombatStateMachine CreateDefault()
        {
            return new CombatStateMachine(
                new MoveSpec(MoveId.Light_1, 7, 4, 16, 6, 0.8f, 1f, 12, 6, 18, 1f, 3, 3),
                new MoveSpec(MoveId.Light_2, 6, 4, 17, 6, 0.9f, 1f, 14, 7, 20, 1f, 3, 3),
                new MoveSpec(MoveId.Light_3, 11, 5, 24, 10, 1.4f, 1f, 22, 12, 30, 1f, 5, 5),
                new MoveSpec(MoveId.Iai_Charge, 0, 30, 90, 0, 0f, 1f, 0, 0, 0, 1f, 0, 0, 30, 90),
                new MoveSpec(MoveId.Iai_DrawSlash, 6, 5, 18, 8, 4.5f, 0.6f, 42, 28, 65, 0.55f, 7, 4),
                DefaultGoldenCounter(),
                DefaultTalismanDash(),
                DefaultMikiriCounter(),
                DefaultHeadStompCounter(),
                DefaultDeathblowIssen());
        }

        private static MoveSpec DefaultGoldenCounter() =>
            new MoveSpec(MoveId.Golden_Counter, 7, 4, 16, 6, 1.8f, 1f, 30, 20, 42, 1f, 6, 6);

        private static MoveSpec DefaultTalismanDash() =>
            new MoveSpec(MoveId.Talisman_Dash, 8, 4, 18, 8, 2.8f, 1f, 16, 0, 10, 1f, 4, 4);

        private static MoveSpec DefaultMikiriCounter() =>
            new MoveSpec(MoveId.Mikiri_Counter, 4, 12, 18, 10, 1.6f, 1f, 48, 22, 24, 1f, 6, 6);

        private static MoveSpec DefaultHeadStompCounter() =>
            new MoveSpec(MoveId.HeadStomp_Counter, 6, 8, 16, 6, 0f, 1f, 45, 16, 15, 1f, 5, 5);

        private static MoveSpec DefaultDeathblowIssen() =>
            new MoveSpec(MoveId.Deathblow_Issen, 10, 6, 36, 99, 6.0f, 1f, 0, 0, 999, 1f, 8, 8);

        public void TickPassiveTimers()
        {
            if (DeflectWindowRemaining > 0) DeflectWindowRemaining--;
            if (GoldenCounterWindowRemaining > 0) GoldenCounterWindowRemaining--;
            if (PlayerStaggerFrames > 0) PlayerStaggerFrames--;
        }

        public void Tick(int currentFrame, InputBuffer buffer, bool isAttackCurrentlyHeld)
        {
            Tick(currentFrame, buffer, isAttackCurrentlyHeld, false, false);
        }

        public void Tick(
            int currentFrame,
            InputBuffer buffer,
            bool isAttackCurrentlyHeld,
            bool canExecuteDeathblow,
            bool canUseTalisman)
        {
            if (DeflectWindowRemaining > 0) DeflectWindowRemaining--;
            if (GoldenCounterWindowRemaining > 0) GoldenCounterWindowRemaining--;

            if (PlayerStaggerFrames > 0)
            {
                PlayerStaggerFrames--;
                return;
            }

            if (buffer == null)
            {
                return;
            }

            if (CurrentMove == MoveId.None)
            {
                TryEnterFromIdle(currentFrame, buffer, isAttackCurrentlyHeld, canExecuteDeathblow, canUseTalisman);
                return;
            }

            if (CurrentMove == MoveId.Iai_Charge)
            {
                TickIaiCharge(currentFrame, buffer, isAttackCurrentlyHeld);
                return;
            }

            if (CurrentMove == MoveId.Talisman_Dash && _talismanHitCancelUnlocked)
            {
                if (TryCancelTalismanQuick(currentFrame, buffer))
                {
                    return;
                }
            }

            if (CurrentPhase == MovePhase.Recovery && PhaseFrame >= CurrentSpec.CancelFromRecoveryFrame)
            {
                if (TryCancelFromRecovery(currentFrame, buffer, isAttackCurrentlyHeld, canExecuteDeathblow, canUseTalisman))
                {
                    return;
                }
            }

            AdvanceAttackFrame(currentFrame, buffer, isAttackCurrentlyHeld, canExecuteDeathblow, canUseTalisman);
        }

        public void NotifyDeflectSuccess()
        {
            GoldenCounterWindowRemaining = GoldenCounterWindowFrames;
        }

        public void NotifyTalismanAffixed()
        {
            if (CurrentMove == MoveId.Talisman_Dash)
            {
                _talismanHitCancelUnlocked = true;
            }
        }

        public void ApplyPlayerStagger(int frames)
        {
            if (frames <= 0)
            {
                return;
            }

            ForceIdle();
            PlayerStaggerFrames = Math.Max(PlayerStaggerFrames, frames);
        }

        public bool TryTriggerMikiri()
        {
            if (CurrentMove == MoveId.Deathblow_Issen || IsStaggered)
            {
                return false;
            }

            EnterAttackMove(_mikiriCounter, false);
            return true;
        }

        public bool TryTriggerHeadStomp()
        {
            if (CurrentMove == MoveId.Deathblow_Issen || IsStaggered)
            {
                return false;
            }

            EnterAttackMove(_headStompCounter, false);
            return true;
        }

        public float GetCurrentForwardSpeed()
        {
            if (CurrentMove == MoveId.None || CurrentMove == MoveId.Iai_Charge || CurrentPhase == MovePhase.Recovery)
            {
                return 0f;
            }

            var dt = GameBootstrapMarker.CombatFixedDeltaTime;
            if (CurrentMove == MoveId.Iai_DrawSlash)
            {
                var burstStart = Math.Max(1, CurrentSpec.StartupFrames - 1);
                var burstIndex = MoveFrame - burstStart;
                var burstEnd = CurrentSpec.StartupFrames + CurrentSpec.ActiveFrames;
                if (MoveFrame < burstStart || MoveFrame > burstEnd || burstIndex < 0 || burstIndex >= IaiBurstWeights.Length)
                {
                    return 0f;
                }

                var dist = CurrentSpec.DashDistance * (ActiveMoveWasFullCharged ? 1f : CurrentSpec.UnchargedDistanceScale);
                return (dist * IaiBurstWeights[burstIndex]) / dt;
            }

            if (CurrentMove == MoveId.Deathblow_Issen)
            {
                var burstStart = Math.Max(1, CurrentSpec.StartupFrames - 1); // last 2 Startup + 6 Active = 8F
                var burstEnd = CurrentSpec.StartupFrames + CurrentSpec.ActiveFrames;
                var frames = burstEnd - burstStart + 1;
                if (MoveFrame < burstStart || MoveFrame > burstEnd || frames <= 0)
                {
                    return 0f;
                }
                return CurrentSpec.DashDistance / (frames * dt);
            }

            if (CurrentMove == MoveId.Mikiri_Counter)
            {
                var lungeEnd = CurrentSpec.StartupFrames + Math.Min(4, CurrentSpec.ActiveFrames);
                if (MoveFrame < 1 || MoveFrame > lungeEnd || lungeEnd <= 0)
                {
                    return 0f;
                }
                return CurrentSpec.DashDistance / (lungeEnd * dt);
            }

            if (CurrentSpec.DashDistance <= 0f)
            {
                return 0f;
            }

            var lungeStart = Math.Max(1, CurrentSpec.StartupFrames - 2);
            var end = CurrentSpec.StartupFrames + CurrentSpec.ActiveFrames;
            var lungeFrames = end - lungeStart + 1;
            if (MoveFrame < lungeStart || MoveFrame > end || lungeFrames <= 0)
            {
                return 0f;
            }

            return CurrentSpec.DashDistance / (lungeFrames * dt);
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
            _talismanHitCancelUnlocked = false;
            _issenSheathFired = false;
            _issenBurstFired = false;
        }

        public void ResetAll()
        {
            ForceIdle();
            DeflectWindowRemaining = 0;
            GoldenCounterWindowRemaining = 0;
            PlayerStaggerFrames = 0;
        }

        private void OpenDeflectWindow()
        {
            DeflectWindowRemaining = GameBootstrapMarker.DeflectWindowFrames;
            OnDeflectWindowOpened?.Invoke();
        }

        private void TryEnterFromIdle(
            int currentFrame,
            InputBuffer buffer,
            bool isAttackCurrentlyHeld,
            bool canExecuteDeathblow,
            bool canUseTalisman)
        {
            if (buffer.TryConsume(CombatAction.Deflect, currentFrame))
            {
                OpenDeflectWindow();
                return;
            }

            if (canExecuteDeathblow && buffer.TryConsume(CombatAction.AttackLight, currentFrame))
            {
                GoldenCounterWindowRemaining = 0;
                EnterAttackMove(_deathblowIssen, false);
                return;
            }

            if (canUseTalisman && buffer.TryConsume(CombatAction.Talisman, currentFrame))
            {
                OnTalismanConsumedQi?.Invoke();
                EnterAttackMove(_talismanDash, false);
                return;
            }

            if (buffer.TryConsume(CombatAction.AttackHoldTrigger, currentFrame))
            {
                EnterIaiCharge(currentFrame, buffer, isAttackCurrentlyHeld);
                return;
            }

            if (buffer.TryConsume(CombatAction.AttackLight, currentFrame))
            {
                if (GoldenCounterWindowRemaining > 0)
                {
                    GoldenCounterWindowRemaining = 0;
                    EnterAttackMove(_goldenCounter, false);
                }
                else
                {
                    EnterAttackMove(_light1, false);
                }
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
                OpenDeflectWindow();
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

        private bool TryCancelTalismanQuick(int currentFrame, InputBuffer buffer)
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
                OpenDeflectWindow();
                return true;
            }

            return false;
        }

        private bool TryCancelFromRecovery(
            int currentFrame,
            InputBuffer buffer,
            bool isAttackCurrentlyHeld,
            bool canExecuteDeathblow,
            bool canUseTalisman)
        {
            if (CurrentMove == MoveId.Deathblow_Issen)
            {
                return false;
            }

            if (buffer.TryConsume(CombatAction.Dash, currentFrame))
            {
                ForceIdle();
                OnDashCancelRequested?.Invoke();
                return true;
            }

            if (buffer.TryConsume(CombatAction.Deflect, currentFrame))
            {
                ForceIdle();
                OpenDeflectWindow();
                return true;
            }

            if (canExecuteDeathblow && buffer.TryConsume(CombatAction.AttackLight, currentFrame))
            {
                GoldenCounterWindowRemaining = 0;
                EnterAttackMove(_deathblowIssen, false);
                return true;
            }

            if (CurrentMove == MoveId.Talisman_Dash)
            {
                return false;
            }

            if (canUseTalisman && buffer.TryConsume(CombatAction.Talisman, currentFrame))
            {
                OnTalismanConsumedQi?.Invoke();
                EnterAttackMove(_talismanDash, false);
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

            if (CurrentMove == MoveId.Golden_Counter && buffer.TryConsume(CombatAction.AttackLight, currentFrame))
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

        private void AdvanceAttackFrame(
            int currentFrame,
            InputBuffer buffer,
            bool isAttackCurrentlyHeld,
            bool canExecuteDeathblow,
            bool canUseTalisman)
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

                if (CurrentMove == MoveId.Deathblow_Issen)
                {
                    if (!_issenSheathFired && PhaseFrame >= IssenSheathClickRecoveryFrame)
                    {
                        _issenSheathFired = true;
                        OnIssenSheathClick?.Invoke();
                    }

                    if (!_issenBurstFired && PhaseFrame >= IssenBurstRecoveryFrame)
                    {
                        _issenBurstFired = true;
                        OnIssenDelayedBurst?.Invoke();
                    }
                    return;
                }

                if (PhaseFrame >= CurrentSpec.CancelFromRecoveryFrame)
                {
                    TryCancelFromRecovery(currentFrame, buffer, isAttackCurrentlyHeld, canExecuteDeathblow, canUseTalisman);
                }
            }
            else
            {
                ForceIdle();
                TryEnterFromIdle(currentFrame, buffer, isAttackCurrentlyHeld, canExecuteDeathblow, canUseTalisman);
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
            _talismanHitCancelUnlocked = false;
            _issenSheathFired = false;
            _issenBurstFired = false;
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
