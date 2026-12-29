using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Carrom.Editor
{
    public static class CarromLoadingSetup
    {
        public static string AddLoadingPanelToCarrom()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Carrom.unity", OpenSceneMode.Single);
            var shell = Object.FindAnyObjectByType<CarromShellUI>();
            if (shell == null) return "CarromShellUI not found";

            var canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas == null) return "Canvas not found";

            // Remove old LoadingPanel if re-running
            var existing = canvas.transform.Find("LoadingPanel");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CardPanel.png");
            var circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Circle.png");
            var btnN = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CustomButtons/Button_Normal.PNG");
            var btnH = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CustomButtons/Button_Hovered.PNG");
            var btnP = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CustomButtons/Button_Pressed.PNG");

            // Fullscreen dark scrim
            var panelGo = new GameObject("LoadingPanel");
            panelGo.transform.SetParent(canvas.transform, false);
            var pRt = panelGo.AddComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero;
            pRt.anchorMax = Vector2.one;
            pRt.offsetMin = Vector2.zero;
            pRt.offsetMax = Vector2.zero;
            var pImg = panelGo.AddComponent<Image>();
            pImg.color = new Color(0.08f, 0.06f, 0.06f, 0.90f);
            pImg.raycastTarget = true;

            // Keep FadeOverlay above LoadingPanel if it exists
            if (shell.fadeOverlay != null)
            {
                panelGo.transform.SetSiblingIndex(Mathf.Max(0, shell.fadeOverlay.transform.GetSiblingIndex()));
            }

            // Centered Card
            var cardGo = new GameObject("LoadingCard");
            cardGo.transform.SetParent(panelGo.transform, false);
            var cRt = cardGo.AddComponent<RectTransform>();
            cRt.anchorMin = cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(580f, 380f);
            var cImg = cardGo.AddComponent<Image>();
            cImg.sprite = cardSprite;
            cImg.type = Image.Type.Sliced;
            cImg.color = Color.white;
            cImg.raycastTarget = false;

            // Title
            var titleGo = new GameObject("LoadingTitle");
            titleGo.transform.SetParent(cardGo.transform, false);
            var titleTmp = titleGo.AddComponent<TextMeshProUGUI>();
            titleTmp.text = "CONNECTING...";
            titleTmp.fontSize = 40f;
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.characterSpacing = 4f;
            titleTmp.color = Palette.UiAccent;
            titleTmp.alignment = TextAlignmentOptions.Center;
            titleTmp.raycastTarget = false;
            var tRt = titleTmp.rectTransform;
            tRt.anchorMin = tRt.anchorMax = new Vector2(0.5f, 0.80f);
            tRt.sizeDelta = new Vector2(520f, 60f);

            // Orbiting 3-Coin Spinner (White, Red Queen, Gold Striker)
            var spinGo = new GameObject("LoadingSpinner");
            spinGo.transform.SetParent(cardGo.transform, false);
            var sRt = spinGo.AddComponent<RectTransform>();
            sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.56f);
            sRt.sizeDelta = new Vector2(96f, 96f);

            Color[] coinColors = { Palette.CoinWhite, Palette.QueenRed, Palette.StrikerGold };
            for (int i = 0; i < 3; i++)
            {
                float angle = i * (Mathf.PI * 2f / 3f);
                var dotGo = new GameObject($"SpinnerCoin_{i}");
                dotGo.transform.SetParent(spinGo.transform, false);
                var dRt = dotGo.AddComponent<RectTransform>();
                dRt.anchorMin = dRt.anchorMax = new Vector2(0.5f, 0.5f);
                dRt.sizeDelta = new Vector2(26f, 26f);
                dRt.anchoredPosition = new Vector2(Mathf.Cos(angle) * 32f, Mathf.Sin(angle) * 32f);
                var dImg = dotGo.AddComponent<Image>();
                dImg.sprite = circleSprite;
                dImg.color = coinColors[i];
                dImg.raycastTarget = false;
            }

            // Status message
            var statusGo = new GameObject("LoadingStatus");
            statusGo.transform.SetParent(cardGo.transform, false);
            var statusTmp = statusGo.AddComponent<TextMeshProUGUI>();
            statusTmp.text = "Connecting to Unity Relay...";
            statusTmp.fontSize = 20f;
            statusTmp.color = Palette.UiTextLight;
            statusTmp.alignment = TextAlignmentOptions.Center;
            statusTmp.textWrappingMode = TextWrappingModes.Normal;
            statusTmp.raycastTarget = false;
            var stRt = statusTmp.rectTransform;
            stRt.anchorMin = stRt.anchorMax = new Vector2(0.5f, 0.34f);
            stRt.sizeDelta = new Vector2(500f, 70f);

            // Back to Menu button (uses user's custom PNG sprites!)
            var btnGo = new GameObject("BackToMenuBtn");
            btnGo.transform.SetParent(cardGo.transform, false);
            var bRt = btnGo.AddComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 0.14f);
            bRt.sizeDelta = new Vector2(280f, 66f);
            var bImg = btnGo.AddComponent<Image>();
            bImg.sprite = btnN;
            bImg.type = Image.Type.Sliced;
            bImg.pixelsPerUnitMultiplier = 128f / 66f;
            bImg.color = Color.white;
            var btn = btnGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = btnH,
                selectedSprite = btnH,
                pressedSprite = btnP,
                disabledSprite = btnN
            };
            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(btnGo.transform, false);
            var lbl = lblGo.AddComponent<TextMeshProUGUI>();
            lbl.text = "BACK TO MENU";
            lbl.fontSize = 19f;
            lbl.fontStyle = FontStyles.Bold;
            lbl.characterSpacing = 1.5f;
            lbl.color = Palette.UiTextLight;
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.raycastTarget = false;
            var lRt = lbl.rectTransform;
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = Vector2.zero;
            lRt.anchoredPosition = new Vector2(0f, -5.5f * (66f / 128f));

            UnityEventTools.AddPersistentListener(btn.onClick, shell.OnBackToMainMenuPressed);

            // Wire references on CarromShellUI
            shell.loadingPanel = panelGo;
            shell.loadingTitleText = titleTmp;
            shell.loadingStatusText = statusTmp;
            shell.loadingSpinner = sRt;
            panelGo.SetActive(false);

            EditorUtility.SetDirty(shell);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Re-open MainMenu as the active scene
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            return "added_loading_panel";
        }
    }
}
