using System;
using System.Collections;
using System.Collections.Generic;
using GameHub;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TicTacToe
{
    /// <summary>
    /// Single owner of Tic-Tac-Toe state, Classic & Infinite (3-Mark) rules, Minimax AI,
    /// turn timer, series scoreboard/streaks, hover preview, win beam, and modular online sync.
    /// Completely independent of Carrom.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class TicTacToeGameLoop : MonoBehaviour
    {
        public static TicTacToeGameLoop Instance { get; private set; }

        [Header("Board & Swappable Placeholder Prefabs")]
        public List<TicTacToeCell> cells = new List<TicTacToeCell>(9);
        public GameObject pieceXPrefab;
        public GameObject pieceOPrefab;
        public Transform winBeam;
        public Material ghostXMat;
        public Material ghostOMat;

        [Header("Match Defaults")]
        public TttRuleMode ruleMode = TttRuleMode.Classic;
        public TttSeriesFormat seriesFormat = TttSeriesFormat.BestOf3;
        public TttDifficulty aiDifficulty = TttDifficulty.Unbeatable;
        public bool randomizeFirstTurn = true;
        public bool timerEnabled = true;
        public float turnDurationSeconds = 10f;
        public float aiThinkDelaySeconds = 0.48f;
        public string mainMenuSceneName = "MainMenu";

        public TttGameState State { get; private set; } = TttGameState.Playing;
        public TttMark CurrentTurn { get; private set; } = TttMark.X;
        public TttMark Winner { get; private set; } = TttMark.None;
        public int WinLineIndex { get; private set; } = -1;
        public bool IsDraw { get; private set; }

        public bool VersusAi { get; private set; } = true;
        public bool IsOnlineMode { get; private set; }
        public bool IsConnectingOnline { get; private set; }
        public bool IsWaitingForOpponent { get; private set; }
        public bool OnlineConnectFailed { get; private set; }
        public string ActiveJoinCode { get; private set; } = string.Empty;
        public bool IsLocalHost => !IsOnlineMode || (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer);
        public TttMark LocalOnlineMark => IsLocalHost ? TttMark.X : TttMark.O;
        public bool CanLocalPlayerAct =>
            State == TttGameState.Playing
            && !IsConnectingOnline
            && !IsWaitingForOpponent
            && (!IsOnlineMode
                ? (!VersusAi || CurrentTurn == TttMark.X)
                : CurrentTurn == LocalOnlineMark);

        public int XWins { get; private set; }
        public int OWins { get; private set; }
        public int Draws { get; private set; }
        public TttMark StreakMark { get; private set; } = TttMark.None;
        public int StreakCount { get; private set; }
        public int RoundNumber { get; private set; } = 1;
        public int WinsNeeded => seriesFormat == TttSeriesFormat.BestOf3 ? 2 : (seriesFormat == TttSeriesFormat.BestOf5 ? 3 : int.MaxValue);
        public bool IsSeriesComplete => seriesFormat != TttSeriesFormat.FreePlay && (XWins >= WinsNeeded || OWins >= WinsNeeded);
        public TttMark SeriesChampion => !IsSeriesComplete ? TttMark.None : (XWins >= WinsNeeded ? TttMark.X : TttMark.O);
        public float TimeRemaining { get; private set; } = 10f;
        public string StatusBanner { get; private set; } = "X'S TURN";

        public event Action StateDirty;

        private readonly TicTacToeBoard _board = new TicTacToeBoard(TttRuleMode.Classic);
        private int _hoveredCell = -1;
        private GameObject _ghostPreview;
        private TttMark _ghostMark = TttMark.None;
        private int _lastTickSecond = -1;
        private float _lastTimerNetPublish;
        private Coroutine _aiRoutine;
        private string _lastBoardPacked = string.Empty;
        private TicTacToeVfx _vfx;

        private static readonly Color BurstColorX = new Color(0.96f, 0.30f, 0.30f, 1f);
        private static readonly Color BurstColorO = new Color(0.24f, 0.65f, 1.0f, 1f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1f;
            if (winBeam != null) winBeam.gameObject.SetActive(false);
            _vfx = GetComponent<TicTacToeVfx>();
            if (_vfx == null) _vfx = gameObject.AddComponent<TicTacToeVfx>();
        }

        private void Start()
        {
            var mode = LaunchHandoff.Consume(out string joinCode);
            switch (mode)
            {
                case HubLaunchMode.SoloAi:
                    StartSoloMatch();
                    break;
                case HubLaunchMode.Local2P:
                    StartLocalTwoPlayerMatch();
                    break;
                case HubLaunchMode.OnlineHost:
                    BeginConnectingOnline(true);
                    _ = EnsureSessionService().HostSessionAsync(
                        maxPlayers: 2,
                        onSuccess: code => StartOnlineAsHost(code),
                        onFailure: msg => SetConnectionStatus(msg, failed: true));
                    break;
                case HubLaunchMode.OnlineJoin:
                    BeginConnectingOnline(false);
                    _ = EnsureSessionService().JoinSessionAsync(
                        joinCode,
                        onSuccess: StartOnlineAsClient,
                        onFailure: msg => SetConnectionStatus(msg, failed: true));
                    break;
                case HubLaunchMode.None:
                default:
                    // NGO EnableSceneManagement reloads the scene on clients after Relay connect —
                    // stay in online client mode instead of falling back to Solo AI!
                    if (NetworkManager.Singleton != null
                        && NetworkManager.Singleton.IsListening
                        && NetworkManager.Singleton.IsClient
                        && !NetworkManager.Singleton.IsServer)
                    {
                        EnsureSessionService().EnsureNetworkCallbacksHooked();
                        StartOnlineAsClient();
                    }
                    else
                    {
                        StartSoloMatch();
                    }
                    break;
            }
        }

        private void OnDestroy()
        {
            if (MultiplayerSessionService.Instance != null)
            {
                MultiplayerSessionService.Instance.OpponentJoinedEvent -= HandleOpponentJoined;
                MultiplayerSessionService.Instance.OpponentDisconnectedEvent -= HandleOpponentDisconnected;
            }
        }

        private void HandleOpponentJoined()
        {
            if (!IsOnlineMode || !IsLocalHost || !IsWaitingForOpponent) return;
            BeginOnlineHostMatch();
        }

        private void HandleOpponentDisconnected(string message)
        {
            if (!IsOnlineMode) return;
            StopAiRoutine();
            HideGhost();
            IsWaitingForOpponent = false;
            IsConnectingOnline = true;
            OnlineConnectFailed = true;
            StatusBanner = message;
            StateDirty?.Invoke();
        }

        private MultiplayerSessionService EnsureSessionService()
        {
            var svc = MultiplayerSessionService.GetOrCreatePersistent();
            svc.OpponentJoinedEvent -= HandleOpponentJoined;
            svc.OpponentJoinedEvent += HandleOpponentJoined;
            svc.OpponentDisconnectedEvent -= HandleOpponentDisconnected;
            svc.OpponentDisconnectedEvent += HandleOpponentDisconnected;
            svc.EnsureNetworkCallbacksHooked();
            return svc;
        }

        public void CopyJoinCode()
        {
            string code = !string.IsNullOrEmpty(ActiveJoinCode)
                ? ActiveJoinCode
                : (MultiplayerSessionService.Instance != null ? MultiplayerSessionService.Instance.JoinCode : string.Empty);
            if (!string.IsNullOrEmpty(code)) GUIUtility.systemCopyBuffer = code;
        }

        public void StartSoloMatch()
        {
            StopAiRoutine();
            IsOnlineMode = false;
            IsConnectingOnline = false;
            IsWaitingForOpponent = false;
            OnlineConnectFailed = false;
            ActiveJoinCode = string.Empty;
            VersusAi = true;
            ResetSeries();
            BeginRound(firstRound: true);
        }

        public void StartLocalTwoPlayerMatch()
        {
            StopAiRoutine();
            IsOnlineMode = false;
            IsConnectingOnline = false;
            IsWaitingForOpponent = false;
            OnlineConnectFailed = false;
            ActiveJoinCode = string.Empty;
            VersusAi = false;
            ResetSeries();
            BeginRound(firstRound: true);
        }

        public void BeginConnectingOnline(bool isHost)
        {
            StopAiRoutine();
            IsOnlineMode = true;
            IsConnectingOnline = true;
            IsWaitingForOpponent = false;
            OnlineConnectFailed = false;
            VersusAi = false;
            timerEnabled = true;
            State = TttGameState.Playing;
            StatusBanner = isHost ? "Creating online room..." : "Joining online room...";
            StateDirty?.Invoke();
        }

        public void SetConnectionStatus(string message, bool failed = false)
        {
            StatusBanner = message;
            if (failed)
            {
                IsWaitingForOpponent = false;
                OnlineConnectFailed = true;
            }
            StateDirty?.Invoke();
        }

        public void StartOnlineAsHost(string joinCode)
        {
            IsOnlineMode = true;
            IsConnectingOnline = false;
            OnlineConnectFailed = false;
            VersusAi = false;
            ActiveJoinCode = joinCode ?? string.Empty;
            ResetSeries();
            var svc = EnsureSessionService();
            if (svc.HasOpponent)
            {
                BeginOnlineHostMatch();
            }
            else
            {
                IsWaitingForOpponent = true;
                StatusBanner = $"ROOM CODE: {ActiveJoinCode}\nShare this code with your opponent to start!";
                PublishNetState();
                StateDirty?.Invoke();
            }
        }

        private void BeginOnlineHostMatch()
        {
            IsWaitingForOpponent = false;
            IsConnectingOnline = false;
            OnlineConnectFailed = false;
            ResetSeries();
            BeginRound(firstRound: true);
            PublishNetState();
            StateDirty?.Invoke();
        }

        public void StartOnlineAsClient()
        {
            IsOnlineMode = true;
            IsConnectingOnline = false;
            IsWaitingForOpponent = false;
            OnlineConnectFailed = false;
            VersusAi = false;
            if (MultiplayerSessionService.Instance != null && !string.IsNullOrEmpty(MultiplayerSessionService.Instance.JoinCode))
            {
                ActiveJoinCode = MultiplayerSessionService.Instance.JoinCode;
            }
            State = TttGameState.Playing;
            StatusBanner = "Connected — syncing board...";
            TicTacToeNetworkGame.Instance?.ForceSyncToLocalLoop();
            StateDirty?.Invoke();
        }

        public void StartNextRound()
        {
            if (IsOnlineMode && !IsLocalHost)
            {
                TicTacToeNetworkGame.Instance?.RequestRematchRpc();
                return;
            }
            StopAiRoutine();
            if (IsSeriesComplete)
            {
                ResetSeries();
                BeginRound(firstRound: true);
            }
            else
            {
                RoundNumber++;
                BeginRound(firstRound: false);
            }
        }

        public void CycleSeriesFormat()
        {
            var next = seriesFormat switch
            {
                TttSeriesFormat.BestOf3 => TttSeriesFormat.BestOf5,
                TttSeriesFormat.BestOf5 => TttSeriesFormat.FreePlay,
                _ => TttSeriesFormat.BestOf3
            };
            SetSeriesFormat(next);
        }

        public void SetSeriesFormat(TttSeriesFormat nextFormat, bool fromNetworkRequest = false)
        {
            if (IsOnlineMode && !IsLocalHost && !fromNetworkRequest)
            {
                TicTacToeNetworkGame.Instance?.RequestSeriesFormatRpc((int)nextFormat);
                return;
            }
            seriesFormat = nextFormat;
            TicTacToeAudio.Instance?.PlayClick();
            StopAiRoutine();
            ResetSeries();
            BeginRound(firstRound: true);
        }

        public void SetRuleMode(TttRuleMode nextMode, bool fromNetworkRequest = false)
        {
            if (IsOnlineMode && !IsLocalHost && !fromNetworkRequest)
            {
                TicTacToeNetworkGame.Instance?.RequestRuleModeRpc((int)nextMode);
                return;
            }
            if (ruleMode == nextMode && State == TttGameState.Playing) return;
            ruleMode = nextMode;
            TicTacToeAudio.Instance?.PlayClick();
            StopAiRoutine();
            BeginRound(firstRound: false);
        }

        public void CycleDifficulty()
        {
            aiDifficulty = aiDifficulty switch
            {
                TttDifficulty.Easy => TttDifficulty.Medium,
                TttDifficulty.Medium => TttDifficulty.Unbeatable,
                _ => TttDifficulty.Easy
            };
            TicTacToeAudio.Instance?.PlayClick();
            StateDirty?.Invoke();
        }

        public void ToggleTimer()
        {
            if (IsOnlineMode && !IsLocalHost) return;
            timerEnabled = !timerEnabled;
            TimeRemaining = turnDurationSeconds;
            _lastTickSecond = -1;
            TicTacToeAudio.Instance?.PlayClick();
            PublishNetState();
            StateDirty?.Invoke();
        }

        public void Pause()
        {
            if (State != TttGameState.Playing) return;
            Time.timeScale = 0f;
            HideGhost();
            State = TttGameState.Paused;
            TicTacToeAudio.Instance?.PlayClick();
            StateDirty?.Invoke();
        }

        public void Resume()
        {
            if (State != TttGameState.Paused) return;
            Time.timeScale = 1f;
            State = TttGameState.Playing;
            TicTacToeAudio.Instance?.PlayClick();
            StateDirty?.Invoke();
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            if (MultiplayerSessionService.Instance != null)
            {
                _ = MultiplayerSessionService.Instance.LeaveSessionAsync();
            }
            else if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }
            SceneManager.LoadScene(mainMenuSceneName);
        }

        private void ResetSeries()
        {
            XWins = 0;
            OWins = 0;
            Draws = 0;
            StreakMark = TttMark.None;
            StreakCount = 0;
            RoundNumber = 1;
        }

        private void BeginRound(bool firstRound)
        {
            _board.Reset(ruleMode);
            Winner = TttMark.None;
            WinLineIndex = -1;
            IsDraw = false;
            State = TttGameState.Playing;
            TimeRemaining = turnDurationSeconds;
            _lastTickSecond = -1;
            _hoveredCell = -1;
            HideGhost();

            if (winBeam != null) winBeam.gameObject.SetActive(false);
            foreach (var c in cells)
            {
                if (c != null) c.ClearVisual();
            }

            if (firstRound && randomizeFirstTurn)
                CurrentTurn = UnityEngine.Random.value < 0.5f ? TttMark.X : TttMark.O;
            else if (!firstRound)
                CurrentTurn = TicTacToeBoard.OpponentOf(CurrentTurn);
            else
                CurrentTurn = TttMark.X;

            _lastBoardPacked = _board.PackState();
            UpdateTurnBanner();
            RefreshExpiringWarnings();
            PublishNetState();
            StateDirty?.Invoke();

            if (!IsOnlineMode && VersusAi && CurrentTurn == TttMark.O)
            {
                _aiRoutine = StartCoroutine(AiMoveRoutine());
            }
        }

        private void Update()
        {
            if (State == TttGameState.Playing)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    Pause();
                    return;
                }

                if (!IsConnectingOnline && !IsWaitingForOpponent && timerEnabled && IsLocalHost)
                {
                    TimeRemaining -= Time.deltaTime;
                    int sec = Mathf.CeilToInt(TimeRemaining);
                    if (sec <= 3 && sec >= 1 && sec != _lastTickSecond)
                    {
                        _lastTickSecond = sec;
                        TicTacToeAudio.Instance?.PlayTimerTick();
                    }

                    if (IsOnlineMode && Time.unscaledTime - _lastTimerNetPublish >= 0.25f)
                    {
                        _lastTimerNetPublish = Time.unscaledTime;
                        PublishNetState();
                    }

                    if (TimeRemaining <= 0f)
                    {
                        AutoPlayRandomOnTimeout();
                        return;
                    }
                    StateDirty?.Invoke();
                }
                else if (!IsConnectingOnline && !IsWaitingForOpponent && timerEnabled && IsOnlineMode && !IsLocalHost)
                {
                    // Smooth visual countdown on clients between host snapshots
                    TimeRemaining = Mathf.Max(0f, TimeRemaining - Time.deltaTime);
                }

                if (CanLocalPlayerAct)
                {
                    UpdatePointerInteraction();
                }
                else
                {
                    SetHoveredCell(-1);
                    HideGhost();
                }
            }
            else if (State == TttGameState.Paused)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame) Resume();
            }
        }

        private void AutoPlayRandomOnTimeout()
        {
            var open = _board.GetOpenCells();
            if (open.Count == 0) return;
            int pick = open[UnityEngine.Random.Range(0, open.Count)];
            TryPlaceMove(pick, CurrentTurn);
        }

        private void UpdatePointerInteraction()
        {
            var mouse = Mouse.current;
            if (mouse == null || Camera.main == null) return;

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (overUi)
            {
                SetHoveredCell(-1);
                HideGhost();
                return;
            }

            Ray ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
            int hitIdx = -1;
            if (Physics.Raycast(ray, out RaycastHit hit, 50f))
            {
                var cell = hit.collider.GetComponentInParent<TicTacToeCell>();
                if (cell != null && _board.IsCellEmpty(cell.cellIndex))
                {
                    hitIdx = cell.cellIndex;
                }
            }

            if (hitIdx != _hoveredCell)
            {
                SetHoveredCell(hitIdx);
                if (hitIdx >= 0) TicTacToeAudio.Instance?.PlayHover();
            }

            if (hitIdx >= 0) ShowGhostAt(hitIdx, CurrentTurn);
            else HideGhost();

            if (hitIdx >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                if (IsOnlineMode && !IsLocalHost)
                {
                    TicTacToeNetworkGame.Instance?.SubmitMoveRpc(hitIdx);
                }
                else
                {
                    TryPlaceMove(hitIdx, CurrentTurn);
                }
            }
        }

        public bool TryPlaceMove(int cellIndex, TttMark mark)
        {
            if (State != TttGameState.Playing || IsConnectingOnline) return false;
            if (mark != CurrentTurn) return false;

            var res = _board.ApplyMove(cellIndex, mark);
            if (!res.Valid) return false;

            HideGhost();
            SetHoveredCell(-1);

            if (res.ExpiredCell >= 0)
            {
                var expCell = GetCell(res.ExpiredCell);
                if (expCell != null)
                {
                    _vfx?.EmitExpirePuff(expCell.transform.position + Vector3.up * 0.14f);
                    expCell.ClearVisual();
                }
                TicTacToeAudio.Instance?.PlayExpire();
            }

            var placedCell = GetCell(res.PlacedCell);
            if (placedCell != null)
            {
                placedCell.SetMarkVisual(res.Mark, pieceXPrefab, pieceOPrefab, animateDrop: true);
                _vfx?.EmitPlaceBurst(placedCell.transform.position + Vector3.up * 0.12f, res.Mark == TttMark.X ? BurstColorX : BurstColorO);
            }
            TicTacToeAudio.Instance?.PlayPlace(res.Mark);
            _lastBoardPacked = _board.PackState();

            if (IsOnlineMode && IsLocalHost)
            {
                TicTacToeNetworkGame.Instance?.NotifyMoveEffectsRpc(res.PlacedCell, (int)res.Mark, res.ExpiredCell);
            }

            if (res.Winner != TttMark.None)
            {
                HandleRoundWon(res.Winner, res.WinLineIndex);
                return true;
            }
            if (res.IsDraw)
            {
                HandleRoundDraw();
                return true;
            }

            CurrentTurn = TicTacToeBoard.OpponentOf(CurrentTurn);
            TimeRemaining = turnDurationSeconds;
            _lastTickSecond = -1;
            UpdateTurnBanner();
            RefreshExpiringWarnings();
            PublishNetState();
            StateDirty?.Invoke();

            if (!IsOnlineMode && VersusAi && CurrentTurn == TttMark.O)
            {
                StopAiRoutine();
                _aiRoutine = StartCoroutine(AiMoveRoutine());
            }
            return true;
        }

        private void HandleRoundWon(TttMark winner, int winLine)
        {
            Winner = winner;
            WinLineIndex = winLine;
            IsDraw = false;
            State = TttGameState.Ended;

            if (winner == TttMark.X) XWins++;
            else OWins++;

            if (StreakMark == winner) StreakCount++;
            else { StreakMark = winner; StreakCount = 1; }

            if (IsSeriesComplete)
            {
                TttMark champ = SeriesChampion;
                StatusBanner = VersusAi && !IsOnlineMode
                    ? (champ == TttMark.X ? "CHAMPION! YOU WIN!" : "AI WINS MATCH!")
                    : $"{champ} WINS THE MATCH!";
            }
            else
            {
                StatusBanner = VersusAi && !IsOnlineMode
                    ? (winner == TttMark.X ? "YOU WIN!" : "AI WINS!")
                    : $"{winner} WINS!";
            }

            HighlightWinningLine(winLine);
            RefreshExpiringWarnings();
            TicTacToeAudio.Instance?.PlayWin();
            _vfx?.EmitWinBurst(GetWinLineCenter(winLine), isChampion: IsSeriesComplete);
            if (IsSeriesComplete && gameObject.activeInHierarchy)
            {
                StartCoroutine(DelayedChampionChime());
            }

            if (IsOnlineMode && IsLocalHost)
            {
                TicTacToeNetworkGame.Instance?.NotifyRoundEndRpc((int)winner, winLine, false);
            }
            PublishNetState();
            StateDirty?.Invoke();
        }

        private void HandleRoundDraw()
        {
            Winner = TttMark.None;
            WinLineIndex = -1;
            IsDraw = true;
            State = TttGameState.Ended;
            Draws++;
            StreakMark = TttMark.None;
            StreakCount = 0;
            StatusBanner = "IT'S A DRAW!";
            RefreshExpiringWarnings();
            TicTacToeAudio.Instance?.PlayDraw();

            if (IsOnlineMode && IsLocalHost)
            {
                TicTacToeNetworkGame.Instance?.NotifyRoundEndRpc(0, -1, true);
            }
            PublishNetState();
            StateDirty?.Invoke();
        }

        private IEnumerator AiMoveRoutine()
        {
            yield return new WaitForSeconds(aiThinkDelaySeconds);
            if (State != TttGameState.Playing || CurrentTurn != TttMark.O) yield break;

            int move = TicTacToeAI.ChooseMove(_board, TttMark.O, aiDifficulty);
            if (move >= 0) TryPlaceMove(move, TttMark.O);
            _aiRoutine = null;
        }

        private void StopAiRoutine()
        {
            if (_aiRoutine != null)
            {
                StopCoroutine(_aiRoutine);
                _aiRoutine = null;
            }
        }

        public void ApplyNetworkSnapshot(
            TttGameState state,
            TttRuleMode netRuleMode,
            TttSeriesFormat netSeriesFormat,
            TttMark currentTurn,
            bool netTimerOn,
            float netTimeLeft,
            int xWins,
            int oWins,
            int draws,
            TttMark streakMark,
            int streakCount,
            int round,
            TttMark winner,
            int winLine,
            bool isDraw,
            bool waitingForOpponent,
            string joinCode,
            string boardPacked,
            string banner)
        {
            if (IsLocalHost) return;

            State = state;
            ruleMode = netRuleMode;
            seriesFormat = netSeriesFormat;
            CurrentTurn = currentTurn;
            timerEnabled = netTimerOn;
            TimeRemaining = netTimeLeft;
            XWins = xWins;
            OWins = oWins;
            Draws = draws;
            StreakMark = streakMark;
            StreakCount = streakCount;
            RoundNumber = round;
            Winner = winner;
            WinLineIndex = winLine;
            IsDraw = isDraw;
            IsWaitingForOpponent = waitingForOpponent;
            if (!string.IsNullOrEmpty(joinCode)) ActiveJoinCode = joinCode;
            StatusBanner = banner;

            if (boardPacked != _lastBoardPacked)
            {
                var prevCells = (TttMark[])_board.Cells.Clone();
                _board.UnpackState(boardPacked);
                _lastBoardPacked = boardPacked;
                for (int i = 0; i < 9; i++)
                {
                    if (_board.Cells[i] != prevCells[i])
                    {
                        bool animate = _board.Cells[i] != TttMark.None;
                        GetCell(i)?.SetMarkVisual(_board.Cells[i], pieceXPrefab, pieceOPrefab, animate);
                    }
                }
            }

            if (state == TttGameState.Ended && winner != TttMark.None && winLine >= 0)
            {
                HighlightWinningLine(winLine);
            }
            else if (winBeam != null)
            {
                winBeam.gameObject.SetActive(false);
                foreach (var c in cells) c?.SetWinning(false);
            }

            RefreshExpiringWarnings();
            StateDirty?.Invoke();
        }

        public void PlayNetworkMoveEffects(int cellIndex, TttMark mark, int expiredCell)
        {
            if (expiredCell >= 0)
            {
                var expCell = GetCell(expiredCell);
                if (expCell != null) _vfx?.EmitExpirePuff(expCell.transform.position + Vector3.up * 0.14f);
                TicTacToeAudio.Instance?.PlayExpire();
            }
            var cell = GetCell(cellIndex);
            if (cell != null) _vfx?.EmitPlaceBurst(cell.transform.position + Vector3.up * 0.12f, mark == TttMark.X ? BurstColorX : BurstColorO);
            TicTacToeAudio.Instance?.PlayPlace(mark);
        }

        public void PlayNetworkRoundEndEffects(TttMark winner, int winLine, bool isDraw)
        {
            if (isDraw)
            {
                TicTacToeAudio.Instance?.PlayDraw();
            }
            else
            {
                TicTacToeAudio.Instance?.PlayWin();
                _vfx?.EmitWinBurst(GetWinLineCenter(winLine), isChampion: IsSeriesComplete);
            }
        }

        private Vector3 GetWinLineCenter(int winLine)
        {
            if (winLine >= 0 && winLine < 8)
            {
                var ca = GetCell(TicTacToeBoard.WinLines[winLine, 0]);
                var cc = GetCell(TicTacToeBoard.WinLines[winLine, 2]);
                if (ca != null && cc != null) return (ca.transform.position + cc.transform.position) * 0.5f;
            }
            return Vector3.zero;
        }

        private IEnumerator DelayedChampionChime()
        {
            yield return new WaitForSeconds(0.28f);
            if (State == TttGameState.Ended && IsSeriesComplete)
            {
                TicTacToeAudio.Instance?.PlayWin();
            }
        }

        private void PublishNetState()
        {
            if (!IsOnlineMode || !IsLocalHost) return;
            TicTacToeNetworkGame.Instance?.PublishState(
                State, ruleMode, seriesFormat, CurrentTurn, timerEnabled, TimeRemaining,
                XWins, OWins, Draws, StreakMark, StreakCount, RoundNumber,
                Winner, WinLineIndex, IsDraw, IsWaitingForOpponent, ActiveJoinCode, _board.PackState(), StatusBanner);
        }

        private void UpdateTurnBanner()
        {
            if (IsOnlineMode)
            {
                StatusBanner = CurrentTurn == LocalOnlineMark
                    ? $"YOUR TURN ({LocalOnlineMark})"
                    : $"OPPONENT'S TURN ({CurrentTurn})";
            }
            else if (VersusAi)
            {
                StatusBanner = CurrentTurn == TttMark.X ? "YOUR TURN (X)" : "AI THINKING (O)...";
            }
            else
            {
                StatusBanner = $"{CurrentTurn}'S TURN";
            }
        }

        private void RefreshExpiringWarnings()
        {
            int expiringCell = State == TttGameState.Playing ? _board.PeekExpiringCell(CurrentTurn) : -1;
            for (int i = 0; i < cells.Count; i++)
            {
                cells[i]?.SetExpiringWarning(i == expiringCell);
            }
        }

        private void HighlightWinningLine(int lineIdx)
        {
            if (lineIdx < 0 || lineIdx >= 8) return;
            int a = TicTacToeBoard.WinLines[lineIdx, 0];
            int b = TicTacToeBoard.WinLines[lineIdx, 1];
            int c = TicTacToeBoard.WinLines[lineIdx, 2];

            GetCell(a)?.SetWinning(true);
            GetCell(b)?.SetWinning(true);
            GetCell(c)?.SetWinning(true);

            var ca = GetCell(a);
            var cc = GetCell(c);
            if (winBeam != null && ca != null && cc != null)
            {
                Vector3 pa = ca.transform.position + Vector3.up * 0.24f;
                Vector3 pc = cc.transform.position + Vector3.up * 0.24f;
                Vector3 mid = (pa + pc) * 0.5f;
                float len = Vector3.Distance(pa, pc) + 0.55f;
                winBeam.position = mid;
                winBeam.rotation = Quaternion.LookRotation((pc - pa).normalized, Vector3.up);
                winBeam.localScale = new Vector3(0.14f, 0.08f, len);
                winBeam.gameObject.SetActive(true);
            }
        }

        private void ShowGhostAt(int cellIndex, TttMark mark)
        {
            var cell = GetCell(cellIndex);
            if (cell == null) return;

            if (_ghostPreview == null || _ghostMark != mark)
            {
                HideGhost();
                GameObject prefab = mark == TttMark.X ? pieceXPrefab : pieceOPrefab;
                if (prefab == null) return;
                _ghostPreview = Instantiate(prefab);
                _ghostPreview.name = "HoverGhost";
                _ghostMark = mark;
                Material gMat = mark == TttMark.X ? ghostXMat : ghostOMat;
                foreach (var col in _ghostPreview.GetComponentsInChildren<Collider>(true)) Destroy(col);
                if (gMat != null)
                {
                    foreach (var r in _ghostPreview.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = gMat;
                }
            }

            Transform anchor = cell.pieceAnchor != null ? cell.pieceAnchor : cell.transform;
            _ghostPreview.transform.position = anchor.position + Vector3.up * 0.06f;
            _ghostPreview.transform.localScale = Vector3.one * 0.92f;
            _ghostPreview.SetActive(true);
        }

        private void HideGhost()
        {
            if (_ghostPreview != null)
            {
                Destroy(_ghostPreview);
                _ghostPreview = null;
                _ghostMark = TttMark.None;
            }
        }

        private void SetHoveredCell(int idx)
        {
            if (_hoveredCell >= 0) GetCell(_hoveredCell)?.SetHovered(false);
            _hoveredCell = idx;
            if (_hoveredCell >= 0) GetCell(_hoveredCell)?.SetHovered(true);
        }

        private TicTacToeCell GetCell(int idx) => (idx >= 0 && idx < cells.Count) ? cells[idx] : null;
    }
}
