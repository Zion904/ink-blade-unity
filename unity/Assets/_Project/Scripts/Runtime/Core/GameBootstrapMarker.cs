namespace InkBlade.Core
{
    public static class GameBootstrapMarker
    {
        public const string ProjectName = "InkBlade";
        public const int CombatLogicHz = 60;
        public const float CombatFixedDeltaTime = 1f / CombatLogicHz;
        public const int InputBufferFrames = 9;
        public const int IaiHoldThresholdFrames = 12;
        public const int DeflectWindowFrames = 10;
    }
}
