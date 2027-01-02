namespace State
{
    public enum StatusEffectType : byte
    {
        Bleeding,
        Stunned, // cannot move, dodge, shoot or use items
        Burning,
    }

    public class StatusEffectInstance
    {
        public StatusEffectType Type;
        public EId SourceId;
        public int Level = 1; // 1 = light, 2 = heavy (for Bleeding)
        public float AppliedTime;
        public float LastTickTime;
        public float EndTime; // 0 = lasts until something removes it
    }
}
