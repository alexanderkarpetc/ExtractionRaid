using State;
using UnityEngine;

namespace Adapters
{
    public interface IGrenadePositionAdapter
    {
        Vector3? GetPosition(EId id);

        /// <summary>True once the grenade has hit something that starts its impact fuse.</summary>
        bool HasImpacted(EId id);
    }
}
