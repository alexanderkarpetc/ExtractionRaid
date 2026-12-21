using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace Adapters
{
    /// <summary>
    /// Netcode transport over Steam networking sockets: peers are addressed by Steam id and
    /// traffic goes through Steam relays, so no ports have to be open. Steam must be running
    /// (<see cref="SteamLobby.Start"/>) before it is used.
    /// </summary>
    public sealed class SteamTransport : NetworkTransport
    {
        struct QueuedEvent
        {
            public NetworkEvent Type;
            public ulong Client;
            public byte[] Data;
        }

        /// <summary>Client only: Steam id of the host to connect to.</summary>
        public ulong HostSteamId;

        readonly Queue<QueuedEvent> _events = new();
        readonly Dictionary<ulong, HSteamNetConnection> _connections = new();
        readonly Dictionary<HSteamNetConnection, ulong> _clients = new();
        readonly IntPtr[] _inbox = new IntPtr[256];

        Callback<SteamNetConnectionStatusChangedCallback_t> _statusChanged;
        HSteamListenSocket _listenSocket = HSteamListenSocket.Invalid;
        HSteamNetPollGroup _pollGroup = HSteamNetPollGroup.Invalid;
        HSteamNetConnection _server = HSteamNetConnection.Invalid;
        bool _isServer;
        ulong _nextClient;

        public override ulong ServerClientId => 0;

        public override void Initialize(NetworkManager networkManager = null)
        {
            _events.Clear();
            _connections.Clear();
            _clients.Clear();
            _nextClient = 1;
            _statusChanged ??= Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatusChanged);
        }

        public override bool StartServer()
        {
            _isServer = true;
            _listenSocket = SteamNetworkingSockets.CreateListenSocketP2P(0, 0, null);
            _pollGroup = SteamNetworkingSockets.CreatePollGroup();
            return _listenSocket != HSteamListenSocket.Invalid;
        }

        public override bool StartClient()
        {
            _isServer = false;
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(new CSteamID(HostSteamId));
            _server = SteamNetworkingSockets.ConnectP2P(ref identity, 0, 0, null);
            return _server != HSteamNetConnection.Invalid;
        }

        void OnStatusChanged(SteamNetConnectionStatusChangedCallback_t change)
        {
            if (_isServer) OnClientStatus(change.m_hConn, in change.m_info);
            else if (change.m_hConn == _server) OnServerStatus(in change.m_info);
        }

        void OnClientStatus(HSteamNetConnection connection, in SteamNetConnectionInfo_t info)
        {
            if (info.m_hListenSocket != _listenSocket) return;

            switch (info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    if (SteamNetworkingSockets.AcceptConnection(connection) == EResult.k_EResultOK)
                        SteamNetworkingSockets.SetConnectionPollGroup(connection, _pollGroup);
                    else
                        SteamNetworkingSockets.CloseConnection(connection, 0, "not accepted", false);
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if (_clients.ContainsKey(connection)) break;
                    ulong id = _nextClient++;
                    _clients[connection] = id;
                    _connections[id] = connection;
                    _events.Enqueue(new QueuedEvent { Type = NetworkEvent.Connect, Client = id });
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    if (_clients.Remove(connection, out ulong gone))
                    {
                        _connections.Remove(gone);
                        _events.Enqueue(new QueuedEvent { Type = NetworkEvent.Disconnect, Client = gone });
                    }
                    SteamNetworkingSockets.CloseConnection(connection, 0, null, false);
                    break;
            }
        }

        void OnServerStatus(in SteamNetConnectionInfo_t info)
        {
            switch (info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    _events.Enqueue(new QueuedEvent { Type = NetworkEvent.Connect, Client = ServerClientId });
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    Debug.Log($"[Steam] Connection to the host closed, reason {info.m_eEndReason}.");
                    SteamNetworkingSockets.CloseConnection(_server, 0, null, false);
                    _server = HSteamNetConnection.Invalid;
                    _events.Enqueue(new QueuedEvent { Type = NetworkEvent.Disconnect, Client = ServerClientId });
                    break;
            }
        }

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery delivery)
        {
            if (payload.Array == null || !TryGetConnection(clientId, out var connection)) return;

            // The namespace is spelled out: the project has its own Constants.
            int flags = delivery is NetworkDelivery.Unreliable or NetworkDelivery.UnreliableSequenced
                ? Steamworks.Constants.k_nSteamNetworkingSend_UnreliableNoNagle
                : Steamworks.Constants.k_nSteamNetworkingSend_ReliableNoNagle;

            var pin = GCHandle.Alloc(payload.Array, GCHandleType.Pinned);
            try
            {
                SteamNetworkingSockets.SendMessageToConnection(connection,
                    IntPtr.Add(pin.AddrOfPinnedObject(), payload.Offset), (uint)payload.Count, flags, out _);
            }
            finally
            {
                pin.Free();
            }
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload,
            out float receiveTime)
        {
            receiveTime = Time.realtimeSinceStartup;
            if (_events.Count == 0) Receive();
            if (_events.Count == 0)
            {
                clientId = 0;
                payload = default;
                return NetworkEvent.Nothing;
            }

            var next = _events.Dequeue();
            clientId = next.Client;
            payload = next.Data != null ? new ArraySegment<byte>(next.Data) : default;
            return next.Type;
        }

        void Receive()
        {
            int count = 0;
            if (_isServer && _pollGroup != HSteamNetPollGroup.Invalid)
                count = SteamNetworkingSockets.ReceiveMessagesOnPollGroup(_pollGroup, _inbox, _inbox.Length);
            else if (!_isServer && _server != HSteamNetConnection.Invalid)
                count = SteamNetworkingSockets.ReceiveMessagesOnConnection(_server, _inbox, _inbox.Length);

            for (int i = 0; i < count; i++)
            {
                var message = Marshal.PtrToStructure<SteamNetworkingMessage_t>(_inbox[i]);
                ulong sender = ServerClientId;
                bool known = !_isServer || _clients.TryGetValue(message.m_conn, out sender);
                if (known && message.m_cbSize > 0)
                {
                    var data = new byte[message.m_cbSize];
                    Marshal.Copy(message.m_pData, data, 0, data.Length);
                    _events.Enqueue(new QueuedEvent { Type = NetworkEvent.Data, Client = sender, Data = data });
                }
                SteamNetworkingMessage_t.Release(_inbox[i]);
            }
        }

        bool TryGetConnection(ulong clientId, out HSteamNetConnection connection)
        {
            if (_isServer) return _connections.TryGetValue(clientId, out connection);
            connection = _server;
            return connection != HSteamNetConnection.Invalid;
        }

        public override void DisconnectRemoteClient(ulong clientId)
        {
            if (!_connections.Remove(clientId, out var connection)) return;
            _clients.Remove(connection);
            SteamNetworkingSockets.CloseConnection(connection, 0, "disconnected", true);
        }

        public override void DisconnectLocalClient()
        {
            if (_server == HSteamNetConnection.Invalid) return;
            SteamNetworkingSockets.CloseConnection(_server, 0, "left", true);
            _server = HSteamNetConnection.Invalid;
        }

        public override ulong GetCurrentRtt(ulong clientId)
        {
            if (!TryGetConnection(clientId, out var connection)) return 0;
            var status = new SteamNetConnectionRealTimeStatus_t();
            var lanes = new SteamNetConnectionRealTimeLaneStatus_t();
            var result = SteamNetworkingSockets.GetConnectionRealTimeStatus(connection, ref status, 0, ref lanes);
            return result == EResult.k_EResultOK ? (ulong)Mathf.Max(0, status.m_nPing) : 0;
        }

        /// <summary>Safe to call again after Steam itself was shut down: no handles are left then.</summary>
        public override void Shutdown()
        {
            foreach (var connection in _connections.Values)
                SteamNetworkingSockets.CloseConnection(connection, 0, "host left", true);
            DisconnectLocalClient();
            if (_listenSocket != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(_listenSocket);
            if (_pollGroup != HSteamNetPollGroup.Invalid) SteamNetworkingSockets.DestroyPollGroup(_pollGroup);
            _listenSocket = HSteamListenSocket.Invalid;
            _pollGroup = HSteamNetPollGroup.Invalid;

            _connections.Clear();
            _clients.Clear();
            _events.Clear();
            _statusChanged?.Dispose();
            _statusChanged = null;
        }
    }
}
