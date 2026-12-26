using System;

namespace InkBlade.Combat
{
    public enum EnemyAttackKind
    {
        Normal = 0,
        Heavy = 1,
        PerilousThrust = 2,
        PerilousSweep = 3
    }

    public enum DefenseOutcome
    {
        None = 0,
        PerfectDeflect = 1,
        GuardBlock = 2,
        PlayerHit = 3,
        AvoidedByJump = 4,
        Invulnerable = 5
    }

    public enum PerilousCounterOutcome
    {
        None = 0,
        Mikiri = 1,
        HeadStomp = 2
    }

    public readonly struct DefenseResolution
    {
        public readonly DefenseOutcome Outcome;
        public readonly int PlayerHpDamage;
        public readonly int PlayerInternalInjury;
        public readonly int PlayerPostureDamage;
        public readonly int PlayerStaggerFrames;
        public readonly int EnemyPostureDamage;
        public readonly int EnemyInternalInjury;
        public readonly int PlayerQiGain;
        public readonly int HitstopFrames;
        public readonly bool OpenGoldenCounterWindow;

        public DefenseResolution(
            DefenseOutcome outcome,
            int playerHpDamage = 0,
            int playerInternalInjury = 0,
            int playerPostureDamage = 0,
            int playerStaggerFrames = 0,
            int enemyPostureDamage = 0,
            int enemyInternalInjury = 0,
            int playerQiGain = 0,
            int hitstopFrames = 0,
            bool openGoldenCounterWindow = false)
        {
            Outcome = outcome;
            PlayerHpDamage = playerHpDamage;
            PlayerInternalInjury = playerInternalInjury;
            PlayerPostureDamage = playerPostureDamage;
            PlayerStaggerFrames = playerStaggerFrames;
            EnemyPostureDamage = enemyPostureDamage;
            EnemyInternalInjury = enemyInternalInjury;
            PlayerQiGain = playerQiGain;
            HitstopFrames = hitstopFrames;
            OpenGoldenCounterWindow = openGoldenCounterWindow;
        }
    }

    public readonly struct PerilousCounterResolution
    {
        public readonly PerilousCounterOutcome Outcome;
        public readonly int EnemyHpDamage;
        public readonly int EnemyPostureDamage;
        public readonly int EnemyInternalInjury;
        public readonly int EnemyStaggerFrames;
        public readonly int PlayerQiGain;
        public readonly int HitstopFrames;

        public PerilousCounterResolution(
            PerilousCounterOutcome outcome,
            int enemyHpDamage = 0,
            int enemyPostureDamage = 0,
            int enemyInternalInjury = 0,
            int enemyStaggerFrames = 0,
            int playerQiGain = 0,
            int hitstopFrames = 0)
        {
            Outcome = outcome;
            EnemyHpDamage = enemyHpDamage;
            EnemyPostureDamage = enemyPostureDamage;
            EnemyInternalInjury = enemyInternalInjury;
            EnemyStaggerFrames = enemyStaggerFrames;
            PlayerQiGain = playerQiGain;
            HitstopFrames = hitstopFrames;
        }
    }

    public static class CombatResolver
    {
        public const int PerfectDeflectEnemyPosture = 26;
        public const int PerfectDeflectEnemyInternal = 18;
        public const int GuardBlockPlayerPosture = 20;
        public const int PlayerHitStaggerFrames = 14;
        public const float HeavyDeflectMultiplier = 1.3f;
        public const float MikiriMaxDistance = 4.5f;
        public const float HeadStompMaxDistance = 3.5f;

        public static DefenseResolution ResolveIncomingEnemyHit(
            EnemyAttackKind attackKind,
            int incomingHpDamage,
            int incomingPostureDamage,
            bool isInPerfectDeflectWindow,
            bool isHoldingGuard,
            bool isPlayerAirborne,
            bool isPlayerInvulnerable)
        {
            if (isPlayerInvulnerable)
            {
                return new DefenseResolution(DefenseOutcome.Invulnerable);
            }

            if (attackKind == EnemyAttackKind.PerilousSweep && isPlayerAirborne)
            {
                return new DefenseResolution(DefenseOutcome.AvoidedByJump);
            }

            var isBlockable = attackKind == EnemyAttackKind.Normal || attackKind == EnemyAttackKind.Heavy;
            if (isBlockable)
            {
                if (isInPerfectDeflectWindow)
                {
                    var mult = attackKind == EnemyAttackKind.Heavy ? HeavyDeflectMultiplier : 1f;
                    var enemyPosture = (int)Math.Round(PerfectDeflectEnemyPosture * mult);
                    var enemyInternal = (int)Math.Round(PerfectDeflectEnemyInternal * mult);
                    return new DefenseResolution(
                        DefenseOutcome.PerfectDeflect,
                        enemyPostureDamage: enemyPosture,
                        enemyInternalInjury: enemyInternal,
                        playerQiGain: 1,
                        hitstopFrames: 5,
                        openGoldenCounterWindow: true);
                }

                if (isHoldingGuard)
                {
                    var chipInternal = (int)Math.Round(incomingHpDamage * 0.15f);
                    return new DefenseResolution(
                        DefenseOutcome.GuardBlock,
                        playerInternalInjury: chipInternal,
                        playerPostureDamage: GuardBlockPlayerPosture,
                        hitstopFrames: 2);
                }
            }

            return new DefenseResolution(
                DefenseOutcome.PlayerHit,
                playerHpDamage: incomingHpDamage,
                playerPostureDamage: incomingPostureDamage,
                playerStaggerFrames: PlayerHitStaggerFrames,
                hitstopFrames: 4);
        }

        public static PerilousCounterResolution ResolvePerilousCounter(
            EnemyAttackKind attackKind,
            bool isEnemyCounterableWindow,
            bool playerPressedDash,
            bool playerPressedJump,
            bool isPlayerAirborne,
            float distance)
        {
            if (!isEnemyCounterableWindow)
            {
                return default;
            }

            if (attackKind == EnemyAttackKind.PerilousThrust && playerPressedDash && distance <= MikiriMaxDistance)
            {
                return new PerilousCounterResolution(
                    PerilousCounterOutcome.Mikiri,
                    enemyHpDamage: 24,
                    enemyPostureDamage: 48,
                    enemyInternalInjury: 22,
                    enemyStaggerFrames: 42,
                    playerQiGain: 1,
                    hitstopFrames: 6);
            }

            if (attackKind == EnemyAttackKind.PerilousSweep && playerPressedJump && isPlayerAirborne && distance <= HeadStompMaxDistance)
            {
                return new PerilousCounterResolution(
                    PerilousCounterOutcome.HeadStomp,
                    enemyHpDamage: 15,
                    enemyPostureDamage: 45,
                    enemyInternalInjury: 16,
                    enemyStaggerFrames: 42,
                    playerQiGain: 1,
                    hitstopFrames: 5);
            }

            return default;
        }
    }
}
