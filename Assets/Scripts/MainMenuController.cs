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
        public GameObject mainOptionsPanel;
        public GameObject onlineOptionsPanel;
        public GameObject howToPlayPanel;

        [Header("Dynamic Text")]
        public TextMeshProUGUI selectedGameText;
        public TextMeshProUGUI statusText;
        public TextMeshProUGUI howToPlayTitleText;
        public TextMeshProUGUI howToPlayBodyText;
        public TextMeshProUGUI soundButtonLabel;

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

        private GameDefinition SelectedGame =>
            (games != null && _selectedGameIndex >= 0 && _selectedGameIndex < games.Count)
                ? games[_selectedGameIndex]
                : null;

        private void Start()
        {
            ShowMainOptions();
            SelectGame(0);
            SelectSoloMode();
            UpdateSoundLabel();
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

            if (buttonNormalSprite != null && buttonPressedSprite != null)
            {
                for (int i = 0; i < gameBadgeImages.Count; i++)
                {
                    if (gameBadgeImages[i] != null)
                        gameBadgeImages[i].sprite = (i == index) ? buttonPressedSprite : buttonNormalSprite;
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

            var img = btn.GetComponent<Image>();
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
            SetStatus($"ONLINE · {g.displayName}");
        }

        public void ShowMainOptions()
        {
            if (mainOptionsPanel != null) mainOptionsPanel.SetActive(true);
            if (onlineOptionsPanel != null) onlineOptionsPanel.SetActive(false);
            if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
            SetStatus(string.Empty);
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
