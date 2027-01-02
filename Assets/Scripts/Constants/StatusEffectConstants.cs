namespace Constants
{
    public static class StatusEffectConstants
    {
        // Bleeding L1 (light)
        public const float BleedL1DamagePerTick = 3f;

        // Bleeding L2 (heavy)
        public const float BleedL2DamagePerTick = 6f;

        public const float BleedTickInterval = 1f;
        public const float BandageUseTime = 3f;

        // Burning. Runs on for BurnTime after leaving the fire.
        public const float BurnDamagePerTick = 4f;
        public const float BurnTickInterval = 0.5f;
        public const float BurnTime = 2.5f;
    }
}
