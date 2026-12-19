using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Adapters
{
    /// <summary>
    /// Netcode for GameObjects used as a plain message pipe: no NetworkObjects and no
    /// network prefabs, everything goes through one named message. Runs over Unity Transport
    /// (IP address) or over <see cref="SteamTransport"/>.
    /// </summary>
    public sealed class NgoArenaLink : IArenaLink
    {
        const string MessageName = "ExtractionRaid.Arena";
        const int HostPeer = 0;

        readonly SteamLobby _steam = new();

        NetworkManager _manager;
        SteamTransport _steamTransport; // null in a match by IP address
        bool _steamStarted;

        public ArenaLinkStatus Status { get; private set; }
        public bool IsHost { get; private set; }
        public int LocalPeer { get; private set; }
        public string StatusText { get; private set; } = "";
        public string LocalName => _steamTransport != null ? _steam.MyName : null;
        public bool CanInvite => _steamTransport != null && IsHost && _steam.IsOpen;

        public event Action Ready;
        public event Action Closed;
        public event Action<int> PeerLeft;
        public event Action<int, byte[]> Received;

        public bool Host(ushort port)
        {
            if (Status != ArenaLinkStatus.Offline) return false;

            _steam.Leave(); // drops a lobby that is still being joined
            CreateUnityTransport().SetConnectionData("127.0.0.1", port, "0.0.0.0");
            return StartHost($"Hosting on port {port}",
                $"Could not open port {port}. Is a host already running?");
        }

        public bool HostSteam()
        {
            if (Status != ArenaLinkStatus.Offline) return false;
            if (!_steam.Start())
            {
                StatusText = _steam.TakeError();
                return false;
            }

            _steamTransport = CreateManager<SteamTransport>();
            if (!StartHost("Hosting through Steam", "Could not host through Steam.")) return false;
            _steam.Create();
            return true;
        }

        bool StartHost(string status, string failure)
        {
            if (!_manager.StartHost())
            {
                Teardown(failure);
                return false;
            }

            _manager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, OnMessage);
            IsHost = true;
            LocalPeer = HostPeer;
            Status = ArenaLinkStatus.Online;
            StatusText = status;
            Ready?.Invoke();
            return true;
        }

        public bool Join(string address, ushort port)
        {
            if (Status != ArenaLinkStatus.Offline) return false;

            address = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            _steam.Leave();
            CreateUnityTransport().SetConnectionData(address, port);
            return StartClient($"Connecting to {address}:{port}...");
        }

        bool StartClient(string status)
        {
            if (!_manager.StartClient())
            {
                Teardown("Could not start the client.");
                return false;
            }

            _manager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, OnMessage);
            IsHost = false;
            Status = ArenaLinkStatus.Connecting;
            StatusText = status;
            return true;
        }

        public void Tick()
        {
            if (!_steamStarted)
            {
                // Started up front so that an invite works while this peer is still in the menu.
                // Without Steam the arena stays playable by IP address.
                _steamStarted = true;
                _steam.Start();
            }
            _steam.Tick();

            if (_steam.TakeJoinRequest(out ulong lobby))
            {
                Close(""); // leaves the current match, if any
                StatusText = "Joining a friend...";
                _steam.Join(lobby);
            }

            if (_steam.TakeFoundHost(out ulong host) && Status == ArenaLinkStatus.Offline)
            {
                _steamTransport = CreateManager<SteamTransport>();
                _steamTransport.HostSteamId = host;
                StartClient("Connecting through Steam...");
            }

            string error = _steam.TakeError();
            if (!string.IsNullOrEmpty(error)) StatusText = error;
        }

        public List<ArenaFriend> OnlineFriends() => _steam.OnlineFriends();

        public bool Invite(ulong friend) => _steam.Invite(friend);

        public void Leave() => Close("");

        public void Send(int peer, byte[] data, bool reliable)
        {
            if (Status != ArenaLinkStatus.Online || _manager == null) return;

            using var writer = new FastBufferWriter(sizeof(int) + data.Length, Allocator.Temp);
            writer.WriteValueSafe(data.Length);
            writer.WriteBytesSafe(data, data.Length);
            _manager.CustomMessagingManager.SendNamedMessage(MessageName, (ulong)peer, writer,
                reliable
                    ? NetworkDelivery.ReliableFragmentedSequenced
                    : NetworkDelivery.UnreliableSequenced);
        }

        void OnMessage(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int length);
            if (length <= 0 || length > reader.Length) return;
            var data = new byte[length];
            reader.ReadBytesSafe(ref data, length);
            Received?.Invoke((int)sender, data);
        }

        UnityTransport CreateUnityTransport()
        {
            var transport = CreateManager<UnityTransport>();
            transport.ConnectTimeoutMS = 1000;
            transport.MaxConnectAttempts = 8;
            return transport;
        }

        T CreateManager<T>() where T : NetworkTransport
        {
            // Inactive until configured: NetworkManager reads its config in Awake.
            var go = new GameObject("ArenaNetworkManager");
            go.SetActive(false);
            var transport = go.AddComponent<T>();
            _manager = go.AddComponent<NetworkManager>();
            _manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                ConnectionApproval = false,
                TickRate = 30,
            };
            _manager.RunInBackground = true; // the unfocused test window must keep simulating
            go.SetActive(true);

            _manager.OnClientConnectedCallback += OnClientConnected;
            _manager.OnClientDisconnectCallback += OnClientDisconnected;
            _manager.OnTransportFailure += OnTransportFailure;
            return transport;
        }

        void OnClientConnected(ulong id)
        {
            if (_manager == null || _manager.IsServer || id != _manager.LocalClientId) return;

            LocalPeer = (int)id;
            Status = ArenaLinkStatus.Online;
            StatusText = "Connected";
            Ready?.Invoke();
        }

        void OnClientDisconnected(ulong id)
        {
            if (_manager == null) return;

            if (_manager.IsServer)
            {
                if (id != _manager.LocalClientId) PeerLeft?.Invoke((int)id);
                return;
            }

            Close(Status == ArenaLinkStatus.Connecting ? "The host did not respond." : "Connection lost.");
        }

        void OnTransportFailure() => Close("Network failure.");

        void Close(string reason)
        {
            if (Status == ArenaLinkStatus.Offline) return;
            bool wasOnline = Status == ArenaLinkStatus.Online;
            Teardown(reason);
            if (wasOnline) Closed?.Invoke();
        }

        void Teardown(string reason)
        {
            var manager = _manager;
            _manager = null;
            _steamTransport = null;
            _steam.Leave();
            Status = ArenaLinkStatus.Offline;
            IsHost = false;
            LocalPeer = 0;
            StatusText = reason;
            if (manager == null) return;

            manager.OnClientConnectedCallback -= OnClientConnected;
            manager.OnClientDisconnectCallback -= OnClientDisconnected;
            manager.OnTransportFailure -= OnTransportFailure;
            manager.Shutdown();
            Object.Destroy(manager.gameObject);
        }

        public void Dispose()
        {
            Ready = null;
            Closed = null;
            PeerLeft = null;
            Received = null;

            var steamTransport = _steamTransport;
            Teardown("");
            // Netcode closes its transport later, when Steam is already gone.
            if (steamTransport != null) steamTransport.Shutdown();
            _steam.Stop();
        }
    }
}
