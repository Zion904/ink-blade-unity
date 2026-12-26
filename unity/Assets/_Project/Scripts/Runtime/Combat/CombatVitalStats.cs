using System;

namespace InkBlade.Combat
{
    public readonly struct TalismanDetonationResult
    {
        public readonly bool Triggered;
        public readonly int DetonatedInternalDamage;
        public readonly int PostureDamage;
        public readonly bool CausedPostureBreak;

        public TalismanDetonationResult(
            bool triggered,
            int detonatedInternalDamage,
            int postureDamage,
            bool causedPostureBreak)
        {
            Triggered = triggered;
            DetonatedInternalDamage = detonatedInternalDamage;
            PostureDamage = postureDamage;
            CausedPostureBreak = causedPostureBreak;
        }
    }

    public sealed class CombatVitalStats
    {
        public const int DefaultTalismanDelayFrames = 21;
        public const int TalismanDetonatePostureDamage = 16;
        public const int InternalDecayDelayFrames = 180;
        public const float InternalDecayPerSecond = 12f;

        private readonly bool _lockHpAtOneForDeathblow;
        private readonly int _postureBreakWindowFrames;
        private int _framesSinceDamage;
        private float _internalDecayAccum;

        public int MaxHp { get; }
        public int CurrentHp { get; private set; }
        public int MaxPosture { get; }
        public int CurrentPosture { get; private set; }
        public int MaxQi { get; }
        public int CurrentQi { get; private set; }
        public int InternalInjury { get; private set; }
        public bool HasActiveTalisman { get; private set; }
        public int TalismanFramesRemaining { get; private set; }
        public bool IsPostureBroken { get; private set; }
        public int PostureBreakFramesRemaining { get; private set; }
        public bool IsDead { get; private set; }

        public float HpRatio => MaxHp > 0 ? (float)CurrentHp / MaxHp : 0f;
        public float PostureRatio => MaxPosture > 0 ? (float)CurrentPosture / MaxPosture : 0f;
        public float InternalInjuryRatio => MaxHp > 0 ? (float)InternalInjury / MaxHp : 0f;

        public CombatVitalStats(
            int maxHp,
            int maxPosture,
            int maxQi = 0,
            int initialQi = 0,
            int postureBreakWindowFrames = 180,
            bool lockHpAtOneForDeathblow = false)
        {
            MaxHp = Math.Max(1, maxHp);
            MaxPosture = Math.Max(1, maxPosture);
            MaxQi = Math.Max(0, maxQi);
            _postureBreakWindowFrames = Math.Max(1, postureBreakWindowFrames);
            _lockHpAtOneForDeathblow = lockHpAtOneForDeathblow;
            ResetToFull(initialQi);
        }

        public static CombatVitalStats CreatePlayer()
        {
            return new CombatVitalStats(
                maxHp: 100,
                maxPosture: 100,
                maxQi: 3,
                initialQi: 1,
                postureBreakWindowFrames: 24,
                lockHpAtOneForDeathblow: false);
        }

        public static CombatVitalStats CreateRonin()
        {
            return new CombatVitalStats(
                maxHp: 320,
                maxPosture: 160,
                maxQi: 0,
                initialQi: 0,
                postureBreakWindowFrames: 180,
                lockHpAtOneForDeathblow: true);
        }

        public void ResetToFull(int initialQi = 0)
        {
            CurrentHp = MaxHp;
            CurrentPosture = 0;
            CurrentQi = Math.Max(0, Math.Min(MaxQi, initialQi));
            InternalInjury = 0;
            HasActiveTalisman = false;
            TalismanFramesRemaining = 0;
            IsPostureBroken = false;
            PostureBreakFramesRemaining = 0;
            IsDead = false;
            _framesSinceDamage = 0;
            _internalDecayAccum = 0f;
        }

        public bool AddHpDamage(int amount)
        {
            if (IsDead || amount <= 0)
            {
                return false;
            }

            _framesSinceDamage = 0;
            _internalDecayAccum = 0f;

            if (_lockHpAtOneForDeathblow)
            {
                CurrentHp = Math.Max(1, CurrentHp - amount);
                InternalInjury = Math.Min(InternalInjury, CurrentHp);
                if (CurrentHp <= 1)
                {
                    TriggerPostureBreak();
                    return true;
                }
                return false;
            }

            CurrentHp = Math.Max(0, CurrentHp - amount);
            InternalInjury = Math.Min(InternalInjury, CurrentHp);
            if (CurrentHp == 0)
            {
                IsDead = true;
            }
            return false;
        }

