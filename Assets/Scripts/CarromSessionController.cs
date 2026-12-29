using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Manages online 2-player sessions via Unity Multiplayer Services (WithRelayNetwork)
    /// and coordinates with NGO's NetworkManager.
    /// </summary>
    public class CarromSessionController : MonoBehaviour
    {
        public static CarromSessionController Instance { get; private set; }

        public ISession CurrentSession { get; private set; }
        public string JoinCode { get; private set; } = string.Empty;
        public string StatusMessage { get; private set; } = string.Empty;
        public bool IsOnlineMatch => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        public bool IsHostPlayer => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsServer;

        public event Action SessionUpdated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private GameHub.MultiplayerSessionService EnsureService()
        {
            if (GameHub.MultiplayerSessionService.Instance != null) return GameHub.MultiplayerSessionService.Instance;
            var svc = GetComponent<GameHub.MultiplayerSessionService>();
            if (svc == null) svc = gameObject.AddComponent<GameHub.MultiplayerSessionService>();
            return svc;
        }

        public async void HostOnlineMatch()
        {
            var svc = EnsureService();
            svc.SessionUpdated -= HandleServiceUpdated;
            svc.SessionUpdated += HandleServiceUpdated;

            await svc.HostSessionAsync(
                maxPlayers: 2,
                onSuccess: code =>
                {
                    CurrentSession = svc.CurrentSession;
                    JoinCode = code;
                    SetStatus($"ROOM CODE: {JoinCode} — Waiting for opponent...");
                    CarromGameLoop.Instance?.StartOnlineAsHost(JoinCode);
                },
                onFailure: msg =>
                {
                    SetStatus(msg);
                    CarromGameLoop.Instance?.SetConnectionStatus(msg, failed: true);
                });
        }

        public async void JoinOnlineMatch(string code)
        {
            var svc = EnsureService();
            svc.SessionUpdated -= HandleServiceUpdated;
            svc.SessionUpdated += HandleServiceUpdated;

            await svc.JoinSessionAsync(
                code,
                onSuccess: () =>
                {
                    CurrentSession = svc.CurrentSession;
                    JoinCode = svc.JoinCode;
                    SetStatus($"Connected to {JoinCode}");
                    CarromGameLoop.Instance?.StartOnlineAsClient();
                },
                onFailure: msg =>
                {
                    SetStatus(msg);
                    CarromGameLoop.Instance?.SetConnectionStatus(msg, failed: true);
                });
        }

        public async Task LeaveSessionAsync()
        {
            if (GameHub.MultiplayerSessionService.Instance != null)
            {
                await GameHub.MultiplayerSessionService.Instance.LeaveSessionAsync();
            }
            else if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }
            CurrentSession = null;
            JoinCode = string.Empty;
        }

        private void HandleServiceUpdated()
        {
            var svc = GameHub.MultiplayerSessionService.Instance;
            if (svc == null) return;
            JoinCode = svc.JoinCode;
            StatusMessage = svc.StatusMessage;
            SessionUpdated?.Invoke();
        }

        private void SetStatus(string msg)
        {
            StatusMessage = msg;
            SessionUpdated?.Invoke();
        }
    }
}
