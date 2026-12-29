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
            EnsureDir("Assets/UI");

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

            var roundedSprite = GetOrCreateRoundedSprite("Assets/UI/RoundedRect.png", 64, 16);
            var circleSprite = GetOrCreateCircleSprite("Assets/UI/Circle.png", 64);

            var shell = mgrGo.AddComponent<CarromShellUI>();

            // Title Panel (centered Parlor Card)
            var titlePanel = CreatePanel("TitlePanel", canvasGo.transform, new Color(0f, 0f, 0f, 0f));
            var titleCard = CreateCard("TitleCard", titlePanel.transform, Palette.UiPanelBg, roundedSprite, new Vector2(0.5f, 0.5f), new Vector2(540f, 600f), Palette.InlayLine);

            var titleTmp = CreateText("TitleText", titleCard.transform, "CARROM", 84, Palette.UiAccent, FontStyles.Bold);
            titleTmp.characterSpacing = 8f;
            SetAnchors(titleTmp.rectTransform, new Vector2(0.5f, 0.84f), new Vector2(0.5f, 0.84f), new Vector2(480f, 100f));

            var subTmp = CreateText("SubtitleText", titleCard.transform, "PARLOR TABLETOP  ·  3D", 18, Palette.UiTextMuted, FontStyles.Bold);
            subTmp.characterSpacing = 5f;
            SetAnchors(subTmp.rectTransform, new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.74f), new Vector2(440f, 30f));

            var divGo = CreatePanel("Divider", titleCard.transform, new Color(Palette.InlayLine.r, Palette.InlayLine.g, Palette.InlayLine.b, 0.5f));
            SetAnchors(divGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.67f), new Vector2(0.5f, 0.67f), new Vector2(400f, 2f));

            var playBtn = CreateButton("PlayButton", titleCard.transform, "PLAY SOLO (VS AI)", new Vector2(0.5f, 0.55f), new Vector2(360f, 60f), roundedSprite, isPrimary: true);
            var hostBtn = CreateButton("HostOnlineButton", titleCard.transform, "HOST ONLINE", new Vector2(0.5f, 0.42f), new Vector2(360f, 56f), roundedSprite, isPrimary: false);

            var codeInput = CreateInputField("JoinCodeInput", titleCard.transform, "ENTER ROOM CODE", new Vector2(0.38f, 0.29f), new Vector2(226f, 54f), roundedSprite);
            var joinBtn = CreateButton("JoinOnlineButton", titleCard.transform, "JOIN", new Vector2(0.73f, 0.29f), new Vector2(120f, 54f), roundedSprite, isPrimary: false);

            var sessionTxt = CreateText("SessionStatusText", titleCard.transform, "", 18, Palette.UiAccent, FontStyles.Normal);
            SetAnchors(sessionTxt.rectTransform, new Vector2(0.5f, 0.17f), new Vector2(0.5f, 0.17f), new Vector2(460f, 40f));

            var promptTmp = CreateText("PromptText", titleCard.transform, "CHOOSE SOLO OR ONLINE MATCH", 16, Palette.UiTextMuted, FontStyles.Normal);
            promptTmp.characterSpacing = 3f;
            SetAnchors(promptTmp.rectTransform, new Vector2(0.5f, 0.08f), new Vector2(0.5f, 0.08f), new Vector2(460f, 32f));

            shell.titlePanel = titlePanel;
            shell.titlePromptText = promptTmp;
            shell.joinCodeInput = codeInput;
            shell.sessionStatusText = sessionTxt;

            // HUD Panel
            var hudPanel = CreatePanel("HudPanel", canvasGo.transform, new Color(0f, 0f, 0f, 0f));

            var topBar = CreateCard("TopBar", hudPanel.transform, Palette.UiPanelBg, roundedSprite, new Vector2(0.5f, 1f), new Vector2(780f, 82f), Palette.InlayLine, new Vector2(0f, -56f));

            var whiteHighlight = CreateCard("WhiteTurnHighlight", topBar.transform, new Color(Palette.UiAccent.r, Palette.UiAccent.g, Palette.UiAccent.b, 0.18f), roundedSprite, new Vector2(0.18f, 0.5f), new Vector2(210f, 58f), Palette.UiAccent);
            var whiteIcon = CreateIcon("WhiteCoinIcon", topBar.transform, circleSprite, Palette.CoinWhite, new Vector2(0.08f, 0.5f), new Vector2(36f, 36f));
            var whiteTxt = CreateText("WhiteCount", topBar.transform, "WHITE  0/9", 24, Palette.CoinWhite, FontStyles.Bold);
            SetAnchors(whiteTxt.rectTransform, new Vector2(0.21f, 0.5f), new Vector2(0.21f, 0.5f), new Vector2(170f, 44f));

            var queenIcon = CreateIcon("QueenIcon", topBar.transform, circleSprite, Palette.QueenRed, new Vector2(0.41f, 0.5f), new Vector2(24f, 24f));
            var queenTxt = CreateText("QueenStatus", topBar.transform, "QUEEN: ON BOARD", 20, Palette.UiTextLight, FontStyles.Bold);
            SetAnchors(queenTxt.rectTransform, new Vector2(0.53f, 0.5f), new Vector2(0.53f, 0.5f), new Vector2(210f, 44f));

            var blackHighlight = CreateCard("BlackTurnHighlight", topBar.transform, new Color(Palette.UiAccent.r, Palette.UiAccent.g, Palette.UiAccent.b, 0.18f), roundedSprite, new Vector2(0.82f, 0.5f), new Vector2(210f, 58f), Palette.UiAccent);
            var blackIcon = CreateIcon("BlackCoinIcon", topBar.transform, circleSprite, Palette.CoinBlack, new Vector2(0.72f, 0.5f), new Vector2(36f, 36f));
            var blackTxt = CreateText("BlackCount", topBar.transform, "BLACK  0/9", 24, Palette.UiTextLight, FontStyles.Bold);
            SetAnchors(blackTxt.rectTransform, new Vector2(0.85f, 0.5f), new Vector2(0.85f, 0.5f), new Vector2(170f, 44f));

            var bannerCard = CreateCard("TurnBannerPill", hudPanel.transform, Palette.UiPanelBg, roundedSprite, new Vector2(0.5f, 1f), new Vector2(480f, 42f), null, new Vector2(0f, -124f));
            var bannerTxt = CreateText("TurnBanner", bannerCard.transform, "YOUR TURN — DRAG BACK TO SHOOT", 20, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(bannerTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(460f, 36f));

            var roomPill = CreateCard("RoomCodePill", hudPanel.transform, Palette.UiPanelBg, roundedSprite, new Vector2(0.09f, 0.94f), new Vector2(210f, 46f), Palette.UiAccent);
            var roomCodeHud = CreateText("RoomCodeHud", roomPill.transform, "", 20, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(roomCodeHud.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(196f, 36f));
            roomPill.SetActive(false);

            var pauseBtn = CreateButton("PauseButton", hudPanel.transform, "II  PAUSE", new Vector2(0.93f, 0.94f), new Vector2(140f, 48f), roundedSprite, isPrimary: false);

            // Bottom Striker + Power Bar
            var bottomBar = CreateCard("BottomControlBar", hudPanel.transform, Palette.UiPanelBg, roundedSprite, new Vector2(0.5f, 0f), new Vector2(720f, 74f), Palette.InlayLine, new Vector2(0f, 54f));
            var strikerLbl = CreateText("StrikerLbl", bottomBar.transform, "STRIKER", 16, Palette.UiTextMuted, FontStyles.Bold);
            strikerLbl.characterSpacing = 2f;
            SetAnchors(strikerLbl.rectTransform, new Vector2(0.10f, 0.5f), new Vector2(0.10f, 0.5f), new Vector2(110f, 32f));

            var baseSlider = CreateSlider("BaselineSlider", bottomBar.transform, new Vector2(0.43f, 0.5f), new Vector2(340f, 34f), roundedSprite, circleSprite);

            var pwrLbl = CreateText("PowerLbl", bottomBar.transform, "POWER", 14, Palette.UiTextMuted, FontStyles.Bold);
            pwrLbl.characterSpacing = 2f;
            SetAnchors(pwrLbl.rectTransform, new Vector2(0.75f, 0.68f), new Vector2(0.75f, 0.68f), new Vector2(120f, 22f));

            var pwrTrack = CreateCard("PowerTrack", bottomBar.transform, Palette.UiButtonBg, roundedSprite, new Vector2(0.82f, 0.36f), new Vector2(180f, 16f), null);
            var pwrFillGo = new GameObject("PowerFill");
            pwrFillGo.transform.SetParent(pwrTrack.transform, false);
            var pwrRt = pwrFillGo.AddComponent<RectTransform>();
            pwrRt.anchorMin = Vector2.zero;
            pwrRt.anchorMax = Vector2.one;
            pwrRt.offsetMin = Vector2.zero;
            pwrRt.offsetMax = Vector2.zero;
            var pwrImg = pwrFillGo.AddComponent<Image>();
            pwrImg.sprite = roundedSprite;
            pwrImg.type = Image.Type.Filled;
            pwrImg.fillMethod = Image.FillMethod.Horizontal;
            pwrImg.fillAmount = 0f;
            pwrImg.color = Palette.UiAccent;
            pwrImg.raycastTarget = false;

            var pwrPct = CreateText("PowerPercent", bottomBar.transform, "READY", 14, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(pwrPct.rectTransform, new Vector2(0.89f, 0.68f), new Vector2(0.89f, 0.68f), new Vector2(80f, 22f));

            shell.hudPanel = hudPanel;
            shell.roomCodePill = roomPill;
            shell.roomCodeHudText = roomCodeHud;
            shell.whiteCountText = whiteTxt;
            shell.blackCountText = blackTxt;
            shell.queenStatusText = queenTxt;
            shell.turnBannerText = bannerTxt;
            shell.baselineSlider = baseSlider;
            shell.powerBarFill = pwrImg;
            shell.powerPercentText = pwrPct;
            shell.whiteTurnHighlight = whiteHighlight;
            shell.blackTurnHighlight = blackHighlight;

            // Pause Panel
            var pausePanel = CreatePanel("PausePanel", canvasGo.transform, Palette.UiScrim);
            var pauseCard = CreateCard("PauseCard", pausePanel.transform, Palette.UiPanelBg, roundedSprite, new Vector2(0.5f, 0.5f), new Vector2(420f, 380f), Palette.InlayLine);
            var pauseTitle = CreateText("PauseTitle", pauseCard.transform, "PAUSED", 54, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(pauseTitle.rectTransform, new Vector2(0.5f, 0.80f), new Vector2(0.5f, 0.80f), new Vector2(360f, 70f));
            var resumeBtn = CreateButton("ResumeBtn", pauseCard.transform, "RESUME", new Vector2(0.5f, 0.56f), new Vector2(260f, 56f), roundedSprite, isPrimary: true);
            var settingsBtn = CreateButton("SettingsBtn", pauseCard.transform, "SETTINGS", new Vector2(0.5f, 0.38f), new Vector2(260f, 54f), roundedSprite, isPrimary: false);
            var restartPauseBtn = CreateButton("RestartPauseBtn", pauseCard.transform, "RESTART", new Vector2(0.5f, 0.20f), new Vector2(260f, 54f), roundedSprite, isPrimary: false);
            shell.pausePanel = pausePanel;

            // Settings Panel
            var settingsPanel = CreatePanel("SettingsPanel", canvasGo.transform, Palette.UiScrim);
            var setCard = CreateCard("SettingsCard", settingsPanel.transform, Palette.UiPanelBg, roundedSprite, new Vector2(0.5f, 0.5f), new Vector2(480f, 400f), Palette.InlayLine);
            var setTitle = CreateText("SettingsTitle", setCard.transform, "AUDIO", 48, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(setTitle.rectTransform, new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), new Vector2(380f, 64f));

            var musLbl = CreateText("MusicLabel", setCard.transform, "MUSIC", 20, Palette.UiTextLight, FontStyles.Bold);
            SetAnchors(musLbl.rectTransform, new Vector2(0.24f, 0.62f), new Vector2(0.24f, 0.62f), new Vector2(140f, 32f));
            var musVal = CreateText("MusicValue", setCard.transform, "65%", 20, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(musVal.rectTransform, new Vector2(0.76f, 0.62f), new Vector2(0.76f, 0.62f), new Vector2(100f, 32f));
            var musSlider = CreateSlider("MusicSlider", setCard.transform, new Vector2(0.5f, 0.53f), new Vector2(360f, 34f), roundedSprite, circleSprite);

            var sfxLbl = CreateText("SfxLabel", setCard.transform, "SFX", 20, Palette.UiTextLight, FontStyles.Bold);
            SetAnchors(sfxLbl.rectTransform, new Vector2(0.24f, 0.40f), new Vector2(0.24f, 0.40f), new Vector2(140f, 32f));
            var sfxVal = CreateText("SfxValue", setCard.transform, "85%", 20, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(sfxVal.rectTransform, new Vector2(0.76f, 0.40f), new Vector2(0.76f, 0.40f), new Vector2(100f, 32f));
            var sfxSlider = CreateSlider("SfxSlider", setCard.transform, new Vector2(0.5f, 0.31f), new Vector2(360f, 34f), roundedSprite, circleSprite);

            var backBtn = CreateButton("BackBtn", setCard.transform, "BACK", new Vector2(0.5f, 0.14f), new Vector2(220f, 52f), roundedSprite, isPrimary: false);
            shell.settingsPanel = settingsPanel;
            shell.musicSlider = musSlider;
            shell.sfxSlider = sfxSlider;
            shell.musicValueText = musVal;
            shell.sfxValueText = sfxVal;

            // Ended Panel
            var endedPanel = CreatePanel("EndedPanel", canvasGo.transform, Palette.UiScrim);
            var endBanner = CreateCard("EndBannerCard", endedPanel.transform, Palette.UiPanelBg, roundedSprite, new Vector2(0.5f, 0.52f), new Vector2(600f, 350f), Palette.UiAccent);
            var endRect = endBanner.GetComponent<RectTransform>();
            var endTitle = CreateText("EndTitle", endBanner.transform, "VICTORY", 68, Palette.UiAccent, FontStyles.Bold);
            SetAnchors(endTitle.rectTransform, new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.74f), new Vector2(520f, 84f));
            var endStats = CreateText("EndStats", endBanner.transform, "", 24, Palette.UiTextLight, FontStyles.Normal);
            SetAnchors(endStats.rectTransform, new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.44f), new Vector2(520f, 90f));
            var restartEndBtn = CreateButton("PlayAgainBtn", endBanner.transform, "PLAY AGAIN", new Vector2(0.5f, 0.18f), new Vector2(260f, 58f), roundedSprite, isPrimary: true);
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

        private static GameObject CreateCard(string name, Transform parent, Color bgColor, Sprite rounded, Vector2 anchor, Vector2 size, Color? borderColor, Vector2? offset = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, anchor, anchor, size, offset);
            var img = go.AddComponent<Image>();
            img.sprite = rounded;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = false;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -6f);

            if (borderColor.HasValue)
            {
                var outline = go.AddComponent<Outline>();
                outline.effectColor = borderColor.Value;
                outline.effectDistance = new Vector2(2f, -2f);
            }
            return go;
        }

        private static Image CreateIcon(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, anchor, anchor, size);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = Palette.InlayLine;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return img;
        }

        private static Button CreateButton(string name, Transform parent, string label, Vector2 anchor, Vector2 size, Sprite rounded, bool isPrimary)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, anchor, anchor, size);
            var img = go.AddComponent<Image>();
            img.sprite = rounded;
            img.type = Image.Type.Sliced;
            Color baseCol = isPrimary ? Palette.UiAccent : Palette.UiButtonBg;
            img.color = baseCol;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = isPrimary ? Palette.StrikerInner : Palette.InlayLine;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
            shadow.effectDistance = new Vector2(0f, -4f);

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.fadeDuration = 0.12f;
            btn.colors = colors;

            var txtColor = isPrimary ? Palette.PocketDark : Palette.UiTextLight;
            var txt = CreateText("Label", go.transform, label, 22, txtColor, FontStyles.Bold);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            return btn;
        }

        private static Slider CreateSlider(string name, Transform parent, Vector2 anchor, Vector2 size, Sprite rounded, Sprite circle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, anchor, anchor, size);

            var bg = new GameObject("Background");
            bg.transform.SetParent(go.transform, false);
            var bgRt = bg.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.32f);
            bgRt.anchorMax = new Vector2(1f, 0.68f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bg.AddComponent<Image>();
            bgImg.sprite = rounded;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = Palette.UiButtonBg;

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(go.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.32f);
            faRt.anchorMax = new Vector2(1f, 0.68f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fRt = fill.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            var fillImg = fill.AddComponent<Image>();
            fillImg.sprite = rounded;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = Palette.UiAccent;

            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(go.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(12f, 0f);
            haRt.offsetMax = new Vector2(-12f, 0f);

            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(28f, 28f);
            var hImg = handle.AddComponent<Image>();
            hImg.sprite = circle;
            hImg.color = Palette.StrikerInner;
            var hOut = handle.AddComponent<Outline>();
            hOut.effectColor = Palette.UiAccent;
            hOut.effectDistance = new Vector2(2f, -2f);

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.5f;
            return slider;
        }

        private static TMP_InputField CreateInputField(string name, Transform parent, string placeholderText, Vector2 anchor, Vector2 size, Sprite rounded)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchors(rt, anchor, anchor, size);
            var img = go.AddComponent<Image>();
            img.sprite = rounded;
            img.type = Image.Type.Sliced;
            img.color = Palette.UiButtonBg;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = Palette.InlayLine;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var textArea = new GameObject("Text Area");
            textArea.transform.SetParent(go.transform, false);
            var taRt = textArea.AddComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(14f, 4f);
            taRt.offsetMax = new Vector2(-14f, -4f);

            var ph = CreateText("Placeholder", textArea.transform, placeholderText, 18, Palette.UiTextMuted, FontStyles.Italic);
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

        private static Sprite GetOrCreateRoundedSprite(string assetPath, int size, int radius)
        {
            if (!File.Exists(assetPath))
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x - (size - radius) + 0.5f));
                        float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y - (size - radius) + 0.5f));
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        byte a = (byte)(Mathf.Clamp01(radius - dist + 0.5f) * 255f);
                        pixels[y * size + x] = new Color32(255, 255, 255, a);
                    }
                }
                tex.SetPixels32(pixels);
                File.WriteAllBytes(assetPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(assetPath);
            }

            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteBorder = new Vector4(radius, radius, radius, radius);
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite GetOrCreateCircleSprite(string assetPath, int size)
        {
            if (!File.Exists(assetPath))
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color32[size * size];
                float r = size * 0.5f - 1f;
                float c = size * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dist = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                        byte a = (byte)(Mathf.Clamp01(r - dist + 0.5f) * 255f);
                        pixels[y * size + x] = new Color32(255, 255, 255, a);
                    }
                }
                tex.SetPixels32(pixels);
                File.WriteAllBytes(assetPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(assetPath);
            }

            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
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
