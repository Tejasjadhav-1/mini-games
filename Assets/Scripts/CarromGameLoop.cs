using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Carrom
{
    public enum GameState
    {
        Title,
        Playing,
        Paused,
        Ended
    }

    public enum TurnPhase
    {
        Positioning,
        Aiming,
        Simulating,
        AiThinking
    }

    /// <summary>
    /// Single owner of run state (Title, Playing, Paused, Ended) and 3D Carrom rules.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class CarromGameLoop : MonoBehaviour
    {
        public static CarromGameLoop Instance { get; private set; }

        [Header("Board & Pieces")]
        public CarromPiece striker;
        public List<CarromPiece> coins = new List<CarromPiece>();
        public LineRenderer aimLine;
        public Transform strikerRing;

        [Header("Shot Force & Aiming")]
        [Tooltip("Global multiplier applied to all striker shots.")]
        [Range(0.25f, 3f)] public float shotForceMultiplier = 1f;
        [Tooltip("Minimum impulse applied on a light flick.")]
        [Range(1f, 20f)] public float minShotImpulse = 4.5f;
        [Tooltip("Maximum impulse applied at full pull-back.")]
        [Range(10f, 60f)] public float maxShotImpulse = 26f;
        [Tooltip("Minimum drag distance (world units) required to fire a shot.")]
        [Range(0.05f, 1f)] public float minDragDistance = 0.25f;
        [Tooltip("Drag distance (world units) that reaches 100% shot force.")]
        [Range(0.8f, 5f)] public float maxDragDistance = 2.6f;

        [Header("AI Shot Force")]
        [Range(0.1f, 1f)] public float aiMinPower = 0.4f;
        [Range(0.2f, 1f)] public float aiMaxPower = 0.9f;

        [Header("Board & Settle Tuning")]
        [Tooltip("When enabled, randomly picks White or Black to take the opening shot.")]
        public bool randomizeFirstTurn = true;
        public float settleSpeedThreshold = 0.06f;
        public float baselineLimitX = 2.05f;
        public float playerBaselineZ = -2.75f;
        public float aiBaselineZ = 2.75f;

        public GameState State { get; private set; } = GameState.Title;
        public TurnPhase Phase { get; private set; } = TurnPhase.Positioning;
        public bool IsPlayerTurn { get; private set; } = true;
        public bool VersusAi { get; set; } = true;
        public bool IsOnlineMode { get; private set; }
        public bool IsConnectingOnline { get; private set; }
        public bool IsWaitingForOpponent { get; private set; }
        public bool OnlineConnectFailed { get; private set; }
        public string ActiveJoinCode { get; private set; } = string.Empty;
        public bool IsLocalPlayerHost => !IsOnlineMode || (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsServer);
        public bool CanLocalPlayerAct => !IsWaitingForOpponent && !IsConnectingOnline && (!IsOnlineMode ? (IsPlayerTurn || !VersusAi) : (IsLocalPlayerHost ? IsPlayerTurn : !IsPlayerTurn));

        public int WhiteRemaining { get; private set; } = 9;
        public int BlackRemaining { get; private set; } = 9;
        public int QueenOwner { get; private set; } // 0 = on board, 1 = player covered, 2 = AI covered, -1 = pending cover
        public string StatusBanner { get; private set; } = "YOUR TURN — SLIDE & FLICK";
        public bool PlayerWon { get; private set; }
        public float CurrentAimPower01 { get; private set; }

        public event Action<GameState> StateChanged;
        public event Action HudDirty;

        private enum DragMode
        {
            None,
            PendingStriker,
            SlideStriker,
            AimShot
        }

        private readonly List<CarromPiece> _pocketedThisTurn = new List<CarromPiece>();
        private bool _queenPendingThisTurn;
        private int _queenPendingOwner;
        private float _baselineX;
        private DragMode _dragMode;
        private Vector3 _dragStartWorld;
        private Vector3 _dragCurrentWorld;
        private Material _strikerRingMat;
        private float _lastBaselineRpcTime;
        private LineRenderer _ghostRingLine;
        private LineRenderer _targetLine;
        private LineRenderer _deflectLine;
        private LineRenderer _pullLine;
        private LineRenderer _pullTailRing;
        private Material _aimSolidMat;
        private Material _aimDashedMat;
        private Coroutine _slideInRoutine;
        private bool _hitstopActive;
        private float _lastHitstopTime = -10f;
        private RectTransform _calloutLayer;
        private TMP_FontAsset _calloutFont;
        private int _calloutSlotCounter;
        private float _clientHoldBaselineUntil;
        private readonly Dictionary<CarromPiece, Vector3> _lastPiecePositions = new Dictionary<CarromPiece, Vector3>();
        private const float BoardInnerHalf = 4.0f;

        private static readonly Vector3[] PocketPositions =
        {
            new Vector3(-3.70f, 0.05f, -3.70f),
            new Vector3( 3.70f, 0.05f, -3.70f),
            new Vector3(-3.70f, 0.05f,  3.70f),
            new Vector3( 3.70f, 0.05f,  3.70f)
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1f;
            if (GetComponent<CarromWonTrays>() == null) gameObject.AddComponent<CarromWonTrays>();
            if (strikerRing != null)
            {
                var r = strikerRing.GetComponent<Renderer>();
                if (r != null) _strikerRingMat = r.material;
            }
        }

        private void OnDestroy()
        {
            if (GameHub.MultiplayerSessionService.Instance != null)
            {
                GameHub.MultiplayerSessionService.Instance.OpponentJoinedEvent -= HandleOpponentJoined;
                GameHub.MultiplayerSessionService.Instance.OpponentDisconnectedEvent -= HandleOpponentDisconnected;
            }
        }

        private void HandleOpponentJoined()
        {
            if (!IsOnlineMode || !IsLocalPlayerHost || !IsWaitingForOpponent) return;
            BeginOnlineHostMatch(ActiveJoinCode);
        }

        private void HandleOpponentDisconnected(string message)
        {
            if (!IsOnlineMode || State == GameState.Ended) return;
            StopAllCoroutines();
            CancelActiveDrag();
            IsWaitingForOpponent = false;
            IsConnectingOnline = true;
            OnlineConnectFailed = true;
            StatusBanner = message;
            Phase = TurnPhase.Simulating;
            HudDirty?.Invoke();
        }

        public void CopyJoinCode()
        {
            string code = !string.IsNullOrEmpty(ActiveJoinCode)
                ? ActiveJoinCode
                : (GameHub.MultiplayerSessionService.Instance != null ? GameHub.MultiplayerSessionService.Instance.JoinCode : string.Empty);
            if (!string.IsNullOrEmpty(code)) GUIUtility.systemCopyBuffer = code;
        }

        private void HookSessionCallbacks()
        {
            var svc = GameHub.MultiplayerSessionService.GetOrCreatePersistent();
            svc.OpponentJoinedEvent -= HandleOpponentJoined;
            svc.OpponentJoinedEvent += HandleOpponentJoined;
            svc.OpponentDisconnectedEvent -= HandleOpponentDisconnected;
            svc.OpponentDisconnectedEvent += HandleOpponentDisconnected;
            svc.EnsureNetworkCallbacksHooked();
        }

        private void Start()
        {
            if (GameHub.MultiplayerSessionService.Instance != null)
            {
                HookSessionCallbacks();
            }
            CarromCameraRig.Instance?.SetGameplayMode(false);
            if (aimLine != null) aimLine.enabled = false;
            PositionStrikerForTurn(true, animate: false);
            RecountPieces();
            HudDirty?.Invoke();

            var launchMode = GameLaunchConfig.Consume(out string pendingCode);
            switch (launchMode)
            {
                case LaunchMode.SoloAi:
                    StartRun();
                    break;
                case LaunchMode.Local2P:
                    StartLocalTwoPlayer();
                    break;
                case LaunchMode.OnlineHost:
                    BeginConnectingOnline(true);
                    CarromSessionController.Instance?.HostOnlineMatch();
                    break;
                case LaunchMode.OnlineJoin:
                    BeginConnectingOnline(false);
                    CarromSessionController.Instance?.JoinOnlineMatch(pendingCode);
                    break;
                case LaunchMode.None:
                    // NGO EnableSceneManagement reloads the scene on clients after Relay connect —
                    // stay in online client mode instead of falling back to Solo AI physics!
                    var nm = Unity.Netcode.NetworkManager.Singleton;
                    if (nm != null && nm.IsListening && nm.IsClient && !nm.IsServer)
                    {
                        HookSessionCallbacks();
                        StartOnlineAsClient();
                    }
                    else
                    {
                        StartRun();
                    }
                    break;
            }
        }

        public void StartLocalTwoPlayer()
        {
            BeginMatch(
                onlineMode: false,
                versusAi: false,
                whiteBanner: "WHITE'S TURN — SLIDE OR SHOOT",
                blackBanner: "BLACK'S TURN — SLIDE OR SHOOT");
        }

        private void Update()
        {
            if (State == GameState.Title)
            {
                AudioSynth.Instance?.SetSlideIntensity(0f);
                return;
            }

            if (State == GameState.Playing)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    Pause();
                    return;
                }

                // Drive continuous powder-slide audio proportional to fastest moving piece
                if (!IsConnectingOnline && !IsWaitingForOpponent && Phase == TurnPhase.Simulating)
                {
                    AudioSynth.Instance?.SetSlideIntensity(GetMaxPieceSpeedNormalized());
                }
                else
                {
                    AudioSynth.Instance?.SetSlideIntensity(0f);
                }

                // Subtle ready pulse on striker when waiting for local player to grab it
                if (striker != null && !striker.IsPocketed)
                {
                    bool showReadyPulse = !IsConnectingOnline
                        && !IsWaitingForOpponent
                        && Phase == TurnPhase.Positioning
                        && CanLocalPlayerAct
                        && _dragMode == DragMode.None
                        && _slideInRoutine == null;
                    if (showReadyPulse)
                    {
                        float pulse = 1f + 0.036f * Mathf.Sin(Time.time * 4.6f);
                        striker.transform.localScale = striker.BaseScale * pulse;
                    }
                    else
                    {
                        striker.RestoreScale();
                    }
                }

                if (CanLocalPlayerAct && (Phase == TurnPhase.Positioning || Phase == TurnPhase.Aiming))
                {
                    HandlePlayerInput();
                }
            }
            else if (State == GameState.Paused)
            {
                AudioSynth.Instance?.SetSlideIntensity(0f);
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    Resume();
                }
            }
            else
            {
                AudioSynth.Instance?.SetSlideIntensity(0f);
            }
        }

        private void LateUpdate()
        {
            // Keep remote client striker locked to local prediction while dragging/aiming
            // so incoming stale NetworkTransform echoes never cause rubber-band jitter!
            if (IsOnlineMode && !IsLocalPlayerHost && !IsConnectingOnline && !IsWaitingForOpponent
                && State == GameState.Playing && striker != null && !striker.IsPocketed
                && (Phase == TurnPhase.Positioning || Phase == TurnPhase.Aiming) && !IsPlayerTurn)
            {
                bool holdPrediction = _dragMode == DragMode.SlideStriker
                    || _dragMode == DragMode.AimShot
                    || Time.unscaledTime < _clientHoldBaselineUntil;
                if (holdPrediction)
                {
                    striker.transform.position = new Vector3(_baselineX, 0.035f, aiBaselineZ);
                    if (_dragMode == DragMode.AimShot) UpdateAimVisual();
                }
            }
        }

        private float GetMaxPieceSpeedNormalized()
        {
            bool remoteClient = IsOnlineMode && !IsLocalPlayerHost;
            float maxSq = 0f;
            float dt = Mathf.Max(Time.deltaTime, 0.001f);

            if (striker != null && !striker.IsPocketed)
            {
                float sq = SamplePieceSpeedSq(striker, remoteClient, dt);
                if (sq > maxSq) maxSq = sq;
            }
            foreach (var c in coins)
            {
                if (c == null || c.IsPocketed) continue;
                float sq = SamplePieceSpeedSq(c, remoteClient, dt);
                if (sq > maxSq) maxSq = sq;
            }
            return Mathf.Clamp01(Mathf.Sqrt(maxSq) / 10f);
        }

        private float SamplePieceSpeedSq(CarromPiece piece, bool remoteClient, float dt)
        {
            if (remoteClient)
            {
                Vector3 pos = piece.transform.position;
                float sq = 0f;
                if (_lastPiecePositions.TryGetValue(piece, out Vector3 prev))
                {
                    Vector3 d = pos - prev;
                    d.y = 0f;
                    sq = d.sqrMagnitude / (dt * dt);
                }
                _lastPiecePositions[piece] = pos;
                return sq;
            }

            if (piece.Rb == null || piece.Rb.isKinematic) return 0f;
            Vector3 v = piece.Rb.linearVelocity;
            v.y = 0f;
            return v.sqrMagnitude;
        }

        public void TriggerHitstop(float duration = 0.032f)
        {
            if (State != GameState.Playing || IsOnlineMode || _hitstopActive) return;
            if (Time.unscaledTime - _lastHitstopTime < 0.6f) return;
            _lastHitstopTime = Time.unscaledTime;
            StartCoroutine(HitstopRoutine(Mathf.Clamp(duration, 0.016f, 0.055f)));
        }

        private IEnumerator HitstopRoutine(float duration)
        {
            _hitstopActive = true;
            Time.timeScale = 0.06f;
            yield return new WaitForSecondsRealtime(duration);
            if (State == GameState.Playing)
            {
                Time.timeScale = 1f;
            }
            _hitstopActive = false;
        }

        public void ShowCallout(string message, Color color)
        {
            if (string.IsNullOrEmpty(message)) return;
            EnsureCalloutLayer();
            if (_calloutLayer == null) return;

            var go = new GameObject($"Callout_{message}");
            go.transform.SetParent(_calloutLayer, false);
            var rt = go.AddComponent<RectTransform>();
            int slot = (_calloutSlotCounter++) % 3;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(560f, 84f);
            rt.anchoredPosition = new Vector2(0f, 115f + slot * 42f);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (_calloutFont != null) tmp.font = _calloutFont;
            tmp.text = message;
            tmp.fontSize = 48f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            var shadow = go.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0.10f, 0.05f, 0.02f, 0.90f);
            shadow.effectDistance = new Vector2(3f, -3f);

            StartCoroutine(AnimateCalloutRoutine(rt, tmp, shadow, color));
        }

        private void EnsureCalloutLayer()
        {
            if (_calloutLayer != null) return;
            var shell = FindAnyObjectByType<CarromShellUI>();
            Canvas canvas = null;
            if (shell != null)
            {
                if (shell.hudPanel != null) canvas = shell.hudPanel.GetComponentInParent<Canvas>(true);
                if (canvas == null) canvas = shell.GetComponentInParent<Canvas>(true);
            }
            if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            var existingTmp = canvas.GetComponentInChildren<TextMeshProUGUI>(true);
            if (existingTmp != null) _calloutFont = existingTmp.font;

            var layerGo = new GameObject("CalloutLayer", typeof(RectTransform));
            layerGo.transform.SetParent(canvas.transform, false);
            _calloutLayer = layerGo.GetComponent<RectTransform>();
            _calloutLayer.anchorMin = Vector2.zero;
            _calloutLayer.anchorMax = Vector2.one;
            _calloutLayer.offsetMin = Vector2.zero;
            _calloutLayer.offsetMax = Vector2.zero;
            _calloutLayer.SetAsLastSibling();
        }

        private IEnumerator AnimateCalloutRoutine(RectTransform rt, TextMeshProUGUI tmp, UnityEngine.UI.Shadow shadow, Color baseCol)
        {
            Vector2 startPos = rt.anchoredPosition;
            const float totalDur = 0.95f;
            for (float elapsed = 0f; elapsed < totalDur; elapsed += Time.unscaledDeltaTime)
            {
                if (rt == null || tmp == null) yield break;
                float t = Mathf.Clamp01(elapsed / totalDur);
                float popT = Mathf.Clamp01(elapsed / 0.18f);
                float scale = elapsed < 0.18f ? Mathf.LerpUnclamped(0.35f, 1.0f, Ease.OutBack(popT)) : 1f + (t * 0.08f);
                rt.localScale = Vector3.one * scale;
                rt.anchoredPosition = startPos + Vector2.up * (92f * Ease.OutCubic(t));

                float alpha = t < 0.58f ? 1f : 1f - ((t - 0.58f) / 0.42f);
                tmp.color = new Color(baseCol.r, baseCol.g, baseCol.b, alpha);
                if (shadow != null) shadow.effectColor = new Color(0.10f, 0.05f, 0.02f, 0.90f * alpha);
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }

        public void StartRun()
        {
            if (State != GameState.Title) return;
            BeginMatch(
                onlineMode: false,
                versusAi: true,
                whiteBanner: "YOUR TURN — DRAG BACK TO SHOOT",
                blackBanner: "AI STARTS FIRST — THINKING...");
        }

        public void BeginConnectingOnline(bool isHost)
        {
            HookSessionCallbacks();
            IsOnlineMode = true;
            IsConnectingOnline = true;
            IsWaitingForOpponent = false;
            OnlineConnectFailed = false;
            VersusAi = false;
            Phase = TurnPhase.Simulating;
            ApplyPiecesRemoteMode(!isHost);
            SetState(GameState.Playing);
            CarromCameraRig.Instance?.SetGameplayMode(false);
            StatusBanner = isHost ? "Creating online room..." : "Joining online room...";
            HudDirty?.Invoke();
        }

        public void SetConnectionStatus(string message, bool failed = false)
        {
            StatusBanner = message;
            if (failed)
            {
                IsWaitingForOpponent = false;
                OnlineConnectFailed = true;
            }
            HudDirty?.Invoke();
        }

        public void ReturnToMainMenu()
        {
            _hitstopActive = false;
            Time.timeScale = 1f;
            AudioSynth.Instance?.SetSlideIntensity(0f);
            AudioSynth.Instance?.SetPausedDuck(false);
            _ = CarromSessionController.Instance?.LeaveSessionAsync();
            SceneManager.LoadScene("MainMenu");
        }

        public void StartOnlineAsHost(string joinCode)
        {
            IsOnlineMode = true;
            IsConnectingOnline = false;
            OnlineConnectFailed = false;
            VersusAi = false;
            ActiveJoinCode = joinCode ?? string.Empty;
            HookSessionCallbacks();
            var svc = GameHub.MultiplayerSessionService.GetOrCreatePersistent();
            if (svc.HasOpponent)
            {
                BeginOnlineHostMatch(ActiveJoinCode);
            }
            else
            {
                IsWaitingForOpponent = true;
                Phase = TurnPhase.Simulating;
                SetState(GameState.Playing);
                CarromCameraRig.Instance?.SetGameplayMode(false);
                StatusBanner = $"ROOM CODE: {ActiveJoinCode}\nShare this code with your opponent to start!";
                PublishNetState();
                HudDirty?.Invoke();
            }
        }

        private void BeginOnlineHostMatch(string joinCode)
        {
            IsWaitingForOpponent = false;
            BeginMatch(
                onlineMode: true,
                versusAi: false,
                whiteBanner: "YOUR TURN — SLIDE OR SHOOT",
                blackBanner: "OPPONENT'S TURN");
        }

        private void BeginMatch(bool onlineMode, bool versusAi, string whiteBanner, string blackBanner)
        {
            StopAllCoroutines();
            IsOnlineMode = onlineMode;
            IsConnectingOnline = false;
            IsWaitingForOpponent = false;
            OnlineConnectFailed = false;
            VersusAi = versusAi;
            AudioSynth.Instance?.PlayUiClick();
            SetState(GameState.Playing);
            CarromCameraRig.Instance?.SetGameplayMode(true, false, topDown: !versusAi && !onlineMode);

            bool whiteStarts = !randomizeFirstTurn || UnityEngine.Random.value < 0.5f;
            PositionStrikerForTurn(whiteStarts);
            StatusBanner = whiteStarts ? whiteBanner : blackBanner;

            if (!whiteStarts && versusAi && !onlineMode)
            {
                Phase = TurnPhase.AiThinking;
                PublishNetState();
                HudDirty?.Invoke();
                StartCoroutine(AiTurnRoutine());
            }
            else
            {
                Phase = TurnPhase.Positioning;
                PublishNetState();
                HudDirty?.Invoke();
            }
        }

        public void StartOnlineAsClient()
        {
            IsOnlineMode = true;
            IsConnectingOnline = false;
            IsWaitingForOpponent = false;
            OnlineConnectFailed = false;
            VersusAi = false;
            _lastPiecePositions.Clear();
            HookSessionCallbacks();
            if (GameHub.MultiplayerSessionService.Instance != null && !string.IsNullOrEmpty(GameHub.MultiplayerSessionService.Instance.JoinCode))
            {
                ActiveJoinCode = GameHub.MultiplayerSessionService.Instance.JoinCode;
            }
            ApplyPiecesRemoteMode(true);
            AudioSynth.Instance?.PlayUiClick();
            SetState(GameState.Playing);
            CarromCameraRig.Instance?.SetGameplayMode(true, true);
            CarromNetworkGame.Instance?.ForceSyncToLocalLoop();
            HudDirty?.Invoke();
        }

        private void ApplyPiecesRemoteMode(bool isRemote)
        {
            if (striker != null) striker.SetRemoteVisualMode(isRemote);
            foreach (var c in coins)
            {
                if (c != null) c.SetRemoteVisualMode(isRemote);
            }
        }

        public void ApplyNetworkState(
            GameState netState, TurnPhase netPhase, bool isHostTurn,
            int whiteRem, int blackRem, int queenOwner, bool hostWon, bool waitingForOpponent, string joinCode, string banner)
        {
            if (IsLocalPlayerHost) return;
            bool stateChanged = State != netState;
            State = netState;
            Phase = netPhase;
            IsPlayerTurn = isHostTurn;
            WhiteRemaining = whiteRem;
            BlackRemaining = blackRem;
            QueenOwner = queenOwner;
            PlayerWon = !hostWon; // Client is Black
            IsWaitingForOpponent = waitingForOpponent;
            if (!string.IsNullOrEmpty(joinCode)) ActiveJoinCode = joinCode;
            StatusBanner = banner;
            if (Phase == TurnPhase.Simulating || IsPlayerTurn)
            {
                _clientHoldBaselineUntil = 0f;
            }
            if (stateChanged) StateChanged?.Invoke(State);
            HudDirty?.Invoke();
        }

        private void PublishNetState()
        {
            if (!IsOnlineMode || !IsLocalPlayerHost) return;
            CarromNetworkGame.Instance?.PublishHostState(
                State, Phase, IsPlayerTurn,
                WhiteRemaining, BlackRemaining, QueenOwner, PlayerWon, IsWaitingForOpponent, ActiveJoinCode, StatusBanner);
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            CancelActiveDrag();
            _hitstopActive = false;
            Time.timeScale = 0f;
            AudioSynth.Instance?.SetSlideIntensity(0f);
            AudioSynth.Instance?.SetPausedDuck(true);
            AudioSynth.Instance?.PlayUiClick();
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            Time.timeScale = 1f;
            AudioSynth.Instance?.SetPausedDuck(false);
            AudioSynth.Instance?.PlayUiClick();
            SetState(GameState.Playing);
        }

        public void Restart()
        {
            _hitstopActive = false;
            Time.timeScale = 1f;
            AudioSynth.Instance?.SetSlideIntensity(0f);
            AudioSynth.Instance?.SetPausedDuck(false);
            AudioSynth.Instance?.PlayUiClick();
            _ = CarromSessionController.Instance?.LeaveSessionAsync();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void Win()
        {
            if (State != GameState.Playing) return;
            PlayerWon = true;
            AudioSynth.Instance?.PlayMilestone();
            CarromVfx.Instance?.EmitWinConfetti(Vector3.zero);
            _ = CarromLiveBootstrap.Instance?.RecordMatchResultAsync(true);
            SetState(GameState.Ended);
            PublishNetState();
        }

        public void Lose()
        {
            if (State != GameState.Playing) return;
            PlayerWon = false;
            AudioSynth.Instance?.PlayUiClick();
            _ = CarromLiveBootstrap.Instance?.RecordMatchResultAsync(false);
            SetState(GameState.Ended);
            PublishNetState();
        }

        public void SetBaselineNormalized(float normalized01)
        {
            if (State != GameState.Playing || Phase != TurnPhase.Positioning) return;
            if (!CanLocalPlayerAct) return;
            float n = IsOnlineMode && !IsLocalPlayerHost ? 1f - Mathf.Clamp01(normalized01) : Mathf.Clamp01(normalized01);
            float targetX = Mathf.Lerp(-baselineLimitX, baselineLimitX, n);
            if (IsOnlineMode && !IsLocalPlayerHost)
            {
                _baselineX = ResolveValidBaselineX(targetX);
                _clientHoldBaselineUntil = Time.unscaledTime + 0.30f;
                if (striker != null) striker.transform.position = new Vector3(_baselineX, 0.035f, aiBaselineZ);
                if (Time.unscaledTime - _lastBaselineRpcTime >= 0.025f)
                {
                    _lastBaselineRpcTime = Time.unscaledTime;
                    CarromNetworkGame.Instance?.SubmitBaselineRpc(_baselineX);
                }
                HudDirty?.Invoke();
                return;
            }
            _baselineX = ResolveValidBaselineX(targetX);
            UpdateStrikerPlacement();
            HudDirty?.Invoke();
        }

        public void SetBaselineX(float x)
        {
            _baselineX = ResolveValidBaselineX(Mathf.Clamp(x, -baselineLimitX, baselineLimitX));
            UpdateStrikerPlacement();
            HudDirty?.Invoke();
        }

        public void SetBaselineWorldX(float worldX, bool forceNetworkSync = false)
        {
            if (State != GameState.Playing || Phase != TurnPhase.Positioning) return;
            if (!CanLocalPlayerAct) return;
            float clampedX = Mathf.Clamp(worldX, -baselineLimitX, baselineLimitX);
            if (IsOnlineMode && !IsLocalPlayerHost)
            {
                _baselineX = ResolveValidBaselineX(clampedX);
                _clientHoldBaselineUntil = Time.unscaledTime + 0.35f;
                if (striker != null) striker.transform.position = new Vector3(_baselineX, 0.035f, aiBaselineZ);
                if (forceNetworkSync)
                {
                    _lastBaselineRpcTime = Time.unscaledTime;
                    CarromNetworkGame.Instance?.SubmitBaselineReliableRpc(_baselineX);
                }
                else if (Time.unscaledTime - _lastBaselineRpcTime >= 0.025f)
                {
                    _lastBaselineRpcTime = Time.unscaledTime;
                    CarromNetworkGame.Instance?.SubmitBaselineRpc(_baselineX);
                }
                HudDirty?.Invoke();
                return;
            }
            _baselineX = ResolveValidBaselineX(clampedX);
            UpdateStrikerPlacement();
            HudDirty?.Invoke();
        }

        public float GetBaselineNormalized()
        {
            return Mathf.InverseLerp(-baselineLimitX, baselineLimitX, _baselineX);
        }

        public void FireShot(Vector3 direction, float power01)
        {
            if (striker == null) return;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            direction.Normalize();

            power01 = Mathf.Clamp01(power01);
            if (power01 < 0.05f) return;

            if (aimLine != null) aimLine.enabled = false;
            HideAimVisuals();
            CancelSlideIn(snapToTarget: true);
            striker.RestoreScale();
            if (strikerRing != null) strikerRing.gameObject.SetActive(false);

            float impulse = Mathf.Lerp(minShotImpulse, maxShotImpulse, power01) * shotForceMultiplier;
            striker.SetPlacementGhostMode(false);
            striker.Rb.isKinematic = false;
            striker.Rb.AddForce(direction * impulse, ForceMode.Impulse);
            AudioSynth.Instance?.PlayWoodClack(0.45f + power01 * 0.4f);

            _dragMode = DragMode.None;
            CurrentAimPower01 = 0f;
            Phase = TurnPhase.Simulating;
            PublishNetState();
            HudDirty?.Invoke();
            _pocketedThisTurn.Clear();
            StartCoroutine(WaitForSettleRoutine());
        }

        public void NotifyPiecePocketed(CarromPiece piece, Vector3 pocketCenter)
        {
            if (piece.IsPocketed) return;
            piece.Pocket(pocketCenter);
            _pocketedThisTurn.Add(piece);
        }

        private void HandlePlayerInput()
        {
            var kb = Keyboard.current;
            if (kb != null && Phase == TurnPhase.Positioning)
            {
                float move = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move += 1f;
                if (Mathf.Abs(move) > 0.01f)
                {
                    float dirSign = (IsOnlineMode && !IsLocalPlayerHost) ? -1f : 1f;
                    float nextX = Mathf.Clamp(_baselineX + move * dirSign * 3.2f * Time.deltaTime, -baselineLimitX, baselineLimitX);
                    if (IsOnlineMode && !IsLocalPlayerHost)
                    {
                        _baselineX = ResolveValidBaselineX(nextX);
                        _clientHoldBaselineUntil = Time.unscaledTime + 0.30f;
                        if (striker != null) striker.transform.position = new Vector3(_baselineX, 0.035f, aiBaselineZ);
                        if (Time.unscaledTime - _lastBaselineRpcTime >= 0.025f)
                        {
                            _lastBaselineRpcTime = Time.unscaledTime;
                            CarromNetworkGame.Instance?.SubmitBaselineRpc(_baselineX);
                        }
                    }
                    else
                    {
                        _baselineX = ResolveValidBaselineX(nextX);
                        UpdateStrikerPlacement();
                    }
                    HudDirty?.Invoke();
                }
            }

            var mouse = Mouse.current;
            if (mouse == null || Camera.main == null || striker == null) return;

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            float baselineZ = IsPlayerTurn ? playerBaselineZ : aiBaselineZ;

            if (mouse.rightButton.wasPressedThisFrame && _dragMode != DragMode.None)
            {
                CancelActiveDrag();
                return;
            }

            if (!pointerOverUi && mouse.leftButton.wasPressedThisFrame && Phase == TurnPhase.Positioning)
            {
                if (TryGetBoardPoint(mouse.position.ReadValue(), out Vector3 hitPt))
                {
                    float distToStriker = Vector2.Distance(
                        new Vector2(hitPt.x, hitPt.z),
                        new Vector2(striker.transform.position.x, striker.transform.position.z));
                    bool onBaselineStrip = Mathf.Abs(hitPt.z - baselineZ) <= 0.55f
                        && Mathf.Abs(hitPt.x) <= baselineLimitX + 0.45f;

                    if (distToStriker <= 0.45f)
                    {
                        CancelSlideIn(snapToTarget: true);
                        _dragMode = DragMode.PendingStriker;
                        _dragStartWorld = hitPt;
                        _dragCurrentWorld = hitPt;
                    }
                    else if (onBaselineStrip)
                    {
                        CancelSlideIn(snapToTarget: true);
                        _dragMode = DragMode.SlideStriker;
                        SetBaselineWorldX(hitPt.x);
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
                        Vector3 delta = hitPt - _dragStartWorld;
                        delta.y = 0f;
                        if (delta.magnitude >= 0.08f)
                        {
                            bool nearBaseline = Mathf.Abs(hitPt.z - baselineZ) <= 0.34f;
                            bool mostlyHorizontal = Mathf.Abs(delta.x) > Mathf.Abs(delta.z) * 1.35f;
                            if (nearBaseline && mostlyHorizontal)
                            {
                                _dragMode = DragMode.SlideStriker;
                                SetBaselineWorldX(hitPt.x);
                            }
                            else if (IsStrikerPlacementValid())
                            {
                                _dragMode = DragMode.AimShot;
                                Phase = TurnPhase.Aiming;
                                UpdateAimVisual();
                            }
                        }
                    }
                    else if (_dragMode == DragMode.SlideStriker)
                    {
                        SetBaselineWorldX(hitPt.x);
                    }
                    else if (_dragMode == DragMode.AimShot)
                    {
                        UpdateAimVisual();
                    }
                }
            }

            if (_dragMode != DragMode.None && mouse.leftButton.wasReleasedThisFrame)
            {
                var finishedMode = _dragMode;
                _dragMode = DragMode.None;
                CurrentAimPower01 = 0f;
                HideAimVisuals();

                if (finishedMode == DragMode.SlideStriker)
                {
                    if (TryGetBoardPoint(mouse.position.ReadValue(), out Vector3 relPt))
                    {
                        SetBaselineWorldX(relPt.x, forceNetworkSync: true);
                    }
                    Phase = TurnPhase.Positioning;
                }
                else if (finishedMode == DragMode.PendingStriker)
                {
                    Phase = TurnPhase.Positioning;
                }
                else if (finishedMode == DragMode.AimShot)
                {
                    Vector3 pull = striker.transform.position - _dragCurrentWorld;
                    pull.y = 0f;
                    float dist = pull.magnitude;
                    if (dist >= minDragDistance)
                    {
                        float power = Mathf.Clamp01((dist - minDragDistance) / (maxDragDistance - minDragDistance));
                        float clampedPower = Mathf.Max(0.18f, power);
                        if (IsOnlineMode && !IsLocalPlayerHost)
                        {
                            _clientHoldBaselineUntil = 0f;
                            Phase = TurnPhase.Simulating;
                            striker.RestoreScale();
                            AudioSynth.Instance?.PlayWoodClack(0.45f + clampedPower * 0.4f);
                            HudDirty?.Invoke();
                            CarromNetworkGame.Instance?.SubmitShotRpc(_baselineX, pull.normalized, clampedPower);
                        }
                        else
                        {
                            FireShot(pull.normalized, clampedPower);
                        }
                    }
                    else
                    {
                        Phase = TurnPhase.Positioning;
                    }
                }
            }
        }

        private void CancelActiveDrag()
        {
            _dragMode = DragMode.None;
            CurrentAimPower01 = 0f;
            HideAimVisuals();
            if (Phase == TurnPhase.Aiming) Phase = TurnPhase.Positioning;
        }

        private void EnsureAimHelpers()
        {
            if (_ghostRingLine != null && _targetLine != null && _deflectLine != null && _pullLine != null && _pullTailRing != null) return;

            var shader = Shader.Find("Sprites/Default");
            _aimSolidMat = new Material(shader);
            if (aimLine != null)
            {
                aimLine.material = _aimSolidMat;
                aimLine.startWidth = 0.055f;
                aimLine.endWidth = 0.032f;
            }

            var dashTex = new Texture2D(32, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point
            };
            for (int x = 0; x < 32; x++)
            {
                dashTex.SetPixel(x, 0, x < 18 ? Color.white : new Color(1f, 1f, 1f, 0f));
            }
            dashTex.Apply();
            _aimDashedMat = new Material(shader) { mainTexture = dashTex };

            _ghostRingLine = CreateHelperLine("AimGhostRing", _aimSolidMat, 0.032f, 0.032f, loop: true);
            _ghostRingLine.positionCount = 32;

            _targetLine = CreateHelperLine("AimTargetReboundLine", _aimDashedMat, 0.045f, 0.032f, loop: false);
            _targetLine.textureMode = LineTextureMode.Tile;

            _deflectLine = CreateHelperLine("AimDeflectLine", _aimDashedMat, 0.032f, 0.020f, loop: false);
            _deflectLine.textureMode = LineTextureMode.Tile;

            _pullLine = CreateHelperLine("AimPullTensionLine", _aimSolidMat, 0.072f, 0.036f, loop: false);
            _pullTailRing = CreateHelperLine("AimPullTailRing", _aimSolidMat, 0.026f, 0.026f, loop: true);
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
            if (aimLine == null || striker == null) return;
            Vector3 pull = striker.transform.position - _dragCurrentWorld;
            pull.y = 0f;
            float dist = pull.magnitude;
            if (dist < minDragDistance)
            {
                CurrentAimPower01 = 0f;
                HideAimVisuals();
                return;
            }

            EnsureAimHelpers();

            float power = Mathf.Clamp01((dist - minDragDistance) / (maxDragDistance - minDragDistance));
            CurrentAimPower01 = power;
            Vector3 dir = pull.normalized;
            float y = 0.105f;

            Vector3 start = new Vector3(striker.transform.position.x, y, striker.transform.position.z);
            float strikerR = striker.BaseScale.x * 0.5f;

            // Pull-back tension indicator behind striker (clamped visually so tail ring stays inside frame)
            Color pullCol = Color.Lerp(new Color(1.0f, 0.90f, 0.45f, 0.90f), new Color(1.0f, 0.25f, 0.18f, 0.96f), power);
            float visualPullLen = Mathf.Lerp(0.28f, 0.88f, power);
            Vector3 pullTail = start - dir * visualPullLen;
            _pullLine.enabled = true;
            _pullLine.startColor = new Color(pullCol.r, pullCol.g, pullCol.b, 0.55f);
            _pullLine.endColor = pullCol;
            _pullLine.positionCount = 2;
            _pullLine.SetPosition(0, start);
            _pullLine.SetPosition(1, pullTail);
            DrawRing(_pullTailRing, pullTail, Mathf.Lerp(0.085f, 0.135f, power), pullCol);

            // 1. Check first coin collision (exact circle-circle sweep)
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
                float rSq = combinedR * combinedR;
                if (perpSq >= rSq) continue;

                float t = proj - Mathf.Sqrt(rSq - perpSq);
                if (t > 0.02f && t < bestCoinT)
                {
                    bestCoinT = t;
                    hitCoin = c;
                }
            }

            // 2. Check first inner rail collision
            float railT = ComputeRailHitDistance(start, dir, BoardInnerHalf - strikerR, out Vector3 railNormal);

            bool hitIsCoin = hitCoin != null && bestCoinT < railT;
            float impactT = hitIsCoin ? bestCoinT : railT;
            impactT = Mathf.Clamp(impactT, 0.05f, 12f);
            Vector3 impactPt = start + dir * impactT;

            Color mainCol = Color.Lerp(new Color(1.0f, 0.90f, 0.45f, 0.92f), new Color(1.0f, 0.34f, 0.22f, 0.95f), power);
            aimLine.enabled = true;
            aimLine.startColor = mainCol;
            aimLine.endColor = mainCol;
            aimLine.positionCount = 2;
            aimLine.SetPosition(0, start);
            aimLine.SetPosition(1, impactPt);

            // Ghost striker ring at exact impact point
            DrawRing(_ghostRingLine, impactPt, strikerR, mainCol);

            if (hitIsCoin)
            {
                Vector3 coinCenter = new Vector3(hitCoin.transform.position.x, y, hitCoin.transform.position.z);
                Vector3 pushDir = (coinCenter - impactPt);
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude > 0.0001f)
                {
                    pushDir.Normalize();
                    float align = Mathf.Clamp01(Vector3.Dot(dir, pushDir));
                    float coinLen = Mathf.Clamp(1.0f + (1.4f + power * 1.4f) * align, 0.6f, ComputeRailHitDistance(coinCenter, pushDir, BoardInnerHalf - hitCoin.transform.localScale.x * 0.5f, out _));
                    DrawDashedLine(_targetLine, coinCenter, coinCenter + pushDir * coinLen, new Color(0.98f, 0.95f, 0.85f, 0.95f));

                    // Subtle striker deflection stub (helps avoid fouls/scratches!)
                    Vector3 tangent = dir - pushDir * Vector3.Dot(dir, pushDir);
                    if (tangent.sqrMagnitude > 0.02f)
                    {
                        tangent.Normalize();
                        float deflLen = Mathf.Clamp(0.45f + (1f - align) * (0.6f + power * 0.7f), 0.35f, ComputeRailHitDistance(impactPt, tangent, BoardInnerHalf - strikerR, out _));
                        DrawDashedLine(_deflectLine, impactPt, impactPt + tangent * deflLen, new Color(1.0f, 0.76f, 0.28f, 0.62f));
                    }
                    else
                    {
                        _deflectLine.enabled = false;
                    }
                }
                else
                {
                    _targetLine.enabled = false;
                    _deflectLine.enabled = false;
                }
            }
            else
            {
                // Rail bank-shot rebound preview!
                Vector3 reflectDir = Vector3.Reflect(dir, railNormal);
                reflectDir.y = 0f;
                reflectDir.Normalize();
                float maxRebound = ComputeRailHitDistance(impactPt, reflectDir, BoardInnerHalf - strikerR, out _);
                float reboundLen = Mathf.Clamp(1.2f + power * 2.4f, 0.8f, maxRebound);
                DrawDashedLine(_targetLine, impactPt, impactPt + reflectDir * reboundLen, new Color(0.55f, 0.88f, 1.0f, 0.92f));
                _deflectLine.enabled = false;
            }
        }

        private static float ComputeRailHitDistance(Vector3 origin, Vector3 dir, float limit, out Vector3 normal)
        {
            float bestT = 12f;
            normal = Vector3.back;

            if (dir.x > 0.0001f)
            {
                float t = (limit - origin.x) / dir.x;
                if (t > 0.001f && t < bestT) { bestT = t; normal = Vector3.left; }
            }
            else if (dir.x < -0.0001f)
            {
                float t = (-limit - origin.x) / dir.x;
                if (t > 0.001f && t < bestT) { bestT = t; normal = Vector3.right; }
            }

            if (dir.z > 0.0001f)
            {
                float t = (limit - origin.z) / dir.z;
                if (t > 0.001f && t < bestT) { bestT = t; normal = Vector3.back; }
            }
            else if (dir.z < -0.0001f)
            {
                float t = (-limit - origin.z) / dir.z;
                if (t > 0.001f && t < bestT) { bestT = t; normal = Vector3.forward; }
            }

            return bestT;
        }

        private static void DrawRing(LineRenderer lr, Vector3 center, float radius, Color color)
        {
            if (lr == null) return;
            lr.enabled = true;
            lr.startColor = color;
            lr.endColor = color;
            int count = lr.positionCount;
            for (int i = 0; i < count; i++)
            {
                float a = (i * 2f * Mathf.PI) / count;
                lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, center.y, center.z + Mathf.Sin(a) * radius));
            }
        }

        private static void DrawDashedLine(LineRenderer lr, Vector3 a, Vector3 b, Color color)
        {
            if (lr == null) return;
            lr.enabled = true;
            lr.startColor = color;
            lr.endColor = color;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            float dist = Vector3.Distance(a, b);
            lr.material.mainTextureScale = new Vector2(Mathf.Max(1f, dist * 3.8f), 1f);
        }

        private bool TryGetBoardPoint(Vector2 screenPos, out Vector3 worldPt)
        {
            Ray ray = Camera.main.ScreenPointToRay(screenPos);
            var plane = new Plane(Vector3.up, new Vector3(0f, 0.06f, 0f));
            if (plane.Raycast(ray, out float enter))
            {
                worldPt = ray.GetPoint(enter);
                return true;
            }
            worldPt = Vector3.zero;
            return false;
        }

        private const float StrikerCoinMinClearance = 0.40f; // striker(0.217) + coin(0.165) + small gap

        private bool IsBaselineXValid(float candidateX, float baselineZ)
        {
            foreach (var c in coins)
            {
                if (c == null || c.IsPocketed || !c.gameObject.activeInHierarchy) continue;
                float dx = candidateX - c.transform.position.x;
                float dz = baselineZ - c.transform.position.z;
                if (dx * dx + dz * dz < StrikerCoinMinClearance * StrikerCoinMinClearance) return false;
            }
            return true;
        }

        private float ResolveValidBaselineX(float desiredX)
        {
            desiredX = Mathf.Clamp(desiredX, -baselineLimitX, baselineLimitX);
            float baselineZ = IsPlayerTurn ? playerBaselineZ : aiBaselineZ;
            if (IsBaselineXValid(desiredX, baselineZ)) return desiredX;

            // Collect blocked edge candidates just outside every coin overlapping the baseline
            float moveDir = desiredX - _baselineX;
            float bestCandidate = _baselineX;
            float bestScore = float.MaxValue;
            bool found = false;

            foreach (var c in coins)
            {
                if (c == null || c.IsPocketed || !c.gameObject.activeInHierarchy) continue;
                float dz = baselineZ - c.transform.position.z;
                float sq = StrikerCoinMinClearance * StrikerCoinMinClearance - dz * dz;
                if (sq <= 0f) continue;

                float halfBlock = Mathf.Sqrt(sq) + 0.005f;
                float leftEdge = Mathf.Clamp(c.transform.position.x - halfBlock, -baselineLimitX, baselineLimitX);
                float rightEdge = Mathf.Clamp(c.transform.position.x + halfBlock, -baselineLimitX, baselineLimitX);

                foreach (float edge in new[] { leftEdge, rightEdge })
                {
                    if (!IsBaselineXValid(edge, baselineZ)) continue;

                    // When moving past a coin with keyboard/drag, slightly prefer hopping forward in move direction
                    float dist = Mathf.Abs(edge - desiredX);
                    bool inMoveDir = (moveDir > 0.001f && edge > _baselineX + 0.01f) || (moveDir < -0.001f && edge < _baselineX - 0.01f);
                    float score = inMoveDir && Mathf.Abs(moveDir) < 0.2f ? dist * 0.25f : dist;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestCandidate = edge;
                        found = true;
                    }
                }
            }

            if (found) return bestCandidate;
            return IsBaselineXValid(_baselineX, baselineZ) ? _baselineX : desiredX;
        }

        private bool IsStrikerPlacementValid()
        {
            if (striker == null) return false;
            return IsBaselineXValid(striker.transform.position.x, striker.transform.position.z);
        }

        private void UpdateStrikerPlacement()
        {
            if (striker == null) return;
            CancelSlideIn(snapToTarget: false);
            float z = IsPlayerTurn ? playerBaselineZ : aiBaselineZ;
            Vector3 pos = new Vector3(_baselineX, 0.035f, z);
            striker.ResetPiece(pos);
            striker.SetPlacementGhostMode(true);

            if (strikerRing != null)
            {
                strikerRing.gameObject.SetActive(false);
            }
        }

        private void CancelSlideIn(bool snapToTarget)
        {
            if (_slideInRoutine != null)
            {
                StopCoroutine(_slideInRoutine);
                _slideInRoutine = null;
                if (snapToTarget && striker != null)
                {
                    float z = IsPlayerTurn ? playerBaselineZ : aiBaselineZ;
                    striker.ResetPiece(new Vector3(_baselineX, 0.035f, z));
                    striker.SetPlacementGhostMode(true);
                }
            }
        }

        private void PositionStrikerForTurn(bool playerTurn, bool animate = true)
        {
            _dragMode = DragMode.None;
            CurrentAimPower01 = 0f;
            HideAimVisuals();
            CancelSlideIn(snapToTarget: false);
            IsPlayerTurn = playerTurn;
            float z = playerTurn ? playerBaselineZ : aiBaselineZ;
            _baselineX = 0f;
            // Find nearest clear spot on baseline if center is occupied
            for (int step = 0; step <= 16; step++)
            {
                float offset = (step == 0) ? 0f : ((step % 2 == 1 ? 1 : -1) * ((step + 1) / 2) * 0.25f);
                if (Mathf.Abs(offset) > baselineLimitX) continue;
                _baselineX = offset;
                if (IsBaselineXValid(offset, z)) break;
            }

            if (animate && State == GameState.Playing && !IsConnectingOnline && gameObject.activeInHierarchy && striker != null)
            {
                Vector3 targetPos = new Vector3(_baselineX, 0.035f, z);
                Vector3 startPos = new Vector3(_baselineX, 0.035f, z + (playerTurn ? -0.45f : 0.45f));
                striker.ResetPiece(startPos);
                striker.SetPlacementGhostMode(true);
                _slideInRoutine = StartCoroutine(SlideInStrikerRoutine(startPos, targetPos));
            }
            else
            {
                UpdateStrikerPlacement();
            }
        }

        private IEnumerator SlideInStrikerRoutine(Vector3 startPos, Vector3 targetPos)
        {
            const float dur = 0.22f;
            for (float elapsed = 0f; elapsed < dur; elapsed += Time.deltaTime)
            {
                if (striker == null) { _slideInRoutine = null; yield break; }
                float t = Ease.OutCubic(Mathf.Clamp01(elapsed / dur));
                Vector3 p = Vector3.Lerp(startPos, targetPos, t);
                striker.transform.position = p;
                if (striker.Rb != null) striker.Rb.position = p;
                yield return null;
            }
            if (striker != null)
            {
                striker.ResetPiece(targetPos);
                striker.SetPlacementGhostMode(true);
            }
            _slideInRoutine = null;
        }

        private IEnumerator WaitForSettleRoutine()
        {
            yield return new WaitForSeconds(0.2f);
            float timeout = 8f;
            while (timeout > 0f)
            {
                if (!AnyPieceMoving()) break;
                timeout -= Time.deltaTime;
                yield return null;
            }

            EvaluateTurn();
        }

        private bool AnyPieceMoving()
        {
            float threshSq = settleSpeedThreshold * settleSpeedThreshold;
            if (striker != null && !striker.IsPocketed && !striker.Rb.isKinematic && striker.Rb.linearVelocity.sqrMagnitude > threshSq)
                return true;

            foreach (var c in coins)
            {
                if (c != null && !c.IsPocketed && !c.Rb.isKinematic && c.Rb.linearVelocity.sqrMagnitude > threshSq)
                    return true;
            }
            return false;
        }

        private void EvaluateTurn()
        {
            bool strikerFoul = false;
            bool ownPocketed = false;
            int ownPocketedCount = 0;
            bool queenPocketedNow = false;
            bool queenCoveredNow = false;

            PieceType ownType = IsPlayerTurn ? PieceType.White : PieceType.Black;
            int actorId = IsPlayerTurn ? 1 : 2;

            foreach (var p in _pocketedThisTurn)
            {
                if (p.pieceType == PieceType.Striker) strikerFoul = true;
                else if (p.pieceType == ownType) { ownPocketed = true; ownPocketedCount++; }
                else if (p.pieceType == PieceType.Queen) queenPocketedNow = true;
            }

            // Handle Queen cover logic
            if (queenPocketedNow)
            {
                if (ownPocketed && !strikerFoul)
                {
                    QueenOwner = actorId;
                    _queenPendingThisTurn = false;
                    queenCoveredNow = true;
                    AudioSynth.Instance?.PlayMilestone();
                }
                else if (!strikerFoul)
                {
                    _queenPendingThisTurn = true;
                    _queenPendingOwner = actorId;
                    QueenOwner = -1;
                }
                else
                {
                    ReturnPieceToCenter(PieceType.Queen);
                    QueenOwner = 0;
                    _queenPendingThisTurn = false;
                }
            }
            else if (_queenPendingThisTurn)
            {
                if (_queenPendingOwner == actorId && ownPocketed && !strikerFoul)
                {
                    QueenOwner = actorId;
                    _queenPendingThisTurn = false;
                    queenCoveredNow = true;
                    AudioSynth.Instance?.PlayMilestone();
                }
                else if (_queenPendingOwner == actorId)
                {
                    ReturnPieceToCenter(PieceType.Queen);
                    QueenOwner = 0;
                    _queenPendingThisTurn = false;
                }
            }

            if (strikerFoul)
            {
                ReturnPieceToCenter(ownType);
                EmitTurnCallout("FOUL!", new Color(1.0f, 0.36f, 0.28f), 1);
            }
            else if (queenCoveredNow)
            {
                EmitTurnCallout("QUEEN COVERED!", new Color(1.0f, 0.85f, 0.28f), 2);
            }
            else if (QueenOwner == -1 && queenPocketedNow)
            {
                EmitTurnCallout("COVER QUEEN!", new Color(1.0f, 0.56f, 0.32f), 3);
            }
            else if (ownPocketedCount >= 2)
            {
                string txt = ownPocketedCount == 2 ? "DOUBLE!" : $"{ownPocketedCount}x COMBO!";
                EmitTurnCallout(txt, new Color(1.0f, 0.88f, 0.35f), 4);
            }
            else if (ownPocketedCount == 1)
            {
                EmitTurnCallout("NICE SHOT!", new Color(0.98f, 0.96f, 0.88f), 0);
            }

            RecountPieces();

            if (WhiteRemaining == 0)
            {
                StatusBanner = "WHITE WINS!";
                HudDirty?.Invoke();
                Win();
                return;
            }

            if (BlackRemaining == 0)
            {
                StatusBanner = VersusAi ? "AI WINS!" : "BLACK WINS!";
                HudDirty?.Invoke();
                Lose();
                return;
            }

            bool keepTurn = !strikerFoul && (ownPocketed || queenPocketedNow);
            bool nextPlayerTurn = keepTurn ? IsPlayerTurn : !IsPlayerTurn;

            PositionStrikerForTurn(nextPlayerTurn);

            if (strikerFoul)
            {
                StatusBanner = IsOnlineMode
                    ? "FOUL!"
                    : (nextPlayerTurn ? "FOUL! WHITE'S TURN" : (VersusAi ? "FOUL! AI'S TURN" : "FOUL! BLACK'S TURN"));
            }
            else if (QueenOwner == -1)
            {
                StatusBanner = IsOnlineMode
                    ? "COVER THE QUEEN!"
                    : (nextPlayerTurn ? "COVER THE QUEEN!" : (VersusAi ? "AI COVERING QUEEN..." : "BLACK: COVER THE QUEEN!"));
            }
            else
            {
                StatusBanner = IsOnlineMode
                    ? (nextPlayerTurn ? "HOST'S TURN" : "OPPONENT'S TURN")
                    : (nextPlayerTurn
                        ? (VersusAi ? "YOUR TURN — DRAG BACK TO SHOOT" : "WHITE'S TURN — SLIDE OR SHOOT")
                        : (VersusAi ? "AI THINKING..." : "BLACK'S TURN — SLIDE OR SHOOT"));
            }

            if (!nextPlayerTurn && VersusAi && !IsOnlineMode)
            {
                Phase = TurnPhase.AiThinking;
                PublishNetState();
                HudDirty?.Invoke();
                StartCoroutine(AiTurnRoutine());
            }
            else
            {
                Phase = TurnPhase.Positioning;
                PublishNetState();
                HudDirty?.Invoke();
            }
        }

        private void EmitTurnCallout(string text, Color color, int colorKind)
        {
            ShowCallout(text, color);
            if (IsOnlineMode && IsLocalPlayerHost)
            {
                CarromNetworkGame.Instance?.NotifyCalloutRpc(text, colorKind);
            }
        }

        private void ReturnPieceToCenter(PieceType type)
        {
            for (int i = 0; i < coins.Count; i++)
            {
                var c = coins[i];
                if (c != null && c.pieceType == type && c.IsPocketed)
                {
                    Vector3 spot = FindClearCenterSpot();
                    c.ResetPiece(spot);
                    if (IsOnlineMode && IsLocalPlayerHost)
                    {
                        CarromNetworkGame.Instance?.NotifyPieceReturnedRpc(i, spot);
                    }
                    return;
                }
            }
        }

        public void ApplyNetworkPiecePocketed(int coinIndex, Vector3 pocketCenter)
        {
            if (IsLocalPlayerHost || coinIndex < 0 || coinIndex >= coins.Count) return;
            var c = coins[coinIndex];
            if (c != null) c.Pocket(pocketCenter, fromNetwork: true);
        }

        public void ApplyNetworkPieceReturned(int coinIndex, Vector3 pos)
        {
            if (IsLocalPlayerHost || coinIndex < 0 || coinIndex >= coins.Count) return;
            var c = coins[coinIndex];
            if (c != null) c.ResetPiece(pos);
        }

        private Vector3 FindClearCenterSpot()
        {
            // Search outward in concentric rings so returned Queen/coins never spawn overlapping another piece
            float[] rings = { 0f, 0.36f, 0.72f, 1.08f, 1.44f, 1.80f };
            for (int rIdx = 0; rIdx < rings.Length; rIdx++)
            {
                float r = rings[rIdx];
                int slots = rIdx == 0 ? 1 : 12 + (rIdx - 1) * 4;
                for (int i = 0; i < slots; i++)
                {
                    float angle = (i * 2f * Mathf.PI) / slots;
                    Vector3 candidate = new Vector3(Mathf.Cos(angle) * r, 0.049f, Mathf.Sin(angle) * r);
                    bool clear = true;
                    foreach (var c in coins)
                    {
                        if (c == null || c.IsPocketed) continue;
                        if (Vector2.Distance(new Vector2(candidate.x, candidate.z),
                            new Vector2(c.transform.position.x, c.transform.position.z)) < 0.35f)
                        {
                            clear = false;
                            break;
                        }
                    }
                    if (clear && striker != null && !striker.IsPocketed)
                    {
                        if (Vector2.Distance(new Vector2(candidate.x, candidate.z),
                            new Vector2(striker.transform.position.x, striker.transform.position.z)) < 0.42f)
                        {
                            clear = false;
                        }
                    }
                    if (clear) return candidate;
                }
            }
            return new Vector3(0f, 0.049f, 0f);
        }

        private void RecountPieces()
        {
            int w = 0, b = 0;
            foreach (var c in coins)
            {
                if (c == null || c.IsPocketed) continue;
                if (c.pieceType == PieceType.White) w++;
                else if (c.pieceType == PieceType.Black) b++;
            }
            WhiteRemaining = w;
            BlackRemaining = b;
        }

        private IEnumerator AiTurnRoutine()
        {
            yield return new WaitForSeconds(0.75f);
            if (State != GameState.Playing) yield break;

            CarromPiece bestTarget = null;
            Vector3 bestShotDir = Vector3.back;
            float bestScore = float.MaxValue;

            foreach (var c in coins)
            {
                if (c == null || c.IsPocketed) continue;
                if (c.pieceType != PieceType.Black && c.pieceType != PieceType.Queen) continue;

                foreach (var pocket in PocketPositions)
                {
                    Vector3 toPocket = pocket - c.transform.position;
                    toPocket.y = 0f;
                    float distToPocket = toPocket.magnitude;
                    Vector3 ghostPos = c.transform.position - toPocket.normalized * 0.38f;

                    float distToShot = Vector3.Distance(striker.transform.position, ghostPos);
                    Vector3 shotDir = ghostPos - striker.transform.position;
                    shotDir.y = 0f;
                    if (shotDir.sqrMagnitude < 0.01f) continue;

                    float align = Vector3.Dot(shotDir.normalized, toPocket.normalized);
                    if (align < 0.25f) continue;

                    float score = distToPocket + distToShot * 0.6f - align * 2.5f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestTarget = c;
                        bestShotDir = shotDir.normalized;
                    }
                }
            }

            if (bestTarget == null)
            {
                // Fallback: shoot toward center cluster
                bestShotDir = (Vector3.zero - striker.transform.position).normalized;
            }

            float minP = Mathf.Min(aiMinPower, aiMaxPower);
            float maxP = Mathf.Max(aiMinPower, aiMaxPower);
            float power = UnityEngine.Random.Range(minP, maxP);
            FireShot(bestShotDir, power);
        }

        private void SetState(GameState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }
    }
}
