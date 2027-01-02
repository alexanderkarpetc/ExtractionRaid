using UnityEngine;

namespace State
{
    public sealed class PlasmaCharge
    {
        public EId Owner, Target;
        public int Hits;
        public float NextDecay;
    }

    // Short flashes and lingering scatter pools share the same footprint.
    public sealed class PlasmaArea
    {
        public EId Owner;
        public Vector3 Center;
        public float Radius, Start, End, NextTick, TickDamage;
    }
}
