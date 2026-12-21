using Constants;
using State;

namespace Systems
{
    /// <summary>
    /// Arena peers allocate EIds from disjoint ranges, so the id alone tells who simulates
    /// the entity.
    /// </summary>
    public static class ArenaIds
    {
        public static int FirstOf(int peer) => (peer + 1) * ArenaConstants.EIdsPerPeer;

        public static int PeerOf(EId id) => id.Value / ArenaConstants.EIdsPerPeer - 1;
    }
}
