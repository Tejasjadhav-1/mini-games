using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Diegetic 3D side trays that display won Carrom coins using the real coin FBX visuals.
    /// White's tray sits at +X (right side for Solo/Host/Local White, left side for 180-rotated Online Client).
    /// Black's tray sits at -X (left side for Solo/Host/Local White, right side for 180-rotated Online Client).
    /// Therefore each player ALWAYS sees their own won coins on their RIGHT side and opponent's on their LEFT.
    /// </summary>
    public class CarromWonTrays : MonoBehaviour
    {
        [Header("Layout")]
        public float trayOffsetX = 5.10f;
        public float trayY = 0.02f;
        public float slotSpacingZ = 0.40f;

        private GameObject _root;
        private Renderer _whiteRimRenderer;
        private Renderer _blackRimRenderer;
        private Material _whiteRimMat;
        private Material _blackRimMat;

        private readonly List<GameObject> _whiteWonVisuals = new List<GameObject>(9);
        private readonly List<GameObject> _blackWonVisuals = new List<GameObject>(9);
        private GameObject _queenWhiteVisual;
        private GameObject _queenBlackVisual;
        private GameObject _queenWhiteSlotRing;
        private GameObject _queenBlackSlotRing;

        private int _shownWhiteWon;
        private int _shownBlackWon;
        private int _shownQueenOwner;
        private bool _initialized;

        private static readonly Color RimIdle = new Color(0.45f, 0.34f, 0.16f, 1f);
        private static readonly Color RimActiveGold = new Color(1.0f, 0.80f, 0.24f, 1f);

        private void Start()
        {
            InitializeIfReady();
        }

        private void OnDestroy()
        {
            if (CarromGameLoop.Instance != null)
            {
                CarromGameLoop.Instance.HudDirty -= Refresh;
            }
        }

        private void InitializeIfReady()
        {
            if (_initialized) return;
            var loop = CarromGameLoop.Instance;
            if (loop == null || loop.coins == null || loop.coins.Count == 0) return;

            CarromPiece whiteSample = null;
            CarromPiece blackSample = null;
            CarromPiece queenSample = null;
            foreach (var c in loop.coins)
            {
                if (c == null) continue;
                if (whiteSample == null && c.pieceType == PieceType.White) whiteSample = c;
                else if (blackSample == null && c.pieceType == PieceType.Black) blackSample = c;
                else if (queenSample == null && c.pieceType == PieceType.Queen) queenSample = c;
            }

            _root = new GameObject("WonPiecesTrays");
            _root.transform.SetParent(transform, false);

            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var woodMat = new Material(litShader) { color = new Color(0.18f, 0.11f, 0.07f, 1f) };
            woodMat.SetFloat("_Smoothness", 0.25f);

            var slotMat = new Material(litShader) { color = new Color(0.09f, 0.06f, 0.04f, 1f) };
            slotMat.SetFloat("_Smoothness", 0.1f);

            var queenRingMat = new Material(litShader) { color = new Color(0.76f, 0.22f, 0.20f, 1f) };
            queenRingMat.SetFloat("_Smoothness", 0.35f);

            _whiteRimMat = new Material(litShader) { color = RimActiveGold };
            _blackRimMat = new Material(litShader) { color = RimIdle };

            // White tray at +X (RIGHT for White/Host/Solo, LEFT for Black/Client)
            BuildTray(
                "WhiteWonTray",
                trayOffsetX,
                queenZ: 2.15f,
                coinSample: whiteSample,
                queenSample: queenSample,
                woodMat: woodMat,
                slotMat: slotMat,
                queenRingMat: queenRingMat,
                rimMat: _whiteRimMat,
                out _whiteRimRenderer,
                _whiteWonVisuals,
                out _queenWhiteVisual,
                out _queenWhiteSlotRing);

            // Black tray at -X (LEFT for White/Host/Solo, RIGHT for Black/Client)
            BuildTray(
                "BlackWonTray",
                -trayOffsetX,
                queenZ: -2.15f,
                coinSample: blackSample,
                queenSample: queenSample,
                woodMat: woodMat,
                slotMat: slotMat,
                queenRingMat: queenRingMat,
                rimMat: _blackRimMat,
                out _blackRimRenderer,
                _blackWonVisuals,
                out _queenBlackVisual,
                out _queenBlackSlotRing);

            loop.HudDirty -= Refresh;
            loop.HudDirty += Refresh;
            _initialized = true;
            Refresh();
        }

        private void BuildTray(
            string trayName,
            float worldX,
            float queenZ,
            CarromPiece coinSample,
            CarromPiece queenSample,
            Material woodMat,
            Material slotMat,
            Material queenRingMat,
            Material rimMat,
            out Renderer rimRendererOut,
            List<GameObject> coinVisualsOut,
            out GameObject queenVisualOut,
            out GameObject queenRingOut)
        {
            var tray = new GameObject(trayName);
            tray.transform.SetParent(_root.transform, false);
            tray.transform.position = new Vector3(worldX, trayY, 0f);

            // Brass border rim (glows gold on active player's turn)
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rim.name = "Rim";
            Destroy(rim.GetComponent<Collider>());
            rim.transform.SetParent(tray.transform, false);
            rim.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            rim.transform.localScale = new Vector3(0.92f, 0.08f, 4.95f);
            rimRendererOut = rim.GetComponent<Renderer>();
            rimRendererOut.sharedMaterial = rimMat;

            // Dark walnut base plate
            var basePlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            basePlate.name = "Base";
            Destroy(basePlate.GetComponent<Collider>());
            basePlate.transform.SetParent(tray.transform, false);
            basePlate.transform.localPosition = new Vector3(0f, 0.00f, 0f);
            basePlate.transform.localScale = new Vector3(0.80f, 0.08f, 4.83f);
            basePlate.GetComponent<Renderer>().sharedMaterial = woodMat;

            // 9 neat vertical slots (bottom-to-top filling toward opponent edge feels super natural)
            float dir = queenZ > 0f ? 1f : -1f;
            for (int i = 0; i < 9; i++)
            {
                float z = (-1.60f + i * slotSpacingZ) * dir;

                var slot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                slot.name = $"Slot_{i}";
                Destroy(slot.GetComponent<Collider>());
                slot.transform.SetParent(tray.transform, false);
                slot.transform.localPosition = new Vector3(0f, 0.036f, z);
                slot.transform.localScale = new Vector3(0.355f, 0.01f, 0.355f);
                slot.GetComponent<Renderer>().sharedMaterial = slotMat;

                var visual = CreateCoinVisual(coinSample, tray.transform, $"WonCoin_{i}", new Vector3(0f, 0.095f, z));
                visual.SetActive(false);
                coinVisualsOut.Add(visual);
            }

            // Dedicated Queen crown slot at end of tray
            queenRingOut = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            queenRingOut.name = "QueenSlotRing";
            Destroy(queenRingOut.GetComponent<Collider>());
            queenRingOut.transform.SetParent(tray.transform, false);
            queenRingOut.transform.localPosition = new Vector3(0f, 0.037f, queenZ);
            queenRingOut.transform.localScale = new Vector3(0.415f, 0.01f, 0.415f);
            queenRingOut.GetComponent<Renderer>().sharedMaterial = queenRingMat;

            var queenWell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            queenWell.name = "QueenSlotWell";
            Destroy(queenWell.GetComponent<Collider>());
            queenWell.transform.SetParent(tray.transform, false);
            queenWell.transform.localPosition = new Vector3(0f, 0.042f, queenZ);
            queenWell.transform.localScale = new Vector3(0.355f, 0.01f, 0.355f);
            queenWell.GetComponent<Renderer>().sharedMaterial = slotMat;

            queenVisualOut = CreateCoinVisual(queenSample, tray.transform, "WonQueen", new Vector3(0f, 0.098f, queenZ));
            queenVisualOut.SetActive(false);
        }

        private static GameObject CreateCoinVisual(CarromPiece sample, Transform parent, string name, Vector3 localPos)
        {
            if (sample != null)
            {
                var clone = Instantiate(sample.gameObject, parent, false);
                clone.name = name;
                // Strip all physics, gameplay, and network components — pure visual coin mesh!
                foreach (var comp in clone.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (comp != null) Destroy(comp);
                }
                foreach (var col in clone.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) Destroy(col);
                }
                foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true))
                {
                    if (rb != null) Destroy(rb);
                }
                clone.transform.localPosition = localPos;
                clone.transform.localRotation = Quaternion.identity;
                clone.transform.localScale = sample.BaseScale;
                return clone;
            }

            var fallback = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fallback.name = name;
            Destroy(fallback.GetComponent<Collider>());
            fallback.transform.SetParent(parent, false);
            fallback.transform.localPosition = localPos;
            fallback.transform.localScale = new Vector3(0.33f, 0.05f, 0.33f);
            return fallback;
        }

        private void Update()
        {
            if (!_initialized) InitializeIfReady();
            var loop = CarromGameLoop.Instance;
            if (loop == null || !_initialized) return;

            bool showTrays = loop.State != GameState.Title && !loop.IsConnectingOnline && !loop.IsWaitingForOpponent;
            if (_root != null && _root.activeSelf != showTrays) _root.SetActive(showTrays);

            // Pulse brass rim on the active player's tray so turn ownership reads cleanly with zero text!
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 4.2f);
            if (_whiteRimMat != null)
            {
                _whiteRimMat.color = (loop.State == GameState.Playing && loop.IsPlayerTurn)
                    ? RimActiveGold * pulse
                    : RimIdle;
            }
            if (_blackRimMat != null)
            {
                _blackRimMat.color = (loop.State == GameState.Playing && !loop.IsPlayerTurn)
                    ? RimActiveGold * pulse
                    : RimIdle;
            }

            // Pulse Queen ring when Queen is pending cover
            float qp = loop.QueenOwner == -1 ? (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 7.5f)) : 1f;
            if (_queenWhiteSlotRing != null) _queenWhiteSlotRing.transform.localScale = new Vector3(0.415f * qp, 0.01f, 0.415f * qp);
            if (_queenBlackSlotRing != null) _queenBlackSlotRing.transform.localScale = new Vector3(0.415f * qp, 0.01f, 0.415f * qp);
        }

        public void Refresh()
        {
            if (!_initialized) return;
            var loop = CarromGameLoop.Instance;
            if (loop == null) return;

            int whiteWon = Mathf.Clamp(9 - loop.WhiteRemaining, 0, 9);
            int blackWon = Mathf.Clamp(9 - loop.BlackRemaining, 0, 9);

            UpdateStack(_whiteWonVisuals, ref _shownWhiteWon, whiteWon);
            UpdateStack(_blackWonVisuals, ref _shownBlackWon, blackWon);

            if (loop.QueenOwner != _shownQueenOwner)
            {
                if (_queenWhiteVisual != null)
                {
                    bool showW = loop.QueenOwner == 1;
                    if (showW && !_queenWhiteVisual.activeSelf)
                    {
                        _queenWhiteVisual.SetActive(true);
                        StartCoroutine(PopInCoin(_queenWhiteVisual.transform, _queenWhiteVisual.transform.localScale));
                    }
                    else if (!showW) _queenWhiteVisual.SetActive(false);
                }
                if (_queenBlackVisual != null)
                {
                    bool showB = loop.QueenOwner == 2;
                    if (showB && !_queenBlackVisual.activeSelf)
                    {
                        _queenBlackVisual.SetActive(true);
                        StartCoroutine(PopInCoin(_queenBlackVisual.transform, _queenBlackVisual.transform.localScale));
                    }
                    else if (!showB) _queenBlackVisual.SetActive(false);
                }
                _shownQueenOwner = loop.QueenOwner;
            }
        }

        private void UpdateStack(List<GameObject> visuals, ref int shownCount, int targetCount)
        {
            if (targetCount == shownCount) return;
            for (int i = 0; i < visuals.Count; i++)
            {
                bool shouldShow = i < targetCount;
                var go = visuals[i];
                if (go == null) continue;
                if (shouldShow && !go.activeSelf)
                {
                    go.SetActive(true);
                    StartCoroutine(PopInCoin(go.transform, go.transform.localScale));
                }
                else if (!shouldShow && go.activeSelf)
                {
                    go.SetActive(false);
                }
            }
            shownCount = targetCount;
        }

        private static IEnumerator PopInCoin(Transform target, Vector3 baseScale)
        {
            const float dur = 0.28f;
            for (float e = 0f; e < dur; e += Time.unscaledDeltaTime)
            {
                if (target == null) yield break;
                float t = Mathf.Clamp01(e / dur);
                const float c1 = 1.70158f;
                const float c3 = c1 + 1f;
                float p = t - 1f;
                float outBack = 1f + c3 * p * p * p + c1 * p * p;
                target.localScale = baseScale * Mathf.Max(0.05f, outBack);
                yield return null;
            }
            if (target != null) target.localScale = baseScale;
        }
    }
}
