using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MiniGamesEditor
{
    /// <summary>
    /// Imports all carved-wood sprites in Assets/UI/NewUI/ and applies them in place
    /// across MainMenu (matching the left-panel + right game-list layout), Carrom, and TicTacToe,
    /// with zero text or custom button backgrounds behind wordmarks.
    /// </summary>
    public static class NewUiIntegrator
    {
        private const string NewUiFolder = "Assets/UI/NewUI";
        private static readonly Color DarkInputColor = new Color(0.11f, 0.07f, 0.04f, 0.85f);
        private static readonly Color LeftPanelWoodTint = new Color(1.28f, 1.21f, 1.14f, 1f);
        private static readonly Color PlaqueWoodTint = new Color(0.95f, 0.91f, 0.87f, 1f);
        private static readonly Color ModalWoodTint = new Color(0.72f, 0.66f, 0.60f, 1f);
        private static readonly Color DropShadowColor = new Color(0.06f, 0.03f, 0.01f, 0.82f);

        [MenuItem("MiniGames/Apply New Wood UI")]
        public static void ApplyAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Exit Play Mode before running NewUiIntegrator.");
                return;
            }

            ConfigureSpriteImporters();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Sprite cardPanel = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CardPanel.png");
            Sprite roundedRect = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/RoundedRect.png");
            Sprite bgWood = LoadSprite("bg_wood.png");
            Sprite panelWood = LoadSprite("panel_wood.png");
            Sprite headerMiniGames = LoadSprite("header_minigames.png");

            Sprite wSelectGame = LoadSprite("word_selectgame.png");
            Sprite wPlay = LoadSprite("word_play.png");
            Sprite wComputer = LoadSprite("word_computer.png");
            Sprite wOffline = LoadSprite("word_offline.png");
            Sprite wOnline = LoadSprite("word_online.png");
            Sprite wHowToPlay = LoadSprite("word_howtoplay.png");
            Sprite wAudio = LoadSprite("word_audio.png");
            Sprite wQuit = LoadSprite("word_quit.png");
            Sprite wCarrom = LoadSprite("word_carrom.png");
            Sprite wTicTacToe = LoadSprite("word_tictactoe.png");
            Sprite wHostGame = LoadSprite("word_hostgame.png");
            Sprite wJoinGame = LoadSprite("word_joingame.png");
            Sprite wBack = LoadSprite("word_back.png");
            Sprite wBackToMenu = LoadSprite("word_backtomenu.png");
            Sprite wClose = LoadSprite("word_close.png");
            Sprite wPause = LoadSprite("word_pause.png");
            Sprite wRestart = LoadSprite("word_restart.png");
            Sprite wResume = LoadSprite("word_resume.png");
            Sprite wSettings = LoadSprite("word_settings.png");
            Sprite wPlayAgain = LoadSprite("word_playagain.png");
            Sprite wConnecting = LoadSprite("word_connecting.png");
            Sprite wVictory = LoadSprite("word_victory.png");
            Sprite wDefeat = LoadSprite("word_defeat.png");

            string originalScene = SceneManager.GetActiveScene().path;

            ApplyMainMenu(cardPanel, roundedRect, bgWood, panelWood, headerMiniGames, wSelectGame,
                wPlay, wComputer, wOffline, wOnline, wHowToPlay, wAudio, wQuit,
                wCarrom, wTicTacToe, wHostGame, wJoinGame, wBack, wClose);

            ApplyCarrom(panelWood,
                wPause, wResume, wSettings, wQuit, wAudio, wBack, wBackToMenu, wPlayAgain,
                wConnecting, wVictory, wDefeat);

            ApplyTicTacToe(panelWood,
                wPause, wRestart, wResume, wQuit, wBackToMenu, wPlayAgain,
                wConnecting, wVictory, wDefeat);

            if (!string.IsNullOrEmpty(originalScene))
                EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);

            Debug.Log("NewUiIntegrator: Applied updated layout and all 26 wood UI sprites.");
        }

        private static void ConfigureSpriteImporters()
        {
            if (!Directory.Exists(NewUiFolder))
            {
                Debug.LogError($"Missing folder: {NewUiFolder}");
                return;
            }

            foreach (string file in Directory.GetFiles(NewUiFolder, "*.png"))
            {
                string assetPath = file.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (imp == null) continue;

                bool isBg = assetPath.EndsWith("/bg_wood.png");
                bool isPanel = assetPath.EndsWith("/panel_wood.png");
                bool changed = false;

                if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; changed = true; }
                if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
                if (Mathf.Abs(imp.spritePixelsPerUnit - 100f) > 0.01f) { imp.spritePixelsPerUnit = 100f; changed = true; }
                if (imp.maxTextureSize != 2048) { imp.maxTextureSize = 2048; changed = true; }
                if (imp.alphaIsTransparency != !isBg) { imp.alphaIsTransparency = !isBg; changed = true; }
                if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }

                if (isPanel)
                {
                    var targetBorder = new Vector4(175f, 130f, 175f, 130f);
                    if (imp.spriteBorder != targetBorder) { imp.spriteBorder = targetBorder; changed = true; }
                    var settings = new TextureImporterSettings();
                    imp.ReadTextureSettings(settings);
                    if (settings.spriteMeshType != SpriteMeshType.FullRect)
                    {
                        settings.spriteMeshType = SpriteMeshType.FullRect;
                        imp.SetTextureSettings(settings);
                        changed = true;
                    }
                }

                if (changed) imp.SaveAndReimport();
            }
        }

        private static Sprite LoadSprite(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{NewUiFolder}/{fileName}");
        }

        private static void ApplyMainMenu(
            Sprite cardPanel, Sprite roundedRect, Sprite bgWood, Sprite panelWood,
            Sprite headerMiniGames, Sprite wSelectGame,
            Sprite wPlay, Sprite wComputer, Sprite wOffline, Sprite wOnline,
            Sprite wHowToPlay, Sprite wAudio, Sprite wQuit,
            Sprite wCarrom, Sprite wTicTacToe,
            Sprite wHostGame, Sprite wJoinGame, Sprite wBack, Sprite wClose)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var canvasGo = GameObject.Find("MainMenuCanvas");
            var cam = Camera.main;
            var mmc = Object.FindAnyObjectByType<Carrom.MainMenuController>();
            if (canvasGo == null) return;
            var canvasTr = canvasGo.transform;

            // Hide old orange/blue 3D split world so full-screen walnut wood background shines cleanly
            var smw = GameObject.Find("SplitMenuWorld");
            if (smw != null) smw.SetActive(false);

            // 1. Full-screen walnut wood grain background behind UI
            if (bgWood != null && cam != null)
            {
                var bgCanvasGo = GameObject.Find("BackplateCanvas");
                if (bgCanvasGo == null)
                    bgCanvasGo = new GameObject("BackplateCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                var bgCanvas = bgCanvasGo.GetComponent<Canvas>();
                bgCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                bgCanvas.worldCamera = cam;
                bgCanvas.planeDistance = 28f;
                bgCanvas.sortingOrder = -10;

                var scaler = bgCanvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                var bgImgTr = EnsureChild(bgCanvasGo.transform, "WoodBackground", typeof(UnityEngine.UI.Image), typeof(AspectRatioFitter));
                var bgRt = bgImgTr.GetComponent<RectTransform>();
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = Vector2.zero;
                bgRt.offsetMax = Vector2.zero;
                var bgImg = bgImgTr.GetComponent<UnityEngine.UI.Image>();
                bgImg.sprite = bgWood;
                bgImg.color = Color.white;
                bgImg.raycastTarget = false;
                var arf = bgImgTr.GetComponent<AspectRatioFitter>();
                arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                arf.aspectRatio = 1920f / 1080f;
            }

            // 2. Left tall wood column panel matching the reference layout
            var centerCol = canvasTr.Find("CenterColumn");
            if (centerCol != null)
            {
                var cRt = centerCol.GetComponent<RectTransform>();
                if (mmc != null) mmc.menuPanelRect = cRt;
                cRt.anchorMin = new Vector2(0.05f, 0.055f);
                cRt.anchorMax = new Vector2(0.335f, 0.945f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.offsetMin = Vector2.zero;
                cRt.offsetMax = Vector2.zero;

                // Disable legacy CardPanel image on CenterColumn and remove any prior Mask on CenterColumn itself
                var oldMask = centerCol.GetComponent<Mask>();
                if (oldMask != null) Object.DestroyImmediate(oldMask);
                var oldSh = centerCol.GetComponent<UnityEngine.UI.Shadow>();
                if (oldSh != null) Object.DestroyImmediate(oldSh);
                var oldFill = centerCol.Find("PanelWoodFill");
                if (oldFill != null) Object.DestroyImmediate(oldFill.gameObject);

                var cImg = centerCol.GetComponent<UnityEngine.UI.Image>();
                if (cImg != null)
                {
                    cImg.sprite = null;
                    cImg.color = new Color(1f, 1f, 1f, 0f);
                    cImg.raycastTarget = false;
                }

                // Soft outer drop shadow silhouette behind rounded tall panel
                var outerShadowTr = EnsureChild(centerCol, "PanelOuterShadow", typeof(UnityEngine.UI.Image));
                var osRt = outerShadowTr.GetComponent<RectTransform>();
                osRt.anchorMin = Vector2.zero;
                osRt.anchorMax = Vector2.one;
                osRt.offsetMin = new Vector2(-4f, -6f);
                osRt.offsetMax = new Vector2(4f, 4f);
                var osImg = outerShadowTr.GetComponent<UnityEngine.UI.Image>();
                osImg.sprite = roundedRect;
                osImg.type = UnityEngine.UI.Image.Type.Sliced;
                osImg.pixelsPerUnitMultiplier = 0.60f;
                osImg.color = new Color(0.05f, 0.02f, 0.01f, 0.42f);
                osImg.raycastTarget = false;
                outerShadowTr.SetSiblingIndex(0);

                // Rounded masked tall wood panel fill (no rivets on outer slab, lighter warm walnut grain)
                var clipTr = EnsureChild(centerCol, "PanelWoodClip", typeof(UnityEngine.UI.Image), typeof(Mask));
                var clipRt = clipTr.GetComponent<RectTransform>();
                clipRt.anchorMin = Vector2.zero;
                clipRt.anchorMax = Vector2.one;
                clipRt.offsetMin = Vector2.zero;
                clipRt.offsetMax = Vector2.zero;
                var clipImg = clipTr.GetComponent<UnityEngine.UI.Image>();
                clipImg.sprite = roundedRect;
                clipImg.type = UnityEngine.UI.Image.Type.Sliced;
                clipImg.pixelsPerUnitMultiplier = 0.60f;
                clipImg.color = Color.white;
                clipImg.raycastTarget = false;
                var clipMask = clipTr.GetComponent<Mask>();
                clipMask.showMaskGraphic = false;
                clipTr.SetSiblingIndex(1);

                var slabBgTr = EnsureChild(clipTr, "PanelWoodFill", typeof(UnityEngine.UI.Image));
                var slabRt = slabBgTr.GetComponent<RectTransform>();
                slabRt.anchorMin = Vector2.zero;
                slabRt.anchorMax = Vector2.one;
                slabRt.offsetMin = Vector2.zero;
                slabRt.offsetMax = Vector2.zero;
                var slabImg = slabBgTr.GetComponent<UnityEngine.UI.Image>();
                slabImg.sprite = bgWood;
                slabImg.preserveAspect = false;
                slabImg.color = LeftPanelWoodTint;
                slabImg.raycastTarget = false;

                var oldHeader = centerCol.Find("MiniGamesHeader");
                if (oldHeader != null) Object.DestroyImmediate(oldHeader.gameObject);

                var hub1 = centerCol.Find("HubTitle");
                var hub2 = centerCol.Find("HubTitle2");
                if (hub1 != null) hub1.gameObject.SetActive(false);
                if (hub2 != null) hub2.gameObject.SetActive(false);

                // Riveted wood plaque at top of left panel containing "Mini Games"
                var plaqueTr = EnsureChild(centerCol, "MiniGamesPlaque", typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Shadow));
                var pRt = plaqueTr.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.08f, 0.68f);
                pRt.anchorMax = new Vector2(0.92f, 0.945f);
                pRt.offsetMin = Vector2.zero;
                pRt.offsetMax = Vector2.zero;
                var pImg = plaqueTr.GetComponent<UnityEngine.UI.Image>();
                ApplyPanelWood(pImg, panelWood, 3.1f, PlaqueWoodTint);
                pImg.raycastTarget = false;
                var pSh = plaqueTr.GetComponent<UnityEngine.UI.Shadow>();
                pSh.effectColor = new Color(0.05f, 0.02f, 0.01f, 0.55f);
                pSh.effectDistance = new Vector2(2f, -3f);
                plaqueTr.SetSiblingIndex(2);

                CreateHeaderArt(plaqueTr, "MiniGamesHeader", headerMiniGames,
                    new Vector2(0.5f, 0.5f), new Vector2(345f, 206f));

                // MainOptionsPanel layout matching mockup exactly:
                // Row 1: computer | Offline
                // Row 2: Play (large)
                // Row 3: Online
                // Row 4: Quit
                // Row 5: How To Play | Audio
                var mainOpts = centerCol.Find("MainOptionsPanel");
                if (mainOpts != null)
                {
                    PlaceRect(mainOpts.Find("VsComputerButton"), new Vector2(0.27f, 0.60f), new Vector2(220f, 76f));
                    SetButtonWordmark(mainOpts.Find("VsComputerButton"), wComputer, new Vector2(180f, 54f), Vector2.zero, false);

                    PlaceRect(mainOpts.Find("Local2PButton"), new Vector2(0.73f, 0.60f), new Vector2(200f, 76f));
                    SetButtonWordmark(mainOpts.Find("Local2PButton"), wOffline, new Vector2(146f, 44f), Vector2.zero, false);

                    PlaceRect(mainOpts.Find("PlayButton"), new Vector2(0.50f, 0.455f), new Vector2(350f, 134f));
                    SetButtonWordmark(mainOpts.Find("PlayButton"), wPlay, new Vector2(290f, 118f), Vector2.zero, false);

                    PlaceRect(mainOpts.Find("OnlineMultiplayerButton"), new Vector2(0.50f, 0.325f), new Vector2(300f, 94f));
                    SetButtonWordmark(mainOpts.Find("OnlineMultiplayerButton"), wOnline, new Vector2(228f, 78f), Vector2.zero, false);

                    PlaceRect(mainOpts.Find("QuitButton"), new Vector2(0.50f, 0.205f), new Vector2(220f, 82f));
                    SetButtonWordmark(mainOpts.Find("QuitButton"), wQuit, new Vector2(150f, 66f), Vector2.zero, false);

                    PlaceRect(mainOpts.Find("HowToPlayButton"), new Vector2(0.285f, 0.085f), new Vector2(236f, 68f));
                    SetButtonWordmark(mainOpts.Find("HowToPlayButton"), wHowToPlay, new Vector2(208f, 48f), Vector2.zero, false);

                    var soundBtn = mainOpts.Find("SoundToggleButton");
                    PlaceRect(soundBtn, new Vector2(0.755f, 0.085f), new Vector2(196f, 72f));
                    var soundWord = SetButtonWordmark(soundBtn, wAudio, new Vector2(146f, 52f), new Vector2(0f, 6f), true);
                    if (mmc != null)
                    {
                        mmc.soundWordmarkImage = soundWord;
                        if (soundBtn != null)
                        {
                            var sLbl = soundBtn.Find("Label")?.GetComponent<TextMeshProUGUI>();
                            if (sLbl != null)
                            {
                                sLbl.fontSize = 13f;
                                sLbl.fontStyle = FontStyles.Bold;
                                sLbl.alignment = TextAlignmentOptions.Bottom;
                                sLbl.rectTransform.anchorMin = Vector2.zero;
                                sLbl.rectTransform.anchorMax = Vector2.one;
                                sLbl.rectTransform.offsetMin = new Vector2(0f, -4f);
                                sLbl.rectTransform.offsetMax = Vector2.zero;
                                sLbl.text = string.Empty;
                                mmc.soundButtonLabel = sLbl;
                            }
                        }
                    }
                }

                // OnlineOptionsPanel tucked cleanly below MiniGamesPlaque
                var onlineOpts = centerCol.Find("OnlineOptionsPanel");
                if (onlineOpts != null)
                {
                    PlaceRect(onlineOpts.Find("HostGameButton"), new Vector2(0.50f, 0.54f), new Vector2(360f, 74f));
                    SetButtonWordmark(onlineOpts.Find("HostGameButton"), wHostGame, new Vector2(292f, 54f), Vector2.zero, false);

                    var jci = onlineOpts.Find("JoinCodeInput");
                    if (jci != null)
                    {
                        PlaceRect(jci, new Vector2(0.50f, 0.405f), new Vector2(400f, 68f));
                        var jImg = jci.GetComponent<UnityEngine.UI.Image>();
                        if (jImg != null && (cardPanel != null || roundedRect != null))
                        {
                            jImg.sprite = cardPanel != null ? cardPanel : roundedRect;
                            jImg.type = UnityEngine.UI.Image.Type.Sliced;
                            jImg.pixelsPerUnitMultiplier = 2.0f;
                            jImg.color = DarkInputColor;
                        }
                    }

                    PlaceRect(onlineOpts.Find("JoinGameButton"), new Vector2(0.50f, 0.275f), new Vector2(340f, 72f));
                    SetButtonWordmark(onlineOpts.Find("JoinGameButton"), wJoinGame, new Vector2(276f, 52f), Vector2.zero, false);

                    PlaceRect(onlineOpts.Find("BackFromOnlineButton"), new Vector2(0.50f, 0.145f), new Vector2(220f, 66f));
                    SetButtonWordmark(onlineOpts.Find("BackFromOnlineButton"), wBack, new Vector2(148f, 46f), Vector2.zero, false);
                }

                // StatusText at bottom of left panel
                var status = centerCol.Find("StatusText");
                if (status != null)
                {
                    PlaceRect(status, new Vector2(0.50f, 0.032f), new Vector2(460f, 36f));
                }
            }

            // 3. Right open area: "Select Games" header + vertical list ("Carrom", "Tic-Tac-Toe")
            var selectHeaderImg = CreateHeaderArt(canvasTr, "SelectGamesHeader", wSelectGame,
                new Vector2(0.67f, 0.80f), new Vector2(560f, 98f));

            var carromBadge = canvasTr.Find("CarromBadge");
            PlaceRect(carromBadge, new Vector2(0.67f, 0.59f), new Vector2(420f, 108f));
            SetButtonWordmark(carromBadge, wCarrom, new Vector2(300f, 84f), Vector2.zero, false);
            var carromArea = canvasTr.Find("CarromSelectArea");
            if (carromArea != null)
            {
                var rt = carromArea.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.67f, 0.59f);
                rt.anchorMax = new Vector2(0.67f, 0.59f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(460f, 118f);
            }

            var tttBadge = canvasTr.Find("TttBadge");
            PlaceRect(tttBadge, new Vector2(0.67f, 0.425f), new Vector2(460f, 128f));
            SetButtonWordmark(tttBadge, wTicTacToe, new Vector2(320f, 118f), Vector2.zero, false);
            var tttArea = canvasTr.Find("TicTacToeSelectArea");
            if (tttArea != null)
            {
                var rt = tttArea.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.67f, 0.425f);
                rt.anchorMax = new Vector2(0.67f, 0.425f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(460f, 128f);
            }

            // Wire right-side game picker objects so Online panel cleanly hides them
            if (mmc != null)
            {
                mmc.gameSelectionObjects.Clear();
                if (selectHeaderImg != null) mmc.gameSelectionObjects.Add(selectHeaderImg.gameObject);
                if (carromBadge != null) mmc.gameSelectionObjects.Add(carromBadge.gameObject);
                if (carromArea != null) mmc.gameSelectionObjects.Add(carromArea.gameObject);
                if (tttBadge != null) mmc.gameSelectionObjects.Add(tttBadge.gameObject);
                if (tttArea != null) mmc.gameSelectionObjects.Add(tttArea.gameObject);
            }

            // 4. HowToPlay modal (keep topmost so it dims SelectGamesHeader too)
            var htpPanelTr = canvasTr.Find("HowToPlayPanel");
            if (htpPanelTr != null) htpPanelTr.SetAsLastSibling();
            var htpPanelImg = htpPanelTr?.GetComponent<UnityEngine.UI.Image>();
            if (htpPanelImg != null) htpPanelImg.color = new Color(0.04f, 0.02f, 0.01f, 0.78f);
            var htpCard = canvasTr.Find("HowToPlayPanel/HowToPlayCard");
            if (htpCard != null)
            {
                ApplyPanelWood(htpCard.GetComponent<UnityEngine.UI.Image>(), panelWood, 2.7f, ModalWoodTint);
                var body = htpCard.Find("ModalBody")?.GetComponent<TextMeshProUGUI>();
                if (body != null) body.color = new Color(0.98f, 0.94f, 0.85f, 1f);
                SetButtonWordmark(htpCard.Find("CloseHelpBtn"), wClose, new Vector2(142f, 42f), Vector2.zero, false);
            }

            if (mmc != null) EditorUtility.SetDirty(mmc);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyCarrom(
            Sprite panelWood,
            Sprite wPause, Sprite wResume, Sprite wSettings, Sprite wQuit, Sprite wAudio,
            Sprite wBack, Sprite wBackToMenu, Sprite wPlayAgain,
            Sprite wConnecting, Sprite wVictory, Sprite wDefeat)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Carrom.unity", OpenSceneMode.Single);
            var canvasGo = GameObject.Find("CarromCanvas");
            var shell = Object.FindAnyObjectByType<Carrom.CarromShellUI>();
            if (canvasGo == null) return;
            var ct = canvasGo.transform;

            // HUD Pause button -> floating Pause wordmark
            SetButtonWordmark(ct.Find("HudPanel/PauseButton"), wPause, new Vector2(146f, 48f), Vector2.zero, false);

            // PauseCard -> Pause title + Resume / Settings / Quit wordmarks
            var pauseCard = ct.Find("PausePanel/PauseCard");
            if (pauseCard != null)
            {
                ApplyPanelWood(pauseCard.GetComponent<UnityEngine.UI.Image>(), panelWood, 2.9f, ModalWoodTint);
                HideTmpObject(pauseCard.Find("PauseTitle"));
                CreateHeaderArt(pauseCard, "PauseTitleArt", wPause, new Vector2(0.5f, 0.80f), new Vector2(210f, 68f));
                SetButtonWordmark(pauseCard.Find("ResumeBtn"), wResume, new Vector2(190f, 46f), Vector2.zero, false);
                SetButtonWordmark(pauseCard.Find("SettingsBtn"), wSettings, new Vector2(196f, 48f), Vector2.zero, false);
                SetButtonWordmark(pauseCard.Find("QuitBtn"), wQuit, new Vector2(138f, 48f), Vector2.zero, false);
            }

            // SettingsCard
            var settingsCard = ct.Find("SettingsPanel/SettingsCard");
            if (settingsCard != null)
            {
                ApplyPanelWood(settingsCard.GetComponent<UnityEngine.UI.Image>(), panelWood, 2.9f, ModalWoodTint);
                HideTmpObject(settingsCard.Find("SettingsTitle"));
                CreateHeaderArt(settingsCard, "AudioHeader", wAudio,
                    new Vector2(0.5f, 0.81f), new Vector2(204f, 70f));
                SetButtonWordmark(settingsCard.Find("BackBtn"), wBack, new Vector2(146f, 46f), Vector2.zero, false);
            }

            // EndBannerCard
            var endCard = ct.Find("EndedPanel/EndBannerCard");
            if (endCard != null)
            {
                ApplyPanelWood(endCard.GetComponent<UnityEngine.UI.Image>(), panelWood, 2.7f, ModalWoodTint);
                var innerEndImg = CreateHeaderArt(endCard, "EndTitleArt", wVictory,
                    new Vector2(0.5f, 0.74f), new Vector2(360f, 74f));
                if (shell != null)
                {
                    shell.endTitleImage = innerEndImg;
                    shell.victorySprite = wVictory;
                    shell.defeatSprite = wDefeat;
                }
                SetButtonWordmark(endCard.Find("PlayAgainBtn"), wPlayAgain, new Vector2(202f, 44f), Vector2.zero, false);
                SetButtonWordmark(endCard.Find("QuitBtn"), wQuit, new Vector2(138f, 46f), Vector2.zero, false);
            }

            // LoadingCard -> Connecting + Back To Menu
            var loadCard = ct.Find("LoadingPanel/LoadingCard");
            if (loadCard != null)
            {
                ApplyPanelWood(loadCard.GetComponent<UnityEngine.UI.Image>(), panelWood, 2.7f, ModalWoodTint);
                var loadImg = CreateHeaderArt(loadCard, "LoadingTitleArt", wConnecting,
                    new Vector2(0.5f, 0.80f), new Vector2(390f, 66f));
                if (shell != null)
                {
                    shell.loadingTitleBackdrop = null;
                    shell.loadingTitleImage = loadImg;
                    shell.connectingSprite = wConnecting;
                }
                SetButtonWordmark(loadCard.Find("BackToMenuBtn"), wBackToMenu, new Vector2(256f, 44f), Vector2.zero, false);
            }

            // Side HUD cards (2P Local right column) -> wood panel
            var sideTurn = ct.Find("HudPanel/SideHudGroup/SideRightColumn/SideTurnCard");
            if (sideTurn != null) ApplyPanelWood(sideTurn.GetComponent<UnityEngine.UI.Image>(), panelWood, 3.6f, ModalWoodTint);
            var sidePower = ct.Find("HudPanel/SideHudGroup/SideRightColumn/SidePowerCard");
            if (sidePower != null) ApplyPanelWood(sidePower.GetComponent<UnityEngine.UI.Image>(), panelWood, 3.9f, ModalWoodTint);

            if (shell != null) EditorUtility.SetDirty(shell);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyTicTacToe(
            Sprite panelWood,
            Sprite wPause, Sprite wRestart, Sprite wResume, Sprite wQuit, Sprite wBackToMenu,
            Sprite wPlayAgain, Sprite wConnecting, Sprite wVictory, Sprite wDefeat)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/TicTacToe.unity", OpenSceneMode.Single);
            var canvasGo = GameObject.Find("TicTacToeCanvas");
            var shell = Object.FindAnyObjectByType<TicTacToe.TicTacToeShellUI>();
            if (canvasGo == null) return;
            var ct = canvasGo.transform;

            // HUD Pause button -> floating Pause wordmark
            SetButtonWordmark(ct.Find("HudPanel/PauseButton"), wPause, new Vector2(146f, 48f), Vector2.zero, false);

            // Side panels -> wood panels
            string[] sideCards =
            {
                "HudPanel/LeftScoreColumn/XCard",
                "HudPanel/LeftScoreColumn/OCard",
                "HudPanel/LeftScoreColumn/SeriesCard",
                "HudPanel/RightControlColumn/TurnCard",
                "HudPanel/RightControlColumn/ControlsCard"
            };
            foreach (var p in sideCards)
            {
                var tr = ct.Find(p);
                if (tr != null) ApplyPanelWood(tr.GetComponent<UnityEngine.UI.Image>(), panelWood, 3.9f, ModalWoodTint);
            }

            // PauseCard -> Pause title + Resume / Restart / Quit
            var pauseCard = ct.Find("PausePanel/PauseCard");
            if (pauseCard != null)
            {
                ApplyPanelWood(pauseCard.GetComponent<UnityEngine.UI.Image>(), panelWood, 2.9f, ModalWoodTint);
                HideTmpObject(pauseCard.Find("PauseTitle"));
                CreateHeaderArt(pauseCard, "PauseTitleArt", wPause, new Vector2(0.5f, 0.80f), new Vector2(210f, 68f));
                SetButtonWordmark(pauseCard.Find("ResumeBtn"), wResume, new Vector2(190f, 46f), Vector2.zero, false);
                SetButtonWordmark(pauseCard.Find("RematchBtn"), wRestart, new Vector2(174f, 48f), Vector2.zero, false);
                SetButtonWordmark(pauseCard.Find("QuitBtn"), wQuit, new Vector2(138f, 48f), Vector2.zero, false);
            }

            // EndedCard
            var endCard = ct.Find("EndedPanel/EndedCard");
            if (endCard != null)
            {
                ApplyPanelWood(endCard.GetComponent<UnityEngine.UI.Image>(), panelWood, 2.7f, ModalWoodTint);
                var endImg = CreateHeaderArt(endCard, "EndTitleArt", wVictory,
                    new Vector2(0.5f, 0.74f), new Vector2(360f, 74f));
                endImg.gameObject.SetActive(false);
                if (shell != null)
                {
                    shell.endTitleBackdrop = null;
                    shell.endTitleImage = endImg;
                    shell.victorySprite = wVictory;
                    shell.defeatSprite = wDefeat;
                }
                SetButtonWordmark(endCard.Find("RematchBtn"), wPlayAgain, new Vector2(202f, 44f), Vector2.zero, false);
                SetButtonWordmark(endCard.Find("QuitBtn"), wQuit, new Vector2(138f, 46f), Vector2.zero, false);
                if (shell != null) shell.endRematchButtonLabel = null;
            }

            // LoadingCard -> Connecting + Back To Menu
            var loadCard = ct.Find("LoadingPanel/LoadingCard");
            if (loadCard != null)
            {
                ApplyPanelWood(loadCard.GetComponent<UnityEngine.UI.Image>(), panelWood, 2.7f, ModalWoodTint);
                var loadImg = CreateHeaderArt(loadCard, "LoadingTitleArt", wConnecting,
                    new Vector2(0.5f, 0.80f), new Vector2(390f, 66f));
                if (shell != null)
                {
                    shell.loadingTitleBackdrop = null;
                    shell.loadingTitleImage = loadImg;
                    shell.connectingSprite = wConnecting;
                }
                SetButtonWordmark(loadCard.Find("BackToMenuBtn"), wBackToMenu, new Vector2(256f, 44f), Vector2.zero, false);
            }

            if (shell != null) EditorUtility.SetDirty(shell);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void HideTmpObject(Transform tr)
        {
            if (tr == null) return;
            var tmp = tr.GetComponent<TextMeshProUGUI>();
            if (tmp != null) tmp.text = string.Empty;
            tr.gameObject.SetActive(false);
        }

        private static void PlaceRect(Transform tr, Vector2 anchor, Vector2 sizeDelta)
        {
            if (tr == null) return;
            var rt = tr as RectTransform;
            if (rt == null) return;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = sizeDelta;
        }

        private static void ApplyPanelWood(UnityEngine.UI.Image img, Sprite panelWood, float ppuMultiplier, Color tint)
        {
            if (img == null || panelWood == null) return;
            img.sprite = panelWood;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
            img.color = tint;
        }

        private static UnityEngine.UI.Image SetButtonWordmark(
            Transform btnTr, Sprite wordSprite, Vector2 wordBoxSize, Vector2 offset, bool keepEmptyLabelActive)
        {
            if (btnTr == null || wordSprite == null) return null;

            var lbl = btnTr.Find("Label");
            if (lbl != null)
            {
                var tmp = lbl.GetComponent<TextMeshProUGUI>();
                if (tmp != null) tmp.text = string.Empty;
                if (!keepEmptyLabelActive) lbl.gameObject.SetActive(false);
            }

            var oldPlate = btnTr.Find("WordPlate");
            if (oldPlate != null) Object.DestroyImmediate(oldPlate.gameObject);

            var bgImg = btnTr.GetComponent<UnityEngine.UI.Image>();
            if (bgImg != null)
            {
                bgImg.sprite = null;
                bgImg.color = new Color(1f, 1f, 1f, 0f);
            }

            var wTr = EnsureChild(btnTr, "Wordmark", typeof(UnityEngine.UI.Image));
            var wrt = wTr.GetComponent<RectTransform>();
            wrt.anchorMin = new Vector2(0.5f, 0.5f);
            wrt.anchorMax = new Vector2(0.5f, 0.5f);
            wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.anchoredPosition = offset;
            wrt.sizeDelta = wordBoxSize;

            var wImg = wTr.GetComponent<UnityEngine.UI.Image>();
            wImg.sprite = wordSprite;
            wImg.preserveAspect = true;
            wImg.color = Color.white;
            wImg.raycastTarget = false;
            AddDropShadow(wTr.gameObject);

            var btn = btnTr.GetComponent<UnityEngine.UI.Button>();
            if (btn != null)
            {
                btn.transition = Selectable.Transition.ColorTint;
                btn.targetGraphic = wImg;
                btn.colors = new ColorBlock
                {
                    normalColor = Color.white,
                    highlightedColor = new Color(1f, 0.94f, 0.74f, 1f),
                    pressedColor = new Color(0.76f, 0.62f, 0.42f, 1f),
                    selectedColor = Color.white,
                    disabledColor = new Color(0.55f, 0.50f, 0.44f, 0.45f),
                    colorMultiplier = 1f,
                    fadeDuration = 0.08f
                };
            }
            return wImg;
        }

        private static UnityEngine.UI.Image CreateHeaderArt(
            Transform parent, string name, Sprite sprite, Vector2 anchorPos, Vector2 size)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var wTr = EnsureChild(parent, name, typeof(UnityEngine.UI.Image));
            var wrt = wTr.GetComponent<RectTransform>();
            wrt.anchorMin = anchorPos;
            wrt.anchorMax = anchorPos;
            wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.anchoredPosition = Vector2.zero;
            wrt.sizeDelta = size;

            var wImg = wTr.GetComponent<UnityEngine.UI.Image>();
            wImg.sprite = sprite;
            wImg.preserveAspect = true;
            wImg.color = Color.white;
            wImg.raycastTarget = false;
            AddDropShadow(wTr.gameObject);
            return wImg;
        }

        private static void AddDropShadow(GameObject go)
        {
            var sh = go.GetComponent<UnityEngine.UI.Shadow>();
            if (sh == null) sh = go.AddComponent<UnityEngine.UI.Shadow>();
            sh.effectColor = DropShadowColor;
            sh.effectDistance = new Vector2(2f, -2f);
            sh.useGraphicAlpha = true;
        }

        private static Transform EnsureChild(Transform parent, string name, params System.Type[] components)
        {
            var existing = parent.Find(name);
            if (existing != null)
            {
                foreach (var c in components)
                {
                    if (existing.GetComponent(c) == null) existing.gameObject.AddComponent(c);
                }
                return existing;
            }
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            foreach (var c in components) go.AddComponent(c);
            return go.transform;
        }
    }
}
