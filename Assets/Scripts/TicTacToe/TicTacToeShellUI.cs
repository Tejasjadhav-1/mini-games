using System.Collections;
using GameHub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TicTacToe
{
    /// <summary>
    /// Standalone Tic-Tac-Toe UI controller matching the parlor aesthetic (royal blue, cream, gold).
    /// Handles Classic/Infinite rule toggle, AI difficulty, turn timer, series scoreboard/streak,
    /// room code pill, online loading overlay, pause menu, and rematch/quit end screen.
    /// </summary>
    public class TicTacToeShellUI : MonoBehaviour
    {
        [Header("Panels")]
        public GameObject hudPanel;
        public GameObject pausePanel;
        public GameObject endedPanel;
        public GameObject loadingPanel;

        [Header("Left Side Scoreboard")]
        public TextMeshProUGUI xScoreText;
        public TextMeshProUGUI oScoreText;
        public TextMeshProUGUI xStateText;
        public TextMeshProUGUI oStateText;
        public GameObject xActiveHighlight;
        public GameObject oActiveHighlight;
        public TextMeshProUGUI drawScoreText;
        public TextMeshProUGUI streakText;
        public TextMeshProUGUI roundText;

        [Header("Right Side Controls & Status")]
        public TextMeshProUGUI turnTitleText;
        public TextMeshProUGUI turnHintText;
        public TextMeshProUGUI timerText;
        public Image timerFillImage;
        public GameObject timerContainer;
        public Button ruleClassicButton;
        public Button ruleInfiniteButton;
        public Button difficultyButton;
        public TextMeshProUGUI difficultyLabel;
        public Button timerToggleButton;
        public TextMeshProUGUI timerToggleLabel;
        public Button seriesFormatButton;
        public TextMeshProUGUI seriesFormatLabel;
        public TextMeshProUGUI seriesGoalText;
        public GameObject roomCodePill;
        public TextMeshProUGUI roomCodeText;

        [Header("Button Sprites")]
        public Sprite buttonNormalSprite;
        public Sprite buttonPressedSprite;

        [Header("Ended Panel")]
        public TextMeshProUGUI endTitleText;
        public TextMeshProUGUI endStatsText;
        public TextMeshProUGUI endRematchButtonLabel;

        [Header("Loading Panel")]
        public TextMeshProUGUI loadingTitleText;
        public TextMeshProUGUI loadingStatusText;
        public RectTransform loadingSpinner;

        [Header("Optional New Wood UI Sprites")]
        public UnityEngine.UI.Image endTitleImage;
        public UnityEngine.UI.Image endTitleBackdrop;
        public Sprite victorySprite;
        public Sprite defeatSprite;
        public UnityEngine.UI.Image loadingTitleImage;
        public UnityEngine.UI.Image loadingTitleBackdrop;
        public Sprite connectingSprite;

        private RectTransform _endedCardRect;
        private TttGameState _lastRenderedState = TttGameState.Playing;
        private int _lastXWins = -1;
        private int _lastOWins = -1;
        private Coroutine _endedPopRoutine;
        private Coroutine _xBumpRoutine;
        private Coroutine _oBumpRoutine;
        private Button _waitCopyBtn;
        private TextMeshProUGUI _waitCopyLabel;
        private Button _waitCancelBtn;
        private GameObject _waitActionsRow;

        private void Awake()
        {
            if (endedPanel != null)
            {
                var card = endedPanel.transform.Find("EndedCard") as RectTransform;
                _endedCardRect = card != null ? card : endedPanel.GetComponent<RectTransform>();
            }
        }

        private void Start()
        {
            if (TicTacToeGameLoop.Instance != null)
            {
                TicTacToeGameLoop.Instance.StateDirty += Refresh;
            }
            if (MultiplayerSessionService.Instance != null)
            {
                MultiplayerSessionService.Instance.SessionUpdated += Refresh;
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (TicTacToeGameLoop.Instance != null)
            {
                TicTacToeGameLoop.Instance.StateDirty -= Refresh;
            }
            if (MultiplayerSessionService.Instance != null)
            {
                MultiplayerSessionService.Instance.SessionUpdated -= Refresh;
            }
        }

        private void Update()
        {
            var loop = TicTacToeGameLoop.Instance;
            if (loop == null) return;

            if ((loop.IsConnectingOnline || loop.IsWaitingForOpponent) && !loop.OnlineConnectFailed && loadingSpinner != null)
            {
                loadingSpinner.Rotate(0f, 0f, -220f * Time.unscaledDeltaTime);
            }

            if (loop.State == TttGameState.Playing && !loop.IsConnectingOnline && !loop.IsWaitingForOpponent && loop.timerEnabled)
            {
                float ratio = Mathf.Clamp01(loop.TimeRemaining / Mathf.Max(0.1f, loop.turnDurationSeconds));
                if (timerFillImage != null)
                {
                    timerFillImage.fillAmount = ratio;
                    timerFillImage.color = Color.Lerp(new Color(0.90f, 0.25f, 0.25f, 1f), new Color(0.95f, 0.72f, 0.20f, 1f), ratio);
                }
                if (timerText != null)
                {
                    timerText.text = $"{Mathf.Max(0, Mathf.CeilToInt(loop.TimeRemaining))}s";
                }
            }
        }

        public void OnSelectClassic() => TicTacToeGameLoop.Instance?.SetRuleMode(TttRuleMode.Classic);
        public void OnSelectInfinite() => TicTacToeGameLoop.Instance?.SetRuleMode(TttRuleMode.Infinite);
        public void OnCycleDifficulty() => TicTacToeGameLoop.Instance?.CycleDifficulty();
        public void OnToggleTimer() => TicTacToeGameLoop.Instance?.ToggleTimer();
        public void OnCycleSeriesFormat() => TicTacToeGameLoop.Instance?.CycleSeriesFormat();
        public void OnPause() => TicTacToeGameLoop.Instance?.Pause();
        public void OnResume() => TicTacToeGameLoop.Instance?.Resume();
        public void OnRematch() => TicTacToeGameLoop.Instance?.StartNextRound();
        public void OnQuitToMenu() => TicTacToeGameLoop.Instance?.ReturnToMainMenu();

        private void Refresh()
        {
            var loop = TicTacToeGameLoop.Instance;
            if (loop == null) return;

            bool connectingOrWaiting = loop.IsConnectingOnline || loop.IsWaitingForOpponent;
            if (loadingPanel != null)
            {
                loadingPanel.SetActive(connectingOrWaiting);
                if (connectingOrWaiting)
                {
                    EnsureWaitingActions();
                    bool useConnectingArt = !loop.OnlineConnectFailed && !loop.IsWaitingForOpponent;
                    string fallbackTitle = loop.OnlineConnectFailed
                        ? "CONNECTION FAILED"
                        : (loop.IsWaitingForOpponent ? "WAITING FOR OPPONENT" : "CONNECTING...");
                    SetLoadingTitle(useConnectingArt, fallbackTitle);
                    if (loadingStatusText != null)
                    {
                        loadingStatusText.text = loop.StatusBanner;
                    }
                    if (_waitActionsRow != null) _waitActionsRow.SetActive(true);
                    if (_waitCopyBtn != null) _waitCopyBtn.gameObject.SetActive(loop.IsWaitingForOpponent && !loop.OnlineConnectFailed);
                }
            }
            if (hudPanel != null) hudPanel.SetActive(!connectingOrWaiting && loop.State != TttGameState.Paused);
            if (pausePanel != null) pausePanel.SetActive(!connectingOrWaiting && loop.State == TttGameState.Paused);
            if (endedPanel != null) endedPanel.SetActive(!connectingOrWaiting && loop.State == TttGameState.Ended);

            // Punchy OutBack pop-in on Victory / Champion card
            if (!connectingOrWaiting && loop.State == TttGameState.Ended && _lastRenderedState != TttGameState.Ended && _endedCardRect != null && gameObject.activeInHierarchy)
            {
                if (_endedPopRoutine != null) StopCoroutine(_endedPopRoutine);
                _endedPopRoutine = StartCoroutine(PopCardOutBack(_endedCardRect, 0.34f));
            }
            _lastRenderedState = loop.State;

            // Scores & Turn Highlights (with punch bump on increment)
            if (xScoreText != null)
            {
                xScoreText.text = loop.XWins.ToString();
                if (_lastXWins >= 0 && loop.XWins > _lastXWins && gameObject.activeInHierarchy)
                {
                    if (_xBumpRoutine != null) StopCoroutine(_xBumpRoutine);
                    _xBumpRoutine = StartCoroutine(BumpScale(xScoreText.rectTransform));
                }
            }
            if (oScoreText != null)
            {
                oScoreText.text = loop.OWins.ToString();
                if (_lastOWins >= 0 && loop.OWins > _lastOWins && gameObject.activeInHierarchy)
                {
                    if (_oBumpRoutine != null) StopCoroutine(_oBumpRoutine);
                    _oBumpRoutine = StartCoroutine(BumpScale(oScoreText.rectTransform));
                }
            }
            _lastXWins = loop.XWins;
            _lastOWins = loop.OWins;
            if (drawScoreText != null) drawScoreText.text = $"DRAWS: {loop.Draws}";
            if (roundText != null) roundText.text = $"ROUND {loop.RoundNumber}";
            if (seriesGoalText != null)
            {
                seriesGoalText.text = loop.seriesFormat switch
                {
                    TttSeriesFormat.BestOf3 => "BEST OF 3 · FIRST TO 2",
                    TttSeriesFormat.BestOf5 => "BEST OF 5 · FIRST TO 3",
                    _ => "FREE PLAY"
                };
            }
            if (seriesFormatLabel != null)
            {
                seriesFormatLabel.text = loop.seriesFormat switch
                {
                    TttSeriesFormat.BestOf3 => "MATCH: BEST OF 3",
                    TttSeriesFormat.BestOf5 => "MATCH: BEST OF 5",
                    _ => "MATCH: FREE PLAY"
                };
            }
            if (seriesFormatButton != null) seriesFormatButton.interactable = !loop.IsOnlineMode || loop.IsLocalHost;
            if (streakText != null)
            {
                streakText.text = (loop.StreakMark != TttMark.None && loop.StreakCount > 1)
                    ? $"STREAK: {loop.StreakMark} ×{loop.StreakCount}"
                    : "STREAK: —";
            }

            bool xTurn = loop.CurrentTurn == TttMark.X;
            if (xActiveHighlight != null) xActiveHighlight.SetActive(loop.State == TttGameState.Playing && xTurn);
            if (oActiveHighlight != null) oActiveHighlight.SetActive(loop.State == TttGameState.Playing && !xTurn);
            if (xStateText != null)
            {
                xStateText.text = loop.IsOnlineMode
                    ? (loop.IsLocalHost ? "YOU (HOST)" : "OPPONENT")
                    : (xTurn ? "ACTIVE" : "WAITING");
            }
            if (oStateText != null)
            {
                oStateText.text = loop.IsOnlineMode
                    ? (!loop.IsLocalHost ? "YOU" : "OPPONENT")
                    : (loop.VersusAi ? "AI" : (!xTurn ? "ACTIVE" : "WAITING"));
            }

            // Right Panel Turn & Controls
            if (turnTitleText != null) turnTitleText.text = loop.StatusBanner;
            if (turnHintText != null)
            {
                turnHintText.text = loop.ruleMode == TttRuleMode.Infinite
                    ? "INFINITE TWIST: Max 3 marks each.\nPulsing mark vanishes on your next move!"
                    : "CLASSIC 3×3: Get three in a row\nhorizontally, vertically, or diagonally.";
            }

            if (timerContainer != null) timerContainer.SetActive(loop.timerEnabled);
            if (timerToggleLabel != null) timerToggleLabel.text = loop.timerEnabled ? "TIMER: ON" : "TIMER: OFF";
            if (timerToggleButton != null) timerToggleButton.interactable = !loop.IsOnlineMode || loop.IsLocalHost;

            bool canToggleRule = !loop.IsOnlineMode || loop.IsLocalHost;
            if (ruleClassicButton != null)
            {
                ruleClassicButton.interactable = canToggleRule;
                ApplySprite(ruleClassicButton, loop.ruleMode == TttRuleMode.Classic);
            }
            if (ruleInfiniteButton != null)
            {
                ruleInfiniteButton.interactable = canToggleRule;
                ApplySprite(ruleInfiniteButton, loop.ruleMode == TttRuleMode.Infinite);
            }

            if (difficultyButton != null) difficultyButton.gameObject.SetActive(!loop.IsOnlineMode && loop.VersusAi);
            if (difficultyLabel != null) difficultyLabel.text = $"AI: {loop.aiDifficulty.ToString().ToUpper()}";

            // Room Code Pill
            var svc = MultiplayerSessionService.Instance;
            string code = !string.IsNullOrEmpty(loop.ActiveJoinCode)
                ? loop.ActiveJoinCode
                : (svc != null ? svc.JoinCode : string.Empty);
            bool hasCode = loop.IsOnlineMode && !string.IsNullOrEmpty(code);
            if (roomCodePill != null) roomCodePill.SetActive(hasCode);
            if (roomCodeText != null && hasCode) roomCodeText.text = $"CODE: {code}";

            // Ended Panel
            if (loop.State == TttGameState.Ended)
            {
                string titleStr = loop.IsDraw ? "DRAW!" : loop.StatusBanner;
                string upper = titleStr != null ? titleStr.ToUpperInvariant() : string.Empty;
                Sprite endArt = null;
                if (!loop.IsDraw && !upper.Contains("CHAMPION"))
                {
                    if (upper.Contains("LOSE") || upper.Contains("DEFEAT")) endArt = defeatSprite;
                    else if (upper.Contains("WIN") || upper.Contains("VICTORY")) endArt = victorySprite;
                }
                bool useEndArt = endTitleImage != null && endArt != null;
                if (endTitleImage != null)
                {
                    endTitleImage.gameObject.SetActive(useEndArt);
                    if (useEndArt) endTitleImage.sprite = endArt;
                }
                if (endTitleBackdrop != null) endTitleBackdrop.gameObject.SetActive(useEndArt);
                if (endTitleText != null)
                {
                    endTitleText.gameObject.SetActive(!useEndArt);
                    endTitleText.text = titleStr;
                }
                if (endStatsText != null)
                {
                    string modeLbl = loop.ruleMode == TttRuleMode.Infinite ? "INFINITE" : "CLASSIC";
                    string fmtLbl = loop.seriesFormat switch
                    {
                        TttSeriesFormat.BestOf3 => "Best of 3",
                        TttSeriesFormat.BestOf5 => "Best of 5",
                        _ => "Free Play"
                    };
                    endStatsText.text = loop.IsSeriesComplete
                        ? $"FINAL SCORE — X: {loop.XWins}  ·  O: {loop.OWins}  ·  Draws: {loop.Draws}\n{fmtLbl} ({modeLbl}) Complete!"
                        : $"X: {loop.XWins}   ·   O: {loop.OWins}   ·   Draws: {loop.Draws}\nMode: {modeLbl}   ·   Round {loop.RoundNumber}";
                }
                if (endRematchButtonLabel != null)
                {
                    endRematchButtonLabel.text = loop.IsSeriesComplete ? "NEW MATCH" : "NEXT ROUND";
                }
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
            _waitCopyBtn = CreateActionBtn(rowGo.transform, "CopyCodeBtn", "COPY CODE", font, new Color(0.90f, 0.68f, 0.20f, 1f), new Color(0.18f, 0.10f, 0.04f, 1f), out _waitCopyLabel);
            _waitCopyBtn.onClick.AddListener(() =>
            {
                TicTacToeGameLoop.Instance?.CopyJoinCode();
                if (_waitCopyLabel != null) _waitCopyLabel.text = "COPIED!";
                StartCoroutine(ResetCopyLabelRoutine());
            });

            _waitCancelBtn = CreateActionBtn(rowGo.transform, "CancelWaitBtn", "CANCEL", font, new Color(0.32f, 0.22f, 0.16f, 1f), new Color(0.98f, 0.94f, 0.84f, 1f), out _);
            _waitCancelBtn.onClick.AddListener(OnQuitToMenu);

            _waitActionsRow = rowGo;
        }

        private IEnumerator ResetCopyLabelRoutine()
        {
            yield return new WaitForSecondsRealtime(1.2f);
            if (_waitCopyLabel != null) _waitCopyLabel.text = "COPY CODE";
        }

        private static Button CreateActionBtn(Transform parent, string name, string text, TMP_FontAsset font, Color bgColor, Color textColor, out TextMeshProUGUI labelOut)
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

        private void ApplySprite(Button btn, bool selected)
        {
            if (btn == null || buttonNormalSprite == null || buttonPressedSprite == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null) img.sprite = selected ? buttonPressedSprite : buttonNormalSprite;
        }

        private static IEnumerator PopCardOutBack(RectTransform target, float duration)
        {
            target.localScale = Vector3.one * 0.55f;
            for (float e = 0f; e < duration; e += Time.unscaledDeltaTime)
            {
                if (target == null) yield break;
                float t = Mathf.Clamp01(e / duration);
                const float c1 = 1.70158f;
                const float c3 = c1 + 1f;
                float p = t - 1f;
                float outBack = 1f + c3 * p * p * p + c1 * p * p;
                target.localScale = Vector3.one * Mathf.LerpUnclamped(0.55f, 1f, outBack);
                yield return null;
            }
            if (target != null) target.localScale = Vector3.one;
        }

        private static IEnumerator BumpScale(RectTransform target)
        {
            const float dur = 0.26f;
            for (float e = 0f; e < dur; e += Time.unscaledDeltaTime)
            {
                if (target == null) yield break;
                float t = Mathf.Clamp01(e / dur);
                float bump = 1f + 0.42f * Mathf.Sin(t * Mathf.PI);
                target.localScale = Vector3.one * bump;
                yield return null;
            }
            if (target != null) target.localScale = Vector3.one;
        }
    }
}
