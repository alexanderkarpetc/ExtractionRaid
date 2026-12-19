using System;
using System.Collections.Generic;

namespace Adapters
{
    public enum ArenaLinkStatus : byte { Offline, Connecting, Online }

    public struct ArenaFriend
    {
        public ulong Id;
        public string Name;
        public bool InGame;
    }

    /// <summary>
    /// Byte transport between arena peers, by IP address or through Steam. Star topology:
    /// clients talk only to the host (peer 0).
    /// </summary>
    public interface IArenaLink : IDisposable
    {
        ArenaLinkStatus Status { get; }
        bool IsHost { get; }
        int LocalPeer { get; }
        string StatusText { get; }

        /// <summary>Steam name in a Steam match, null otherwise.</summary>
        string LocalName { get; }
        /// <summary>This peer hosts a Steam match and its lobby is open.</summary>
        bool CanInvite { get; }

        bool Host(ushort port);
        bool Join(string address, ushort port);
        bool HostSteam();
        void Leave();

        /// <summary>Call every frame: runs Steam callbacks and joins accepted invites.</summary>
        void Tick();

        List<ArenaFriend> OnlineFriends();
        bool Invite(ulong friend);

        void Send(int peer, byte[] data, bool reliable);

        event Action Ready;
        event Action Closed;
        event Action<int> PeerLeft;
        event Action<int, byte[]> Received;
    }
}
