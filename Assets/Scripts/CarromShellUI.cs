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
        public CanvasGroup fadeOverlay;

        public TextMeshProUGUI titlePromptText;
        public TMP_InputField joinCodeInput;
        public TextMeshProUGUI sessionStatusText;
        public TextMeshProUGUI roomCodeHudText;
        public TextMeshProUGUI whiteCountText;
        public TextMeshProUGUI blackCountText;
        public TextMeshProUGUI queenStatusText;
        public TextMeshProUGUI turnBannerText;
        public Slider baselineSlider;

        public Slider musicSlider;
        public Slider sfxSlider;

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

            if (baselineSlider != null)
            {
                baselineSlider.onValueChanged.AddListener(v => CarromGameLoop.Instance?.SetBaselineNormalized(v));
            }

            if (musicSlider != null)
            {
                musicSlider.value = AudioSynth.Instance != null ? AudioSynth.Instance.musicVolume : 0.65f;
                musicSlider.onValueChanged.AddListener(v => AudioSynth.Instance?.SetMusicVolume(v));
            }

            if (sfxSlider != null)
            {
                sfxSlider.value = AudioSynth.Instance != null ? AudioSynth.Instance.sfxVolume : 0.85f;
                sfxSlider.onValueChanged.AddListener(v => AudioSynth.Instance?.SetSfxVolume(v));
            }

            if (CarromSessionController.Instance != null)
            {
                CarromSessionController.Instance.SessionUpdated += RefreshSessionStatus;
            }

            ApplyStateImmediate(CarromGameLoop.Instance != null ? CarromGameLoop.Instance.State : GameState.Title);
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
                roomCodeHudText.text = string.IsNullOrEmpty(sess.JoinCode) ? string.Empty : $"CODE: {sess.JoinCode}";
        }
        public void OnPausePressed() => CarromGameLoop.Instance?.Pause();
        public void OnResumePressed() => CarromGameLoop.Instance?.Resume();
        public void OnRestartPressed() => CarromGameLoop.Instance?.Restart();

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
            if (titlePanel != null) titlePanel.SetActive(state == GameState.Title);
            if (hudPanel != null) hudPanel.SetActive(state == GameState.Playing);
            if (pausePanel != null) pausePanel.SetActive(state == GameState.Paused);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (endedPanel != null) endedPanel.SetActive(state == GameState.Ended);
        }

        private void RefreshHud()
        {
            var loop = CarromGameLoop.Instance;
            if (loop == null) return;

            if (whiteCountText != null) whiteCountText.text = $"WHITE  {9 - loop.WhiteRemaining}/9";
            if (blackCountText != null) blackCountText.text = $"BLACK  {9 - loop.BlackRemaining}/9";
            if (turnBannerText != null) turnBannerText.text = loop.StatusBanner;

            if (queenStatusText != null)
            {
                queenStatusText.text = loop.QueenOwner switch
                {
                    1 => "QUEEN: WHITE",
                    2 => "QUEEN: BLACK",
                    -1 => "QUEEN: COVER!",
                    _ => "QUEEN: ON BOARD"
                };
            }

            if (baselineSlider != null)
            {
                float norm = loop.GetBaselineNormalized();
                if (loop.IsOnlineMode && !loop.IsLocalPlayerHost) norm = 1f - norm;
                baselineSlider.SetValueWithoutNotify(norm);
                baselineSlider.interactable = loop.State == GameState.Playing && loop.Phase == TurnPhase.Positioning
                    && loop.CanLocalPlayerAct;
            }
            RefreshSessionStatus();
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