        public void AddInternalInjury(int amount)
        {
            if (IsDead || amount <= 0)
            {
                return;
            }

            _framesSinceDamage = 0;
            _internalDecayAccum = 0f;
            InternalInjury = Math.Min(CurrentHp, InternalInjury + amount);
        }

        public bool AddPostureDamage(int amount)
        {
            if (IsDead || amount <= 0)
            {
                return false;
            }

            _framesSinceDamage = 0;
            CurrentPosture = Math.Min(MaxPosture, CurrentPosture + amount);
            if (CurrentPosture >= MaxPosture)
            {
                if (_lockHpAtOneForDeathblow)
                {
                    TriggerPostureBreak();
                    return true;
                }

                // Player guard-break resets posture immediately and returns true for stagger handling.
                CurrentPosture = 0;
                return true;
            }
            return false;
        }

        public void TriggerPostureBreak()
        {
            if (IsDead)
            {
                return;
            }

            CurrentPosture = MaxPosture;
            IsPostureBroken = true;
            PostureBreakFramesRemaining = _postureBreakWindowFrames;
        }

        public void AddQi(int amount)
        {
            if (MaxQi <= 0 || amount <= 0)
            {
                return;
            }

            CurrentQi = Math.Min(MaxQi, CurrentQi + amount);
        }

        public bool TryConsumeQi(int amount = 1)
        {
            if (amount <= 0 || CurrentQi < amount)
            {
                return false;
            }

            CurrentQi -= amount;
            return true;
        }

        public void ApplyTalisman(int delayFrames = DefaultTalismanDelayFrames)
        {
            if (IsDead)
            {
                return;
            }

            HasActiveTalisman = true;
            TalismanFramesRemaining = Math.Max(1, delayFrames);
            _framesSinceDamage = 0;
            _internalDecayAccum = 0f;
        }

        public void ExecuteLethalDeathblow()
        {
            CurrentHp = 0;
            CurrentPosture = 0;
            InternalInjury = 0;
            HasActiveTalisman = false;
            TalismanFramesRemaining = 0;
            IsPostureBroken = false;
            PostureBreakFramesRemaining = 0;
            IsDead = true;
        }

        public void Tick(int currentFrame, out TalismanDetonationResult detonation)
        {
            detonation = default;
            if (IsDead)
            {
                return;
            }

            if (HasActiveTalisman)
            {
                TalismanFramesRemaining--;
                if (TalismanFramesRemaining <= 0)
                {
                    HasActiveTalisman = false;
                    TalismanFramesRemaining = 0;
                    var burstDamage = InternalInjury;
                    InternalInjury = 0;
                    var hpBroke = AddHpDamage(burstDamage);
                    var postureBroke = AddPostureDamage(TalismanDetonatePostureDamage);
                    detonation = new TalismanDetonationResult(
                        true,
                        burstDamage,
                        TalismanDetonatePostureDamage,
                        hpBroke || postureBroke);
                }
            }
            else if (IsPostureBroken)
            {
                PostureBreakFramesRemaining--;
                if (PostureBreakFramesRemaining <= 0)
                {
                    IsPostureBroken = false;
                    PostureBreakFramesRemaining = 0;
                    // Recover 35% posture on timeout so combat resumes cleanly.
                    CurrentPosture = (int)Math.Round(MaxPosture * 0.65f);
                }
            }
            else
            {
                _framesSinceDamage++;
                if (_framesSinceDamage >= InternalDecayDelayFrames && InternalInjury > 0)
                {
                    _internalDecayAccum += InternalDecayPerSecond / 60f;
                    var drop = (int)_internalDecayAccum;
                    if (drop > 0)
                    {
                        _internalDecayAccum -= drop;
                        InternalInjury = Math.Max(0, InternalInjury - drop);
                    }
                }
            }
        }
    }
}
