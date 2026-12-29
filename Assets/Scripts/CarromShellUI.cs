using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Carrom
{
    /// <summary>
    /// Palette-styled uGUI + TextMeshPro shell (Title, HUD, Pause, Settings, Ended) with 0.3s unscaled fades.
    /// </summary>
    public class CarromShellUI : MonoBehaviour
    {
        public GameObject titlePanel;
        public GameObject hudPanel;
        public GameObject pausePanel;
        public GameObject settingsPanel;
        public GameObject endedPanel;
        public GameObject loadingPanel;
        public TextMeshProUGUI loadingTitleText;
        public TextMeshProUGUI loadingStatusText;
        public RectTransform loadingSpinner;
        public CanvasGroup fadeOverlay;

        [Header("HUD Groups")]
        public GameObject topHudGroup;
        public GameObject sideHudGroup;

        public TextMeshProUGUI titlePromptText;
        public TMP_InputField joinCodeInput;
        public TextMeshProUGUI sessionStatusText;
        public TextMeshProUGUI roomCodeHudText;
        public TextMeshProUGUI whiteCountText;
        public TextMeshProUGUI blackCountText;
        public TextMeshProUGUI queenStatusText;
        public TextMeshProUGUI turnBannerText;
        public Image powerBarFill;
        public TextMeshProUGUI powerPercentText;
        public GameObject roomCodePill;
        public GameObject whiteTurnHighlight;
        public GameObject blackTurnHighlight;
        public RectTransform bottomControlBar;

        [Header("2P Local Side HUD")]
        public TextMeshProUGUI sideWhiteCountText;
        public TextMeshProUGUI sideBlackCountText;
        public TextMeshProUGUI sideWhiteStateText;
        public TextMeshProUGUI sideBlackStateText;
        public TextMeshProUGUI sideQueenStatusText;
        public TextMeshProUGUI sideTurnTitleText;
        public TextMeshProUGUI sideTurnHintText;
        public GameObject sideWhiteHighlight;
        public GameObject sideBlackHighlight;
        public Image sidePowerBarFill;
        public TextMeshProUGUI sidePowerPercentText;

        [Header("Optional Legacy Ref")]
        public Slider baselineSlider;

        public Slider musicSlider;
        public Slider sfxSlider;
        public TextMeshProUGUI musicValueText;
        public TextMeshProUGUI sfxValueText;

        public TextMeshProUGUI endTitleText;
        public TextMeshProUGUI endStatsText;
        public RectTransform endBannerRect;

        private bool _isTransitioning;

        private void Start()
        {
            if (CarromGameLoop.Instance != null)
            {
                CarromGameLoop.Instance.StateChanged += OnStateChanged;
                CarromGameLoop.Instance.HudDirty += RefreshHud;
            }

            if (bottomControlBar != null)
            {
                bottomControlBar.gameObject.SetActive(false);
            }

            if (musicSlider != null)
            {
                musicSlider.value = AudioSynth.Instance != null ? AudioSynth.Instance.musicVolume : 0.65f;
                UpdateVolumeLabel(musicValueText, musicSlider.value);
                musicSlider.onValueChanged.AddListener(v =>
                {
                    AudioSynth.Instance?.SetMusicVolume(v);
                    UpdateVolumeLabel(musicValueText, v);
                });
            }

            if (sfxSlider != null)
            {
                sfxSlider.value = AudioSynth.Instance != null ? AudioSynth.Instance.sfxVolume : 0.85f;
                UpdateVolumeLabel(sfxValueText, sfxSlider.value);
                sfxSlider.onValueChanged.AddListener(v =>
                {
                    AudioSynth.Instance?.SetSfxVolume(v);
                    UpdateVolumeLabel(sfxValueText, v);
                });
            }

            if (CarromSessionController.Instance != null)
            {
                CarromSessionController.Instance.SessionUpdated += RefreshSessionStatus;
            }

            var pending = GameLaunchConfig.PendingMode;
            bool startingOnline = pending == LaunchMode.OnlineHost || pending == LaunchMode.OnlineJoin;
            if (startingOnline)
            {
                if (titlePanel != null) titlePanel.SetActive(false);
                if (hudPanel != null) hudPanel.SetActive(false);
                if (pausePanel != null) pausePanel.SetActive(false);
                if (settingsPanel != null) settingsPanel.SetActive(false);
                if (endedPanel != null) endedPanel.SetActive(false);
                if (loadingPanel != null) loadingPanel.SetActive(true);
                if (loadingTitleText != null) loadingTitleText.text = pending == LaunchMode.OnlineHost ? "CREATING ROOM" : "JOINING ROOM";
                if (loadingStatusText != null) loadingStatusText.text = "Connecting to Unity Relay...";
            }
            else
            {
                var initialState = (pending != LaunchMode.None || titlePanel == null)
                    ? GameState.Playing
                    : (CarromGameLoop.Instance != null ? CarromGameLoop.Instance.State : GameState.Title);
                ApplyStateImmediate(initialState);
            }
            RefreshHud();
            RefreshSessionStatus();
            StartCoroutine(PulseTitlePromptRoutine());
        }

        private void OnDestroy()
        {
            if (CarromGameLoop.Instance != null)
            {
                CarromGameLoop.Instance.StateChanged -= OnStateChanged;
                CarromGameLoop.Instance.HudDirty -= RefreshHud;
            }
            if (CarromSessionController.Instance != null)
            {
                CarromSessionController.Instance.SessionUpdated -= RefreshSessionStatus;
            }
        }

        public void OnPlayPressed() => CarromGameLoop.Instance?.StartRun();
        public void OnHostOnlinePressed() => CarromSessionController.Instance?.HostOnlineMatch();
        public void OnJoinOnlinePressed() => CarromSessionController.Instance?.JoinOnlineMatch(joinCodeInput != null ? joinCodeInput.text : string.Empty);

        private void RefreshSessionStatus()
        {
            var sess = CarromSessionController.Instance;
            if (sess == null) return;
            if (sessionStatusText != null) sessionStatusText.text = sess.StatusMessage;
            if (roomCodeHudText != null)
            {
                bool hasCode = !string.IsNullOrEmpty(sess.JoinCode);
                roomCodeHudText.text = hasCode ? $"CODE: {sess.JoinCode}" : string.Empty;
                if (roomCodePill != null) roomCodePill.SetActive(hasCode);
            }
        }
        public void OnPausePressed() => CarromGameLoop.Instance?.Pause();
        public void OnResumePressed() => CarromGameLoop.Instance?.Resume();
        public void OnRestartPressed() => CarromGameLoop.Instance?.Restart();
        public void OnBackToMainMenuPressed() => CarromGameLoop.Instance?.ReturnToMainMenu();

        public void OnOpenSettings()
        {
            AudioSynth.Instance?.PlayUiClick();
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void OnCloseSettings()
        {
            AudioSynth.Instance?.PlayUiClick();
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(true);
        }

        private void OnStateChanged(GameState state)
        {
            RefreshHud();
            if (state == GameState.Ended)
            {
                ApplyStateImmediate(state);
                StartCoroutine(AnimateEndBannerRoutine());
                return;
            }
            if (!_isTransitioning && gameObject.activeInHierarchy)
            {
                StartCoroutine(FadeTransitionRoutine(state));
            }
            else
            {
                ApplyStateImmediate(state);
            }
        }

        private IEnumerator FadeTransitionRoutine(GameState targetState)
        {
            _isTransitioning = true;
            if (fadeOverlay != null)
            {
                yield return Ease.Tween(0.15f, t => fadeOverlay.alpha = t, Ease.OutCubic, unscaled: true);
            }
            ApplyStateImmediate(targetState);
            if (fadeOverlay != null)
            {
                yield return Ease.Tween(0.15f, t => fadeOverlay.alpha = 1f - t, Ease.OutCubic, unscaled: true);
            }
            _isTransitioning = false;
        }

        private void ApplyStateImmediate(GameState state)
        {
            bool connecting = CarromGameLoop.Instance != null && CarromGameLoop.Instance.IsConnectingOnline;
            if (loadingPanel != null) loadingPanel.SetActive(connecting);
            if (titlePanel != null) titlePanel.SetActive(!connecting && state == GameState.Title);
            if (hudPanel != null) hudPanel.SetActive(!connecting && state == GameState.Playing);
            if (pausePanel != null) pausePanel.SetActive(!connecting && state == GameState.Paused);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (endedPanel != null) endedPanel.SetActive(!connecting && state == GameState.Ended);
        }

        private void RefreshHud()
        {
            var loop = CarromGameLoop.Instance;
            if (loop == null) return;

            if (loadingPanel != null)
            {
                loadingPanel.SetActive(loop.IsConnectingOnline);
                if (loop.IsConnectingOnline)
                {
                    if (titlePanel != null) titlePanel.SetActive(false);
                    if (hudPanel != null) hudPanel.SetActive(false);
                    if (loadingTitleText != null)
                        loadingTitleText.text = loop.OnlineConnectFailed ? "CONNECTION FAILED" : "CONNECTING...";
                    if (loadingStatusText != null)
                        loadingStatusText.text = loop.StatusBanner;
                }
                else if (loop.State == GameState.Playing && hudPanel != null && !hudPanel.activeSelf)
                {
                    hudPanel.SetActive(true);
                }
            }

            string whiteText = $"WHITE  {9 - loop.WhiteRemaining}/9";
            string blackText = $"BLACK  {9 - loop.BlackRemaining}/9";
            string queenText = loop.QueenOwner switch
            {
                1 => "QUEEN: WHITE",
                2 => "QUEEN: BLACK",
                -1 => "QUEEN: COVER!",
                _ => "QUEEN: ON BOARD"
            };

            bool isLocal2P = !loop.IsOnlineMode && !loop.VersusAi;
            if (topHudGroup != null) topHudGroup.SetActive(!isLocal2P);
            if (sideHudGroup != null) sideHudGroup.SetActive(isLocal2P);
            if (bottomControlBar != null) bottomControlBar.gameObject.SetActive(false);

            if (whiteCountText != null) whiteCountText.text = whiteText;
            if (blackCountText != null) blackCountText.text = blackText;
            if (turnBannerText != null) turnBannerText.text = loop.StatusBanner;
            if (queenStatusText != null) queenStatusText.text = queenText;
            if (whiteTurnHighlight != null) whiteTurnHighlight.SetActive(loop.IsPlayerTurn);
            if (blackTurnHighlight != null) blackTurnHighlight.SetActive(!loop.IsPlayerTurn);

            if (sideWhiteCountText != null) sideWhiteCountText.text = $"{9 - loop.WhiteRemaining}/9";
            if (sideBlackCountText != null) sideBlackCountText.text = $"{9 - loop.BlackRemaining}/9";
            if (sideWhiteStateText != null) sideWhiteStateText.text = loop.IsPlayerTurn ? "YOUR TURN" : "WAITING";
            if (sideBlackStateText != null) sideBlackStateText.text = !loop.IsPlayerTurn ? "YOUR TURN" : "WAITING";
            if (sideQueenStatusText != null) sideQueenStatusText.text = queenText;
            if (sideWhiteHighlight != null) sideWhiteHighlight.SetActive(loop.IsPlayerTurn);
            if (sideBlackHighlight != null) sideBlackHighlight.SetActive(!loop.IsPlayerTurn);
            if (sideTurnTitleText != null) sideTurnTitleText.text = loop.IsPlayerTurn ? "WHITE'S TURN" : "BLACK'S TURN";
            if (sideTurnHintText != null)
            {
                if (loop.Phase == TurnPhase.Simulating)
                    sideTurnHintText.text = "SHOT IN PROGRESS...";
                else if (loop.QueenOwner == -1)
                    sideTurnHintText.text = "POCKET ONE OF YOUR COINS TO COVER THE QUEEN!";
                else if (loop.StatusBanner.Contains("FOUL"))
                    sideTurnHintText.text = "FOUL! PIECE RETURNED TO CENTER.\nSLIDE OR PULL BACK TO SHOOT.";
                else
                    sideTurnHintText.text = "DRAG STRIKER TO SLIDE\nPULL BACK TO AIM & SHOOT";
            }

            RefreshSessionStatus();
        }

        private void Update()
        {
            var loop = CarromGameLoop.Instance;
            if (loop != null && loop.IsConnectingOnline && !loop.OnlineConnectFailed && loadingSpinner != null)
            {
                loadingSpinner.Rotate(0f, 0f, -220f * Time.unscaledDeltaTime);
            }
            if (loop != null && loop.State == GameState.Playing)
            {
                float p = loop.CurrentAimPower01;
                Color fillCol = Color.Lerp(Palette.UiAccent, Palette.QueenRed, p);
                string pct = p > 0.01f ? $"{Mathf.RoundToInt(p * 100f)}%" : "READY";

                if (powerBarFill != null)
                {
                    powerBarFill.fillAmount = p;
                    powerBarFill.color = fillCol;
                }
                if (powerPercentText != null) powerPercentText.text = pct;

                if (sidePowerBarFill != null)
                {
                    sidePowerBarFill.fillAmount = p;
                    sidePowerBarFill.color = fillCol;
                }
                if (sidePowerPercentText != null) sidePowerPercentText.text = pct;
            }
        }

        private static void UpdateVolumeLabel(TextMeshProUGUI label, float v)
        {
            if (label != null) label.text = $"{Mathf.RoundToInt(v * 100f)}%";
        }

        private IEnumerator PulseTitlePromptRoutine()
        {
            while (true)
            {
                if (titlePromptText != null && titlePanel != null && titlePanel.activeInHierarchy)
                {
                    float a = 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI / 1.6f));
                    var c = Palette.UiTextLight;
                    c.a = a;
                    titlePromptText.color = c;
                }
                yield return null;
            }
        }

        private IEnumerator AnimateEndBannerRoutine()
        {
            var loop = CarromGameLoop.Instance;
            if (loop != null)
            {
                if (endTitleText != null)
                    endTitleText.text = loop.PlayerWon ? "VICTORY" : "DEFEAT";

                int wins = CarromLiveBootstrap.Instance != null ? CarromLiveBootstrap.Instance.TotalWins : 0;
                int games = CarromLiveBootstrap.Instance != null ? CarromLiveBootstrap.Instance.GamesPlayed : 0;
                if (endStatsText != null)
                    endStatsText.text = $"White Pocketed: {9 - loop.WhiteRemaining}/9  ·  Black Pocketed: {9 - loop.BlackRemaining}/9\nCareer Wins: {wins}/{games}";
            }

            if (endBannerRect != null)
            {
                endBannerRect.localScale = Vector3.zero;
                yield return Ease.Tween(0.35f, t => endBannerRect.localScale = Vector3.one * t, Ease.OutBack, unscaled: true);
            }
        }
    }
}
