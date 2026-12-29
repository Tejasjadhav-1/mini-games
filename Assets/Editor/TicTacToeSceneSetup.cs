using System.Collections.Generic;
using System.IO;
using GameHub;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TicTacToe.Editor
{
    /// <summary>
    /// Builds the standalone TicTacToe scene, swappable placeholder piece/tile prefabs,
    /// materials, modular networking root, and UI, and registers it in Build Settings.
    /// Completely independent of Carrom scripts.
    /// </summary>
    public static class TicTacToeSceneSetup
    {
        private const string MatDir = "Assets/Materials/TicTacToe";
        private const string PrefabDir = "Assets/Prefabs/TicTacToe";
        private const string ScenePath = "Assets/Scenes/TicTacToe.unity";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

        private static readonly Color BgBlue = new Color(0.082f, 0.212f, 0.345f, 1f);
        private static readonly Color TrayBlue = new Color(0.145f, 0.333f, 0.510f, 1f);
        private static readonly Color TileCream = new Color(0.890f, 0.800f, 0.640f, 1f);
        private static readonly Color CrossRed = new Color(0.86f, 0.23f, 0.23f, 1f);
        private static readonly Color RingBlue = new Color(0.20f, 0.56f, 0.90f, 1f);
        private static readonly Color Gold = new Color(0.95f, 0.70f, 0.21f, 1f);
        private static readonly Color Cream = new Color(0.96f, 0.92f, 0.83f, 1f);

        [MenuItem("TicTacToe/Build Scene & Prefabs")]
        public static void BuildAll()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("Exit Play Mode before building TicTacToe scene.");
                return;
            }

            EnsureDir(MatDir);
            EnsureDir(PrefabDir);

            // 1. Materials
            var matTray = MakeMat($"{MatDir}/Mat_TTT_Tray.mat", TrayBlue, 0.35f);
            var matTile = MakeMat($"{MatDir}/Mat_TTT_Tile.mat", TileCream, 0.25f);
            var matX = MakeMat($"{MatDir}/Mat_TTT_X.mat", CrossRed, 0.45f);
            var matO = MakeMat($"{MatDir}/Mat_TTT_O.mat", RingBlue, 0.45f);
            var matGold = MakeMat($"{MatDir}/Mat_TTT_Gold.mat", Gold, 0.65f);
            var matGhostX = MakeTransparentMat($"{MatDir}/Mat_TTT_GhostX.mat", new Color(CrossRed.r, CrossRed.g, CrossRed.b, 0.42f));
            var matGhostO = MakeTransparentMat($"{MatDir}/Mat_TTT_GhostO.mat", new Color(RingBlue.r, RingBlue.g, RingBlue.b, 0.42f));

            // 2. Swappable Placeholder Prefabs (replace ModelAnchor child later with Blender FBX!)
            var xPrefab = BuildPieceXPrefab($"{PrefabDir}/TTT_PieceX.prefab", matX);
            var oPrefab = BuildPieceOPrefab($"{PrefabDir}/TTT_PieceO.prefab", matO);
            var tilePrefab = BuildTilePrefab($"{PrefabDir}/TTT_Tile.prefab", matTile);

            // 3. New Scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgBlue;
            cam.fieldOfView = 42f;
            camGo.transform.position = new Vector3(0f, 8.2f, -2.5f);
            camGo.transform.LookAt(new Vector3(0f, 0f, -0.05f));
            camGo.AddComponent<AudioListener>();

            // Lighting
            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1.0f, 0.96f, 0.88f);
            key.intensity = 1.65f;
            key.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(52f, -28f, 0f);

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.55f, 0.78f, 1.0f);
            fill.intensity = 0.55f;
            fillGo.transform.rotation = Quaternion.Euler(35f, 145f, 0f);

            // Board Tray & 3x3 Tiles
            var boardRoot = new GameObject("TicTacToeBoard");
            var tray = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tray.name = "BoardTray";
            tray.transform.SetParent(boardRoot.transform, false);
            tray.transform.localPosition = new Vector3(0f, -0.18f, 0f);
            tray.transform.localScale = new Vector3(4.95f, 0.28f, 4.95f);
            tray.GetComponent<Renderer>().sharedMaterial = matTray;
            Object.DestroyImmediate(tray.GetComponent<Collider>());

            // Gold trim under tray
            var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trim.name = "BoardTrim";
            trim.transform.SetParent(boardRoot.transform, false);
            trim.transform.localPosition = new Vector3(0f, -0.26f, 0f);
            trim.transform.localScale = new Vector3(5.12f, 0.14f, 5.12f);
            trim.GetComponent<Renderer>().sharedMaterial = matGold;
            Object.DestroyImmediate(trim.GetComponent<Collider>());

            var winBeam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            winBeam.name = "WinBeam";
            winBeam.transform.SetParent(boardRoot.transform, false);
            winBeam.GetComponent<Renderer>().sharedMaterial = matGold;
            Object.DestroyImmediate(winBeam.GetComponent<Collider>());
            winBeam.SetActive(false);

            var cellList = new List<TicTacToeCell>(9);
            const float spacing = 1.48f;
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    int idx = row * 3 + col;
                    float x = (col - 1) * spacing;
                    float z = (1 - row) * spacing; // row 0 is top (+Z)
                    var tileGo = (GameObject)PrefabUtility.InstantiatePrefab(tilePrefab, boardRoot.transform);
                    tileGo.name = $"Tile_{idx}";
                    tileGo.transform.localPosition = new Vector3(x, 0f, z);
                    var cell = tileGo.GetComponent<TicTacToeCell>();
                    cell.cellIndex = idx;
                    EditorUtility.SetDirty(cell);
                    cellList.Add(cell);
                }
            }

            // Networking Root (NGO + UTP for Relay)
            var netRoot = new GameObject("NetworkRoot");
            var nm = netRoot.AddComponent<NetworkManager>();
            var transport = netRoot.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                TickRate = 30
            };

            // Managers
            var mgr = new GameObject("GameManagers");
            mgr.AddComponent<NetworkObject>();
            mgr.AddComponent<MultiplayerSessionService>();
            mgr.AddComponent<TicTacToeAudio>();
            mgr.AddComponent<TicTacToeNetworkGame>();
            var loop = mgr.AddComponent<TicTacToeGameLoop>();
            var ui = mgr.AddComponent<TicTacToeShellUI>();

            loop.cells = cellList;
            loop.pieceXPrefab = xPrefab;
            loop.pieceOPrefab = oPrefab;
            loop.winBeam = winBeam.transform;
            loop.ghostXMat = matGhostX;
            loop.ghostOMat = matGhostO;

            // EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Build UI Canvas
            BuildUI(ui);

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);
            UpdateMainMenuComingSoon();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[TicTacToeSceneSetup] Built TicTacToe.unity, prefabs, materials, and wired MainMenu/Build Settings.");
        }

        private static GameObject BuildPieceXPrefab(string path, Material mat)
        {
            var root = new GameObject("TTT_PieceX");
            var anchor = new GameObject("ModelAnchor");
            anchor.transform.SetParent(root.transform, false);

            var barA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            barA.name = "BarA";
            barA.transform.SetParent(anchor.transform, false);
            barA.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            barA.transform.localScale = new Vector3(0.95f, 0.22f, 0.24f);
            barA.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(barA.GetComponent<Collider>());

            var barB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            barB.name = "BarB";
            barB.transform.SetParent(anchor.transform, false);
            barB.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
            barB.transform.localScale = new Vector3(0.95f, 0.22f, 0.24f);
            barB.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(barB.GetComponent<Collider>());

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildPieceOPrefab(string path, Material mat)
        {
            var root = new GameObject("TTT_PieceO");
            var anchor = new GameObject("ModelAnchor");
            anchor.transform.SetParent(root.transform, false);

            // Clean 16-segment 3D torus ring placeholder
            const int segs = 16;
            const float radius = 0.34f;
            for (int i = 0; i < segs; i++)
            {
                float a = i * (2f * Mathf.PI / segs);
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"Seg_{i}";
                seg.transform.SetParent(anchor.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3(0.18f, 0.22f, 0.17f);
                seg.GetComponent<Renderer>().sharedMaterial = mat;
                Object.DestroyImmediate(seg.GetComponent<Collider>());
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildTilePrefab(string path, Material mat)
        {
            var root = new GameObject("TTT_Tile");
            var meshGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            meshGo.name = "TileMesh";
            meshGo.transform.SetParent(root.transform, false);
            meshGo.transform.localScale = new Vector3(1.30f, 0.16f, 1.30f);
            meshGo.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(meshGo.GetComponent<Collider>());

            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(1.34f, 0.24f, 1.34f);

            var anchor = new GameObject("PieceAnchor");
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = new Vector3(0f, 0.20f, 0f);

            var cell = root.AddComponent<TicTacToeCell>();
            cell.pieceAnchor = anchor.transform;
            cell.tileRenderer = meshGo.GetComponent<Renderer>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void BuildUI(TicTacToeShellUI ui)
        {
            Sprite cardSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CardPanel.png");
            Sprite roundSpr = LoadNamedSprite("Assets/UI/RoundedRect.png", "RoundedRect_0");
            Sprite circleSpr = LoadNamedSprite("Assets/UI/Circle.png", "Circle_0");
            Sprite btnNormal = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CustomButtons/Button_Normal.PNG");
            Sprite btnHover = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CustomButtons/Button_Hovered.PNG");
            Sprite btnPressed = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CustomButtons/Button_Pressed.PNG");
            ui.buttonNormalSprite = btnNormal;
            ui.buttonPressedSprite = btnPressed;

            var canvasGo = new GameObject("TicTacToeCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // --- HUD Panel ---
            var hud = MakeFullPanel("HudPanel", canvasGo.transform, Color.clear);
            ui.hudPanel = hud;

            // Room Code Pill (top-left)
            var roomPill = MakeCard("RoomCodePill", hud.transform, roundSpr, new Color(0.10f, 0.16f, 0.24f, 0.92f));
            SetRect(roomPill.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(215f, -64f), new Vector2(310f, 52f));
            ui.roomCodeText = MakeTmp("RoomCodeText", roomPill.transform, "", 20f, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(290f, 38f));
            roomPill.SetActive(false);
            ui.roomCodePill = roomPill;

            // Left Scoreboard Column
            var left = new GameObject("LeftScoreColumn", typeof(RectTransform));
            left.transform.SetParent(hud.transform, false);
            SetRect(left.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(225f, 0f), new Vector2(340f, 640f));

            BuildPlayerScoreCard("XCard", left.transform, new Vector2(0f, 195f), cardSpr, roundSpr, "X", CrossRed,
                out ui.xActiveHighlight, out ui.xScoreText, out ui.xStateText);
            BuildPlayerScoreCard("OCard", left.transform, new Vector2(0f, -15f), cardSpr, roundSpr, "O", RingBlue,
                out ui.oActiveHighlight, out ui.oScoreText, out ui.oStateText);

            var seriesCard = MakeCard("SeriesCard", left.transform, cardSpr, Color.white);
            SetRect(seriesCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -210f), new Vector2(332f, 174f));
            ui.roundText = MakeTmp("RoundText", seriesCard.transform, "ROUND 1", 22f, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.80f), new Vector2(290f, 34f));
            ui.roundText.fontStyle = FontStyles.Bold;
            ui.seriesGoalText = MakeTmp("SeriesGoalText", seriesCard.transform, "BEST OF 3 · FIRST TO 2", 14f, new Color(0.75f, 0.90f, 1f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.60f), new Vector2(296f, 24f));
            ui.drawScoreText = MakeTmp("DrawsText", seriesCard.transform, "DRAWS: 0", 19f, Cream, TextAlignmentOptions.Center, new Vector2(0.5f, 0.39f), new Vector2(290f, 28f));
            ui.streakText = MakeTmp("StreakText", seriesCard.transform, "STREAK: —", 17f, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.19f), new Vector2(290f, 26f));

            // Pause button (top-right)
            var pauseBtn = MakeButton("PauseButton", hud.transform, "II  PAUSE", btnNormal, btnHover, btnPressed, 19f,
                new Vector2(1f, 1f), new Vector2(-225f, -68f), new Vector2(220f, 62f));
            UnityEventTools.AddPersistentListener(pauseBtn.onClick, ui.OnPause);

            // Right Column (Turn + Timer + Controls)
            var right = new GameObject("RightControlColumn", typeof(RectTransform));
            right.transform.SetParent(hud.transform, false);
            SetRect(right.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-225f, -24f), new Vector2(340f, 620f));

            var turnCard = MakeCard("TurnCard", right.transform, cardSpr, Color.white);
            SetRect(turnCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 158f), new Vector2(332f, 218f));
            ui.turnTitleText = MakeTmp("TurnTitle", turnCard.transform, "X'S TURN", 28f, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.77f), new Vector2(300f, 44f));
            ui.turnTitleText.fontStyle = FontStyles.Bold;
            ui.turnTitleText.enableAutoSizing = true;
            ui.turnTitleText.fontSizeMin = 18f;
            ui.turnTitleText.fontSizeMax = 28f;

            ui.turnHintText = MakeTmp("TurnHint", turnCard.transform, "CLASSIC 3×3: Get three in a row!", 16f, Cream, TextAlignmentOptions.Center, new Vector2(0.5f, 0.48f), new Vector2(292f, 66f));
            ui.turnHintText.textWrappingMode = TextWrappingModes.Normal;

            var timerBox = new GameObject("TimerBox", typeof(RectTransform));
            timerBox.transform.SetParent(turnCard.transform, false);
            SetRect(timerBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.19f), Vector2.zero, new Vector2(280f, 42f));
            ui.timerContainer = timerBox;

            var tTrack = MakeCard("TimerTrack", timerBox.transform, roundSpr, new Color(0.14f, 0.09f, 0.06f, 1f));
            SetRect(tTrack.GetComponent<RectTransform>(), new Vector2(0.42f, 0.5f), Vector2.zero, new Vector2(216f, 18f));
            var tFill = new GameObject("TimerFill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            tFill.transform.SetParent(tTrack.transform, false);
            tFill.sprite = roundSpr;
            tFill.type = Image.Type.Filled;
            tFill.fillMethod = Image.FillMethod.Horizontal;
            tFill.color = Gold;
            Stretch(tFill.rectTransform);
            ui.timerFillImage = tFill;
            ui.timerText = MakeTmp("TimerText", timerBox.transform, "10s", 18f, Gold, TextAlignmentOptions.Right, new Vector2(0.90f, 0.5f), new Vector2(54f, 30f));

            // Controls Card (Rule Mode, Match Format, AI Difficulty, Timer Toggle)
            var ctrlCard = MakeCard("ControlsCard", right.transform, cardSpr, Color.white);
            SetRect(ctrlCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -152f), new Vector2(332f, 368f));
            MakeTmp("ModeLbl", ctrlCard.transform, "MATCH OPTIONS", 14f, Cream, TextAlignmentOptions.Center, new Vector2(0.5f, 0.92f), new Vector2(280f, 22f));

            ui.ruleClassicButton = MakeButton("ClassicBtn", ctrlCard.transform, "CLASSIC  3×3", btnNormal, btnHover, btnPressed, 16f,
                new Vector2(0.5f, 0.79f), Vector2.zero, new Vector2(282f, 48f));
            UnityEventTools.AddPersistentListener(ui.ruleClassicButton.onClick, ui.OnSelectClassic);

            ui.ruleInfiniteButton = MakeButton("InfiniteBtn", ctrlCard.transform, "INFINITE  (3-MARK)", btnNormal, btnHover, btnPressed, 15f,
                new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(282f, 48f));
            UnityEventTools.AddPersistentListener(ui.ruleInfiniteButton.onClick, ui.OnSelectInfinite);

            ui.seriesFormatButton = MakeButton("SeriesFormatBtn", ctrlCard.transform, "MATCH: BEST OF 3", btnNormal, btnHover, btnPressed, 15f,
                new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(282f, 48f));
            ui.seriesFormatLabel = ui.seriesFormatButton.GetComponentInChildren<TextMeshProUGUI>();
            UnityEventTools.AddPersistentListener(ui.seriesFormatButton.onClick, ui.OnCycleSeriesFormat);

            ui.difficultyButton = MakeButton("DifficultyBtn", ctrlCard.transform, "AI: UNBEATABLE", btnNormal, btnHover, btnPressed, 15f,
                new Vector2(0.5f, 0.28f), Vector2.zero, new Vector2(282f, 48f));
            ui.difficultyLabel = ui.difficultyButton.GetComponentInChildren<TextMeshProUGUI>();
            UnityEventTools.AddPersistentListener(ui.difficultyButton.onClick, ui.OnCycleDifficulty);

            ui.timerToggleButton = MakeButton("TimerToggleBtn", ctrlCard.transform, "TIMER: ON", btnNormal, btnHover, btnPressed, 15f,
                new Vector2(0.5f, 0.11f), Vector2.zero, new Vector2(282f, 48f));
            ui.timerToggleLabel = ui.timerToggleButton.GetComponentInChildren<TextMeshProUGUI>();
            UnityEventTools.AddPersistentListener(ui.timerToggleButton.onClick, ui.OnToggleTimer);

            // --- Pause Panel ---
            var pausePanel = MakeFullPanel("PausePanel", canvasGo.transform, new Color(0.03f, 0.08f, 0.14f, 0.78f));
            var pCard = MakeCard("PauseCard", pausePanel.transform, cardSpr, Color.white);
            SetRect(pCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 400f));
            MakeTmp("PauseTitle", pCard.transform, "PAUSED", 48f, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.80f), new Vector2(360f, 64f)).fontStyle = FontStyles.Bold;
            var resBtn = MakeButton("ResumeBtn", pCard.transform, "RESUME", btnNormal, btnHover, btnPressed, 21f, new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(268f, 68f));
            UnityEventTools.AddPersistentListener(resBtn.onClick, ui.OnResume);
            var remPBtn = MakeButton("RematchBtn", pCard.transform, "RESTART ROUND", btnNormal, btnHover, btnPressed, 19f, new Vector2(0.5f, 0.39f), Vector2.zero, new Vector2(268f, 68f));
            UnityEventTools.AddPersistentListener(remPBtn.onClick, ui.OnRematch);
            var quitPBtn = MakeButton("QuitBtn", pCard.transform, "QUIT TO MENU", btnNormal, btnHover, btnPressed, 20f, new Vector2(0.5f, 0.20f), Vector2.zero, new Vector2(268f, 68f));
            UnityEventTools.AddPersistentListener(quitPBtn.onClick, ui.OnQuitToMenu);
            pausePanel.SetActive(false);
            ui.pausePanel = pausePanel;

            // --- Ended Panel ---
            var endedPanel = MakeFullPanel("EndedPanel", canvasGo.transform, new Color(0.03f, 0.08f, 0.14f, 0.58f));
            var eCard = MakeCard("EndedCard", endedPanel.transform, cardSpr, Color.white);
            SetRect(eCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(600f, 350f));
            ui.endTitleText = MakeTmp("EndTitle", eCard.transform, "YOU WIN!", 52f, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.74f), new Vector2(540f, 72f));
            ui.endTitleText.fontStyle = FontStyles.Bold;
            ui.endTitleText.enableAutoSizing = true;
            ui.endTitleText.fontSizeMin = 28f;
            ui.endTitleText.fontSizeMax = 52f;
            ui.endStatsText = MakeTmp("EndStats", eCard.transform, "", 22f, Cream, TextAlignmentOptions.Center, new Vector2(0.5f, 0.46f), new Vector2(520f, 84f));
            ui.endStatsText.textWrappingMode = TextWrappingModes.Normal;
            var rematchBtn = MakeButton("RematchBtn", eCard.transform, "NEXT ROUND", btnNormal, btnHover, btnPressed, 18f, new Vector2(0.5f, 0.19f), new Vector2(-130f, 0f), new Vector2(236f, 68f));
            ui.endRematchButtonLabel = rematchBtn.GetComponentInChildren<TextMeshProUGUI>();
            UnityEventTools.AddPersistentListener(rematchBtn.onClick, ui.OnRematch);
            var quitEBtn = MakeButton("QuitBtn", eCard.transform, "QUIT", btnNormal, btnHover, btnPressed, 21f, new Vector2(0.5f, 0.19f), new Vector2(130f, 0f), new Vector2(236f, 68f));
            UnityEventTools.AddPersistentListener(quitEBtn.onClick, ui.OnQuitToMenu);
            endedPanel.SetActive(false);
            ui.endedPanel = endedPanel;

            // --- Loading Panel ---
            var loadPanel = MakeFullPanel("LoadingPanel", canvasGo.transform, new Color(0.04f, 0.10f, 0.18f, 0.90f));
            var lCard = MakeCard("LoadingCard", loadPanel.transform, cardSpr, Color.white);
            SetRect(lCard.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 380f));
            ui.loadingTitleText = MakeTmp("LoadingTitle", lCard.transform, "CONNECTING...", 40f, Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 0.80f), new Vector2(520f, 60f));
            ui.loadingTitleText.fontStyle = FontStyles.Bold;

            var spinner = new GameObject("LoadingSpinner", typeof(RectTransform));
            spinner.transform.SetParent(lCard.transform, false);
            var spRt = spinner.GetComponent<RectTransform>();
            SetRect(spRt, new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(96f, 96f));
            Color[] dotColors = { CrossRed, RingBlue, Gold };
            for (int i = 0; i < 3; i++)
            {
                float a = i * (2f * Mathf.PI / 3f);
                var dot = new GameObject($"Dot_{i}", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                dot.transform.SetParent(spinner.transform, false);
                dot.sprite = circleSpr;
                dot.color = dotColors[i];
                SetRect(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(Mathf.Cos(a) * 30f, Mathf.Sin(a) * 30f), new Vector2(26f, 26f));
            }
            ui.loadingSpinner = spRt;
            ui.loadingStatusText = MakeTmp("LoadingStatus", lCard.transform, "Connecting to Unity Relay...", 20f, Cream, TextAlignmentOptions.Center, new Vector2(0.5f, 0.34f), new Vector2(500f, 70f));
            ui.loadingStatusText.textWrappingMode = TextWrappingModes.Normal;
            var backLoad = MakeButton("BackToMenuBtn", lCard.transform, "BACK TO MENU", btnNormal, btnHover, btnPressed, 19f, new Vector2(0.5f, 0.14f), Vector2.zero, new Vector2(280f, 66f));
            UnityEventTools.AddPersistentListener(backLoad.onClick, ui.OnQuitToMenu);
            loadPanel.SetActive(false);
            ui.loadingPanel = loadPanel;
        }

        private static void BuildPlayerScoreCard(
            string name,
            Transform parent,
            Vector2 pos,
            Sprite cardSpr,
            Sprite roundSpr,
            string symbol,
            Color symbolColor,
            out GameObject highlight,
            out TextMeshProUGUI scoreTmp,
            out TextMeshProUGUI stateTmp)
        {
            var card = MakeCard(name, parent, cardSpr, Color.white);
            SetRect(card.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, new Vector2(332f, 152f));

            var hl = new GameObject("ActiveHighlight", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            hl.transform.SetParent(card.transform, false);
            hl.sprite = roundSpr;
            hl.type = Image.Type.Sliced;
            hl.color = new Color(Gold.r, Gold.g, Gold.b, 0.24f);
            hl.raycastTarget = false;
            var hlRt = hl.rectTransform;
            hlRt.anchorMin = new Vector2(0.04f, 0.09f);
            hlRt.anchorMax = new Vector2(0.96f, 0.91f);
            hlRt.offsetMin = Vector2.zero;
            hlRt.offsetMax = Vector2.zero;
            highlight = hl.gameObject;

            var sym = MakeTmp("Symbol", card.transform, symbol, 60f, symbolColor, TextAlignmentOptions.Center, new Vector2(0.20f, 0.50f), new Vector2(84f, 84f));
            sym.fontStyle = FontStyles.Bold;

            var lbl = MakeTmp("Label", card.transform, $"PLAYER {symbol}", 21f, Cream, TextAlignmentOptions.Left, new Vector2(0.54f, 0.66f), new Vector2(148f, 34f));
            lbl.fontStyle = FontStyles.Bold;

            stateTmp = MakeTmp("State", card.transform, "WAITING", 15f, Gold, TextAlignmentOptions.Left, new Vector2(0.54f, 0.34f), new Vector2(148f, 26f));

            scoreTmp = MakeTmp("Score", card.transform, "0", 44f, Cream, TextAlignmentOptions.Right, new Vector2(0.84f, 0.50f), new Vector2(72f, 60f));
            scoreTmp.fontStyle = FontStyles.Bold;
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    found = true;
                    break;
                }
            }
            if (!found) scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void UpdateMainMenuComingSoon()
        {
            if (!File.Exists(MainMenuScenePath)) return;
            var mmScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            var pill = GameObject.Find("ComingSoonPill");
            if (pill != null)
            {
                pill.SetActive(false);
                EditorUtility.SetDirty(pill);
                EditorSceneManager.MarkSceneDirty(mmScene);
                EditorSceneManager.SaveScene(mmScene);
            }
        }

        private static GameObject MakeFullPanel(string name, Transform parent, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = bg;
            img.raycastTarget = bg.a > 0.01f;
            Stretch(go.GetComponent<RectTransform>());
            return go;
        }

        private static GameObject MakeCard(string name, Transform parent, Sprite sprite, Color tint)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = tint;
            img.raycastTarget = false;
            return go;
        }

        private static Button MakeButton(
            string name,
            Transform parent,
            string label,
            Sprite normal,
            Sprite hover,
            Sprite pressed,
            float fontSize,
            Vector2 anchor,
            Vector2 pos,
            Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            SetRect(go.GetComponent<RectTransform>(), anchor, pos, size);
            var img = go.GetComponent<Image>();
            img.sprite = normal;
            img.type = Image.Type.Sliced;
            img.color = Color.white;

            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = hover != null ? hover : normal,
                pressedSprite = pressed != null ? pressed : normal,
                selectedSprite = normal,
                disabledSprite = normal
            };

            var lbl = MakeTmp("Label", go.transform, label, fontSize, Cream, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), size);
            Stretch(lbl.rectTransform);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, -2.5f);
            lbl.fontStyle = FontStyles.Bold;
            return btn;
        }

        private static TextMeshProUGUI MakeTmp(
            string name,
            Transform parent,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions align,
            Vector2 anchor,
            Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            SetRect(go.GetComponent<RectTransform>(), anchor, Vector2.zero, size);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetRect(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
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

        private static Material MakeMat(string path, Color color, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakeTransparentMat(string path, Color color)
        {
            var mat = MakeMat(path, color, 0.2f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            mat.SetOverrideTag("RenderType", "Transparent");
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Sprite LoadNamedSprite(string path, string spriteName)
        {
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj is Sprite s && (string.IsNullOrEmpty(spriteName) || s.name == spriteName))
                    return s;
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
