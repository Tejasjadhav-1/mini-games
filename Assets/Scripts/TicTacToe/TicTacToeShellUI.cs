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

        private RectTransform _endedCardRect;
        private TttGameState _lastRenderedState = TttGameState.Playing;
        private int _lastXWins = -1;
        private int _lastOWins = -1;
        private Coroutine _endedPopRoutine;
        private Coroutine _xBumpRoutine;
        private Coroutine _oBumpRoutine;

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

            if (loop.IsConnectingOnline && !loop.OnlineConnectFailed && loadingSpinner != null)
            {
                loadingSpinner.Rotate(0f, 0f, -220f * Time.unscaledDeltaTime);
            }

            if (loop.State == TttGameState.Playing && loop.timerEnabled)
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

            bool connecting = loop.IsConnectingOnline;
            if (loadingPanel != null)
            {
                loadingPanel.SetActive(connecting);
                if (loadingTitleText != null)
                    loadingTitleText.text = loop.OnlineConnectFailed ? "CONNECTION FAILED" : "CONNECTING...";
                if (loadingStatusText != null)
                    loadingStatusText.text = loop.StatusBanner;
            }
            if (hudPanel != null) hudPanel.SetActive(!connecting && loop.State != TttGameState.Paused);
            if (pausePanel != null) pausePanel.SetActive(!connecting && loop.State == TttGameState.Paused);
            if (endedPanel != null) endedPanel.SetActive(!connecting && loop.State == TttGameState.Ended);

            // Punchy OutBack pop-in on Victory / Champion card
            if (!connecting && loop.State == TttGameState.Ended && _lastRenderedState != TttGameState.Ended && _endedCardRect != null && gameObject.activeInHierarchy)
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
            bool hasCode = loop.IsOnlineMode && svc != null && !string.IsNullOrEmpty(svc.JoinCode);
            if (roomCodePill != null) roomCodePill.SetActive(hasCode);
            if (roomCodeText != null && hasCode) roomCodeText.text = $"CODE: {svc.JoinCode}";

            // Ended Panel
            if (loop.State == TttGameState.Ended)
            {
                if (endTitleText != null)
                {
                    endTitleText.text = loop.IsDraw
                        ? "DRAW!"
                        : (loop.StatusBanner);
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
