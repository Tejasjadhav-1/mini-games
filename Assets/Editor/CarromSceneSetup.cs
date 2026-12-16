using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Carrom.Editor
{
    public static class CarromSceneSetup
    {
        public static string BuildScene()
        {
            EnsureDir("Assets/Scenes");
            EnsureDir("Assets/Materials");
            EnsureDir("Assets/Settings");

            if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                TMP_PackageResourceImporter.ImportResources(true, false, false);
            }

            // Highest quality tier for desktop
            if (QualitySettings.names.Length > 0)
            {
                QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Materials from active URP defaultMaterial
            var baseMat = GraphicsSettings.currentRenderPipeline != null
                ? GraphicsSettings.currentRenderPipeline.defaultMaterial
                : new Material(Shader.Find("Universal Render Pipeline/Lit"));

            Material MakeMat(string name, Color col, float smoothness = 0.25f, float metallic = 0f)
            {
                string path = $"Assets/Materials/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(baseMat);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.color = col;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                EditorUtility.SetDirty(mat);
                return mat;
            }

            var matTable = MakeMat("Mat_TableCloth", Palette.TableCloth, 0.1f);
            var matBoard = MakeMat("Mat_BoardWood", Palette.BoardWood, 0.28f);
            var matFrame = MakeMat("Mat_FrameWood", Palette.FrameWood, 0.35f);
            var matPocket = MakeMat("Mat_PocketDark", Palette.PocketDark, 0.05f);
            var matInlay = MakeMat("Mat_InlayLine", Palette.InlayLine, 0.2f);
            var matWhite = MakeMat("Mat_CoinWhite", Palette.CoinWhite, 0.45f);
            var matBlack = MakeMat("Mat_CoinBlack", Palette.CoinBlack, 0.45f);
            var matQueen = MakeMat("Mat_QueenRed", Palette.QueenRed, 0.45f);
            var matStriker = MakeMat("Mat_StrikerGold", Palette.StrikerGold, 0.55f, 0.15f);
            var matStrikerInner = MakeMat("Mat_StrikerInner", Palette.StrikerInner, 0.4f);

            var physMat = new PhysicsMaterial("CarromSlide")
            {
                dynamicFriction = 0.02f,
                staticFriction = 0.02f,
                bounciness = 0.86f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };
            AssetDatabase.CreateAsset(physMat, "Assets/Settings/CarromSlide.physicMaterial");

            // Lighting
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor = Palette.AmbientGround;
            RenderSettings.skybox = null;

            var keyGo = new GameObject("ParlorKeyLight");
            var keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = Palette.KeyLightColor;
            keyLight.intensity = 1.25f;
            keyLight.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            // Global Volume
            var volGo = new GameObject("GlobalVolume");
            var volume = volGo.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, "Assets/Settings/CarromVolumeProfile.asset");

            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.28f);
            bloom.threshold.Override(1.1f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.22f);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.saturation.Override(8f);
            colorAdj.contrast.Override(5f);

            volume.sharedProfile = profile;
            EditorUtility.SetDirty(profile);

            // Camera + Cinemachine
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.PocketDark;
            cam.fieldOfView = 46f;
            var uacd = camGo.AddComponent<UniversalAdditionalCameraData>();
            uacd.renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();
            camGo.AddComponent<CinemachineImpulseListener>();

            var rigGo = new GameObject("CarromCameraRig");
            var rig = rigGo.AddComponent<CarromCameraRig>();
            var imp = rigGo.AddComponent<CinemachineImpulseSource>();
            imp.ImpulseDefinition.ImpulseDuration = 0.18f;

            var pivotGo = new GameObject("OrbitPivot");
            pivotGo.transform.SetParent(rigGo.transform, false);
            rig.orbitPivot = pivotGo.transform;

            var titleCamGo = new GameObject("TitleCam");
            titleCamGo.transform.SetParent(pivotGo.transform, false);
            titleCamGo.transform.position = new Vector3(0f, 5.6f, -7.2f);
            titleCamGo.transform.LookAt(Vector3.zero);
            var titleCam = titleCamGo.AddComponent<CinemachineCamera>();
            titleCam.Priority = 20;
            titleCam.Lens.FieldOfView = 46f;
            rig.titleCam = titleCam;

            var playCamGo = new GameObject("PlayCam");
            playCamGo.transform.SetParent(rigGo.transform, false);
            playCamGo.transform.position = new Vector3(0f, 9.6f, -4.4f);
            playCamGo.transform.LookAt(new Vector3(0f, 0f, -0.15f));
            var playCam = playCamGo.AddComponent<CinemachineCamera>();
            playCam.Priority = 5;
            playCam.Lens.FieldOfView = 46f;
            rig.playCam = playCam;

            // Parlor Table & Carrom Board
            var boardRoot = new GameObject("CarromBoard");

            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "ParlorTable";
            table.transform.SetParent(boardRoot.transform, false);
            table.transform.position = new Vector3(0f, -0.30f, 0f);
            table.transform.localScale = new Vector3(22f, 0.2f, 22f);
            table.GetComponent<Renderer>().sharedMaterial = matTable;

            var surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
            surface.name = "BoardSurface";
            surface.transform.SetParent(boardRoot.transform, false);
            surface.transform.position = new Vector3(0f, -0.10f, 0f);
            surface.transform.localScale = new Vector3(8.0f, 0.2f, 8.0f);
            surface.GetComponent<Renderer>().sharedMaterial = matBoard;
            surface.GetComponent<Collider>().sharedMaterial = physMat;

            // 4 Rosewood Frame Rails
            CreateRail("RailNorth", new Vector3(0f, 0.12f, 4.22f), new Vector3(8.88f, 0.44f, 0.44f), boardRoot.transform, matFrame, physMat);
            CreateRail("RailSouth", new Vector3(0f, 0.12f, -4.22f), new Vector3(8.88f, 0.44f, 0.44f), boardRoot.transform, matFrame, physMat);
            CreateRail("RailEast", new Vector3(4.22f, 0.12f, 0f), new Vector3(0.44f, 0.44f, 8.0f), boardRoot.transform, matFrame, physMat);
            CreateRail("RailWest", new Vector3(-4.22f, 0.12f, 0f), new Vector3(0.44f, 0.44f, 8.0f), boardRoot.transform, matFrame, physMat);

            // 4 Corner Pockets
            Vector3[] pockets =
            {
                new Vector3(-3.55f, 0.004f, -3.55f),
                new Vector3( 3.55f, 0.004f, -3.55f),
                new Vector3(-3.55f, 0.004f,  3.55f),
                new Vector3( 3.55f, 0.004f,  3.55f)
            };
            for (int i = 0; i < pockets.Length; i++)
            {
                var pGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pGo.name = $"Pocket_{i}";
                pGo.transform.SetParent(boardRoot.transform, false);
                pGo.transform.position = pockets[i];
                pGo.transform.localScale = new Vector3(0.84f, 0.005f, 0.84f);
                pGo.GetComponent<Renderer>().sharedMaterial = matPocket;
                Object.DestroyImmediate(pGo.GetComponent<Collider>());

                var trig = pGo.AddComponent<SphereCollider>();
                trig.isTrigger = true;
                trig.radius = 0.50f;
                pGo.AddComponent<CarromPocketTrigger>();
            }

            // Board Inlays (Center circle, 4 baselines, 8 end circles)
            CreateRing("CenterOuterRing", Vector3.zero, 0.96f, 0.035f, boardRoot.transform, matInlay);
            CreateRing("CenterInnerRing", Vector3.zero, 0.25f, 0.028f, boardRoot.transform, matQueen);

            float[] bz = { -2.75f, 2.75f };
            foreach (float z in bz)
            {
                CreateLineStrip($"BaselineZ_{z}", new Vector3(-2.05f, 0.004f, z), new Vector3(2.05f, 0.004f, z), 0.03f, boardRoot.transform, matInlay);
                CreateDisc($"BaselineEndL_{z}", new Vector3(-2.05f, 0.004f, z), 0.22f, boardRoot.transform, matQueen);
                CreateDisc($"BaselineEndR_{z}", new Vector3(2.05f, 0.004f, z), 0.22f, boardRoot.transform, matQueen);
            }
            foreach (float x in bz)
            {
                CreateLineStrip($"BaselineX_{x}", new Vector3(x, 0.004f, -2.05f), new Vector3(x, 0.004f, 2.05f), 0.03f, boardRoot.transform, matInlay);
                CreateDisc($"BaselineEndB_{x}", new Vector3(x, 0.004f, -2.05f), 0.22f, boardRoot.transform, matQueen);
                CreateDisc($"BaselineEndT_{x}", new Vector3(x, 0.004f, 2.05f), 0.22f, boardRoot.transform, matQueen);
            }

            // NetworkManager (NGO + UnityTransport)
            var netRoot = new GameObject("NetworkManager");
            var netMgr = netRoot.AddComponent<NetworkManager>();
            var transport = netRoot.AddComponent<UnityTransport>();
            netMgr.NetworkConfig = new NetworkConfig { NetworkTransport = transport };

            // Managers
            var mgrGo = new GameObject("GameManagers");
            mgrGo.AddComponent<NetworkObject>();
            mgrGo.AddComponent<AudioSynth>();
            mgrGo.AddComponent<CarromVfx>();
            mgrGo.AddComponent<CarromLiveBootstrap>();
            mgrGo.AddComponent<CarromSessionController>();
            mgrGo.AddComponent<CarromNetworkGame>();
            var loop = mgrGo.AddComponent<CarromGameLoop>();

            // Aim Line
            var aimGo = new GameObject("AimLine");
            aimGo.transform.SetParent(mgrGo.transform, false);
            var lr = aimGo.AddComponent<LineRenderer>();
            lr.startWidth = 0.06f;
            lr.endWidth = 0.02f;
            lr.material = matStriker;
            lr.enabled = false;
            loop.aimLine = lr;

            // Striker Ring indicator
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGo.name = "StrikerIndicatorRing";
            ringGo.transform.SetParent(mgrGo.transform, false);
            ringGo.transform.localScale = new Vector3(0.68f, 0.006f, 0.68f);
            ringGo.GetComponent<Renderer>().sharedMaterial = MakeMat("Mat_StrikerRing", Palette.StrikerGold, 0.2f);
            Object.DestroyImmediate(ringGo.GetComponent<Collider>());
            loop.strikerRing = ringGo.transform;

            // Spawn 19 Coins (1 Queen + 9 White + 9 Black)
            var piecesRoot = new GameObject("CarromPieces");
            loop.coins = new List<CarromPiece>();

            var queen = CreatePiece("Queen", PieceType.Queen, new Vector3(0f, 0.06f, 0f), 0.44f, 0.11f, 1.0f, matQueen, physMat, piecesRoot.transform);
            loop.coins.Add(queen);

            int whiteCount = 0;
            int blackCount = 0;

            // Inner ring: 6 coins
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * 0.46f, 0.06f, Mathf.Sin(angle) * 0.46f);
                bool isWhite = i % 2 == 0;
                var type = isWhite ? PieceType.White : PieceType.Black;
                if (isWhite) whiteCount++; else blackCount++;
                var coin = CreatePiece($"Coin_{(isWhite ? "W" : "B")}_{i}", type, pos, 0.44f, 0.11f, 1.0f, isWhite ? matWhite : matBlack, physMat, piecesRoot.transform);
                loop.coins.Add(coin);
            }

            // Outer ring: 12 coins (6 White, 6 Black)
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * 0.91f, 0.06f, Mathf.Sin(angle) * 0.91f);
                bool isWhite = (whiteCount < 9) && (i % 2 == 0 || blackCount >= 9);
                var type = isWhite ? PieceType.White : PieceType.Black;
                if (isWhite) whiteCount++; else blackCount++;
                var coin = CreatePiece($"Coin_{(isWhite ? "W" : "B")}_O{i}", type, pos, 0.44f, 0.11f, 1.0f, isWhite ? matWhite : matBlack, physMat, piecesRoot.transform);
                loop.coins.Add(coin);
            }

            // Striker
            var striker = CreatePiece("Striker", PieceType.Striker, new Vector3(0f, 0.07f, -2.75f), 0.56f, 0.13f, 2.4f, matStriker, physMat, piecesRoot.transform);
            var strikerCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            strikerCap.name = "StrikerInnerRing";
            strikerCap.transform.SetParent(striker.transform, false);
            strikerCap.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            strikerCap.transform.localScale = new Vector3(0.55f, 0.12f, 0.55f);
            strikerCap.GetComponent<Renderer>().sharedMaterial = matStrikerInner;
            Object.DestroyImmediate(strikerCap.GetComponent<Collider>());
            loop.striker = striker;

            // UI Shell
            BuildShellUI(mgrGo, cam);

            string scenePath = "Assets/Scenes/Carrom.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            AssetDatabase.SaveAssets();
            return scenePath;
        }

        private static void EnsureDir(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }

        private static void CreateRail(string name, Vector3 pos, Vector3 scale, Transform parent, Material mat, PhysicsMaterial phys)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Collider>().sharedMaterial = phys;
        }

        private static void CreateRing(string name, Vector3 center, float radius, float width, Transform parent, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sharedMaterial = mat;
            const int segs = 48;
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float a = i * 2f * Mathf.PI / segs;
                lr.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0.005f, Mathf.Sin(a) * radius));
            }
        }

        private static void CreateLineStrip(string name, Vector3 a, Vector3 b, float width, Transform parent, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sharedMaterial = mat;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
        }

        private static void CreateDisc(string name, Vector3 pos, float radius, Transform parent, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(radius * 2f, 0.002f, radius * 2f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static CarromPiece CreatePiece(string name, PieceType type, Vector3 pos, float diameter, float height, float mass, Material mat, PhysicsMaterial phys, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = mat;

            Object.DestroyImmediate(go.GetComponent<Collider>());
            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.5f;
            col.sharedMaterial = phys;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 1.65f;
            rb.angularDamping = 2.0f;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            var piece = go.AddComponent<CarromPiece>();
            piece.pieceType = type;

            go.AddComponent<NetworkObject>();
            var nt = go.AddComponent<NetworkTransform>();
            nt.SyncScaleX = false;
            nt.SyncScaleY = false;
            nt.SyncScaleZ = false;
            return piece;
        }

        private static void BuildShellUI(GameObject mgrGo, Camera mainCam)
        {
            var evGo = new GameObject("EventSystem");
            evGo.AddComponent<EventSystem>();
            evGo.AddComponent<InputSystemUIInputModule>();

            var canvasGo = new GameObject("CarromCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = mainCam;
            canvas.planeDistance = 1.2f;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var shell = mgrGo.AddComponent<CarromShellUI>();

            // Title Panel
            var titlePanel = CreatePanel("TitlePanel", canvasGo.transform, new Color(0f, 0f, 0f, 0f));
            var titleTmp = CreateText("TitleText", titlePanel.transform, "CARROM", 110, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(titleTmp.rectTransform, new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), new Vector2(700f, 140f));

            var playBtn = CreateButton("PlayButton", titlePanel.transform, "PLAY SOLO (VS AI)", new Vector2(0.5f, 0.52f), new Vector2(300f, 58f));
            var hostBtn = CreateButton("HostOnlineButton", titlePanel.transform, "HOST ONLINE", new Vector2(0.5f, 0.42f), new Vector2(300f, 58f));

            var codeInput = CreateInputField("JoinCodeInput", titlePanel.transform, "ENTER ROOM CODE", new Vector2(0.43f, 0.32f), new Vector2(210f, 52f));
            var joinBtn = CreateButton("JoinOnlineButton", titlePanel.transform, "JOIN", new Vector2(0.58f, 0.32f), new Vector2(120f, 52f));

            var sessionTxt = CreateText("SessionStatusText", titlePanel.transform, "", 22, Palette.UiTextLight, FontStyles.Normal);
            SetAnchors(sessionTxt.rectTransform, new Vector2(0.5f, 0.22f), new Vector2(0.5f, 0.22f), new Vector2(680f, 44f));

            var promptTmp = CreateText("PromptText", titlePanel.transform, "CHOOSE SOLO OR ONLINE MATCH", 24, Palette.UiTextMuted, FontStyles.Normal);
            SetAnchors(promptTmp.rectTransform, new Vector2(0.5f, 0.14f), new Vector2(0.5f, 0.14f), new Vector2(600f, 44f));

            shell.titlePanel = titlePanel;
            shell.titlePromptText = promptTmp;
            shell.joinCodeInput = codeInput;
            shell.sessionStatusText = sessionTxt;

            // HUD Panel
            var hudPanel = CreatePanel("HudPanel", canvasGo.transform, new Color(0f, 0f, 0f, 0f));
            var topBar = CreatePanel("TopBar", hudPanel.transform, Palette.UiPanelBg);
            SetAnchors(topBar.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(960f, 76f), new Vector2(0f, -54f));

            var whiteTxt = CreateText("WhiteCount", topBar.transform, "WHITE  0/9", 26, Palette.CoinWhite, FontStyles.Bold);
            SetAnchors(whiteTxt.rectTransform, new Vector2(0.16f, 0.5f), new Vector2(0.16f, 0.5f), new Vector2(220f, 44f));

            var queenTxt = CreateText("QueenStatus", topBar.transform, "QUEEN: ON BOARD", 22, Palette.QueenRed, FontStyles.Bold);
            SetAnchors(queenTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(280f, 44f));

            var blackTxt = CreateText("BlackCount", topBar.transform, "BLACK  0/9", 26, Palette.UiTextLight, FontStyles.Bold);
            SetAnchors(blackTxt.rectTransform, new Vector2(0.84f, 0.5f), new Vector2(0.84f, 0.5f), new Vector2(220f, 44f));

            var bannerTxt = CreateText("TurnBanner", hudPanel.transform, "YOUR TURN — DRAG BACK TO SHOOT", 26, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(bannerTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(720f, 44f), new Vector2(0f, -118f));

            var pauseBtn = CreateButton("PauseButton", hudPanel.transform, "PAUSE", new Vector2(0.94f, 0.94f), new Vector2(130f, 48f));
            var roomCodeHud = CreateText("RoomCodeHud", hudPanel.transform, "", 22, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(roomCodeHud.rectTransform, new Vector2(0.08f, 0.94f), new Vector2(0.08f, 0.94f), new Vector2(240f, 44f));

            var baseSlider = CreateSlider("BaselineSlider", hudPanel.transform, new Vector2(0.5f, 0.06f), new Vector2(520f, 36f));

            shell.hudPanel = hudPanel;
            shell.roomCodeHudText = roomCodeHud;
            shell.whiteCountText = whiteTxt;
            shell.blackCountText = blackTxt;
            shell.queenStatusText = queenTxt;
            shell.turnBannerText = bannerTxt;
            shell.baselineSlider = baseSlider;

            // Pause Panel
            var pausePanel = CreatePanel("PausePanel", canvasGo.transform, Palette.UiScrim);
            var pauseTitle = CreateText("PauseTitle", pausePanel.transform, "PAUSED", 64, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(pauseTitle.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.68f), new Vector2(400f, 90f));
            var resumeBtn = CreateButton("ResumeBtn", pausePanel.transform, "RESUME", new Vector2(0.5f, 0.52f), new Vector2(240f, 58f));
            var settingsBtn = CreateButton("SettingsBtn", pausePanel.transform, "SETTINGS", new Vector2(0.5f, 0.42f), new Vector2(240f, 58f));
            var restartPauseBtn = CreateButton("RestartPauseBtn", pausePanel.transform, "RESTART", new Vector2(0.5f, 0.32f), new Vector2(240f, 58f));
            shell.pausePanel = pausePanel;

            // Settings Panel
            var settingsPanel = CreatePanel("SettingsPanel", canvasGo.transform, Palette.UiScrim);
            var setTitle = CreateText("SettingsTitle", settingsPanel.transform, "AUDIO", 56, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(setTitle.rectTransform, new Vector2(0.5f, 0.70f), new Vector2(0.5f, 0.70f), new Vector2(400f, 80f));
            var musLbl = CreateText("MusicLabel", settingsPanel.transform, "MUSIC", 26, Palette.UiTextLight, FontStyles.Bold);
            SetAnchors(musLbl.rectTransform, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), new Vector2(300f, 36f));
            var musSlider = CreateSlider("MusicSlider", settingsPanel.transform, new Vector2(0.5f, 0.52f), new Vector2(380f, 34f));
            var sfxLbl = CreateText("SfxLabel", settingsPanel.transform, "SFX", 26, Palette.UiTextLight, FontStyles.Bold);
            SetAnchors(sfxLbl.rectTransform, new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.44f), new Vector2(300f, 36f));
            var sfxSlider = CreateSlider("SfxSlider", settingsPanel.transform, new Vector2(0.5f, 0.38f), new Vector2(380f, 34f));
            var backBtn = CreateButton("BackBtn", settingsPanel.transform, "BACK", new Vector2(0.5f, 0.25f), new Vector2(220f, 56f));
            shell.settingsPanel = settingsPanel;
            shell.musicSlider = musSlider;
            shell.sfxSlider = sfxSlider;

            // Ended Panel
            var endedPanel = CreatePanel("EndedPanel", canvasGo.transform, Palette.UiScrim);
            var endBanner = CreatePanel("EndBannerCard", endedPanel.transform, Palette.UiPanelBg);
            var endRect = endBanner.GetComponent<RectTransform>();
            SetAnchors(endRect, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(640f, 320f));
            var endTitle = CreateText("EndTitle", endBanner.transform, "VICTORY", 72, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(endTitle.rectTransform, new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), new Vector2(560f, 90f));
            var endStats = CreateText("EndStats", endBanner.transform, "", 26, Palette.UiTextLight, FontStyles.Normal);
            SetAnchors(endStats.rectTransform, new Vector2(0.5f, 0.40f), new Vector2(0.5f, 0.40f), new Vector2(580f, 90f));
            var restartEndBtn = CreateButton("PlayAgainBtn", endBanner.transform, "PLAY AGAIN", new Vector2(0.5f, 0.16f), new Vector2(260f, 60f));
            shell.endedPanel = endedPanel;
            shell.endTitleText = endTitle;
            shell.endStatsText = endStats;
            shell.endBannerRect = endRect;

            // Fade Overlay
            var fadeGo = CreatePanel("FadeOverlay", canvasGo.transform, Palette.PocketDark);
            var cg = fadeGo.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            shell.fadeOverlay = cg;

            // Wire persistent button listeners
            UnityEditor.Events.UnityEventTools.AddPersistentListener(playBtn.onClick, shell.OnPlayPressed);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(hostBtn.onClick, shell.OnHostOnlinePressed);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(joinBtn.onClick, shell.OnJoinOnlinePressed);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(pauseBtn.onClick, shell.OnPausePressed);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(resumeBtn.onClick, shell.OnResumePressed);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(settingsBtn.onClick, shell.OnOpenSettings);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(restartPauseBtn.onClick, shell.OnRestartPressed);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(backBtn.onClick, shell.OnCloseSettings);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(restartEndBtn.onClick, shell.OnRestartPressed);
        }

        private static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = color.a > 0.01f;
            return go;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, Color color, FontStyles style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(string name, Transform parent, string label, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, anchor, anchor, size);
            var img = go.AddComponent<Image>();
            img.color = Palette.UiButtonBg;
            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Palette.UiButtonBg;
            colors.highlightedColor = Palette.FrameWood;
            colors.pressedColor = Palette.UiAccent;
            btn.colors = colors;

            var txt = CreateText("Label", go.transform, label, 24, Palette.UiTextLight, FontStyles.Bold);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            return btn;
        }

        private static Slider CreateSlider(string name, Transform parent, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, anchor, anchor, size);

            var bg = new GameObject("Background");
            bg.transform.SetParent(go.transform, false);
            var bgRt = bg.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.3f);
            bgRt.anchorMax = new Vector2(1f, 0.7f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bg.AddComponent<Image>().color = Palette.UiButtonBg;

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(go.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.3f);
            faRt.anchorMax = new Vector2(1f, 0.7f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fRt = fill.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            fill.AddComponent<Image>().color = Palette.UiAccent;

            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(go.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(10f, 0f);
            haRt.offsetMax = new Vector2(-10f, 0f);

            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(26f, 26f);
            handle.AddComponent<Image>().color = Palette.UiTextLight;

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.5f;
            return slider;
        }

        private static TMP_InputField CreateInputField(string name, Transform parent, string placeholderText, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, anchor, anchor, size);
            go.AddComponent<Image>().color = Palette.UiPanelBg;

            var textArea = new GameObject("Text Area");
            textArea.transform.SetParent(go.transform, false);
            var taRt = textArea.AddComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(12f, 4f);
            taRt.offsetMax = new Vector2(-12f, -4f);

            var ph = CreateText("Placeholder", textArea.transform, placeholderText, 20, Palette.UiTextMuted, FontStyles.Italic);
            ph.rectTransform.anchorMin = Vector2.zero;
            ph.rectTransform.anchorMax = Vector2.one;
            ph.rectTransform.offsetMin = Vector2.zero;
            ph.rectTransform.offsetMax = Vector2.zero;

            var txt = CreateText("Text", textArea.transform, "", 22, Palette.UiTextLight, FontStyles.Bold);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            var input = go.AddComponent<TMP_InputField>();
            input.textViewport = taRt;
            input.textComponent = txt;
            input.placeholder = ph;
            input.characterLimit = 10;
            return input;
        }

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max, Vector2 size, Vector2? offset = null)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.sizeDelta = size;
            rt.anchoredPosition = offset ?? Vector2.zero;
        }
    }
}
