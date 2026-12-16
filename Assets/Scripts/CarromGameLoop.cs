using System;
using System.Collections;
using System.Collections.Generic;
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
    public class CarromGameLoop : MonoBehaviour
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
        public float settleSpeedThreshold = 0.06f;
        public float baselineLimitX = 2.05f;
        public float playerBaselineZ = -2.75f;
        public float aiBaselineZ = 2.75f;

        public GameState State { get; private set; } = GameState.Title;
        public TurnPhase Phase { get; private set; } = TurnPhase.Positioning;
        public bool IsPlayerTurn { get; private set; } = true;
        public bool VersusAi { get; set; } = true;
        public bool IsOnlineMode { get; private set; }
        public bool IsLocalPlayerHost => !IsOnlineMode || (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsServer);
        public bool CanLocalPlayerAct => !IsOnlineMode ? (IsPlayerTurn || !VersusAi) : (IsLocalPlayerHost ? IsPlayerTurn : !IsPlayerTurn);

        public int WhiteRemaining { get; private set; } = 9;
        public int BlackRemaining { get; private set; } = 9;
        public int QueenOwner { get; private set; } // 0 = on board, 1 = player covered, 2 = AI covered, -1 = pending cover
        public string StatusBanner { get; private set; } = "YOUR TURN — SLIDE & FLICK";
        public bool PlayerWon { get; private set; }

        public event Action<GameState> StateChanged;
        public event Action HudDirty;

        private readonly List<CarromPiece> _pocketedThisTurn = new List<CarromPiece>();
        private bool _queenPendingThisTurn;
        private int _queenPendingOwner;
        private float _baselineX;
        private bool _isDraggingAim;
        private Vector3 _dragCurrentWorld;
        private Material _strikerRingMat;

        private static readonly Vector3[] PocketPositions =
        {
            new Vector3(-3.55f, 0.06f, -3.55f),
            new Vector3( 3.55f, 0.06f, -3.55f),
            new Vector3(-3.55f, 0.06f,  3.55f),
            new Vector3( 3.55f, 0.06f,  3.55f)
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
            if (strikerRing != null)
            {
                var r = strikerRing.GetComponent<Renderer>();
                if (r != null) _strikerRingMat = r.material;
            }
        }

        private void Start()
        {
            CarromCameraRig.Instance?.SetGameplayMode(false);
            if (aimLine != null) aimLine.enabled = false;
            PositionStrikerForTurn(true);
            RecountPieces();
            HudDirty?.Invoke();
        }

        private void Update()
        {
            if (State == GameState.Title)
            {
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

                if (CanLocalPlayerAct && (Phase == TurnPhase.Positioning || Phase == TurnPhase.Aiming))
                {
                    HandlePlayerInput();
                }
            }
            else if (State == GameState.Paused)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    Resume();
                }
            }
        }

        public void StartRun()
        {
            if (State != GameState.Title) return;
            IsOnlineMode = false;
            VersusAi = true;
            AudioSynth.Instance?.PlayUiClick();
            SetState(GameState.Playing);
            CarromCameraRig.Instance?.SetGameplayMode(true, false);
            IsPlayerTurn = true;
            Phase = TurnPhase.Positioning;
            PositionStrikerForTurn(true);
            StatusBanner = "YOUR TURN — DRAG BACK TO SHOOT";
            HudDirty?.Invoke();
        }

        public void StartOnlineAsHost(string joinCode)
        {
            IsOnlineMode = true;
            VersusAi = false;
            AudioSynth.Instance?.PlayUiClick();
            SetState(GameState.Playing);
            CarromCameraRig.Instance?.SetGameplayMode(true, false);
            IsPlayerTurn = true;
            Phase = TurnPhase.Positioning;
            PositionStrikerForTurn(true);
            StatusBanner = $"ROOM {joinCode} — WHITE TURN (HOST)";
            PublishNetState();
            HudDirty?.Invoke();
        }

        public void StartOnlineAsClient()
        {
            IsOnlineMode = true;
            VersusAi = false;
            AudioSynth.Instance?.PlayUiClick();
            SetState(GameState.Playing);
            CarromCameraRig.Instance?.SetGameplayMode(true, true);
            HudDirty?.Invoke();
        }

        public void ApplyNetworkState(
            GameState netState, TurnPhase netPhase, bool isHostTurn,
            int whiteRem, int blackRem, int queenOwner, bool hostWon, string banner)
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
            StatusBanner = banner;
            if (stateChanged) StateChanged?.Invoke(State);
            HudDirty?.Invoke();
        }

        private void PublishNetState()
        {
            if (!IsOnlineMode || !IsLocalPlayerHost) return;
            CarromNetworkGame.Instance?.PublishHostState(
                State, Phase, IsPlayerTurn,
                WhiteRemaining, BlackRemaining, QueenOwner, PlayerWon, StatusBanner);
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            Time.timeScale = 0f;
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
            Time.timeScale = 1f;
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
                CarromNetworkGame.Instance?.SubmitBaselineRpc(targetX);
                return;
            }
            _baselineX = targetX;
            UpdateStrikerPlacement();
        }

        public void SetBaselineX(float x)
        {
            _baselineX = Mathf.Clamp(x, -baselineLimitX, baselineLimitX);
            UpdateStrikerPlacement();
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
            if (strikerRing != null) strikerRing.gameObject.SetActive(false);

            float impulse = Mathf.Lerp(minShotImpulse, maxShotImpulse, power01) * shotForceMultiplier;
            striker.Rb.isKinematic = false;
            striker.Rb.AddForce(direction * impulse, ForceMode.Impulse);
            AudioSynth.Instance?.PlayWoodClack(0.45f + power01 * 0.4f);

            Phase = TurnPhase.Simulating;
            PublishNetState();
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
                        CarromNetworkGame.Instance?.SubmitBaselineRpc(nextX);
                    }
                    else
                    {
                        _baselineX = nextX;
                        UpdateStrikerPlacement();
                    }
                    HudDirty?.Invoke();
                }
            }

            var mouse = Mouse.current;
            if (mouse == null || Camera.main == null) return;

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (!pointerOverUi && mouse.leftButton.wasPressedThisFrame && Phase == TurnPhase.Positioning)
            {
                if (TryGetBoardPoint(mouse.position.ReadValue(), out Vector3 hitPt))
                {
                    float dist = Vector2.Distance(new Vector2(hitPt.x, hitPt.z),
                        new Vector2(striker.transform.position.x, striker.transform.position.z));
                    if (dist <= 0.75f && IsStrikerPlacementValid())
                    {
                        _isDraggingAim = true;
                        Phase = TurnPhase.Aiming;
                        _dragCurrentWorld = hitPt;
                    }
                }
            }

            if (_isDraggingAim && mouse.leftButton.isPressed)
            {
                if (TryGetBoardPoint(mouse.position.ReadValue(), out Vector3 hitPt))
                {
                    _dragCurrentWorld = hitPt;
                    UpdateAimVisual();
                }
            }

            if (_isDraggingAim && mouse.leftButton.wasReleasedThisFrame)
            {
                _isDraggingAim = false;
                if (aimLine != null) aimLine.enabled = false;

                Vector3 pull = striker.transform.position - _dragCurrentWorld;
                pull.y = 0f;
                float dist = pull.magnitude;
                if (dist >= minDragDistance)
                {
                    float power = Mathf.Clamp01((dist - minDragDistance) / (maxDragDistance - minDragDistance));
                    float clampedPower = Mathf.Max(0.18f, power);
                    if (IsOnlineMode && !IsLocalPlayerHost)
                    {
                        Phase = TurnPhase.Simulating;
                        CarromNetworkGame.Instance?.SubmitShotRpc(pull.normalized, clampedPower);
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

        private void UpdateAimVisual()
        {
            if (aimLine == null || striker == null) return;
            Vector3 pull = striker.transform.position - _dragCurrentWorld;
            pull.y = 0f;
            float dist = pull.magnitude;
            if (dist < minDragDistance)
            {
                aimLine.enabled = false;
                return;
            }

            float power = Mathf.Clamp01((dist - minDragDistance) / (maxDragDistance - minDragDistance));
            Vector3 dir = pull.normalized;
            aimLine.enabled = true;
            aimLine.positionCount = 2;
            aimLine.SetPosition(0, striker.transform.position + Vector3.up * 0.03f);
            aimLine.SetPosition(1, striker.transform.position + dir * (0.6f + power * 2.4f) + Vector3.up * 0.03f);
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

        private bool IsStrikerPlacementValid()
        {
            if (striker == null) return false;
            Vector3 pos = striker.transform.position;
            foreach (var c in coins)
            {
                if (c == null || c.IsPocketed || !c.gameObject.activeInHierarchy) continue;
                float d = Vector2.Distance(new Vector2(pos.x, pos.z),
                    new Vector2(c.transform.position.x, c.transform.position.z));
                if (d < 0.46f) return false;
            }
            return true;
        }

        private void UpdateStrikerPlacement()
        {
            if (striker == null) return;
            float z = IsPlayerTurn ? playerBaselineZ : aiBaselineZ;
            Vector3 pos = new Vector3(_baselineX, 0.07f, z);
            striker.ResetPiece(pos);
            striker.Rb.isKinematic = true;

            if (strikerRing != null)
            {
                strikerRing.gameObject.SetActive(true);
                strikerRing.position = new Vector3(pos.x, 0.015f, pos.z);
                if (_strikerRingMat != null)
                {
                    _strikerRingMat.color = IsStrikerPlacementValid() ? Palette.StrikerGold : Palette.FoulRed;
                }
            }
        }

        private void PositionStrikerForTurn(bool playerTurn)
        {
            IsPlayerTurn = playerTurn;
            _baselineX = 0f;
            // Find nearest clear spot on baseline if center is occupied
            for (int step = 0; step <= 16; step++)
            {
                float offset = (step == 0) ? 0f : ((step % 2 == 1 ? 1 : -1) * ((step + 1) / 2) * 0.25f);
                if (Mathf.Abs(offset) > baselineLimitX) continue;
                _baselineX = offset;
                UpdateStrikerPlacement();
                if (IsStrikerPlacementValid()) break;
            }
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
            bool queenPocketedNow = false;

            PieceType ownType = IsPlayerTurn ? PieceType.White : PieceType.Black;
            int actorId = IsPlayerTurn ? 1 : 2;

            foreach (var p in _pocketedThisTurn)
            {
                if (p.pieceType == PieceType.Striker) strikerFoul = true;
                else if (p.pieceType == ownType) ownPocketed = true;
                else if (p.pieceType == PieceType.Queen) queenPocketedNow = true;
            }

            // Handle Queen cover logic
            if (queenPocketedNow)
            {
                if (ownPocketed && !strikerFoul)
                {
                    QueenOwner = actorId;
                    _queenPendingThisTurn = false;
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
                StatusBanner = nextPlayerTurn ? "FOUL! YOUR TURN" : "FOUL! AI'S TURN";
            }
            else if (QueenOwner == -1)
            {
                StatusBanner = nextPlayerTurn ? "COVER THE QUEEN!" : "AI COVERING QUEEN...";
            }
            else
            {
                StatusBanner = nextPlayerTurn
                    ? "YOUR TURN — DRAG BACK TO SHOOT"
                    : (VersusAi ? "AI THINKING..." : "BLACK'S TURN — DRAG BACK TO SHOOT");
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

        private void ReturnPieceToCenter(PieceType type)
        {
            foreach (var c in coins)
            {
                if (c != null && c.pieceType == type && c.IsPocketed)
                {
                    Vector3 spot = FindClearCenterSpot();
                    c.ResetPiece(spot);
                    return;
                }
            }
        }

        private Vector3 FindClearCenterSpot()
        {
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                float r = (i == 0) ? 0f : 0.48f;
                Vector3 candidate = new Vector3(Mathf.Cos(angle) * r, 0.06f, Mathf.Sin(angle) * r);
                bool clear = true;
                foreach (var c in coins)
                {
                    if (c == null || c.IsPocketed) continue;
                    if (Vector2.Distance(new Vector2(candidate.x, candidate.z),
                        new Vector2(c.transform.position.x, c.transform.position.z)) < 0.46f)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear) return candidate;
            }
            return new Vector3(0f, 0.06f, 0f);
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
                    Vector3 ghostPos = c.transform.position - toPocket.normalized * 0.44f;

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
