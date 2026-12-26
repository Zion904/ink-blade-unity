using InkBlade.Combat;

namespace InkBlade.Enemy
{
    public enum RoninMoveId
    {
        None = 0,
        Combo_2 = 1,
        DelayedHeavy = 2,
        Perilous_Thrust = 3,
        Perilous_Sweep = 4
    }

    public enum RoninState
    {
        Idle = 0,
        Approach = 1,
        StrafeWait = 2,
        Attack = 3,
        Staggered = 4,
        PostureBroken = 5,
        DefeatedFrozen = 6,
        DefeatedDead = 7
    }

    public readonly struct RoninAttackHitInfo
    {
        public readonly RoninMoveId MoveId;
        public readonly EnemyAttackKind AttackKind;
        public readonly int HitId;
        public readonly int HpDamage;
        public readonly int PostureDamage;
        public readonly float Reach;
        public readonly float HalfAngleDeg;

        public RoninAttackHitInfo(
            RoninMoveId moveId,
            EnemyAttackKind attackKind,
            int hitId,
            int hpDamage,
            int postureDamage,
            float reach,
            float halfAngleDeg)
        {
            MoveId = moveId;
            AttackKind = attackKind;
            HitId = hitId;
            HpDamage = hpDamage;
            PostureDamage = postureDamage;
            Reach = reach;
            HalfAngleDeg = halfAngleDeg;
        }
    }
}
