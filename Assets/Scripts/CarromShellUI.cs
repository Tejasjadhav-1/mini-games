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

        [Header("Optional New Wood UI Sprites")]
        public UnityEngine.UI.Image endTitleImage;
        public Sprite victorySprite;
        public Sprite defeatSprite;
        public UnityEngine.UI.Image loadingTitleImage;
        public UnityEngine.UI.Image loadingTitleBackdrop;
        public Sprite connectingSprite;

        private bool _isTransitioning;
        private Button _waitCopyBtn;
        private TextMeshProUGUI _waitCopyLabel;
        private Button _waitCancelBtn;
        private GameObject _waitActionsRow;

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
                SetLoadingTitle(true, pending == LaunchMode.OnlineHost ? "CREATING ROOM" : "JOINING ROOM");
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
            var loop = CarromGameLoop.Instance;
            if (sessionStatusText != null && sess != null) sessionStatusText.text = sess.StatusMessage;
            if (roomCodeHudText != null)
            {
                string code = (loop != null && !string.IsNullOrEmpty(loop.ActiveJoinCode))
                    ? loop.ActiveJoinCode
                    : (sess != null && !string.IsNullOrEmpty(sess.JoinCode)
                        ? sess.JoinCode
                        : (CarromNetworkGame.Instance != null ? CarromNetworkGame.Instance.NetJoinCode.Value.ToString() : string.Empty));
                bool hasCode = !string.IsNullOrEmpty(code);
                roomCodeHudText.text = hasCode ? $"CODE: {code}" : string.Empty;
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
            var loop = CarromGameLoop.Instance;
            bool connectingOrWaiting = loop != null && (loop.IsConnectingOnline || loop.IsWaitingForOpponent);
            if (loadingPanel != null) loadingPanel.SetActive(connectingOrWaiting);
            if (titlePanel != null) titlePanel.SetActive(!connectingOrWaiting && state == GameState.Title);
            if (hudPanel != null) hudPanel.SetActive(!connectingOrWaiting && state == GameState.Playing);
            if (pausePanel != null) pausePanel.SetActive(!connectingOrWaiting && state == GameState.Paused);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (endedPanel != null) endedPanel.SetActive(!connectingOrWaiting && state == GameState.Ended);
        }

        private void RefreshHud()
        {
            var loop = CarromGameLoop.Instance;
            if (loop == null) return;

            bool connectingOrWaiting = loop.IsConnectingOnline || loop.IsWaitingForOpponent;
            if (loadingPanel != null)
            {
                loadingPanel.SetActive(connectingOrWaiting);
                if (connectingOrWaiting)
                {
                    EnsureWaitingActions();
                    if (titlePanel != null) titlePanel.SetActive(false);
                    if (hudPanel != null) hudPanel.SetActive(false);
                    bool useConnectingArt = !loop.OnlineConnectFailed && !loop.IsWaitingForOpponent;
                    string fallbackTitle = loop.OnlineConnectFailed
                        ? "CONNECTION FAILED"
                        : (loop.IsWaitingForOpponent ? "WAITING FOR OPPONENT" : "CONNECTING...");
                    SetLoadingTitle(useConnectingArt, fallbackTitle);
                    if (loadingStatusText != null) loadingStatusText.text = loop.StatusBanner;
                    if (_waitActionsRow != null) _waitActionsRow.SetActive(true);
                    if (_waitCopyBtn != null) _waitCopyBtn.gameObject.SetActive(loop.IsWaitingForOpponent && !loop.OnlineConnectFailed);
                }
                else if (loop.State == GameState.Playing && hudPanel != null && !hudPanel.activeSelf)
                {
                    hudPanel.SetActive(true);
                }
            }

            bool isLocal2P = !loop.IsOnlineMode && !loop.VersusAi;
            if (topHudGroup != null)
            {
                topHudGroup.SetActive(!isLocal2P);
                // Remove old "WHITE x/9 | QUEEN | BLACK x/9" TopBar — replaced by 3D won-coin trays beside the board!
                var oldTopBar = topHudGroup.transform.Find("TopBar");
                if (oldTopBar != null && oldTopBar.gameObject.activeSelf) oldTopBar.gameObject.SetActive(false);

                var bannerPill = topHudGroup.transform.Find("TurnBannerPill") as RectTransform;
                if (bannerPill != null) bannerPill.anchoredPosition = new Vector2(0f, -24f);
            }
            if (sideHudGroup != null)
            {
                sideHudGroup.SetActive(isLocal2P);
                // Remove old White/Black left score cards — replaced by 3D won-coin trays beside the board!
                var oldSideLeft = sideHudGroup.transform.Find("SideLeftColumn");
                if (oldSideLeft != null && oldSideLeft.gameObject.activeSelf) oldSideLeft.gameObject.SetActive(false);

                // Keep compact SideRightColumn tucked cleanly at the far right edge so it never overlaps the right coin tray or clips
                var sideRight = sideHudGroup.transform.Find("SideRightColumn") as RectTransform;
                if (sideRight != null)
                {
                    sideRight.anchorMin = new Vector2(1f, 0.5f);
                    sideRight.anchorMax = new Vector2(1f, 0.5f);
                    sideRight.pivot = new Vector2(1f, 0.5f);
                    sideRight.anchoredPosition = new Vector2(-24f, 0f);
                    sideRight.localScale = Vector3.one * 0.78f;
                }
            }
            if (bottomControlBar != null) bottomControlBar.gameObject.SetActive(false);

            // In online mode, show perspective-relative turn text without White/Black labels
            string bannerText = loop.StatusBanner;
            if (loop.IsOnlineMode && !loop.IsConnectingOnline && !loop.IsWaitingForOpponent)
            {
                if (loop.QueenOwner == -1)
                    bannerText = loop.CanLocalPlayerAct ? "COVER THE QUEEN!" : "OPPONENT COVERING QUEEN...";
                else if (loop.StatusBanner.Contains("FOUL"))
                    bannerText = loop.CanLocalPlayerAct ? "FOUL! YOUR TURN" : "FOUL! OPPONENT'S TURN";
                else
                    bannerText = loop.CanLocalPlayerAct ? "YOUR TURN — SLIDE OR SHOOT" : "OPPONENT'S TURN";
            }

            if (whiteCountText != null) whiteCountText.text = string.Empty;
            if (blackCountText != null) blackCountText.text = string.Empty;
            if (turnBannerText != null) turnBannerText.text = bannerText;
            if (queenStatusText != null) queenStatusText.text = string.Empty;
            if (whiteTurnHighlight != null) whiteTurnHighlight.SetActive(false);
            if (blackTurnHighlight != null) blackTurnHighlight.SetActive(false);

            if (sideWhiteCountText != null) sideWhiteCountText.text = string.Empty;
            if (sideBlackCountText != null) sideBlackCountText.text = string.Empty;
            if (sideWhiteStateText != null) sideWhiteStateText.text = string.Empty;
            if (sideBlackStateText != null) sideBlackStateText.text = string.Empty;
            if (sideQueenStatusText != null) sideQueenStatusText.text = string.Empty;
            if (sideWhiteHighlight != null) sideWhiteHighlight.SetActive(false);
            if (sideBlackHighlight != null) sideBlackHighlight.SetActive(false);
            if (sideTurnTitleText != null) sideTurnTitleText.text = loop.IsPlayerTurn ? "BOTTOM'S TURN" : "TOP'S TURN";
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
            if (loop != null && (loop.IsConnectingOnline || loop.IsWaitingForOpponent) && !loop.OnlineConnectFailed && loadingSpinner != null)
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

        private void EnsureWaitingActions()
        {
            if (_waitActionsRow != null || loadingPanel == null) return;
            Transform card = loadingPanel.transform.Find("LoadingCard");
            if (card == null) card = loadingPanel.transform;

            var oldBack = card.Find("BackToMenuBtn");
            if (oldBack != null) oldBack.gameObject.SetActive(false);

            var rowGo = new GameObject("WaitingActionsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(card, false);
            var rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0.5f, 0f);
            rowRt.anchorMax = new Vector2(0.5f, 0f);
            rowRt.pivot = new Vector2(0.5f, 0f);
            rowRt.anchoredPosition = new Vector2(0f, 22f);
            rowRt.sizeDelta = new Vector2(460f, 52f);
            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            TMP_FontAsset font = loadingTitleText != null ? loadingTitleText.font : null;
            _waitCopyBtn = CreateWaitingBtn(rowGo.transform, "CopyCodeBtn", "COPY CODE", font, new Color(0.90f, 0.68f, 0.20f, 1f), new Color(0.18f, 0.10f, 0.04f, 1f), out _waitCopyLabel);
            _waitCopyBtn.onClick.AddListener(() =>
            {
                CarromGameLoop.Instance?.CopyJoinCode();
                if (_waitCopyLabel != null) _waitCopyLabel.text = "COPIED!";
                StartCoroutine(ResetCopyLabelRoutine());
            });

            _waitCancelBtn = CreateWaitingBtn(rowGo.transform, "CancelWaitBtn", "CANCEL", font, new Color(0.32f, 0.22f, 0.16f, 1f), Palette.UiTextLight, out _);
            _waitCancelBtn.onClick.AddListener(OnBackToMainMenuPressed);

            _waitActionsRow = rowGo;
        }

        private IEnumerator ResetCopyLabelRoutine()
        {
            yield return new WaitForSecondsRealtime(1.2f);
            if (_waitCopyLabel != null) _waitCopyLabel.text = "COPY CODE";
        }

        private static Button CreateWaitingBtn(Transform parent, string name, string text, TMP_FontAsset font, Color bgColor, Color textColor, out TextMeshProUGUI labelOut)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(180f, 46f);
            var img = go.GetComponent<Image>();
            img.color = bgColor;
            var btn = go.GetComponent<Button>();

            var txtGo = new GameObject("Label", typeof(RectTransform));
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;
            var tmp = txtGo.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = 20f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = textColor;
            labelOut = tmp;
            return btn;
        }

        private void SetLoadingTitle(bool showConnectingArt, string fallbackText)
        {
            bool useArt = showConnectingArt && loadingTitleImage != null && connectingSprite != null;
            if (loadingTitleImage != null)
            {
                loadingTitleImage.gameObject.SetActive(useArt);
                if (useArt) loadingTitleImage.sprite = connectingSprite;
            }
            if (loadingTitleBackdrop != null) loadingTitleBackdrop.gameObject.SetActive(useArt);
            if (loadingTitleText != null)
            {
                loadingTitleText.gameObject.SetActive(!useArt);
                if (!useArt) loadingTitleText.text = fallbackText;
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
                Sprite targetEndSprite = loop.PlayerWon ? victorySprite : defeatSprite;
                bool useEndArt = endTitleImage != null && targetEndSprite != null;
                if (endTitleImage != null)
                {
                    endTitleImage.gameObject.SetActive(useEndArt);
                    if (useEndArt) endTitleImage.sprite = targetEndSprite;
                }
                if (endTitleText != null)
                {
                    endTitleText.gameObject.SetActive(!useEndArt);
                    endTitleText.text = loop.PlayerWon ? "VICTORY" : "DEFEAT";
                }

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
