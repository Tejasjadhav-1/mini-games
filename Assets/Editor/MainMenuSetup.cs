using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Carrom.Editor
{
    public static class MainMenuSetup
    {
        private static readonly Color LeftWalnut = new Color(0.56f, 0.34f, 0.20f, 1f);
        private static readonly Color RightNavy = new Color(0.14f, 0.41f, 0.65f, 1f);
        private static readonly Color BlueBadge = new Color(0.11f, 0.34f, 0.56f, 1f);
        private static readonly Color CyanAccent = new Color(0.32f, 0.78f, 1.00f, 1f);
        private static readonly Color TttRed = new Color(0.87f, 0.24f, 0.25f, 1f);
        private static readonly Color TttBlue = new Color(0.18f, 0.55f, 0.88f, 1f);
        private static readonly Color CenterColumnBg = new Color(0.16f, 0.10f, 0.07f, 0.96f);

        [MenuItem("Carrom/Build Split-Screen Main Menu")]
        public static string BuildMainMenu()
        {
            EnsureDir("Assets/UI");
            EnsureDir("Assets/Scenes");
            EnsureDir("Assets/GameData");
            EnsureDir("Assets/Materials/Menu");

            var carromDef = GetOrCreateGameDef(
                "Assets/GameData/Game_Carrom.asset",
                "carrom", "CARROM", "Carrom", true, "PLAYABLE",
                true, true, true, Palette.UiAccent,
                "Slide your striker along the bottom baseline with A/D, Arrow keys, or the slider.\nDrag back from the striker to aim & charge, then release to shoot.\nPocket all 9 of your coins before your opponent. Cover the red Queen by pocketing one of your coins on the same or next shot!");

            var tttDef = GetOrCreateGameDef(
                "Assets/GameData/Game_TicTacToe.asset",
                "tictactoe", "TIC-TAC-TOE", "TicTacToe", false, "COMING SOON",
                true, true, true, CyanAccent,
                "Take turns placing X or O on the 3x3 grid.\nGet three in a row horizontally, vertically, or diagonally to win!\n(Coming soon — wired into the modular game selector.)");

            var cardSprite = MakeRoundedSprite("Assets/UI/CardPanel.png", 256, 32, 4, new Color(0.22f, 0.13f, 0.085f, 1f), Palette.UiAccent);
            var carromBadgeSprite = MakeRoundedSprite("Assets/UI/CarromBadge.png", 256, 40, 6, Palette.FrameWood, Palette.UiAccent);
            var tttBadgeSprite = MakeRoundedSprite("Assets/UI/TttBadge.png", 256, 40, 6, BlueBadge, CyanAccent);
            var highlightGold = MakeRoundedOutlineSprite("Assets/UI/HighlightGold.png", 256, 28, 8, Palette.UiAccent);
            var highlightCyan = MakeRoundedOutlineSprite("Assets/UI/HighlightCyan.png", 256, 28, 8, CyanAccent);

            var btnNormal = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CustomButtons/Button_Normal.PNG");
            var btnHovered = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CustomButtons/Button_Hovered.PNG");
            var btnPressed = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CustomButtons/Button_Pressed.PNG");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting & post-processing
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.50f, 0.58f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.34f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.18f, 0.16f);
            RenderSettings.skybox = null;

            var keyGo = new GameObject("ParlorKeyLight");
            var keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = Palette.KeyLightColor;
            keyLight.intensity = 1.65f;
            keyLight.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(50f, -25f, 0f);

            var volGo = new GameObject("GlobalVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/CarromVolumeProfile.asset");

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.PocketDark;
            cam.fieldOfView = 42f;
            camGo.transform.position = new Vector3(0f, 10.5f, -9.8f);
            camGo.transform.LookAt(new Vector3(0f, 0f, 0.2f));
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();

            // Split-screen 3D tabletop world (Carrom left, Tic-Tac-Toe right)
            BuildSplitWorld();

            // EventSystem
            var evGo = new GameObject("EventSystem");
            evGo.AddComponent<EventSystem>();
            evGo.AddComponent<InputSystemUIInputModule>();

            // Canvas
            var canvasGo = new GameObject("MainMenuCanvas");
            var ctrl = canvasGo.AddComponent<MainMenuController>();
            ctrl.games = new List<GameDefinition> { carromDef, tttDef };
            ctrl.gameSelectionHighlights = new List<GameObject>();
            ctrl.gameBadgeImages = new List<Image>();
            ctrl.buttonNormalSprite = btnNormal;
            ctrl.buttonHoveredSprite = btnHovered;
            ctrl.buttonPressedSprite = btnPressed;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1.2f;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // --- LEFT SIDE: CARROM SELECTABLE SHOWCASE ---
            var leftSelectGo = MakeClickableArea("CarromSelectArea", canvasGo.transform, new Vector2(0f, 0f), new Vector2(0.35f, 1f));
            var leftBtn = leftSelectGo.AddComponent<Button>();
            UnityEventTools.AddIntPersistentListener(leftBtn.onClick, ctrl.SelectGame, 0);

            var carromBadge = MakeImage("CarromBadge", canvasGo.transform, btnPressed, Color.white, true);
            carromBadge.pixelsPerUnitMultiplier = 128f / 84f;
            SetRect(carromBadge.rectTransform, new Vector2(0.175f, 0.80f), new Vector2(360f, 84f));
            var cbLbl = MakeText("Label", carromBadge.transform, "CARROM", 34f, Palette.UiTextLight, FontStyles.Bold, Vector2.zero, new Vector2(340f, 70f), 4f);
            Stretch(cbLbl.rectTransform);
            cbLbl.rectTransform.anchoredPosition = new Vector2(0f, -5.5f * (84f / 128f));
            ctrl.gameBadgeImages.Add(carromBadge);

            // --- RIGHT SIDE: TIC-TAC-TOE SELECTABLE SHOWCASE ---
            var rightSelectGo = MakeClickableArea("TicTacToeSelectArea", canvasGo.transform, new Vector2(0.65f, 0f), new Vector2(1f, 1f));
            var rightBtn = rightSelectGo.AddComponent<Button>();
            UnityEventTools.AddIntPersistentListener(rightBtn.onClick, ctrl.SelectGame, 1);

            var tttBadge = MakeImage("TttBadge", canvasGo.transform, btnNormal, Color.white, true);
            tttBadge.pixelsPerUnitMultiplier = 128f / 84f;
            SetRect(tttBadge.rectTransform, new Vector2(0.825f, 0.80f), new Vector2(410f, 84f));
            var tbLbl = MakeText("Label", tttBadge.transform, "TIC-TAC-TOE", 32f, Palette.UiTextLight, FontStyles.Bold, Vector2.zero, new Vector2(390f, 70f), 3f);
            Stretch(tbLbl.rectTransform);
            tbLbl.rectTransform.anchoredPosition = new Vector2(0f, -5.5f * (84f / 128f));
            ctrl.gameBadgeImages.Add(tttBadge);

            var soonPill = MakeImage("ComingSoonPill", canvasGo.transform, btnNormal, Color.white, true);
            soonPill.pixelsPerUnitMultiplier = 128f / 54f;
            SetRect(soonPill.rectTransform, new Vector2(0.825f, 0.14f), new Vector2(250f, 54f));
            var spLbl = MakeText("Label", soonPill.transform, "COMING SOON", 17f, CyanAccent, FontStyles.Bold, Vector2.zero, new Vector2(220f, 40f), 2.5f);
            Stretch(spLbl.rectTransform);
            spLbl.rectTransform.anchoredPosition = new Vector2(0f, -5.5f * (54f / 128f));

            // --- CENTER COLUMN ---
            var centerCol = MakeImage("CenterColumn", canvasGo.transform, cardSprite, Color.white, true);
            centerCol.pixelsPerUnitMultiplier = 1.6f;
            SetRect(centerCol.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(530f, 1000f));

            // Header Banner
            MakeText("HubTitle", centerCol.transform, "CARROM &", 42f, Palette.UiAccent, FontStyles.Bold, new Vector2(0.5f, 0.90f), new Vector2(470f, 56f), 4f);
            MakeText("HubTitle2", centerCol.transform, "TIC-TAC-TOE", 44f, Palette.UiTextLight, FontStyles.Bold, new Vector2(0.5f, 0.835f), new Vector2(470f, 56f), 4f);
            ctrl.selectedGameText = null;

            // Main Options Panel
            var mainPanel = new GameObject("MainOptionsPanel");
            mainPanel.transform.SetParent(centerCol.transform, false);
            var mpRt = mainPanel.AddComponent<RectTransform>();
            Stretch(mpRt);
            ctrl.mainOptionsPanel = mainPanel;

            // Mode Row: VS COMPUTER | 2 PLAYERS (LOCAL)
            var soloBtn = MakeCustomButton("VsComputerButton", mainPanel.transform, "VS\nCOMPUTER", new Vector2(0.275f, 0.64f), new Vector2(216f, 84f), btnPressed, btnHovered, btnPressed, 19f);
            ctrl.soloModeButton = soloBtn;
            ctrl.soloSelectedHighlight = null;

            var localBtn = MakeCustomButton("Local2PButton", mainPanel.transform, "2 PLAYERS\n(LOCAL)", new Vector2(0.725f, 0.64f), new Vector2(216f, 84f), btnNormal, btnHovered, btnPressed, 19f);
            ctrl.local2PModeButton = localBtn;
            ctrl.local2PSelectedHighlight = null;

            // Big PLAY button
            var playBtn = MakeCustomButton("PlayButton", mainPanel.transform, "PLAY", new Vector2(0.5f, 0.49f), new Vector2(448f, 114f), btnNormal, btnHovered, btnPressed, 40f);
            playBtn.GetComponentInChildren<TextMeshProUGUI>().color = Palette.UiAccent;
            ctrl.playButton = playBtn;

            // ONLINE MULTIPLAYER button
            var onlineBtn = MakeCustomButton("OnlineMultiplayerButton", mainPanel.transform, "ONLINE MULTIPLAYER", new Vector2(0.5f, 0.345f), new Vector2(448f, 84f), btnNormal, btnHovered, btnPressed, 23f);
            ctrl.onlineMenuButton = onlineBtn;

            // Utility Row: HOW TO PLAY | SFX
            var helpBtn = MakeCustomButton("HowToPlayButton", mainPanel.transform, "HOW TO PLAY", new Vector2(0.275f, 0.22f), new Vector2(216f, 74f), btnNormal, btnHovered, btnPressed, 18f);
            var sfxBtn = MakeCustomButton("SoundToggleButton", mainPanel.transform, "SFX", new Vector2(0.725f, 0.22f), new Vector2(216f, 74f), btnNormal, btnHovered, btnPressed, 20f);
            ctrl.soundButtonLabel = sfxBtn.GetComponentInChildren<TextMeshProUGUI>();

            // Bottom QUIT button
            var quitBtn = MakeCustomButton("QuitButton", mainPanel.transform, "QUIT", new Vector2(0.5f, 0.11f), new Vector2(260f, 68f), btnNormal, btnHovered, btnPressed, 21f);

            // Online Options Panel (Host / Join by Code / Back)
            var onlinePanel = new GameObject("OnlineOptionsPanel");
            onlinePanel.transform.SetParent(centerCol.transform, false);
            Stretch(onlinePanel.AddComponent<RectTransform>());
            onlinePanel.SetActive(false);
            ctrl.onlineOptionsPanel = onlinePanel;

            var hostBtn = MakeCustomButton("HostGameButton", onlinePanel.transform, "HOST GAME", new Vector2(0.5f, 0.56f), new Vector2(440f, 88f), btnNormal, btnHovered, btnPressed, 26f);
            hostBtn.GetComponentInChildren<TextMeshProUGUI>().color = Palette.UiAccent;

            var codeInput = MakeInputField("JoinCodeInput", onlinePanel.transform, "ENTER ROOM CODE", new Vector2(0.5f, 0.43f), new Vector2(440f, 68f), cardSprite);
            ctrl.joinCodeInput = codeInput;

            var joinBtn = MakeCustomButton("JoinGameButton", onlinePanel.transform, "JOIN GAME", new Vector2(0.5f, 0.31f), new Vector2(440f, 84f), btnNormal, btnHovered, btnPressed, 24f);
            var backOnlineBtn = MakeCustomButton("BackFromOnlineButton", onlinePanel.transform, "BACK", new Vector2(0.5f, 0.17f), new Vector2(260f, 70f), btnNormal, btnHovered, btnPressed, 21f);

            // Status line at bottom of center column
            var statusTxt = MakeText("StatusText", centerCol.transform, "", 17f, Palette.UiAccent, FontStyles.Bold, new Vector2(0.5f, 0.042f), new Vector2(460f, 36f), 1f);
            ctrl.statusText = statusTxt;

            // How To Play Modal
            var modalBg = new GameObject("HowToPlayPanel");
            modalBg.transform.SetParent(canvasGo.transform, false);
            Stretch(modalBg.AddComponent<RectTransform>());
            var modalDim = modalBg.AddComponent<Image>();
            modalDim.color = new Color(0f, 0f, 0f, 0.65f);
            modalBg.SetActive(false);
            ctrl.howToPlayPanel = modalBg;

            var modalCard = MakeImage("HowToPlayCard", modalBg.transform, cardSprite, Color.white, true);
            SetRect(modalCard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(680f, 420f));
            ctrl.howToPlayTitleText = MakeText("ModalTitle", modalCard.transform, "HOW TO PLAY", 34f, Palette.UiAccent, FontStyles.Bold, new Vector2(0.5f, 0.80f), new Vector2(620f, 56f), 2f);
            ctrl.howToPlayBodyText = MakeText("ModalBody", modalCard.transform, "", 22f, Palette.UiTextLight, FontStyles.Normal, new Vector2(0.5f, 0.48f), new Vector2(600f, 180f), 0f);
            var closeHelpBtn = MakeCustomButton("CloseHelpBtn", modalCard.transform, "CLOSE", new Vector2(0.5f, 0.16f), new Vector2(220f, 64f), btnNormal, btnHovered, btnPressed, 20f);

            // Wire persistent listeners
            UnityEventTools.AddPersistentListener(soloBtn.onClick, ctrl.SelectSoloMode);
            UnityEventTools.AddPersistentListener(localBtn.onClick, ctrl.SelectLocal2PMode);
            UnityEventTools.AddPersistentListener(playBtn.onClick, ctrl.PlaySelectedGame);
            UnityEventTools.AddPersistentListener(onlineBtn.onClick, ctrl.OpenOnlinePanel);
            UnityEventTools.AddPersistentListener(hostBtn.onClick, ctrl.HostSelectedGame);
            UnityEventTools.AddPersistentListener(joinBtn.onClick, ctrl.JoinSelectedGame);
            UnityEventTools.AddPersistentListener(backOnlineBtn.onClick, ctrl.ShowMainOptions);
            UnityEventTools.AddPersistentListener(helpBtn.onClick, ctrl.OpenHowToPlay);
            UnityEventTools.AddPersistentListener(closeHelpBtn.onClick, ctrl.CloseHowToPlay);
            UnityEventTools.AddPersistentListener(sfxBtn.onClick, ctrl.ToggleSound);
            UnityEventTools.AddPersistentListener(quitBtn.onClick, ctrl.QuitGame);

            const string scenePath = "Assets/Scenes/MainMenu.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/MainMenu.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Carrom.unity", true)
            };
            AssetDatabase.SaveAssets();
            return scenePath;
        }

        private static void BuildSplitWorld()
        {
            var mWalnut = MakeMat("Assets/Materials/Menu/Mat_LeftWalnut.mat", LeftWalnut, 0.25f);
            var mNavy = MakeMat("Assets/Materials/Menu/Mat_RightNavy.mat", RightNavy, 0.25f);
            var mTttTile = MakeMat("Assets/Materials/Menu/Mat_TttTile.mat", new Color(0.24f, 0.43f, 0.62f), 0.3f);
            var mTttRed = MakeMat("Assets/Materials/Menu/Mat_TttRed.mat", TttRed, 0.45f);
            var mTttBlue = MakeMat("Assets/Materials/Menu/Mat_TttBlue.mat", TttBlue, 0.45f);

            var mBoard = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_BoardWood.mat");
            var mFrame = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_FrameWood.mat");
            var mPocket = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_PocketDark.mat");
            var mWhite = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CoinWhite.mat");
            var mBlack = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CoinBlack.mat");
            var mQueen = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_QueenRed.mat");
            var mStriker = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_StrikerGold.mat");

            var world = new GameObject("SplitMenuWorld");

            // Split floor
            MakeProp("LeftFloor", PrimitiveType.Cube, new Vector3(-12f, -0.4f, 0f), new Vector3(24f, 0.2f, 28f), mWalnut, world.transform);
            MakeProp("RightFloor", PrimitiveType.Cube, new Vector3(12f, -0.4f, 0f), new Vector3(24f, 0.2f, 28f), mNavy, world.transform);

            // --- Left: 3D Carrom Showcase ---
            var carrom = new GameObject("CarromShowcase");
            carrom.transform.SetParent(world.transform, false);
            carrom.transform.position = new Vector3(-6.4f, 0f, -0.2f);
            carrom.transform.rotation = Quaternion.Euler(0f, 16f, 0f);
            carrom.transform.localScale = Vector3.one * 0.62f;

            MakeProp("Surface", PrimitiveType.Cube, new Vector3(0f, -0.1f, 0f), new Vector3(7.6f, 0.2f, 7.6f), mBoard, carrom.transform);
            MakeProp("RailN", PrimitiveType.Cube, new Vector3(0f, 0.14f, 4.0f), new Vector3(8.4f, 0.48f, 0.42f), mFrame, carrom.transform);
            MakeProp("RailS", PrimitiveType.Cube, new Vector3(0f, 0.14f, -4.0f), new Vector3(8.4f, 0.48f, 0.42f), mFrame, carrom.transform);
            MakeProp("RailE", PrimitiveType.Cube, new Vector3(4.0f, 0.14f, 0f), new Vector3(0.42f, 0.48f, 7.6f), mFrame, carrom.transform);
            MakeProp("RailW", PrimitiveType.Cube, new Vector3(-4.0f, 0.14f, 0f), new Vector3(0.42f, 0.48f, 7.6f), mFrame, carrom.transform);
            foreach (var p in new[] { new Vector3(-3.35f, 0.01f, -3.35f), new Vector3(3.35f, 0.01f, -3.35f), new Vector3(-3.35f, 0.01f, 3.35f), new Vector3(3.35f, 0.01f, 3.35f) })
                MakeProp("Pocket", PrimitiveType.Cylinder, p, new Vector3(0.84f, 0.01f, 0.84f), mPocket, carrom.transform);
            MakeProp("Queen", PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.80f, 0.08f, 0.80f), mQueen, carrom.transform);
            MakeProp("CoinW1", PrimitiveType.Cylinder, new Vector3(1.5f, 0.08f, 0.9f), new Vector3(0.76f, 0.08f, 0.76f), mWhite, carrom.transform);
            MakeProp("CoinW2", PrimitiveType.Cylinder, new Vector3(-1.3f, 0.08f, -1.6f), new Vector3(0.76f, 0.08f, 0.76f), mWhite, carrom.transform);
            MakeProp("CoinB1", PrimitiveType.Cylinder, new Vector3(-1.6f, 0.08f, 0.9f), new Vector3(0.76f, 0.08f, 0.76f), mBlack, carrom.transform);
            MakeProp("CoinB2", PrimitiveType.Cylinder, new Vector3(1.4f, 0.08f, -1.4f), new Vector3(0.76f, 0.08f, 0.76f), mBlack, carrom.transform);
            MakeProp("Striker", PrimitiveType.Cylinder, new Vector3(-0.6f, 0.1f, -2.5f), new Vector3(0.95f, 0.1f, 0.95f), mStriker, carrom.transform);

            // --- Right: 3D Tic-Tac-Toe Showcase ---
            var ttt = new GameObject("TicTacToeShowcase");
            ttt.transform.SetParent(world.transform, false);
            ttt.transform.position = new Vector3(6.4f, 0f, -0.2f);
            ttt.transform.rotation = Quaternion.Euler(0f, -16f, 0f);
            ttt.transform.localScale = Vector3.one * 0.78f;

            // Grid layout: 1 = X (red), 2 = O (blue)
            int[,] grid = { { 1, 2, 1 }, { 2, 1, 2 }, { 0, 2, 1 } };
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    float x = (c - 1) * 1.95f;
                    float z = (1 - r) * 1.95f;
                    var tileMat = ((r + c) % 2 == 0) ? mBoard : mTttTile;
                    MakeProp($"Tile_{r}_{c}", PrimitiveType.Cube, new Vector3(x, 0.05f, z), new Vector3(1.75f, 0.36f, 1.75f), tileMat, ttt.transform);

                    if (grid[r, c] == 1)
                    {
                        var bar1 = MakeProp($"X1_{r}_{c}", PrimitiveType.Cube, new Vector3(x, 0.36f, z), new Vector3(1.25f, 0.24f, 0.30f), mTttRed, ttt.transform);
                        bar1.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                        var bar2 = MakeProp($"X2_{r}_{c}", PrimitiveType.Cube, new Vector3(x, 0.36f, z), new Vector3(1.25f, 0.24f, 0.30f), mTttRed, ttt.transform);
                        bar2.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
                    }
                    else if (grid[r, c] == 2)
                    {
                        MakeProp($"OOuter_{r}_{c}", PrimitiveType.Cylinder, new Vector3(x, 0.32f, z), new Vector3(1.18f, 0.14f, 1.18f), mTttBlue, ttt.transform);
                        MakeProp($"OInner_{r}_{c}", PrimitiveType.Cylinder, new Vector3(x, 0.35f, z), new Vector3(0.62f, 0.14f, 0.62f), tileMat, ttt.transform);
                    }
                }
            }
        }

        private static GameDefinition GetOrCreateGameDef(
            string path, string id, string displayName, string sceneName,
            bool available, string soonLabel, bool solo, bool local2P, bool online, Color accent, string rules)
        {
            var def = AssetDatabase.LoadAssetAtPath<GameDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<GameDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }
            def.gameId = id;
            def.displayName = displayName;
            def.sceneName = sceneName;
            def.isAvailable = available;
            def.comingSoonLabel = soonLabel;
            def.supportsSolo = solo;
            def.supportsLocal2P = local2P;
            def.supportsOnline = online;
            def.accentColor = accent;
            def.howToPlayText = rules;
            EditorUtility.SetDirty(def);
            return def;
        }

        private static Material MakeMat(string path, Color color, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var baseMat = GraphicsSettings.currentRenderPipeline != null
                    ? GraphicsSettings.currentRenderPipeline.defaultMaterial
                    : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat = new Material(baseMat);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject MakeProp(string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            return go;
        }

        private static GameObject MakeClickableArea(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;
            return go;
        }

        private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color, bool sliced)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI MakeText(string name, Transform parent, string text, float fontSize, Color color, FontStyles style, Vector2 anchor, Vector2 size, float spacing)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.characterSpacing = spacing;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            SetRect(tmp.rectTransform, anchor, size);
            return tmp;
        }

        private static Button MakeCustomButton(string name, Transform parent, string label, Vector2 anchor, Vector2 size, Sprite normal, Sprite hovered, Sprite pressed, float fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetRect(rt, anchor, size);

            var img = go.AddComponent<Image>();
            img.sprite = normal;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 128f / Mathf.Max(size.y, 1f);
            img.color = Color.white;

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = hovered,
                selectedSprite = hovered,
                pressedSprite = pressed,
                disabledSprite = normal
            };

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(go.transform, false);
            var tmp = lblGo.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = fontSize;
            tmp.color = Palette.UiTextLight;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 1.5f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            var lrt = tmp.rectTransform;
            Stretch(lrt);
            lrt.anchoredPosition = new Vector2(0f, -5.5f * (size.y / 128f));
            return btn;
        }

        private static TMP_InputField MakeInputField(string name, Transform parent, string placeholderText, Vector2 anchor, Vector2 size, Sprite bgSprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SetRect(go.AddComponent<RectTransform>(), anchor, size);
            var img = go.AddComponent<Image>();
            img.sprite = bgSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2.6f;
            img.color = Color.white;

            var ta = new GameObject("Text Area");
            ta.transform.SetParent(go.transform, false);
            var taRt = ta.AddComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(18f, 6f);
            taRt.offsetMax = new Vector2(-18f, -6f);

            var ph = MakeText("Placeholder", ta.transform, placeholderText, 20f, Palette.UiTextMuted, FontStyles.Italic, Vector2.zero, Vector2.zero, 1f);
            Stretch(ph.rectTransform);
            var txt = MakeText("Text", ta.transform, "", 24f, Palette.UiTextLight, FontStyles.Bold, Vector2.zero, Vector2.zero, 2f);
            Stretch(txt.rectTransform);

            var input = go.AddComponent<TMP_InputField>();
            input.textViewport = taRt;
            input.textComponent = txt;
            input.placeholder = ph;
            input.characterLimit = 10;
            return input;
        }

        private static Sprite MakeRoundedSprite(string assetPath, int size, int radius, int borderWidth, Color bg, Color border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x - (size - radius) + 0.5f));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y - (size - radius) + 0.5f));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerA = Mathf.Clamp01(radius - d + 0.5f);
                    float borderT = Mathf.Clamp01((d - (radius - borderWidth)) + 0.5f);
                    var c = Color.Lerp(bg, border, borderT);
                    c.a *= outerA;
                    px[y * size + x] = c;
                }
            }
            return SaveSprite(assetPath, tex, px, radius);
        }

        private static Sprite MakeRoundedOutlineSprite(string assetPath, int size, int radius, int thickness, Color border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x - (size - radius) + 0.5f));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y - (size - radius) + 0.5f));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float outer = Mathf.Clamp01(radius - d + 0.5f);
                    float inner = Mathf.Clamp01(d - (radius - thickness) + 0.5f);
                    var c = border;
                    c.a = outer * inner;
                    px[y * size + x] = c;
                }
            }
            return SaveSprite(assetPath, tex, px, radius);
        }

        private static Sprite SaveSprite(string assetPath, Texture2D tex, Color32[] px, int radius)
        {
            tex.SetPixels32(px);
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteBorder = new Vector4(radius, radius, radius, radius);
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void SetRect(RectTransform rt, Vector2 anchor, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void EnsureDir(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }
    }
}
