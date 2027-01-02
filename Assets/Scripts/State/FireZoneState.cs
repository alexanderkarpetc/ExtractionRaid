using UnityEngine;

namespace State
{
    /// <summary>A burning puddle left by a fire grenade.</summary>
    public class FireZoneState
    {
        public EId Id;
        public EId OwnerId;
        public Vector3 Position;
        public float Radius;
        public float EndTime;
    }
}
