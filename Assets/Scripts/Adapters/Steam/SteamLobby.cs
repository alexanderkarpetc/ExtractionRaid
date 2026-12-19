using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace Adapters
{
    /// <summary>
    /// Steam client and the friends-only lobby that advertises a hosted match. The lobby only
    /// tells friends whom to connect to; game traffic goes through <see cref="SteamTransport"/>.
    /// Results are polled after <see cref="Tick"/>, so nothing is started inside a Steam callback.
    /// </summary>
    sealed class SteamLobby
    {
        const uint AppId = 480; // Spacewar, Steam's public test app, until the game has its own id
        const int MaxPlayers = 8;
        const string HostKey = "host";

        // Kept in fields: Steamworks.NET drops callbacks that get garbage collected.
        Callback<GameLobbyJoinRequested_t> _joinRequested;
        Callback<LobbyEnter_t> _lobbyEntered;
        CallResult<LobbyCreated_t> _lobbyCreated;

        ulong _lobby;
        bool _creating;
        bool _joining;
        ulong _requestedLobby;
        ulong _foundHost;

        public bool IsReady { get; private set; }
        public string Error { get; private set; } = "";
        public bool IsOpen => _lobby != 0;
        public string MyName => IsReady ? SteamFriends.GetPersonaName() : null;

        public bool Start()
        {
            if (IsReady) return true;
            try
            {
                // Lets the editor and builds started outside Steam use the app id.
                Environment.SetEnvironmentVariable("SteamAppId", AppId.ToString());
                Environment.SetEnvironmentVariable("SteamGameId", AppId.ToString());
                var result = SteamAPI.InitEx(out string message);
                if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    Error = "Steam is not available. Start Steam and sign in.";
                    Debug.Log($"[Steam] {result}: {message}");
                    return false;
                }
            }
            catch (Exception e) // missing or mismatched native library
            {
                Error = "Steam library failed to load.";
                Debug.LogWarning($"[Steam] {e.Message}");
                return false;
            }

            IsReady = true;
            Error = "";
            SteamNetworkingUtils.InitRelayNetworkAccess();
            _joinRequested = Callback<GameLobbyJoinRequested_t>.Create(
                request => _requestedLobby = request.m_steamIDLobby.m_SteamID);
            _lobbyEntered = Callback<LobbyEnter_t>.Create(OnLobbyEntered);
            _lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
            return true;
        }

        public void Tick()
        {
            if (IsReady) SteamAPI.RunCallbacks();
        }

        public void Stop()
        {
            if (!IsReady) return;
            Leave();
            _joinRequested.Dispose();
            _lobbyEntered.Dispose();
            _lobbyCreated.Dispose();
            IsReady = false;
            SteamAPI.Shutdown();
        }

        // ── Lobby ────────────────────────────────────────────

        public void Create()
        {
            Leave();
            _creating = true;
            _lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, MaxPlayers));
        }

        public void Join(ulong lobby)
        {
            Leave();
            _joining = true;
            SteamMatchmaking.JoinLobby(new CSteamID(lobby));
        }

        public void Leave()
        {
            if (IsReady && _lobby != 0) SteamMatchmaking.LeaveLobby(new CSteamID(_lobby));
            _lobby = 0;
            _creating = false;
            _joining = false;
            _foundHost = 0;
        }

        /// <summary>The user accepted an invite or pressed Join Game in Steam.</summary>
        public bool TakeJoinRequest(out ulong lobby)
        {
            lobby = _requestedLobby;
            _requestedLobby = 0;
            return lobby != 0;
        }

        /// <summary>A friend's lobby was entered: this is the Steam id to connect to.</summary>
        public bool TakeFoundHost(out ulong host)
        {
            host = _foundHost;
            _foundHost = 0;
            return host != 0;
        }

        public string TakeError()
        {
            string error = Error;
            Error = "";
            return error;
        }

        void OnLobbyCreated(LobbyCreated_t result, bool ioFailure)
        {
            if (ioFailure || result.m_eResult != EResult.k_EResultOK)
            {
                if (_creating) Error = "Steam could not create a lobby. Friends cannot join.";
                _creating = false;
                return;
            }

            var lobby = new CSteamID(result.m_ulSteamIDLobby);
            if (!_creating) // the match was closed meanwhile
            {
                SteamMatchmaking.LeaveLobby(lobby);
                return;
            }
            _creating = false;
            _lobby = result.m_ulSteamIDLobby;
            SteamMatchmaking.SetLobbyData(lobby, HostKey, SteamUser.GetSteamID().m_SteamID.ToString());
        }

        void OnLobbyEntered(LobbyEnter_t result)
        {
            var lobby = new CSteamID(result.m_ulSteamIDLobby);
            if (SteamMatchmaking.GetLobbyOwner(lobby) == SteamUser.GetSteamID()) return; // our own

            bool entered = result.m_EChatRoomEnterResponse
                == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            if (!_joining)
            {
                if (entered) SteamMatchmaking.LeaveLobby(lobby);
                return;
            }
            _joining = false;

            if (!entered)
            {
                Error = "Could not enter the friend's lobby.";
                return;
            }
            _lobby = result.m_ulSteamIDLobby;
            if (!ulong.TryParse(SteamMatchmaking.GetLobbyData(lobby, HostKey), out _foundHost))
            {
                Leave();
                Error = "That lobby has no match to join.";
            }
        }

        // ── Friends ──────────────────────────────────────────

        public List<ArenaFriend> OnlineFriends()
        {
            var friends = new List<ArenaFriend>();
            if (!IsReady) return friends;

            var app = SteamUtils.GetAppID();
            int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (int i = 0; i < count; i++)
            {
                var id = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (SteamFriends.GetFriendPersonaState(id) == EPersonaState.k_EPersonaStateOffline) continue;
                friends.Add(new ArenaFriend
                {
                    Id = id.m_SteamID,
                    Name = SteamFriends.GetFriendPersonaName(id),
                    InGame = SteamFriends.GetFriendGamePlayed(id, out var game) && game.m_gameID.AppID() == app,
                });
            }
            friends.Sort((a, b) => a.InGame != b.InGame
                ? b.InGame.CompareTo(a.InGame)
                : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return friends;
        }

        public bool Invite(ulong friend)
            => IsReady && IsOpen
               && SteamMatchmaking.InviteUserToLobby(new CSteamID(_lobby), new CSteamID(friend));
    }
}
