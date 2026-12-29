using Adapters;
using UnityEngine;

namespace Tests.EditMode.Fakes
{
    public class FakeNavMeshAdapter : INavMeshAdapter
    {
        public bool Traversable = true;
        /// <summary>Optional geometry: false for points off the mesh.</summary>
        public System.Func<Vector3, bool> Walkable;

        public bool SamplePosition(Vector3 source, float maxDistance, out Vector3 result)
        {
            result = source;
            return Walkable?.Invoke(source) ?? true;
        }

        public int CalculatePath(Vector3 from, Vector3 to, Vector3[] corners, bool requireComplete = false)
        {
            if ((requireComplete && !Traversable) || corners == null || corners.Length < 2)
                return 0;

            corners[0] = from;
            corners[1] = to;
            return 2;
        }
    }
}
