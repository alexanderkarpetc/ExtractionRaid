using System.Collections.Generic;
using State;
using UnityEngine;

namespace Adapters
{
    public class GrenadePositionAdapter : IGrenadePositionAdapter
    {
        readonly Dictionary<EId, Transform> _tracked = new();
        readonly HashSet<EId> _impacted = new();

        public void Register(EId id, Transform transform) => _tracked[id] = transform;
        public void MarkImpacted(EId id) => _impacted.Add(id);

        public void Unregister(EId id)
        {
            _tracked.Remove(id);
            _impacted.Remove(id);
        }

        public Vector3? GetPosition(EId id)
        {
            if (_tracked.TryGetValue(id, out var t) && t != null)
                return t.position;
            return null;
        }

        public bool HasImpacted(EId id) => _impacted.Contains(id);

        public void Clear()
        {
            _tracked.Clear();
            _impacted.Clear();
        }
    }
}
