using System.Collections.Generic;
using Carrom.PhysicsLab;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Carrom.EditorTools
{
    /// <summary>
    /// Safely duplicates Assets/Scenes/Carrom.unity into Assets/Scenes/CarromPhysicsLab.unity,
    /// strips all multiplayer/session/match-loop components, and adds an interactive single-player Physics Lab HUD.
    /// Never modifies Carrom.unity or project PhysicsMaterial assets on disk.
    /// </summary>
    public static class CarromPhysicsLabBuilder
    {
        private const string SourceScenePath = "Assets/Scenes/Carrom.unity";
        private const string TargetScenePath = "Assets/Scenes/CarromPhysicsLab.unity";

        [MenuItem("Carrom/Build Physics Lab Scene")]
        public static void BuildLabScene()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[CarromPhysicsLabBuilder] Exit Play Mode first.");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<Object>(TargetScenePath) != null)
            {
                AssetDatabase.DeleteAsset(TargetScenePath);
            }
            if (!AssetDatabase.CopyAsset(SourceScenePath, TargetScenePath))
            {
                Debug.LogError($"[CarromPhysicsLabBuilder] Failed to copy {SourceScenePath} -> {TargetScenePath}");
                return;
            }

            var scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

            // 1. Collect references from the copied Carrom scene before stripping CarromGameLoop
            var oldLoop = Object.FindAnyObjectByType<CarromGameLoop>();
            CarromPiece striker = oldLoop != null ? oldLoop.striker : null;
            var coins = new List<CarromPiece>();
            if (oldLoop != null && oldLoop.coins != null) coins.AddRange(oldLoop.coins);
            var pockets = new List<CarromPocketTrigger>(Object.FindObjectsByType<CarromPocketTrigger>(FindObjectsInactive.Include));

            // 2. Unpack coin prefab instances in the Lab scene only and strip Network components
            foreach (var c in coins)
            {
                if (c == null) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(c.gameObject))
                {
                    PrefabUtility.UnpackPrefabInstance(c.gameObject, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                }
                StripNetworkComponents(c.gameObject);
            }
            if (striker != null)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(striker.gameObject))
                {
                    PrefabUtility.UnpackPrefabInstance(striker.gameObject, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                }
                StripNetworkComponents(striker.gameObject);
            }

            // 3. Collect rail colliders (solid BoxColliders that aren't the board floor or triggers)
            var railColliders = new List<Collider>();
            foreach (var col in Object.FindObjectsByType<Collider>())
            {
                if (col.isTrigger) continue;
                if (col.GetComponentInParent<CarromPiece>() != null) continue;
                string n = col.gameObject.name.ToLowerInvariant();
                if (n.Contains("rail") || n.Contains("wall") || n.Contains("border") || n.Contains("frame"))
                {
                    railColliders.Add(col);
                }
            }

            // 4. Remove all multiplayer / liveops / match shell / Cinemachine / old UI Canvas objects
            DestroyAll<NetworkManager>();
            DestroyAll<CarromNetworkGame>();
            DestroyAll<CarromSessionController>();
            DestroyAll<CarromLiveBootstrap>();
            DestroyAll<GameHub.MultiplayerSessionService>();
            DestroyAll<CarromShellUI>();
            DestroyAll<CarromCameraRig>();
            DestroyAll<CarromGameLoop>();
            DestroyByName("CarromCanvas");
            DestroyByName("NetworkManager");
            DestroyByName("TitleCam");
            DestroyByName("PlayCam");
            DestroyByName("OrbitPivot");

            // Strip CinemachineBrain from Camera.main so Lab camera moves cleanly
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                foreach (var comp in mainCam.GetComponents<Component>())
                {
                    if (comp != null && comp.GetType().Name.Contains("Cinemachine"))
                    {
                        Object.DestroyImmediate(comp);
                    }
                }
                mainCam.transform.position = new Vector3(-2.15f, 12.6f, 0.3f);
                mainCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                mainCam.backgroundColor = new Color(0.11f, 0.08f, 0.07f, 1f);
                mainCam.clearFlags = CameraClearFlags.SolidColor;
            }

            // Ensure AudioSynth and CarromVfx exist (clean single-player juice)
            if (Object.FindAnyObjectByType<AudioSynth>() == null)
            {
                new GameObject("AudioSynth").AddComponent<AudioSynth>();
            }
            if (Object.FindAnyObjectByType<CarromVfx>() == null)
            {
                new GameObject("CarromVfx").AddComponent<CarromVfx>();
            }

            // Ensure EventSystem uses Input System UI module
            var es = Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }

            // 5. Carve 4 real corner pocket holes into BoardSurface (Lab scene only) + dark catch wells below
            var boardFloorColliders = BuildPocketCutoutFloor();

            // 6. Create standalone CarromPhysicsLabController + interactive Canvas UI
            var labGo = new GameObject("CarromPhysicsLab");
            var lab = labGo.AddComponent<CarromPhysicsLabController>();
            lab.striker = striker;
            lab.coins = coins;
            lab.pockets = pockets;
            lab.railColliders = railColliders;
            lab.boardFloorColliders = boardFloorColliders;
            lab.labCamera = mainCam;

            foreach (var c in coins)
            {
                if (c != null) c.usePhysicalPocketDrop = true;
            }
            if (striker != null) striker.usePhysicalPocketDrop = true;

            BuildLabCanvas(lab);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CarromPhysicsLabBuilder] Built {TargetScenePath} (coins={coins.Count}, pockets={pockets.Count}, rails={railColliders.Count}).");
        }

        private static List<Collider> BuildPocketCutoutFloor()
        {
            var floorList = new List<Collider>();
            var boardGo = GameObject.Find("CarromBoard");
            Transform parent = boardGo != null ? boardGo.transform : null;

            PhysicsMaterial boardMat = null;
            var oldFloorGo = GameObject.Find("BoardSurface");
            if (oldFloorGo != null)
            {
                var oldCol = oldFloorGo.GetComponent<BoxCollider>();
                if (oldCol != null)
                {
                    boardMat = oldCol.sharedMaterial;
                    oldCol.enabled = false;
                }
            }

            var cutoutRoot = new GameObject("LabBoardFloorCutouts");
            if (parent != null) cutoutRoot.transform.SetParent(parent, false);

            // Crossing solid floor slabs leave exact 0.59x0.59 corner pocket openings at (±3.705, ±3.705)
            floorList.Add(AddFloorBox(cutoutRoot.transform, "FloorSlab_NS", new Vector3(0f, -0.10f, 0f), new Vector3(6.82f, 0.20f, 8.00f), Quaternion.identity, boardMat));
            floorList.Add(AddFloorBox(cutoutRoot.transform, "FloorSlab_EW", new Vector3(0f, -0.10f, 0f), new Vector3(8.00f, 0.20f, 6.82f), Quaternion.identity, boardMat));

            // 4 diagonal bevel corner fillers smoothing the circular pocket rim lip
            float[] signs = { -1f, 1f };
            const string catchMatPath = "Assets/Settings/Physics/Lab_PocketCatch.physicMaterial";
            var catchMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(catchMatPath);
            if (catchMat == null)
            {
                catchMat = new PhysicsMaterial("Lab_PocketCatch")
                {
                    bounciness = 0.18f,
                    dynamicFriction = 0.55f,
                    staticFriction = 0.65f,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
                AssetDatabase.CreateAsset(catchMat, catchMatPath);
            }

            const string wellMatPath = "Assets/Materials/Lab_PocketWell.mat";
            var pocketVisualMat = AssetDatabase.LoadAssetAtPath<Material>(wellMatPath);
            if (pocketVisualMat == null)
            {
                pocketVisualMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                pocketVisualMat.color = new Color(0.04f, 0.03f, 0.025f, 1f);
                AssetDatabase.CreateAsset(pocketVisualMat, wellMatPath);
            }

            int idx = 0;
            foreach (float sx in signs)
            {
                foreach (float sz in signs)
                {
                    Vector3 pocketCenter = new Vector3(3.702f * sx, 0f, 3.702f * sz);
                    // Diagonal lip placed 0.34 toward board center so fast diagonal shots roll smoothly up to the circle edge
                    Vector3 inward = new Vector3(-sx, 0f, -sz).normalized;
                    Vector3 lipCenter = pocketCenter + inward * 0.42f + Vector3.down * 0.10f;
                    Quaternion lipRot = Quaternion.Euler(0f, (sx * sz > 0f) ? 45f : -45f, 0f);
                    floorList.Add(AddFloorBox(cutoutRoot.transform, $"PocketLip_{idx}", lipCenter, new Vector3(0.46f, 0.20f, 0.24f), lipRot, boardMat));

                    // Soft pocket catch floor below the hole so fallen pieces rattle & stay visibly inside the pocket
                    var catchGo = new GameObject($"PocketCatch_{idx}", typeof(BoxCollider));
                    catchGo.transform.SetParent(cutoutRoot.transform, false);
                    catchGo.transform.localPosition = new Vector3(pocketCenter.x, -0.44f, pocketCenter.z);
                    var catchCol = catchGo.GetComponent<BoxCollider>();
                    catchCol.size = new Vector3(0.76f, 0.08f, 0.76f);
                    catchCol.sharedMaterial = catchMat;

                    // Dark pocket well visual depth plate just under catch bottom
                    var wellGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wellGo.name = $"PocketWellVisual_{idx}";
                    Object.DestroyImmediate(wellGo.GetComponent<Collider>());
                    wellGo.transform.SetParent(cutoutRoot.transform, false);
                    wellGo.transform.localPosition = new Vector3(pocketCenter.x, -0.40f, pocketCenter.z);
                    wellGo.transform.localScale = new Vector3(0.62f, 0.01f, 0.62f);
                    wellGo.GetComponent<Renderer>().sharedMaterial = pocketVisualMat;

                    idx++;
                }
            }
            return floorList;
        }

        private static Collider AddFloorBox(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot, PhysicsMaterial mat)
        {
            var go = new GameObject(name, typeof(BoxCollider));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var bc = go.GetComponent<BoxCollider>();
            bc.size = size;
            bc.sharedMaterial = mat;
            return bc;
        }

        private static void StripNetworkComponents(GameObject go)
        {
            foreach (var nt in go.GetComponentsInChildren<NetworkTransform>(true)) Object.DestroyImmediate(nt);
            foreach (var no in go.GetComponentsInChildren<NetworkObject>(true)) Object.DestroyImmediate(no);
        }

        private static void DestroyAll<T>() where T : Component
        {
            foreach (var obj in Object.FindObjectsByType<T>(FindObjectsInactive.Include))
            {
                if (obj != null)
                {
                    if (obj.gameObject.name == "GameManagers" || obj.gameObject.GetComponents<Component>().Length <= 2)
                        Object.DestroyImmediate(obj.gameObject);
                    else
                        Object.DestroyImmediate(obj);
                }
            }
        }

        private static void DestroyByName(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) Object.DestroyImmediate(go);
        }

        private static void BuildLabCanvas(CarromPhysicsLabController lab)
        {
            var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            var canvasGo = new GameObject("LabCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Color bgPanel = new Color(0.14f, 0.09f, 0.06f, 0.94f);
            Color gold = new Color(0.95f, 0.76f, 0.24f, 1f);
            Color cream = new Color(0.96f, 0.92f, 0.84f, 1f);
            Color btnDark = new Color(0.28f, 0.18f, 0.12f, 1f);

            // Left control panel (cleanly off the board)
            var panelGo = CreatePanel(canvasGo.transform, "PhysicsLabPanel", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(430f, 1020f), bgPanel);
            var outline = panelGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.92f, 0.72f, 0.22f, 0.75f);
            outline.effectDistance = new Vector2(2f, -2f);

            var vlg = panelGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(18, 18, 16, 16);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            CreateText(panelGo.transform, "Title", "CARROM PHYSICS LAB", font, 26f, gold, TextAlignmentOptions.Center, FontStyles.Bold, 34f);
            lab.presetLabel = CreateText(panelGo.transform, "PresetLabel", "PRESET: Current Live", font, 15f, cream, TextAlignmentOptions.Center, FontStyles.Normal, 22f);

            // Presets 2x2 grid
            var pRow1 = CreateRow(panelGo.transform, "PresetsRow1", 34f, 8f);
            AddActionButton(pRow1.transform, "PresetLive", "Live", font, btnDark, cream, lab.PresetLive);
            AddActionButton(pRow1.transform, "PresetPowder", "Powder", font, btnDark, cream, lab.PresetPowder);
            var pRow2 = CreateRow(panelGo.transform, "PresetsRow2", 34f, 8f);
            AddActionButton(pRow2.transform, "PresetHeavy", "Heavy", font, btnDark, cream, lab.PresetHeavy);
            AddActionButton(pRow2.transform, "PresetArcade", "Arcade", font, btnDark, cream, lab.PresetArcade);

            lab.scenarioLabel = CreateText(panelGo.transform, "ScenarioLabel", "SCENARIO: Full Rack (Break)", font, 15f, gold, TextAlignmentOptions.Center, FontStyles.Bold, 24f);
            var sRow1 = CreateRow(panelGo.transform, "ScenarioRow1", 32f, 6f);
            AddActionButton(sRow1.transform, "ScRack", "Rack", font, btnDark, cream, lab.ScenarioRack);
            AddActionButton(sRow1.transform, "ScBank", "Bank", font, btnDark, cream, lab.ScenarioBank);
            AddActionButton(sRow1.transform, "ScCut", "Cut", font, btnDark, cream, lab.ScenarioCut);
            var sRow2 = CreateRow(panelGo.transform, "ScenarioRow2", 32f, 6f);
            AddActionButton(sRow2.transform, "ScLip", "Rim-Out", font, btnDark, cream, lab.ScenarioRimOut);
            AddActionButton(sRow2.transform, "ScChain", "Chain", font, btnDark, cream, lab.ScenarioChain);

            // 10 Live Tuning Sliders
            CreateSliderRow(panelGo.transform, "Coin Decel (m/s²)", font, cream, gold, out lab.coinDecelSlider, out lab.coinDecelVal);
            CreateSliderRow(panelGo.transform, "Striker Decel (m/s²)", font, cream, gold, out lab.strikerDecelSlider, out lab.strikerDecelVal);
            CreateSliderRow(panelGo.transform, "Coin Bounce", font, cream, gold, out lab.coinBounceSlider, out lab.coinBounceVal);
            CreateSliderRow(panelGo.transform, "Striker Bounce", font, cream, gold, out lab.strikerBounceSlider, out lab.strikerBounceVal);
            CreateSliderRow(panelGo.transform, "Rail Bounce", font, cream, gold, out lab.railBounceSlider, out lab.railBounceVal);
            CreateSliderRow(panelGo.transform, "Contact Friction", font, cream, gold, out lab.frictionSlider, out lab.frictionVal);
            CreateSliderRow(panelGo.transform, "Striker Mass", font, cream, gold, out lab.strikerMassSlider, out lab.strikerMassVal);
            CreateSliderRow(panelGo.transform, "Max Shot Impulse", font, cream, gold, out lab.maxImpulseSlider, out lab.maxImpulseVal);
            CreateSliderRow(panelGo.transform, "Pocket Funnel Pull", font, cream, gold, out lab.funnelPullSlider, out lab.funnelPullVal);
            CreateSliderRow(panelGo.transform, "Spin / English (Lab)", font, cream, gold, out lab.spinEnglishSlider, out lab.spinEnglishVal);

            // Action buttons row
            var aRow1 = CreateRow(panelGo.transform, "ActionsRow1", 38f, 8f);
            AddActionButton(aRow1.transform, "ResetBoardBtn", "RESET [R]", font, new Color(0.50f, 0.28f, 0.14f, 1f), cream, lab.ResetCurrentScenario);
            AddActionButton(aRow1.transform, "ResetStrikerBtn", "STRIKER [SPC]", font, btnDark, cream, lab.PlaceStrikerReady);
            var aRow2 = CreateRow(panelGo.transform, "ActionsRow2", 38f, 8f);
            AddActionButton(aRow2.transform, "CamBtn", "CAMERA [C]", font, btnDark, cream, lab.ToggleCameraView);
            var copyBtn = AddActionButton(aRow2.transform, "CopyBtn", "COPY PARAMS", font, gold, new Color(0.16f, 0.09f, 0.04f, 1f), lab.CopyTuningToClipboard);
            lab.copyBtnLabel = copyBtn.GetComponentInChildren<TextMeshProUGUI>();
            var aRow3 = CreateRow(panelGo.transform, "ActionsRow3", 36f, 8f);
            AddActionButton(aRow3.transform, "MenuBtn", "BACK TO MENU", font, new Color(0.22f, 0.14f, 0.10f, 1f), cream, lab.ReturnToMainMenu);

            // Top-right compact telemetry pill
            var teleGo = CreatePanel(canvasGo.transform, "TelemetryPanel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(670f, 98f), bgPanel);
            var teleOut = teleGo.AddComponent<Outline>();
            teleOut.effectColor = new Color(0.92f, 0.72f, 0.22f, 0.65f);
            teleOut.effectDistance = new Vector2(2f, -2f);
            lab.telemetryText = CreateText(teleGo.transform, "TelemetryText", "Step: 100 Hz", font, 16f, cream, TextAlignmentOptions.MidlineRight, FontStyles.Normal, 92f);
            var trt = lab.telemetryText.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(14f, 8f); trt.offsetMax = new Vector2(-14f, -8f);
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = col;
            return go;
        }

        private static GameObject CreateRow(Transform parent, string name, float height, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, height);
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return go;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align, FontStyles style, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, height);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            return tmp;
        }

        private static Button AddActionButton(Transform parent, string name, string label, TMP_FontAsset font, Color bg, Color fg, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bg;
            var btn = go.GetComponent<Button>();
            UnityEventTools.AddVoidPersistentListener(btn.onClick, action);

            var lbl = CreateText(go.transform, "Label", label, font, 15f, fg, TextAlignmentOptions.Center, FontStyles.Bold, 0f);
            var rt = lbl.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return btn;
        }

        private static void CreateSliderRow(Transform parent, string title, TMP_FontAsset font, Color cream, Color gold, out Slider slider, out TextMeshProUGUI valText)
        {
            var row = new GameObject($"Row_{title}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 44f);

            var lbl = CreateText(row.transform, "Label", title, font, 14f, cream, TextAlignmentOptions.Left, FontStyles.Normal, 18f);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f); lbl.rectTransform.anchorMax = new Vector2(0.75f, 1f);
            lbl.rectTransform.pivot = new Vector2(0f, 1f); lbl.rectTransform.anchoredPosition = Vector2.zero;

            valText = CreateText(row.transform, "Value", "0.00", font, 14f, gold, TextAlignmentOptions.Right, FontStyles.Bold, 18f);
            valText.rectTransform.anchorMin = new Vector2(0.75f, 1f); valText.rectTransform.anchorMax = new Vector2(1f, 1f);
            valText.rectTransform.pivot = new Vector2(1f, 1f); valText.rectTransform.anchoredPosition = Vector2.zero;

            var sGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sGo.transform.SetParent(row.transform, false);
            var sRt = sGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f); sRt.anchorMax = new Vector2(1f, 0f);
            sRt.pivot = new Vector2(0.5f, 0f); sRt.anchoredPosition = new Vector2(0f, 2f);
            sRt.sizeDelta = new Vector2(0f, 20f);

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(sGo.transform, false);
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f); bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(0.28f, 0.20f, 0.14f, 1f);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sGo.transform, false);
            var faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f); faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.offsetMin = Vector2.zero; faRt.offsetMax = Vector2.zero;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            var fRt = fill.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color = gold;

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sGo.transform, false);
            var haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero; haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(8f, 0f); haRt.offsetMax = new Vector2(-8f, 0f);

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = handle.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(18f, 0f);
            handle.GetComponent<Image>().color = cream;

            slider = sGo.GetComponent<Slider>();
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
        }
    }
}
