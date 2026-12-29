using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Carrom.Editor
{
    /// <summary>
    /// Upgrades Carrom.unity HUD in place:
    /// - Removes the bottom striker slider bar (players drag the striker directly on the board)
    /// - Organizes Solo/Online HUD into TopHudGroup + compact bottom-right PowerPill + fixes QueenIcon overlap
    /// - Builds a dedicated SideHudGroup on the empty left/right margins for 2 Player Local
    ///   so the zoomed top-down board can occupy nearly full screen height.
    /// </summary>
    public static class CarromHudUpgrade
    {
        private const string ScenePath = "Assets/Scenes/Carrom.unity";

        [MenuItem("Carrom/Apply Side HUD & Remove Striker Slider")]
        public static void ApplyAll()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("Exit Play Mode before updating HUD.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var sh = Object.FindAnyObjectByType<CarromShellUI>();
            if (sh == null || sh.hudPanel == null)
            {
                Debug.LogError("[CarromHudUpgrade] CarromShellUI or HudPanel not found.");
                return;
            }

            var hud = sh.hudPanel.transform;
            TMP_FontAsset font = sh.whiteCountText != null ? sh.whiteCountText.font : null;

            Sprite cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CardPanel.png");
            Sprite circleSprite = LoadNamedSprite("Assets/UI/Circle.png", "Circle_0");
            Sprite roundedSprite = LoadNamedSprite("Assets/UI/RoundedRect.png", "RoundedRect_0");
            Sprite barSprite = cardSprite != null ? cardSprite : roundedSprite;

            // 1. Remove BottomControlBar (striker slider) cleanly
            var oldBottom = hud.Find("BottomControlBar");
            if (oldBottom != null) Object.DestroyImmediate(oldBottom.gameObject);
            sh.bottomControlBar = null;
            sh.baselineSlider = null;

            // 2. Clean previous rebuilds of TopHudGroup / SideHudGroup
            var prevTopGrp = hud.Find("TopHudGroup");
            if (prevTopGrp != null)
            {
                // Move children back temporarily if needed before destroying
                string[] topNames = { "TopBar", "TurnBannerPill", "RoomCodePill" };
                foreach (var n in topNames)
                {
                    var child = prevTopGrp.Find(n);
                    if (child != null) child.SetParent(hud, false);
                }
                Object.DestroyImmediate(prevTopGrp.gameObject);
            }
            var prevSideGrp = hud.Find("SideHudGroup");
            if (prevSideGrp != null) Object.DestroyImmediate(prevSideGrp.gameObject);

            // 3. Create TopHudGroup (used for Solo vs AI & Online Multiplayer)
            var topGroup = new GameObject("TopHudGroup", typeof(RectTransform));
            topGroup.transform.SetParent(hud, false);
            StretchFull(topGroup.GetComponent<RectTransform>());
            topGroup.transform.SetAsFirstSibling();
            sh.topHudGroup = topGroup;

            foreach (var n in new[] { "TopBar", "TurnBannerPill", "RoomCodePill" })
            {
                var tr = hud.Find(n);
                if (tr != null) tr.SetParent(topGroup.transform, false);
            }

            // Fix tiny QueenIcon overlapping 'Q' in QUEEN: ON BOARD on TopBar
            var topBar = topGroup.transform.Find("TopBar");
            if (topBar != null)
            {
                var qIcon = topBar.Find("QueenIcon")?.GetComponent<RectTransform>();
                var qStatus = topBar.Find("QueenStatus")?.GetComponent<RectTransform>();
                if (qIcon != null)
                {
                    qIcon.anchorMin = new Vector2(0.376f, 0.5f);
                    qIcon.anchorMax = new Vector2(0.376f, 0.5f);
                    EditorUtility.SetDirty(qIcon);
                }
                if (qStatus != null)
                {
                    qStatus.anchorMin = new Vector2(0.542f, 0.5f);
                    qStatus.anchorMax = new Vector2(0.542f, 0.5f);
                    EditorUtility.SetDirty(qStatus);
                }
            }

            // Build compact bottom-right SoloPowerPill inside TopHudGroup
            var soloPower = MakeCard("SoloPowerPill", topGroup.transform, roundedSprite, new Color(0.118f, 0.094f, 0.082f, 0.90f));
            var spRt = soloPower.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(1f, 0f);
            spRt.anchorMax = new Vector2(1f, 0f);
            spRt.anchoredPosition = new Vector2(-148f, 52f);
            spRt.sizeDelta = new Vector2(232f, 64f);

            MakeTmp("SoloPowerLbl", soloPower.transform, "POWER", font, 14f, new Color(0.957f, 0.914f, 0.824f, 0.72f),
                TextAlignmentOptions.Left, new Vector2(0.28f, 0.68f), Vector2.zero, new Vector2(96f, 22f));
            var soloPct = MakeTmp("SoloPowerPercent", soloPower.transform, "READY", font, 15f, Palette.UiAccent,
                TextAlignmentOptions.Right, new Vector2(0.72f, 0.68f), Vector2.zero, new Vector2(96f, 22f));
            var soloFill = BuildPowerBar(soloPower.transform, roundedSprite, new Vector2(0.5f, 0.30f), new Vector2(194f, 14f));
            sh.powerBarFill = soloFill;
            sh.powerPercentText = soloPct;

            // Align PauseButton cleanly into the right margin so it works nicely in all modes
            var pauseBtn = hud.Find("PauseButton")?.GetComponent<RectTransform>();
            if (pauseBtn != null)
            {
                pauseBtn.anchorMin = new Vector2(1f, 1f);
                pauseBtn.anchorMax = new Vector2(1f, 1f);
                pauseBtn.anchoredPosition = new Vector2(-235f, -72f);
                pauseBtn.sizeDelta = new Vector2(210f, 62f);
                pauseBtn.SetAsLastSibling();
                EditorUtility.SetDirty(pauseBtn);
            }

            // 4. Build SideHudGroup (exclusive to 2 Player Local — occupies left/right empty margins!)
            var sideGroup = new GameObject("SideHudGroup", typeof(RectTransform));
            sideGroup.transform.SetParent(hud, false);
            StretchFull(sideGroup.GetComponent<RectTransform>());
            sideGroup.transform.SetSiblingIndex(1);
            sideGroup.SetActive(false); // Hidden in Edit Mode & Solo/Online; toggled at runtime by RefreshHud()
            sh.sideHudGroup = sideGroup;

            // --- LEFT MARGIN: Black (top), Queen (middle), White (bottom) matching board sides! ---
            var leftCol = new GameObject("SideLeftColumn", typeof(RectTransform));
            leftCol.transform.SetParent(sideGroup.transform, false);
            var lcRt = leftCol.GetComponent<RectTransform>();
            lcRt.anchorMin = new Vector2(0f, 0.5f);
            lcRt.anchorMax = new Vector2(0f, 0.5f);
            lcRt.anchoredPosition = new Vector2(235f, 0f);
            lcRt.sizeDelta = new Vector2(370f, 660f);

            BuildPlayerCard(
                "BlackPlayerCard", leftCol.transform, new Vector2(0f, 200f),
                barSprite, circleSprite, roundedSprite, font,
                "BLACK", Palette.CoinBlack,
                out sh.sideBlackHighlight, out sh.sideBlackCountText, out sh.sideBlackStateText);

            // Queen card in center-left
            var queenCard = MakeCard("QueenCard", leftCol.transform, barSprite, Color.white);
            var qcRt = queenCard.GetComponent<RectTransform>();
            qcRt.anchorMin = new Vector2(0.5f, 0.5f);
            qcRt.anchorMax = new Vector2(0.5f, 0.5f);
            qcRt.anchoredPosition = new Vector2(0f, 0f);
            qcRt.sizeDelta = new Vector2(356f, 92f);

            var qImg = new GameObject("QueenCoinIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            qImg.transform.SetParent(queenCard.transform, false);
            qImg.sprite = circleSprite;
            qImg.color = Palette.QueenRed;
            qImg.raycastTarget = false;
            var qiRt = qImg.rectTransform;
            qiRt.anchorMin = new Vector2(0.14f, 0.5f);
            qiRt.anchorMax = new Vector2(0.14f, 0.5f);
            qiRt.sizeDelta = new Vector2(34f, 34f);

            sh.sideQueenStatusText = MakeTmp("SideQueenStatus", queenCard.transform, "QUEEN: ON BOARD", font, 21f,
                Palette.UiTextLight, TextAlignmentOptions.Left, new Vector2(0.60f, 0.5f), Vector2.zero, new Vector2(235f, 44f));

            BuildPlayerCard(
                "WhitePlayerCard", leftCol.transform, new Vector2(0f, -200f),
                barSprite, circleSprite, roundedSprite, font,
                "WHITE", Palette.CoinWhite,
                out sh.sideWhiteHighlight, out sh.sideWhiteCountText, out sh.sideWhiteStateText);

            // --- RIGHT MARGIN (under PauseButton): Turn Card + Shot Power Card ---
            var rightCol = new GameObject("SideRightColumn", typeof(RectTransform));
            rightCol.transform.SetParent(sideGroup.transform, false);
            var rcRt = rightCol.GetComponent<RectTransform>();
            rcRt.anchorMin = new Vector2(1f, 0.5f);
            rcRt.anchorMax = new Vector2(1f, 0.5f);
            rcRt.anchoredPosition = new Vector2(-235f, -28f);
            rcRt.sizeDelta = new Vector2(370f, 480f);

            var turnCard = MakeCard("SideTurnCard", rightCol.transform, barSprite, Color.white);
            var tcRt = turnCard.GetComponent<RectTransform>();
            tcRt.anchorMin = new Vector2(0.5f, 0.5f);
            tcRt.anchorMax = new Vector2(0.5f, 0.5f);
            tcRt.anchoredPosition = new Vector2(0f, 102f);
            tcRt.sizeDelta = new Vector2(356f, 206f);

            sh.sideTurnTitleText = MakeTmp("SideTurnTitle", turnCard.transform, "WHITE'S TURN", font, 30f,
                Palette.UiAccent, TextAlignmentOptions.Center, new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(320f, 52f));
            sh.sideTurnTitleText.fontStyle = FontStyles.Bold;

            sh.sideTurnHintText = MakeTmp("SideTurnHint", turnCard.transform, "DRAG STRIKER TO SLIDE\nPULL BACK TO AIM & SHOOT",
                font, 18f, new Color(0.957f, 0.914f, 0.824f, 0.88f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.34f), Vector2.zero, new Vector2(316f, 88f));
            sh.sideTurnHintText.textWrappingMode = TextWrappingModes.Normal;
            sh.sideTurnHintText.lineSpacing = 6f;

            var powerCard = MakeCard("SidePowerCard", rightCol.transform, barSprite, Color.white);
            var pcRt = powerCard.GetComponent<RectTransform>();
            pcRt.anchorMin = new Vector2(0.5f, 0.5f);
            pcRt.anchorMax = new Vector2(0.5f, 0.5f);
            pcRt.anchoredPosition = new Vector2(0f, -92f);
            pcRt.sizeDelta = new Vector2(356f, 128f);

            MakeTmp("SidePowerLbl", powerCard.transform, "SHOT POWER", font, 17f, new Color(0.957f, 0.914f, 0.824f, 0.78f),
                TextAlignmentOptions.Left, new Vector2(0.32f, 0.68f), Vector2.zero, new Vector2(160f, 28f));
            sh.sidePowerPercentText = MakeTmp("SidePowerPercent", powerCard.transform, "READY", font, 21f, Palette.UiAccent,
                TextAlignmentOptions.Right, new Vector2(0.72f, 0.68f), Vector2.zero, new Vector2(130f, 30f));
            sh.sidePowerPercentText.fontStyle = FontStyles.Bold;

            sh.sidePowerBarFill = BuildPowerBar(powerCard.transform, roundedSprite, new Vector2(0.5f, 0.33f), new Vector2(296f, 20f));

            EditorUtility.SetDirty(sh);
            EditorUtility.SetDirty(sh.hudPanel);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[CarromHudUpgrade] Applied side HUD and removed striker slider.");
        }

        private static void BuildPlayerCard(
            string name,
            Transform parent,
            Vector2 pos,
            Sprite cardSprite,
            Sprite circleSprite,
            Sprite roundedSprite,
            TMP_FontAsset font,
            string title,
            Color coinColor,
            out GameObject highlightObj,
            out TextMeshProUGUI countTmp,
            out TextMeshProUGUI stateTmp)
        {
            var card = MakeCard(name, parent, cardSprite, Color.white);
            var rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(356f, 152f);

            var hl = new GameObject("ActiveHighlight", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            hl.transform.SetParent(card.transform, false);
            hl.sprite = roundedSprite;
            hl.type = Image.Type.Sliced;
            hl.color = new Color(Palette.UiAccent.r, Palette.UiAccent.g, Palette.UiAccent.b, 0.22f);
            hl.raycastTarget = false;
            var hlRt = hl.rectTransform;
            hlRt.anchorMin = new Vector2(0.04f, 0.09f);
            hlRt.anchorMax = new Vector2(0.96f, 0.91f);
            hlRt.offsetMin = Vector2.zero;
            hlRt.offsetMax = Vector2.zero;
            highlightObj = hl.gameObject;

            var rim = new GameObject("CoinRim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            rim.transform.SetParent(card.transform, false);
            rim.sprite = circleSprite;
            rim.color = new Color(Palette.UiTextLight.r, Palette.UiTextLight.g, Palette.UiTextLight.b, 0.38f);
            rim.raycastTarget = false;
            var rmRt = rim.rectTransform;
            rmRt.anchorMin = new Vector2(0.17f, 0.5f);
            rmRt.anchorMax = new Vector2(0.17f, 0.5f);
            rmRt.sizeDelta = new Vector2(60f, 60f);

            var icon = new GameObject("CoinIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(card.transform, false);
            icon.sprite = circleSprite;
            icon.color = coinColor;
            icon.raycastTarget = false;
            var icRt = icon.rectTransform;
            icRt.anchorMin = new Vector2(0.17f, 0.5f);
            icRt.anchorMax = new Vector2(0.17f, 0.5f);
            icRt.sizeDelta = new Vector2(54f, 54f);

            var lbl = MakeTmp("PlayerName", card.transform, title, font, 24f, Palette.UiTextLight,
                TextAlignmentOptions.Left, new Vector2(0.49f, 0.68f), Vector2.zero, new Vector2(150f, 36f));
            lbl.fontStyle = FontStyles.Bold;

            stateTmp = MakeTmp("PlayerState", card.transform, "YOUR TURN", font, 16f, Palette.UiAccent,
                TextAlignmentOptions.Left, new Vector2(0.49f, 0.34f), Vector2.zero, new Vector2(150f, 28f));

            countTmp = MakeTmp("PlayerScore", card.transform, "0/9", font, 34f, Palette.UiTextLight,
                TextAlignmentOptions.Right, new Vector2(0.80f, 0.5f), Vector2.zero, new Vector2(100f, 48f));
            countTmp.fontStyle = FontStyles.Bold;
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

        private static Image BuildPowerBar(Transform parent, Sprite roundedSprite, Vector2 anchor, Vector2 size)
        {
            var track = new GameObject("PowerTrack", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            track.transform.SetParent(parent, false);
            track.sprite = roundedSprite;
            track.type = Image.Type.Sliced;
            track.color = new Color(0.15f, 0.09f, 0.06f, 1f);
            track.raycastTarget = false;
            var trRt = track.rectTransform;
            trRt.anchorMin = anchor;
            trRt.anchorMax = anchor;
            trRt.sizeDelta = size;

            var fill = new GameObject("PowerFill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fill.transform.SetParent(track.transform, false);
            fill.sprite = roundedSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 0f;
            fill.color = Palette.UiAccent;
            fill.raycastTarget = false;
            StretchFull(fill.rectTransform);
            return fill;
        }

        private static TextMeshProUGUI MakeTmp(
            string name,
            Transform parent,
            string text,
            TMP_FontAsset font,
            float size,
            Color color,
            TextAlignmentOptions align,
            Vector2 anchor,
            Vector2 pos,
            Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Sprite LoadNamedSprite(string assetPath, string spriteName)
        {
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (obj is Sprite s && (string.IsNullOrEmpty(spriteName) || s.name == spriteName))
                    return s;
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }
    }
}
