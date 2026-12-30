using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace GameHub
{
    public enum SessionState
    {
        Idle,
        Connecting,
        Hosted,
        Joined,
        Failed
    }

    /// <summary>
    /// Reusable, game-agnostic online session service using Unity Services Auth + Multiplayer Services (Relay) + NGO.
    /// Any game scene (Carrom, Tic-Tac-Toe, future games) can attach or use this without depending on other games.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class MultiplayerSessionService : MonoBehaviour
    {
        public static MultiplayerSessionService Instance { get; private set; }

        public ISession CurrentSession { get; private set; }
        public string JoinCode { get; private set; } = string.Empty;
        public string StatusMessage { get; private set; } = string.Empty;
        public SessionState State { get; private set; } = SessionState.Idle;
        public bool OpponentDisconnected { get; private set; }

        public bool IsOnlineActive => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        public bool IsHost => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsServer;
        public bool HasOpponent
        {
            get
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsListening) return false;
                return nm.IsServer ? nm.ConnectedClientsIds.Count >= 2 : nm.IsConnectedClient;
            }
        }

        public event Action SessionUpdated;
        public event Action OpponentJoinedEvent;
        public event Action<string> OpponentDisconnectedEvent;

        private bool _leavingIntentionally;
        private bool _callbacksHooked;

        public static MultiplayerSessionService GetOrCreatePersistent()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GameHub_MultiplayerSession");
            DontDestroyOnLoad(go);
            return go.AddComponent<MultiplayerSessionService>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent == null && gameObject.name == "GameHub_MultiplayerSession")
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnDestroy()
        {
            UnhookNetworkCallbacks();
        }

        public void EnsureNetworkCallbacksHooked()
        {
            if (_callbacksHooked || NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
            _callbacksHooked = true;
        }

        private void UnhookNetworkCallbacks()
        {
            if (!_callbacksHooked) return;
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
            _callbacksHooked = false;
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (_leavingIntentionally) return;
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return;

            if (nm.IsServer && nm.ConnectedClientsIds.Count >= 2)
            {
                OpponentDisconnected = false;
                SetStatus("Opponent connected — starting match!");
                OpponentJoinedEvent?.Invoke();
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (_leavingIntentionally) return;
            if (State != SessionState.Hosted && State != SessionState.Joined) return;

            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            if (State == SessionState.Hosted && clientId == nm.LocalClientId) return;
            if (State == SessionState.Joined && clientId != nm.LocalClientId) return;

            OpponentDisconnected = true;
            State = SessionState.Failed;
            string msg = nm.IsServer
                ? "Opponent disconnected. Return to menu to start a new room."
                : "Host disconnected. Return to menu to join another room.";
            SetStatus(msg);
            OpponentDisconnectedEvent?.Invoke(msg);
        }

        public static async Task EnsureSignedInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync();
            }
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        public async Task<string> HostSessionAsync(
            int maxPlayers = 2,
            Action<string> onSuccess = null,
            Action<string> onFailure = null)
        {
            try
            {
                _leavingIntentionally = false;
                OpponentDisconnected = false;
                State = SessionState.Connecting;
                SetStatus("Creating online room...");
                await EnsureSignedInAsync();

                var options = new SessionOptions { MaxPlayers = maxPlayers }.WithRelayNetwork();
                CurrentSession = await MultiplayerService.Instance.CreateSessionAsync(options);
                JoinCode = CurrentSession.Code;
                State = SessionState.Hosted;
                EnsureNetworkCallbacksHooked();
                SetStatus($"ROOM CODE: {JoinCode} — Waiting for opponent...");
                onSuccess?.Invoke(JoinCode);
                return JoinCode;
            }
            catch (Exception ex)
            {
                State = SessionState.Failed;
                string msg = $"Host failed: {ex.Message}";
                SetStatus(msg);
                Debug.LogWarning($"[MultiplayerSessionService] {msg}");
                onFailure?.Invoke(msg);
                return null;
            }
        }

        public async Task<bool> JoinSessionAsync(
            string code,
            Action onSuccess = null,
            Action<string> onFailure = null)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                State = SessionState.Failed;
                string emptyMsg = "Enter a valid room code.";
                SetStatus(emptyMsg);
                onFailure?.Invoke(emptyMsg);
                return false;
            }

            try
            {
                _leavingIntentionally = false;
                OpponentDisconnected = false;
                string trimmed = code.Trim().ToUpperInvariant();
                State = SessionState.Connecting;
                SetStatus($"Joining {trimmed}...");
                await EnsureSignedInAsync();

                CurrentSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(trimmed);
                JoinCode = trimmed;
                State = SessionState.Joined;
                EnsureNetworkCallbacksHooked();
                SetStatus($"Connected to {JoinCode}");
                onSuccess?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                State = SessionState.Failed;
                string msg = $"Join failed: {ex.Message}";
                SetStatus(msg);
                Debug.LogWarning($"[MultiplayerSessionService] {msg}");
                onFailure?.Invoke(msg);
                return false;
            }
        }

        public async Task LeaveSessionAsync()
        {
            try
            {
                _leavingIntentionally = true;
                UnhookNetworkCallbacks();
                OpponentDisconnected = false;
                if (CurrentSession != null)
                {
                    await CurrentSession.LeaveAsync();
                    CurrentSession = null;
                }
                JoinCode = string.Empty;
                State = SessionState.Idle;
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                {
                    NetworkManager.Singleton.Shutdown();
                }
                SetStatus(string.Empty);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MultiplayerSessionService] LeaveSessionAsync: {ex.Message}");
            }
        }

        private void SetStatus(string msg)
        {
            StatusMessage = msg;
            SessionUpdated?.Invoke();
        }
    }
}
