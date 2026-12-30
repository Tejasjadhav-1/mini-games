using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Carrom
{
    /// <summary>
    /// Modular split-screen Main Menu hub supporting multiple games (Carrom, Tic-Tac-Toe, future games),
    /// Solo vs AI, Local 2P, and Online Host/Join launch options.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Modular Game Catalog")]
        public List<GameDefinition> games = new List<GameDefinition>();
        public List<GameObject> gameSelectionHighlights = new List<GameObject>();
        public List<Image> gameBadgeImages = new List<Image>();

        [Header("Center Menu Panels")]
        public RectTransform menuPanelRect;
        public GameObject mainOptionsPanel;
        public GameObject onlineOptionsPanel;
        public GameObject howToPlayPanel;
        public List<GameObject> gameSelectionObjects = new List<GameObject>();

        [Header("Dynamic Text")]
        public TextMeshProUGUI selectedGameText;
        public TextMeshProUGUI statusText;
        public TextMeshProUGUI howToPlayTitleText;
        public TextMeshProUGUI howToPlayBodyText;
        public TextMeshProUGUI soundButtonLabel;
        public UnityEngine.UI.Image soundWordmarkImage;

        [Header("Mode Selection Visuals")]
        public GameObject soloSelectedHighlight;
        public GameObject local2PSelectedHighlight;
        public Button soloModeButton;
        public Button local2PModeButton;
        public Button onlineMenuButton;
        public Button playButton;
        public TMP_InputField joinCodeInput;
        public Sprite buttonNormalSprite;
        public Sprite buttonHoveredSprite;
        public Sprite buttonPressedSprite;

        private int _selectedGameIndex;
        private LaunchMode _selectedMode = LaunchMode.SoloAi;
        private bool _isMuted;
        private Vector2 _homeAnchorMin;
        private Vector2 _homeAnchorMax;
        private bool _hasHomeAnchors;
        private Coroutine _panelMoveRoutine;

        private GameDefinition SelectedGame =>
            (games != null && _selectedGameIndex >= 0 && _selectedGameIndex < games.Count)
                ? games[_selectedGameIndex]
                : null;

        private void Awake()
        {
            CacheHomeAnchors();
        }

        private void Start()
        {
            CacheHomeAnchors();
            ShowMainOptions(instant: true);
            SelectGame(0);
            SelectSoloMode();
            UpdateSoundLabel();
        }

        private void CacheHomeAnchors()
        {
            if (_hasHomeAnchors || menuPanelRect == null) return;
            _homeAnchorMin = menuPanelRect.anchorMin;
            _homeAnchorMax = menuPanelRect.anchorMax;
            _hasHomeAnchors = true;
        }

        public void SelectGame(int index)
        {
            if (games == null || index < 0 || index >= games.Count) return;
            _selectedGameIndex = index;

            for (int i = 0; i < gameSelectionHighlights.Count; i++)
            {
                if (gameSelectionHighlights[i] != null)
                    gameSelectionHighlights[i].SetActive(false);
            }

            for (int i = 0; i < gameBadgeImages.Count; i++)
            {
                var badgeImg = gameBadgeImages[i];
                if (badgeImg == null) continue;
                bool isSel = (i == index);
                var wordmark = badgeImg.transform.Find("Wordmark")?.GetComponent<UnityEngine.UI.Image>();
                if (badgeImg.sprite == null && wordmark != null)
                {
                    wordmark.rectTransform.localScale = Vector3.one * (isSel ? 1.12f : 0.94f);
                    wordmark.color = isSel ? new Color(1f, 0.95f, 0.78f, 1f) : new Color(0.90f, 0.86f, 0.80f, 0.64f);
                }
                else if (buttonNormalSprite != null && buttonPressedSprite != null)
                {
                    badgeImg.sprite = isSel ? buttonPressedSprite : buttonNormalSprite;
                }
            }

            var g = SelectedGame;
            if (g == null) return;

            if (selectedGameText != null)
            {
                selectedGameText.text = g.isAvailable
                    ? $"SELECTED: {g.displayName}"
                    : $"{g.displayName}  ·  {g.comingSoonLabel}";
                selectedGameText.color = g.isAvailable ? g.accentColor : Palette.UiTextMuted;
            }

            if (soloModeButton != null) soloModeButton.interactable = g.supportsSolo;
            if (local2PModeButton != null) local2PModeButton.interactable = g.supportsLocal2P;
            if (onlineMenuButton != null) onlineMenuButton.interactable = g.supportsOnline;

            if (statusText != null)
            {
                statusText.text = g.isAvailable ? string.Empty : $"{g.displayName} is coming soon!";
            }
        }

        public void SelectSoloMode()
        {
            _selectedMode = LaunchMode.SoloAi;
            RefreshModeVisuals();
        }

        public void SelectLocal2PMode()
        {
            _selectedMode = LaunchMode.Local2P;
            RefreshModeVisuals();
        }

        private void RefreshModeVisuals()
        {
            if (soloSelectedHighlight != null) soloSelectedHighlight.SetActive(false);
            if (local2PSelectedHighlight != null) local2PSelectedHighlight.SetActive(false);

            ApplyModeButtonSprite(soloModeButton, _selectedMode == LaunchMode.SoloAi);
            ApplyModeButtonSprite(local2PModeButton, _selectedMode == LaunchMode.Local2P);
        }

        private void ApplyModeButtonSprite(Button btn, bool isSelected)
        {
            if (btn == null) return;

            var lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null) lbl.color = Palette.UiTextLight;

            var img = btn.GetComponent<UnityEngine.UI.Image>();
            var wordmark = btn.transform.Find("Wordmark")?.GetComponent<UnityEngine.UI.Image>();
            if (img != null && img.sprite == null && wordmark != null)
            {
                Color selCol = new Color(1f, 0.92f, 0.66f, 1f);
                Color unselCol = new Color(0.92f, 0.88f, 0.82f, 0.62f);
                Color curCol = isSelected ? selCol : unselCol;
                wordmark.rectTransform.localScale = Vector3.one * (isSelected ? 1.12f : 0.94f);
                wordmark.color = curCol;
                btn.transition = Selectable.Transition.ColorTint;
                btn.targetGraphic = wordmark;
                btn.colors = new ColorBlock
                {
                    normalColor = Color.white,
                    highlightedColor = new Color(1f, 0.97f, 0.84f, 1f),
                    pressedColor = new Color(0.76f, 0.62f, 0.42f, 1f),
                    selectedColor = Color.white,
                    disabledColor = new Color(0.55f, 0.50f, 0.44f, 0.45f),
                    colorMultiplier = 1f,
                    fadeDuration = 0.08f
                };
                return;
            }

            if (img != null && buttonNormalSprite != null && buttonPressedSprite != null)
            {
                img.sprite = isSelected ? buttonPressedSprite : buttonNormalSprite;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = isSelected ? buttonPressedSprite : (buttonHoveredSprite != null ? buttonHoveredSprite : buttonNormalSprite),
                    selectedSprite = isSelected ? buttonPressedSprite : buttonNormalSprite,
                    pressedSprite = buttonPressedSprite,
                    disabledSprite = buttonNormalSprite
                };
            }
        }

        public void PlaySelectedGame()
        {
            var g = SelectedGame;
            if (g == null) return;
            if (!g.isAvailable)
            {
                SetStatus($"{g.displayName} is coming soon!");
                return;
            }

            GameLaunchConfig.SetPending(g.gameId, _selectedMode);
            SceneManager.LoadScene(g.sceneName);
        }

        public void OpenOnlinePanel()
        {
            var g = SelectedGame;
            if (g == null) return;
            if (!g.isAvailable)
            {
                SetStatus($"{g.displayName} is coming soon!");
                return;
            }

            if (mainOptionsPanel != null) mainOptionsPanel.SetActive(false);
            if (onlineOptionsPanel != null) onlineOptionsPanel.SetActive(true);
            SetGamePickerVisible(false);
            MoveMenuPanel(centered: true, instant: false);
            SetStatus($"ONLINE · {g.displayName}");
        }

        public void ShowMainOptions() => ShowMainOptions(instant: false);

        private void ShowMainOptions(bool instant)
        {
            if (mainOptionsPanel != null) mainOptionsPanel.SetActive(true);
            if (onlineOptionsPanel != null) onlineOptionsPanel.SetActive(false);
            if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
            SetGamePickerVisible(true);
            MoveMenuPanel(centered: false, instant: instant);
            SetStatus(string.Empty);
        }

        private void MoveMenuPanel(bool centered, bool instant)
        {
            CacheHomeAnchors();
            if (menuPanelRect == null) return;

            float halfWidth = (_homeAnchorMax.x - _homeAnchorMin.x) * 0.5f;
            Vector2 targetMin = centered ? new Vector2(0.5f - halfWidth, _homeAnchorMin.y) : _homeAnchorMin;
            Vector2 targetMax = centered ? new Vector2(0.5f + halfWidth, _homeAnchorMax.y) : _homeAnchorMax;

            if (_panelMoveRoutine != null)
            {
                StopCoroutine(_panelMoveRoutine);
                _panelMoveRoutine = null;
            }

            if (instant || !gameObject.activeInHierarchy)
            {
                menuPanelRect.anchorMin = targetMin;
                menuPanelRect.anchorMax = targetMax;
                menuPanelRect.offsetMin = Vector2.zero;
                menuPanelRect.offsetMax = Vector2.zero;
                return;
            }

            _panelMoveRoutine = StartCoroutine(AnimateMenuPanelRoutine(targetMin, targetMax, 0.22f));
        }

        private IEnumerator AnimateMenuPanelRoutine(Vector2 targetMin, Vector2 targetMax, float duration)
        {
            Vector2 startMin = menuPanelRect.anchorMin;
            Vector2 startMax = menuPanelRect.anchorMax;
            for (float e = 0f; e < duration; e += Time.unscaledDeltaTime)
            {
                float t = Mathf.Clamp01(e / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                menuPanelRect.anchorMin = Vector2.LerpUnclamped(startMin, targetMin, ease);
                menuPanelRect.anchorMax = Vector2.LerpUnclamped(startMax, targetMax, ease);
                menuPanelRect.offsetMin = Vector2.zero;
                menuPanelRect.offsetMax = Vector2.zero;
                yield return null;
            }
            menuPanelRect.anchorMin = targetMin;
            menuPanelRect.anchorMax = targetMax;
            menuPanelRect.offsetMin = Vector2.zero;
            menuPanelRect.offsetMax = Vector2.zero;
            _panelMoveRoutine = null;
        }

        private void SetGamePickerVisible(bool visible)
        {
            if (gameSelectionObjects == null) return;
            for (int i = 0; i < gameSelectionObjects.Count; i++)
            {
                if (gameSelectionObjects[i] != null)
                    gameSelectionObjects[i].SetActive(visible);
            }
        }

        public void HostSelectedGame()
        {
            var g = SelectedGame;
            if (g == null || !g.isAvailable) return;
            GameLaunchConfig.SetPending(g.gameId, LaunchMode.OnlineHost);
            SceneManager.LoadScene(g.sceneName);
        }

        public void JoinSelectedGame()
        {
            var g = SelectedGame;
            if (g == null || !g.isAvailable) return;
            string code = joinCodeInput != null ? joinCodeInput.text.Trim().ToUpperInvariant() : string.Empty;
            if (string.IsNullOrEmpty(code))
            {
                SetStatus("Enter a room code first.");
                return;
            }
            GameLaunchConfig.SetPending(g.gameId, LaunchMode.OnlineJoin, code);
            SceneManager.LoadScene(g.sceneName);
        }

        public void OpenHowToPlay()
        {
            var g = SelectedGame;
            if (howToPlayTitleText != null)
                howToPlayTitleText.text = g != null ? $"HOW TO PLAY · {g.displayName}" : "HOW TO PLAY";
            if (howToPlayBodyText != null)
                howToPlayBodyText.text = g != null ? g.howToPlayText : string.Empty;
            if (howToPlayPanel != null) howToPlayPanel.SetActive(true);
        }

        public void CloseHowToPlay()
        {
            if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
        }

        public void ToggleSound()
        {
            _isMuted = !_isMuted;
            AudioListener.volume = _isMuted ? 0f : 1f;
            UpdateSoundLabel();
        }

        private void UpdateSoundLabel()
        {
            if (soundWordmarkImage != null)
            {
                soundWordmarkImage.color = _isMuted
                    ? new Color(0.75f, 0.36f, 0.30f, 0.65f)
                    : Color.white;
                if (soundButtonLabel != null)
                {
                    soundButtonLabel.text = _isMuted ? "MUTED" : string.Empty;
                    soundButtonLabel.color = new Color(1f, 0.55f, 0.45f, 1f);
                }
                return;
            }
            if (soundButtonLabel != null)
                soundButtonLabel.text = _isMuted ? "OFF" : "SFX";
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetStatus(string msg)
        {
            if (statusText != null) statusText.text = msg;
        }
    }
}
