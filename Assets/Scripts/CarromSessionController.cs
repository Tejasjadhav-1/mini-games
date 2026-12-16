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

        private async Task EnsureSignedInAsync()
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

        public async void HostOnlineMatch()
        {
            try
            {
                SetStatus("Creating online match...");
                await EnsureSignedInAsync();

                var options = new SessionOptions { MaxPlayers = 2 }.WithRelayNetwork();
                var hostSession = await MultiplayerService.Instance.CreateSessionAsync(options);
                CurrentSession = hostSession;
                JoinCode = hostSession.Code;

                SetStatus($"ROOM CODE: {JoinCode} — Waiting for opponent...");
                CarromGameLoop.Instance?.StartOnlineAsHost(JoinCode);
            }
            catch (Exception ex)
            {
                SetStatus($"Host failed: {ex.Message}");
                Debug.LogWarning($"[CarromSessionController] HostOnlineMatch failed: {ex}");
            }
        }

        public async void JoinOnlineMatch(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                SetStatus("Enter a valid room code.");
                return;
            }

            try
            {
                string trimmed = code.Trim().ToUpperInvariant();
                SetStatus($"Joining {trimmed}...");
                await EnsureSignedInAsync();

                CurrentSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(trimmed);
                JoinCode = trimmed;

                SetStatus($"Connected to {JoinCode}");
                CarromGameLoop.Instance?.StartOnlineAsClient();
            }
            catch (Exception ex)
            {
                SetStatus($"Join failed: {ex.Message}");
                Debug.LogWarning($"[CarromSessionController] JoinOnlineMatch failed: {ex}");
            }
        }

        public async Task LeaveSessionAsync()
        {
            try
            {
                if (CurrentSession != null)
                {
                    await CurrentSession.LeaveAsync();
                    CurrentSession = null;
                }
                JoinCode = string.Empty;
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                {
                    NetworkManager.Singleton.Shutdown();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CarromSessionController] LeaveSessionAsync: {ex.Message}");
            }
        }

        private void SetStatus(string msg)
        {
            StatusMessage = msg;
            SessionUpdated?.Invoke();
        }
    }
}
