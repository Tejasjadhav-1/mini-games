using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using Unity.Services.RemoteConfig;
using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Live Floor bootstrap: anonymous player identity, Cloud Save progress, and Remote Config kill switch.
    /// Degrades gracefully if offline or unprovisioned.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class CarromLiveBootstrap : MonoBehaviour
    {
        public static CarromLiveBootstrap Instance { get; private set; }

        public bool LiveOpsEnabled { get; private set; } = true;
        public bool IsSignedIn { get; private set; }
        public string PlayerId { get; private set; }
        public int TotalWins { get; private set; }
        public int GamesPlayed { get; private set; }

        private struct UserAttributes { }
        private struct AppAttributes { }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _ = InitServicesAsync();
        }

        private async Task InitServicesAsync()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    await UnityServices.InitializeAsync();
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                IsSignedIn = AuthenticationService.Instance.IsSignedIn;
                PlayerId = AuthenticationService.Instance.PlayerId;

                await RefreshRemoteConfigAsync();
                if (LiveOpsEnabled)
                {
                    await LoadProgressAsync();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CarromLiveBootstrap] Services unavailable (local fallback active): {ex.Message}");
            }
        }

        public async Task RefreshRemoteConfigAsync()
        {
            try
            {
                if (!IsSignedIn) return;
                await RemoteConfigService.Instance.FetchConfigsAsync(new UserAttributes(), new AppAttributes());
                LiveOpsEnabled = RemoteConfigService.Instance.appConfig.GetBool("liveops_enabled", true);
            }
            catch
            {
                // Default true if unprovisioned or offline
            }
        }

        public async Task LoadProgressAsync()
        {
            if (!IsSignedIn || !LiveOpsEnabled) return;
            try
            {
                var keys = new HashSet<string> { "carrom_wins", "carrom_games" };
                var data = await CloudSaveService.Instance.Data.Player.LoadAsync(keys);
                if (data.TryGetValue("carrom_wins", out var winsItem))
                    TotalWins = winsItem.Value.GetAs<int>();
                if (data.TryGetValue("carrom_games", out var gamesItem))
                    GamesPlayed = gamesItem.Value.GetAs<int>();
            }
            catch
            {
                // Local fallback
            }
        }

        public async Task RecordMatchResultAsync(bool playerWon)
        {
            GamesPlayed++;
            if (playerWon) TotalWins++;

            if (!IsSignedIn || !LiveOpsEnabled) return;
            try
            {
                var payload = new Dictionary<string, object>
                {
                    { "carrom_wins", TotalWins },
                    { "carrom_games", GamesPlayed }
                };
                await CloudSaveService.Instance.Data.Player.SaveAsync(payload);
            }
            catch
            {
                // Local fallback
            }
        }
    }
}
