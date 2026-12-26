using UnityEngine;

namespace InkBlade.Combat
{
    public enum MoveId
    {
        None = 0,
        Light_1 = 1,
        Light_2 = 2,
        Light_3 = 3,
        Iai_Charge = 4,
        Iai_DrawSlash = 5,
        Golden_Counter = 6,
        Talisman_Dash = 7,
        Mikiri_Counter = 8,
        HeadStomp_Counter = 9,
        Deathblow_Issen = 10
    }

    public enum MovePhase
    {
        None = 0,
        Startup = 1,
        Active = 2,
        Recovery = 3,
        Charging = 4
    }

    public readonly struct MoveSpec
    {
        public readonly MoveId Id;
        public readonly int StartupFrames;
        public readonly int ActiveFrames;
        public readonly int RecoveryFrames;
        public readonly int CancelFromRecoveryFrame;
        public readonly float DashDistance;
        public readonly float UnchargedDistanceScale;
        public readonly int PostureDamage;
        public readonly int InternalInjury;
        public readonly int HpDamage;
        public readonly float UnchargedDamageScale;
        public readonly int HitstopFrames;
        public readonly int UnchargedHitstopFrames;
        public readonly int ChargeFullFrames;
        public readonly int ChargeMaxFrames;

        public int TotalFrames => StartupFrames + ActiveFrames + RecoveryFrames;

        public MoveSpec(
            MoveId id,
            int startupFrames,
            int activeFrames,
            int recoveryFrames,
            int cancelFromRecoveryFrame,
            float dashDistance,
            float unchargedDistanceScale,
            int postureDamage,
            int internalInjury,
            int hpDamage,
            float unchargedDamageScale,
            int hitstopFrames,
            int unchargedHitstopFrames,
            int chargeFullFrames = 0,
            int chargeMaxFrames = 0)
        {
            Id = id;
            StartupFrames = startupFrames;
            ActiveFrames = activeFrames;
            RecoveryFrames = recoveryFrames;
            CancelFromRecoveryFrame = cancelFromRecoveryFrame;
            DashDistance = dashDistance;
            UnchargedDistanceScale = unchargedDistanceScale;
            PostureDamage = postureDamage;
            InternalInjury = internalInjury;
            HpDamage = hpDamage;
            UnchargedDamageScale = unchargedDamageScale;
            HitstopFrames = hitstopFrames;
            UnchargedHitstopFrames = unchargedHitstopFrames;
            ChargeFullFrames = chargeFullFrames;
            ChargeMaxFrames = chargeMaxFrames;
        }
    }

    [CreateAssetMenu(menuName = "InkBlade/Move Data", fileName = "Move_New")]
    public sealed class MoveDataSO : ScriptableObject
    {
        public MoveId moveId;
        public int startupFrames;
        public int activeFrames;
        public int recoveryFrames;
        public int cancelFromRecoveryFrame;
        public float dashDistance;
        public float unchargedDistanceScale = 1f;
        public int postureDamage;
        public int internalInjury;
        public int hpDamage;
        public float unchargedDamageScale = 1f;
        public int hitstopFrames;
        public int unchargedHitstopFrames;
        public int chargeFullFrames;
        public int chargeMaxFrames;

        public MoveSpec ToSpec()
        {
            return new MoveSpec(
                moveId,
                startupFrames,
                activeFrames,
                recoveryFrames,
                cancelFromRecoveryFrame,
                dashDistance,
                unchargedDistanceScale,
                postureDamage,
                internalInjury,
                hpDamage,
                unchargedDamageScale,
                hitstopFrames,
                unchargedHitstopFrames,
                chargeFullFrames,
                chargeMaxFrames);
        }
    }
}
