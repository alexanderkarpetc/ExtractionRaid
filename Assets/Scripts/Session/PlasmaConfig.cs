namespace Session
{
    public struct PlasmaConfig
    {
        public float SingleRadius, SingleSplash;
        public float AutoRadius, AutoSplash, BurstRadius, BurstDamage, DecayInterval;
        public int BurstHits;
        public float ScatterRadius, ScatterSplash, PoolDuration, PoolInterval, PoolDamage;
        public float LeverDistance, LeverRadius, LeverMaxRadius, LeverSplash, LeverMaxSplash;

        // Damage coefficients are fractions of composed damage per projectile.
        public static PlasmaConfig Default => new()
        {
            SingleRadius = 1.65f, SingleSplash = .55f,
            AutoRadius = .85f, AutoSplash = .2f, BurstRadius = 2.2f,
            BurstDamage = 1.8f, BurstHits = 5, DecayInterval = .8f,
            ScatterRadius = .95f, ScatterSplash = .3f, PoolDuration = 1.5f,
            PoolInterval = .3f, PoolDamage = .12f,
            LeverDistance = 15f, LeverRadius = 1.1f, LeverMaxRadius = 3.1f,
            LeverSplash = .2f, LeverMaxSplash = .85f,
        };
    }
}
