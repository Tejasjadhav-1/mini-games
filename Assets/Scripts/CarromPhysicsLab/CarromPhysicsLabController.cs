using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Carrom.PhysicsLab
{
    [Serializable]
    public struct PhysicsPreset
    {
        public string name;
        public float coinDecel;
        public float strikerDecel;
        public float coinBounce;
        public float strikerBounce;
        public float railBounce;
        public float coinFriction;
        public float strikerMass;
        public float maxImpulse;
        public float funnelPull;
        public float spinEnglish;
    }

    /// <summary>
    /// Standalone single-player Carrom physics sandbox controller.
    /// Mutates runtime PhysicsMaterial clones only — never alters project assets or Carrom.unity.
    /// </summary>
    public class CarromPhysicsLabController : MonoBehaviour
    {
        [Header("Scene References")]
        public CarromPiece striker;
        public List<CarromPiece> coins = new List<CarromPiece>();
        public List<CarromPocketTrigger> pockets = new List<CarromPocketTrigger>();
        public List<Collider> railColliders = new List<Collider>();
        public List<Collider> boardFloorColliders = new List<Collider>();
        public Camera labCamera;
        public LineRenderer aimLine;

        [Header("Board Geometry")]
        public float boardInnerHalf = 4.0f;
        public float baselineZ = -2.75f;
        public float baselineLimitX = 2.05f;
        public float coinY = 0.049f;
        public float strikerY = 0.035f;
        public float minDragDistance = 0.25f;
        public float maxDragDistance = 2.6f;

        [Header("UI Refs (built by CarromPhysicsLabBuilder)")]
        public TextMeshProUGUI presetLabel;
        public TextMeshProUGUI scenarioLabel;
        public TextMeshProUGUI telemetryText;
        public TextMeshProUGUI copyBtnLabel;

        public Slider coinDecelSlider;
        public Slider strikerDecelSlider;
        public Slider coinBounceSlider;
        public Slider strikerBounceSlider;
        public Slider railBounceSlider;
        public Slider frictionSlider;
        public Slider strikerMassSlider;
        public Slider maxImpulseSlider;
        public Slider funnelPullSlider;
        public Slider spinEnglishSlider;

        public TextMeshProUGUI coinDecelVal;
        public TextMeshProUGUI strikerDecelVal;
        public TextMeshProUGUI coinBounceVal;
        public TextMeshProUGUI strikerBounceVal;
        public TextMeshProUGUI railBounceVal;
        public TextMeshProUGUI frictionVal;
        public TextMeshProUGUI strikerMassVal;
        public TextMeshProUGUI maxImpulseVal;
        public TextMeshProUGUI funnelPullVal;
        public TextMeshProUGUI spinEnglishVal;

        public enum LabScenario
        {
            FullRack,
            BankShot,
            CutShot,
            RimOutLip,
            ChainBreak
        }

        private PhysicsMaterial _coinMat;
        private PhysicsMaterial _strikerMat;
        private PhysicsMaterial _railMat;

        private readonly List<Vector3> _initialRackPositions = new List<Vector3>();
        private LabScenario _currentScenario = LabScenario.FullRack;
        private bool _suppressSliderCallbacks;
        private bool _topDownCam = true;

        private enum DragMode { None, PendingStriker, SlideStriker, AimShot }
        private DragMode _dragMode;
        private float _baselineX;
        private Vector3 _dragStartWorld;
        private Vector3 _dragCurrentWorld;

        private LineRenderer _ghostRingLine;
        private LineRenderer _targetLine;
        private LineRenderer _deflectLine;
        private LineRenderer _pullLine;
        private LineRenderer _pullTailRing;
        private Material _aimSolidMat;
        private Material _aimDashedMat;

        // Live tuning state
        private float _coinDecel = 3.8f;
        private float _strikerDecel = 3.4f;
        private float _coinBounce = 0.88f;
        private float _strikerBounce = 0.90f;
        private float _railBounce = 0.72f;
        private float _coinFriction = 0.04f;
        private float _strikerMass = 2.4f;
        private float _maxImpulse = 26f;
        private float _funnelPull = 10f;
        private float _spinEnglish = 0.0f;

        // Telemetry
        private float _peakSpeed;
        private float _shotTimer;
        private bool _shotActive;
        private Vector3 _shotStartPos;
        private float _rollDist;
        private int _pocketedCount;
        private Coroutine _strikerReturnRoutine;
        private bool _returningToLine;
        private float _returnDelayTimer;

        private readonly PhysicsPreset[] _presets =
        {
            new PhysicsPreset { name = "Current Live", coinDecel = 3.8f, strikerDecel = 3.4f, coinBounce = 0.88f, strikerBounce = 0.90f, railBounce = 0.72f, coinFriction = 0.04f, strikerMass = 2.4f, maxImpulse = 26f, funnelPull = 10f, spinEnglish = 0f },
            new PhysicsPreset { name = "Tournament Powder", coinDecel = 2.5f, strikerDecel = 2.2f, coinBounce = 0.82f, strikerBounce = 0.85f, railBounce = 0.66f, coinFriction = 0.06f, strikerMass = 2.7f, maxImpulse = 28f, funnelPull = 12f, spinEnglish = 0.14f },
            new PhysicsPreset { name = "Heavy / Grippy", coinDecel = 5.2f, strikerDecel = 4.6f, coinBounce = 0.74f, strikerBounce = 0.78f, railBounce = 0.58f, coinFriction = 0.12f, strikerMass = 2.6f, maxImpulse = 32f, funnelPull = 9f, spinEnglish = 0.20f },
            new PhysicsPreset { name = "Snappy Arcade", coinDecel = 2.1f, strikerDecel = 1.9f, coinBounce = 0.94f, strikerBounce = 0.96f, railBounce = 0.82f, coinFriction = 0.02f, strikerMass = 2.2f, maxImpulse = 30f, funnelPull = 15f, spinEnglish = 0.08f }
        };

        private void Awake()
        {
            Time.timeScale = 1f;
            if (labCamera == null) labCamera = Camera.main;

            // Cache initial rack layout from scene coins
            _initialRackPositions.Clear();
            foreach (var c in coins)
            {
                _initialRackPositions.Add(c != null ? c.transform.position : Vector3.zero);
            }

            // Create runtime-only PhysicsMaterial clones so project assets on disk are NEVER modified
            _coinMat = new PhysicsMaterial("Lab_Coin_Runtime") { frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Average };
            _strikerMat = new PhysicsMaterial("Lab_Striker_Runtime") { frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Average };
            _railMat = new PhysicsMaterial("Lab_Rail_Runtime") { frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Average };

            var floors = boardFloorColliders.ToArray();
            foreach (var c in coins)
            {
                if (c == null) continue;
                c.usePhysicalPocketDrop = true;
                c.SetFloorColliders(floors);
                var col = c.GetComponent<Collider>();
                if (col != null) col.material = _coinMat;
            }
            if (striker != null)
            {
                striker.usePhysicalPocketDrop = true;
                striker.SetFloorColliders(floors);
                var col = striker.GetComponent<Collider>();
                if (col != null) col.material = _strikerMat;
            }
            foreach (var r in railColliders)
            {
                if (r != null) r.material = _railMat;
            }

            // Add optional spin-english hook to striker & coins
            EnsureEnglishHelpers();
        }

        private void Start()
        {
            WireSliders();
            ApplyPreset(0);
            LoadScenario(LabScenario.FullRack);
            SetCameraView(topDown: true);
        }

        private void EnsureEnglishHelpers()
        {
            if (striker != null)
            {
                var helper = striker.gameObject.GetComponent<LabSpinTransfer>() ?? striker.gameObject.AddComponent<LabSpinTransfer>();
                helper.controller = this;
            }
            foreach (var c in coins)
            {
                if (c == null) continue;
                var helper = c.gameObject.GetComponent<LabSpinTransfer>() ?? c.gameObject.AddComponent<LabSpinTransfer>();
                helper.controller = this;
            }
        }

        public float GetSpinEnglishStrength() => _spinEnglish;

        private void WireSliders()
        {
            BindSlider(coinDecelSlider, 1.0f, 8.0f, v => { _coinDecel = v; ApplyTuning(); });
            BindSlider(strikerDecelSlider, 1.0f, 8.0f, v => { _strikerDecel = v; ApplyTuning(); });
            BindSlider(coinBounceSlider, 0.40f, 0.99f, v => { _coinBounce = v; ApplyTuning(); });
            BindSlider(strikerBounceSlider, 0.40f, 0.99f, v => { _strikerBounce = v; ApplyTuning(); });
            BindSlider(railBounceSlider, 0.30f, 0.95f, v => { _railBounce = v; ApplyTuning(); });
            BindSlider(frictionSlider, 0.00f, 0.35f, v => { _coinFriction = v; ApplyTuning(); });
            BindSlider(strikerMassSlider, 1.0f, 5.0f, v => { _strikerMass = v; ApplyTuning(); });
            BindSlider(maxImpulseSlider, 12f, 45f, v => { _maxImpulse = v; ApplyTuning(); });
            BindSlider(funnelPullSlider, 0f, 25f, v => { _funnelPull = v; ApplyTuning(); });
            BindSlider(spinEnglishSlider, 0f, 0.40f, v => { _spinEnglish = v; ApplyTuning(); });
        }

        private void BindSlider(Slider s, float min, float max, Action<float> onChange)
        {
            if (s == null) return;
            s.minValue = min;
            s.maxValue = max;
            s.onValueChanged.AddListener(val =>
            {
                if (_suppressSliderCallbacks) return;
                if (presetLabel != null) presetLabel.text = "PRESET: Custom";
                onChange(val);
            });
        }

        public void PresetLive() => ApplyPreset(0);
        public void PresetPowder() => ApplyPreset(1);
        public void PresetHeavy() => ApplyPreset(2);
        public void PresetArcade() => ApplyPreset(3);

        public void ScenarioRack() => LoadScenario(LabScenario.FullRack);
        public void ScenarioBank() => LoadScenario(LabScenario.BankShot);
        public void ScenarioCut() => LoadScenario(LabScenario.CutShot);
        public void ScenarioRimOut() => LoadScenario(LabScenario.RimOutLip);
        public void ScenarioChain() => LoadScenario(LabScenario.ChainBreak);

        public void ApplyPreset(int index)
        {
            if (index < 0 || index >= _presets.Length) return;
            var p = _presets[index];
            _coinDecel = p.coinDecel;
            _strikerDecel = p.strikerDecel;
            _coinBounce = p.coinBounce;
            _strikerBounce = p.strikerBounce;
            _railBounce = p.railBounce;
            _coinFriction = p.coinFriction;
            _strikerMass = p.strikerMass;
            _maxImpulse = p.maxImpulse;
            _funnelPull = p.funnelPull;
            _spinEnglish = p.spinEnglish;

            if (presetLabel != null) presetLabel.text = $"PRESET: {p.name}";
            SyncSlidersFromState();
            ApplyTuning();
            AudioSynth.Instance?.PlayUiClick();
        }

        private void SyncSlidersFromState()
        {
            _suppressSliderCallbacks = true;
            if (coinDecelSlider != null) coinDecelSlider.value = _coinDecel;
            if (strikerDecelSlider != null) strikerDecelSlider.value = _strikerDecel;
            if (coinBounceSlider != null) coinBounceSlider.value = _coinBounce;
            if (strikerBounceSlider != null) strikerBounceSlider.value = _strikerBounce;
            if (railBounceSlider != null) railBounceSlider.value = _railBounce;
            if (frictionSlider != null) frictionSlider.value = _coinFriction;
            if (strikerMassSlider != null) strikerMassSlider.value = _strikerMass;
            if (maxImpulseSlider != null) maxImpulseSlider.value = _maxImpulse;
            if (funnelPullSlider != null) funnelPullSlider.value = _funnelPull;
            if (spinEnglishSlider != null) spinEnglishSlider.value = _spinEnglish;
            _suppressSliderCallbacks = false;
        }

        private void ApplyTuning()
        {
            _coinMat.bounciness = _coinBounce;
            _coinMat.dynamicFriction = _coinFriction;
            _coinMat.staticFriction = _coinFriction;

            _strikerMat.bounciness = _strikerBounce;
            _strikerMat.dynamicFriction = Mathf.Max(0.01f, _coinFriction * 0.75f);
            _strikerMat.staticFriction = Mathf.Max(0.01f, _coinFriction * 0.75f);

            _railMat.bounciness = _railBounce;
            _railMat.dynamicFriction = Mathf.Max(0.03f, _coinFriction + 0.04f);
            _railMat.staticFriction = Mathf.Max(0.03f, _coinFriction + 0.04f);

            foreach (var c in coins)
            {
                if (c == null) continue;
                c.slidingDeceleration = _coinDecel;
            }
            if (striker != null)
            {
                striker.slidingDeceleration = _strikerDecel;
                if (striker.Rb != null) striker.Rb.mass = _strikerMass;
            }
            foreach (var p in pockets)
            {
                if (p != null) p.funnelPullStrength = _funnelPull;
            }

            if (coinDecelVal != null) coinDecelVal.text = $"{_coinDecel:F1}";
            if (strikerDecelVal != null) strikerDecelVal.text = $"{_strikerDecel:F1}";
            if (coinBounceVal != null) coinBounceVal.text = $"{_coinBounce:F2}";
            if (strikerBounceVal != null) strikerBounceVal.text = $"{_strikerBounce:F2}";
            if (railBounceVal != null) railBounceVal.text = $"{_railBounce:F2}";
            if (frictionVal != null) frictionVal.text = $"{_coinFriction:F2}";
            if (strikerMassVal != null) strikerMassVal.text = $"{_strikerMass:F1}";
            if (maxImpulseVal != null) maxImpulseVal.text = $"{_maxImpulse:F0}";
            if (funnelPullVal != null) funnelPullVal.text = $"{_funnelPull:F0}";
            if (spinEnglishVal != null) spinEnglishVal.text = $"{_spinEnglish:F2}";
        }

        public void LoadScenario(int scenarioIndex) => LoadScenario((LabScenario)Mathf.Clamp(scenarioIndex, 0, 4));
        public void ResetCurrentScenario() => LoadScenario(_currentScenario);

        public void LoadScenario(LabScenario scenario)
        {
            _currentScenario = scenario;
            HideAimVisuals();
            CancelReturnRoutine();
            _dragMode = DragMode.None;
            _shotActive = false;
            _returningToLine = false;
            _peakSpeed = 0f;
            _shotTimer = 0f;
            _rollDist = 0f;
            _pocketedCount = 0;

            if (scenarioLabel != null)
            {
                scenarioLabel.text = scenario switch
                {
                    LabScenario.FullRack => "SCENARIO: Full Rack (Break)",
                    LabScenario.BankShot => "SCENARIO: Bank Shot",
                    LabScenario.CutShot => "SCENARIO: Cut Shot",
                    LabScenario.RimOutLip => "SCENARIO: Rim-Out Lip",
                    LabScenario.ChainBreak => "SCENARIO: Chain Break",
                    _ => "SCENARIO: Custom"
                };
            }

            // Hide all coins cleanly off-board first, then place selected scenario
            foreach (var c in coins)
            {
                if (c != null)
                {
                    c.ResetPiece(new Vector3(0f, coinY, 0f));
                    c.gameObject.SetActive(false);
                }
            }

            switch (scenario)
            {
                case LabScenario.FullRack:
                    for (int i = 0; i < coins.Count; i++)
                    {
                        if (coins[i] == null) continue;
                        coins[i].ResetPiece(_initialRackPositions[i]);
                    }
                    _baselineX = 0f;
                    break;

                case LabScenario.BankShot:
                    PlaceCoin(0, new Vector3(2.85f, coinY, 1.40f));
                    PlaceCoin(1, new Vector3(-2.60f, coinY, 2.20f));
                    PlaceCoin(2, new Vector3(0.45f, coinY, 0.25f));
                    _baselineX = -0.35f;
                    break;

                case LabScenario.CutShot:
                    PlaceCoin(0, new Vector3(2.25f, coinY, 2.25f));
                    PlaceCoin(1, new Vector3(-2.10f, coinY, 2.10f));
                    PlaceCoin(2, new Vector3(1.50f, coinY, 0.40f));
                    PlaceCoin(3, new Vector3(-1.35f, coinY, 0.85f));
                    _baselineX = 0.0f;
                    break;

                case LabScenario.RimOutLip:
                    PlaceCoin(0, new Vector3(3.38f, coinY, 3.38f));
                    PlaceCoin(1, new Vector3(-3.36f, coinY, 3.40f));
                    PlaceCoin(2, new Vector3(3.40f, coinY, -3.35f));
                    PlaceCoin(3, new Vector3(-3.38f, coinY, -3.36f));
                    _baselineX = 0.85f;
                    break;

                case LabScenario.ChainBreak:
                    for (int i = 0; i < 5; i++)
                    {
                        PlaceCoin(i, new Vector3(0f, coinY, -0.3f + i * 0.36f));
                    }
                    _baselineX = 0f;
                    break;
            }

            PlaceStrikerReady();
            AudioSynth.Instance?.PlayUiClick();
        }

        private void PlaceCoin(int idx, Vector3 pos)
        {
            if (idx < 0 || idx >= coins.Count || coins[idx] == null) return;
            coins[idx].ResetPiece(pos);
        }

        public void PlaceStrikerReady()
        {
            if (striker == null) return;
            CancelReturnRoutine();
            _baselineX = FindClearBaselineX(_baselineX);
            striker.ResetPiece(new Vector3(_baselineX, strikerY, baselineZ));
            striker.SetPlacementGhostMode(true);
            HideAimVisuals();
            _dragMode = DragMode.None;
            _shotActive = false;
            _returningToLine = false;
        }

        private void CancelReturnRoutine()
        {
            if (_strikerReturnRoutine != null)
            {
                StopCoroutine(_strikerReturnRoutine);
                _strikerReturnRoutine = null;
            }
            _returningToLine = false;
        }

        private float FindClearBaselineX(float preferredX)
        {
            const float minClearance = 0.40f;
            preferredX = Mathf.Clamp(preferredX, -baselineLimitX, baselineLimitX);
            if (IsBaselineSpotClear(preferredX, minClearance)) return preferredX;

            for (int step = 0; step <= 24; step++)
            {
                float offset = step == 0 ? 0f : (step % 2 == 1 ? 1f : -1f) * ((step + 1) / 2) * 0.18f;
                float candidate = Mathf.Clamp(offset, -baselineLimitX, baselineLimitX);
                if (IsBaselineSpotClear(candidate, minClearance)) return candidate;
            }
            return 0f;
        }

        private bool IsBaselineSpotClear(float x, float minClearance)
        {
            float minSq = minClearance * minClearance;
            foreach (var c in coins)
            {
                if (c == null || c.IsPocketed || !c.gameObject.activeInHierarchy) continue;
                float dx = x - c.transform.position.x;
                float dz = baselineZ - c.transform.position.z;
                if (dx * dx + dz * dz < minSq) return false;
            }
            return true;
        }

        private System.Collections.IEnumerator SlideStrikerBackRoutine()
        {
            if (striker == null) { _returningToLine = false; yield break; }
            _baselineX = FindClearBaselineX(0f);
            Vector3 target = new Vector3(_baselineX, strikerY, baselineZ);
            Vector3 start = new Vector3(_baselineX, strikerY, baselineZ - 0.45f);
            striker.ResetPiece(start);
            striker.SetPlacementGhostMode(true);

            const float dur = 0.22f;
            for (float elapsed = 0f; elapsed < dur; elapsed += Time.deltaTime)
            {
                if (striker == null) { _strikerReturnRoutine = null; _returningToLine = false; yield break; }
                float u = Mathf.Clamp01(elapsed / dur);
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                Vector3 p = Vector3.Lerp(start, target, eased);
                striker.transform.position = p;
                if (striker.Rb != null) striker.Rb.position = p;
                yield return null;
            }
            if (striker != null)
            {
                striker.ResetPiece(target);
                striker.SetPlacementGhostMode(true);
            }
            _strikerReturnRoutine = null;
            _returningToLine = false;
        }

        public void ToggleCameraView()
        {
            SetCameraView(!_topDownCam);
            AudioSynth.Instance?.PlayUiClick();
        }

        public void SetCameraView(bool topDown)
        {
            _topDownCam = topDown;
            if (labCamera == null) return;
            if (topDown)
            {
                labCamera.transform.position = new Vector3(-2.15f, 12.6f, 0.3f);
                labCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            else
            {
                labCamera.transform.position = new Vector3(-2.15f, 10.4f, -4.8f);
                labCamera.transform.LookAt(new Vector3(-2.0f, 0f, 0.35f));
            }
        }

        public void CopyTuningToClipboard()
        {
            string summary =
                $"Carrom Physics Lab Tuning:\n" +
                $"- coinSlidingDecel: {_coinDecel:F2}\n" +
                $"- strikerSlidingDecel: {_strikerDecel:F2}\n" +
                $"- coinBounciness: {_coinBounce:F2}\n" +
                $"- strikerBounciness: {_strikerBounce:F2}\n" +
                $"- railBounciness: {_railBounce:F2}\n" +
                $"- coinFriction: {_coinFriction:F2}\n" +
                $"- strikerMass: {_strikerMass:F2}\n" +
                $"- maxShotImpulse: {_maxImpulse:F1}\n" +
                $"- pocketFunnelPull: {_funnelPull:F1}\n" +
                $"- spinEnglish: {_spinEnglish:F2}";
            GUIUtility.systemCopyBuffer = summary;
            if (copyBtnLabel != null) copyBtnLabel.text = "COPIED!";
            CancelInvoke(nameof(ResetCopyLabel));
            Invoke(nameof(ResetCopyLabel), 1.3f);
        }

        private void ResetCopyLabel()
        {
            if (copyBtnLabel != null) copyBtnLabel.text = "COPY PARAMS";
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            AudioSynth.Instance?.SetSlideIntensity(0f);
            SceneManager.LoadScene("MainMenu");
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame) { ResetCurrentScenario(); return; }
                if (kb.spaceKey.wasPressedThisFrame) { PlaceStrikerReady(); return; }
                if (kb.cKey.wasPressedThisFrame) { ToggleCameraView(); }
            }

            UpdateTelemetryAndAudio();
            HandleInput();
        }

        private void UpdateTelemetryAndAudio()
        {
            float maxSpeed = 0f;
            int moving = 0;
            int pocketed = 0;

            if (striker != null && !striker.IsPocketed && striker.Rb != null && !striker.Rb.isKinematic)
            {
                Vector3 v = striker.Rb.linearVelocity; v.y = 0f;
                float s = v.magnitude;
                if (s > 0.06f) moving++;
                if (s > maxSpeed) maxSpeed = s;
            }
            foreach (var c in coins)
            {
                if (c == null || !c.gameObject.activeSelf) continue;
                if (c.IsPocketed) { pocketed++; continue; }
                if (c.Rb != null && !c.Rb.isKinematic)
                {
                    Vector3 v = c.Rb.linearVelocity; v.y = 0f;
                    float s = v.magnitude;
                    if (s > 0.06f) moving++;
                    if (s > maxSpeed) maxSpeed = s;
                }
            }
            _pocketedCount = pocketed;

            if (_shotActive)
            {
                _shotTimer += Time.deltaTime;
                if (maxSpeed > _peakSpeed) _peakSpeed = maxSpeed;
                if (striker != null && !striker.IsPocketed)
                {
                    _rollDist = Vector2.Distance(
                        new Vector2(_shotStartPos.x, _shotStartPos.z),
                        new Vector2(striker.transform.position.x, striker.transform.position.z));
                }
                AudioSynth.Instance?.SetSlideIntensity(Mathf.Clamp01(maxSpeed / 10f));
                if (moving == 0 && _shotTimer > 0.25f)
                {
                    _shotActive = false;
                    _returningToLine = true;
                    _returnDelayTimer = 0.30f;
                    AudioSynth.Instance?.SetSlideIntensity(0f);
                }
            }
            else if (_returningToLine && _strikerReturnRoutine == null)
            {
                _returnDelayTimer -= Time.deltaTime;
                if (_returnDelayTimer <= 0f)
                {
                    _strikerReturnRoutine = StartCoroutine(SlideStrikerBackRoutine());
                }
            }
            else
            {
                AudioSynth.Instance?.SetSlideIntensity(0f);
            }

            if (telemetryText != null)
            {
                float hz = Time.fixedDeltaTime > 0f ? 1f / Time.fixedDeltaTime : 0f;
                telemetryText.text =
                    $"Step: {hz:F0} Hz   Moving: {moving}   Pocketed: {_pocketedCount}\n" +
                    $"Peak: {_peakSpeed:F2} m/s   Time: {_shotTimer:F2}s   Disp: {_rollDist:F2}m\n" +
                    "Drag striker to slide/shoot  ·  SPACE reset striker  ·  R reset board  ·  C camera";
            }
        }

        private void HandleInput()
        {
            var mouse = Mouse.current;
            if (mouse == null || labCamera == null || striker == null) return;

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (mouse.rightButton.wasPressedThisFrame && _dragMode != DragMode.None)
            {
                _dragMode = DragMode.None;
                HideAimVisuals();
                return;
            }

            if (!overUi && mouse.leftButton.wasPressedThisFrame && !_shotActive)
            {
                if (_returningToLine || striker.IsPocketed) PlaceStrikerReady();
                if (TryGetBoardPoint(mouse.position.ReadValue(), out Vector3 hitPt))
                {
                    float distToStriker = Vector2.Distance(
                        new Vector2(hitPt.x, hitPt.z),
                        new Vector2(striker.transform.position.x, striker.transform.position.z));
                    bool onBaselineStrip = Mathf.Abs(hitPt.z - baselineZ) <= 0.55f
                        && Mathf.Abs(hitPt.x) <= baselineLimitX + 0.45f;

                    if (distToStriker <= 0.48f)
                    {
                        _dragMode = DragMode.PendingStriker;
                        _dragStartWorld = hitPt;
                        _dragCurrentWorld = hitPt;
                    }
                    else if (onBaselineStrip)
                    {
                        _dragMode = DragMode.SlideStriker;
                        _baselineX = Mathf.Clamp(hitPt.x, -baselineLimitX, baselineLimitX);
                        striker.ResetPiece(new Vector3(_baselineX, strikerY, baselineZ));
                        striker.SetPlacementGhostMode(true);
                    }
                }
            }

            if (_dragMode != DragMode.None && mouse.leftButton.isPressed)
            {
                if (TryGetBoardPoint(mouse.position.ReadValue(), out Vector3 hitPt))
                {
                    _dragCurrentWorld = hitPt;
                    if (_dragMode == DragMode.PendingStriker)
                    {
                        Vector3 d = hitPt - _dragStartWorld; d.y = 0f;
                        if (d.magnitude >= 0.08f)
                        {
                            bool nearLine = Mathf.Abs(hitPt.z - baselineZ) <= 0.34f;
                            bool horizontal = Mathf.Abs(d.x) > Mathf.Abs(d.z) * 1.35f;
                            if (nearLine && horizontal)
                            {
                                _dragMode = DragMode.SlideStriker;
                                _baselineX = Mathf.Clamp(hitPt.x, -baselineLimitX, baselineLimitX);
                                striker.ResetPiece(new Vector3(_baselineX, strikerY, baselineZ));
                                striker.SetPlacementGhostMode(true);
                            }
                            else
                            {
                                _dragMode = DragMode.AimShot;
                                UpdateAimVisual();
                            }
                        }
                    }
                    else if (_dragMode == DragMode.SlideStriker)
                    {
                        _baselineX = Mathf.Clamp(hitPt.x, -baselineLimitX, baselineLimitX);
                        striker.ResetPiece(new Vector3(_baselineX, strikerY, baselineZ));
                        striker.SetPlacementGhostMode(true);
                    }
                    else if (_dragMode == DragMode.AimShot)
                    {
                        UpdateAimVisual();
                    }
                }
            }

            if (_dragMode != DragMode.None && mouse.leftButton.wasReleasedThisFrame)
            {
                var finished = _dragMode;
                _dragMode = DragMode.None;
                HideAimVisuals();

                if (finished == DragMode.AimShot)
                {
                    Vector3 pull = striker.transform.position - _dragCurrentWorld;
                    pull.y = 0f;
                    float dist = pull.magnitude;
                    if (dist >= minDragDistance)
                    {
                        float power = Mathf.Clamp01((dist - minDragDistance) / (maxDragDistance - minDragDistance));
                        FireLabShot(pull.normalized, Mathf.Max(0.18f, power));
                    }
                }
            }
        }

        public void FireLabShot(Vector3 dir, float power01)
        {
            if (striker == null) return;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            dir.Normalize();

            float impulse = Mathf.Lerp(4.5f, _maxImpulse, Mathf.Clamp01(power01));
            CancelReturnRoutine();
            _shotStartPos = striker.transform.position;
            _peakSpeed = 0f;
            _shotTimer = 0f;
            _rollDist = 0f;
            _shotActive = true;

            striker.SetPlacementGhostMode(false);
            striker.Rb.isKinematic = false;
            striker.Rb.mass = _strikerMass;
            striker.Rb.AddForce(dir * impulse, ForceMode.Impulse);
            AudioSynth.Instance?.PlayWoodClack(0.45f + power01 * 0.4f);
        }

        private bool TryGetBoardPoint(Vector2 screenPos, out Vector3 worldPt)
        {
            Ray ray = labCamera.ScreenPointToRay(screenPos);
            var plane = new Plane(Vector3.up, new Vector3(0f, 0.06f, 0f));
            if (plane.Raycast(ray, out float enter))
            {
                worldPt = ray.GetPoint(enter);
                return true;
            }
            worldPt = Vector3.zero;
            return false;
        }

        private void EnsureAimHelpers()
        {
            if (_ghostRingLine != null) return;
            var shader = Shader.Find("Sprites/Default");
            _aimSolidMat = new Material(shader);
            if (aimLine == null)
            {
                aimLine = CreateHelperLine("LabAimLine", _aimSolidMat, 0.055f, 0.032f, false);
            }
            else
            {
                aimLine.material = _aimSolidMat;
                aimLine.startWidth = 0.055f;
                aimLine.endWidth = 0.032f;
            }

            var dashTex = new Texture2D(32, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int x = 0; x < 32; x++) dashTex.SetPixel(x, 0, x < 18 ? Color.white : new Color(1f, 1f, 1f, 0f));
            dashTex.Apply();
            _aimDashedMat = new Material(shader) { mainTexture = dashTex };

            _ghostRingLine = CreateHelperLine("LabGhostRing", _aimSolidMat, 0.032f, 0.032f, true);
            _ghostRingLine.positionCount = 32;
            _targetLine = CreateHelperLine("LabTargetLine", _aimDashedMat, 0.045f, 0.032f, false);
            _targetLine.textureMode = LineTextureMode.Tile;
            _deflectLine = CreateHelperLine("LabDeflectLine", _aimDashedMat, 0.032f, 0.020f, false);
            _deflectLine.textureMode = LineTextureMode.Tile;
            _pullLine = CreateHelperLine("LabPullLine", _aimSolidMat, 0.068f, 0.034f, false);
            _pullTailRing = CreateHelperLine("LabPullRing", _aimSolidMat, 0.026f, 0.026f, true);
            _pullTailRing.positionCount = 24;
        }

        private LineRenderer CreateHelperLine(string name, Material mat, float startW, float endW, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.startWidth = startW;
            lr.endWidth = endW;
            lr.material = mat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private void HideAimVisuals()
        {
            if (aimLine != null) aimLine.enabled = false;
            if (_ghostRingLine != null) _ghostRingLine.enabled = false;
            if (_targetLine != null) _targetLine.enabled = false;
            if (_deflectLine != null) _deflectLine.enabled = false;
            if (_pullLine != null) _pullLine.enabled = false;
            if (_pullTailRing != null) _pullTailRing.enabled = false;
        }

        private void UpdateAimVisual()
        {
            Vector3 pull = striker.transform.position - _dragCurrentWorld;
            pull.y = 0f;
            float dist = pull.magnitude;
            if (dist < minDragDistance) { HideAimVisuals(); return; }

            EnsureAimHelpers();
            float power = Mathf.Clamp01((dist - minDragDistance) / (maxDragDistance - minDragDistance));
            Vector3 dir = pull.normalized;
            float y = 0.105f;
            Vector3 start = new Vector3(striker.transform.position.x, y, striker.transform.position.z);
            float strikerR = striker.BaseScale.x * 0.5f;

            Color pullCol = Color.Lerp(new Color(1f, 0.90f, 0.45f, 0.92f), new Color(1f, 0.25f, 0.18f, 0.96f), power);
            Vector3 pullTail = start - dir * Mathf.Lerp(0.28f, 0.88f, power);
            _pullLine.enabled = true;
            _pullLine.startColor = new Color(pullCol.r, pullCol.g, pullCol.b, 0.55f);
            _pullLine.endColor = pullCol;
            _pullLine.positionCount = 2;
            _pullLine.SetPosition(0, start);
            _pullLine.SetPosition(1, pullTail);
            DrawRing(_pullTailRing, pullTail, Mathf.Lerp(0.085f, 0.135f, power), pullCol);

            float bestCoinT = float.MaxValue;
            CarromPiece hitCoin = null;
            foreach (var c in coins)
            {
                if (c == null || c.IsPocketed || !c.gameObject.activeInHierarchy) continue;
                float coinR = c.transform.localScale.x * 0.5f;
                float combinedR = strikerR + coinR;
                Vector3 toCoin = new Vector3(c.transform.position.x - start.x, 0f, c.transform.position.z - start.z);
                float proj = Vector3.Dot(toCoin, dir);
                if (proj <= 0f) continue;
                float perpSq = toCoin.sqrMagnitude - proj * proj;
                if (perpSq >= combinedR * combinedR) continue;
                float t = proj - Mathf.Sqrt(combinedR * combinedR - perpSq);
                if (t > 0.02f && t < bestCoinT) { bestCoinT = t; hitCoin = c; }
            }

            float railT = ComputeRailHitDistance(start, dir, boardInnerHalf - strikerR, out Vector3 railNormal);
            bool hitIsCoin = hitCoin != null && bestCoinT < railT;
            float impactT = Mathf.Clamp(hitIsCoin ? bestCoinT : railT, 0.05f, 12f);
            Vector3 impactPt = start + dir * impactT;

            aimLine.enabled = true;
            aimLine.startColor = pullCol;
            aimLine.endColor = pullCol;
            aimLine.positionCount = 2;
            aimLine.SetPosition(0, start);
            aimLine.SetPosition(1, impactPt);
            DrawRing(_ghostRingLine, impactPt, strikerR, pullCol);

            if (hitIsCoin)
            {
                Vector3 cc = new Vector3(hitCoin.transform.position.x, y, hitCoin.transform.position.z);
                Vector3 pushDir = (cc - impactPt); pushDir.y = 0f;
                if (pushDir.sqrMagnitude > 0.0001f)
                {
                    pushDir.Normalize();
                    float align = Mathf.Clamp01(Vector3.Dot(dir, pushDir));
                    float coinLen = Mathf.Clamp(1.0f + (1.4f + power * 1.4f) * align, 0.6f, ComputeRailHitDistance(cc, pushDir, boardInnerHalf - hitCoin.transform.localScale.x * 0.5f, out _));
                    DrawDashedLine(_targetLine, cc, cc + pushDir * coinLen, new Color(0.98f, 0.95f, 0.85f, 0.95f));
                    Vector3 tangent = dir - pushDir * Vector3.Dot(dir, pushDir);
                    if (tangent.sqrMagnitude > 0.02f)
                    {
                        tangent.Normalize();
                        float deflLen = Mathf.Clamp(0.45f + (1f - align) * (0.6f + power * 0.7f), 0.35f, ComputeRailHitDistance(impactPt, tangent, boardInnerHalf - strikerR, out _));
                        DrawDashedLine(_deflectLine, impactPt, impactPt + tangent * deflLen, new Color(1f, 0.76f, 0.28f, 0.65f));
                    }
                    else _deflectLine.enabled = false;
                }
            }
            else
            {
                Vector3 refl = Vector3.Reflect(dir, railNormal); refl.y = 0f; refl.Normalize();
                float reboundLen = Mathf.Clamp(1.2f + power * 2.4f, 0.8f, ComputeRailHitDistance(impactPt, refl, boardInnerHalf - strikerR, out _));
                DrawDashedLine(_targetLine, impactPt, impactPt + refl * reboundLen, new Color(0.55f, 0.88f, 1f, 0.92f));
                _deflectLine.enabled = false;
            }
        }

        private static float ComputeRailHitDistance(Vector3 origin, Vector3 dir, float limit, out Vector3 normal)
        {
            float bestT = 12f; normal = Vector3.back;
            if (dir.x > 0.0001f) { float t = (limit - origin.x) / dir.x; if (t > 0.001f && t < bestT) { bestT = t; normal = Vector3.left; } }
            else if (dir.x < -0.0001f) { float t = (-limit - origin.x) / dir.x; if (t > 0.001f && t < bestT) { bestT = t; normal = Vector3.right; } }
            if (dir.z > 0.0001f) { float t = (limit - origin.z) / dir.z; if (t > 0.001f && t < bestT) { bestT = t; normal = Vector3.back; } }
            else if (dir.z < -0.0001f) { float t = (-limit - origin.z) / dir.z; if (t > 0.001f && t < bestT) { bestT = t; normal = Vector3.forward; } }
            return bestT;
        }

        private static void DrawRing(LineRenderer lr, Vector3 center, float radius, Color color)
        {
            lr.enabled = true; lr.startColor = color; lr.endColor = color;
            for (int i = 0; i < lr.positionCount; i++)
            {
                float a = (i * 2f * Mathf.PI) / lr.positionCount;
                lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, center.y, center.z + Mathf.Sin(a) * radius));
            }
        }

        private static void DrawDashedLine(LineRenderer lr, Vector3 a, Vector3 b, Color color)
        {
            lr.enabled = true; lr.startColor = color; lr.endColor = color;
            lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, b);
            lr.material.mainTextureScale = new Vector2(Mathf.Max(1f, Vector3.Distance(a, b) * 3.8f), 1f);
        }
    }

    /// <summary>
    /// Optional subtle planar spin/english transfer helper active only in the Physics Lab scene.
    /// </summary>
    public class LabSpinTransfer : MonoBehaviour
    {
        public CarromPhysicsLabController controller;
        private Rigidbody _rb;

        private void Awake() => _rb = GetComponent<Rigidbody>();

        private void OnCollisionEnter(Collision collision)
        {
            if (controller == null || _rb == null || _rb.isKinematic || collision.contactCount == 0) return;
            float english = controller.GetSpinEnglishStrength();
            if (english <= 0.001f) return;

            var contact = collision.GetContact(0);
            Vector3 normal = contact.normal; normal.y = 0f;
            if (normal.sqrMagnitude < 0.01f) return;
            normal.Normalize();
            Vector3 tangent = new Vector3(-normal.z, 0f, normal.x);

            float tangVel = Vector3.Dot(collision.relativeVelocity, tangent);
            // Impart gentle spin on oblique hits and deflect slightly when already spinning
            float spinImpulse = _rb.angularVelocity.y * english * 0.45f;
            _rb.AddForce(tangent * spinImpulse, ForceMode.VelocityChange);
            _rb.AddTorque(Vector3.up * (-tangVel * english * 0.55f), ForceMode.VelocityChange);
        }
    }
}
