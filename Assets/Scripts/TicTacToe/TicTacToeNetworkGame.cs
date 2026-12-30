using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TicTacToe
{
    /// <summary>
    /// Host-authoritative NGO 3.3.0 bridge for modular online 2-player Tic-Tac-Toe.
    /// Completely decoupled from Carrom or any other game.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class TicTacToeNetworkGame : NetworkBehaviour
    {
        public static TicTacToeNetworkGame Instance { get; private set; }

        public NetworkVariable<int> NetState = new NetworkVariable<int>((int)TttGameState.Playing);
        public NetworkVariable<int> NetRuleMode = new NetworkVariable<int>((int)TttRuleMode.Classic);
        public NetworkVariable<int> NetSeriesFormat = new NetworkVariable<int>((int)TttSeriesFormat.BestOf3);
        public NetworkVariable<int> NetTurn = new NetworkVariable<int>((int)TttMark.X);
        public NetworkVariable<bool> NetTimerEnabled = new NetworkVariable<bool>(true);
        public NetworkVariable<float> NetTimeRemaining = new NetworkVariable<float>(10f);
        public NetworkVariable<int> NetXWins = new NetworkVariable<int>(0);
        public NetworkVariable<int> NetOWins = new NetworkVariable<int>(0);
        public NetworkVariable<int> NetDraws = new NetworkVariable<int>(0);
        public NetworkVariable<int> NetStreakMark = new NetworkVariable<int>(0);
        public NetworkVariable<int> NetStreakCount = new NetworkVariable<int>(0);
        public NetworkVariable<int> NetRound = new NetworkVariable<int>(1);
        public NetworkVariable<int> NetWinner = new NetworkVariable<int>(0);
        public NetworkVariable<int> NetWinLine = new NetworkVariable<int>(-1);
        public NetworkVariable<bool> NetIsDraw = new NetworkVariable<bool>(false);
        public NetworkVariable<bool> NetWaitingForOpponent = new NetworkVariable<bool>(false);
        public NetworkVariable<FixedString32Bytes> NetJoinCode = new NetworkVariable<FixedString32Bytes>(string.Empty);
        public NetworkVariable<FixedString64Bytes> NetBoardPacked = new NetworkVariable<FixedString64Bytes>("000000000||");
        public NetworkVariable<FixedString128Bytes> NetStatusBanner = new NetworkVariable<FixedString128Bytes>("X'S TURN");

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (!IsServer)
            {
                NetState.OnValueChanged += (_, __) => PushToLoop();
                NetRuleMode.OnValueChanged += (_, __) => PushToLoop();
                NetSeriesFormat.OnValueChanged += (_, __) => PushToLoop();
                NetTurn.OnValueChanged += (_, __) => PushToLoop();
                NetTimerEnabled.OnValueChanged += (_, __) => PushToLoop();
                NetTimeRemaining.OnValueChanged += (_, __) => PushToLoop();
                NetXWins.OnValueChanged += (_, __) => PushToLoop();
                NetOWins.OnValueChanged += (_, __) => PushToLoop();
                NetDraws.OnValueChanged += (_, __) => PushToLoop();
                NetStreakMark.OnValueChanged += (_, __) => PushToLoop();
                NetStreakCount.OnValueChanged += (_, __) => PushToLoop();
                NetRound.OnValueChanged += (_, __) => PushToLoop();
                NetWinner.OnValueChanged += (_, __) => PushToLoop();
                NetWinLine.OnValueChanged += (_, __) => PushToLoop();
                NetIsDraw.OnValueChanged += (_, __) => PushToLoop();
                NetWaitingForOpponent.OnValueChanged += (_, __) => PushToLoop();
                NetJoinCode.OnValueChanged += (_, __) => PushToLoop();
                NetBoardPacked.OnValueChanged += (_, __) => PushToLoop();
                NetStatusBanner.OnValueChanged += (_, __) => PushToLoop();
                PushToLoop();
            }
        }

        public void ForceSyncToLocalLoop() => PushToLoop();

        public void PublishState(
            TttGameState state,
            TttRuleMode ruleMode,
            TttSeriesFormat seriesFormat,
            TttMark currentTurn,
            bool timerEnabled,
            float timeRemaining,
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
            if (!IsSpawned || !IsServer) return;
            NetState.Value = (int)state;
            NetRuleMode.Value = (int)ruleMode;
            NetSeriesFormat.Value = (int)seriesFormat;
            NetTurn.Value = (int)currentTurn;
            NetTimerEnabled.Value = timerEnabled;
            NetTimeRemaining.Value = timeRemaining;
            NetXWins.Value = xWins;
            NetOWins.Value = oWins;
            NetDraws.Value = draws;
            NetStreakMark.Value = (int)streakMark;
            NetStreakCount.Value = streakCount;
            NetRound.Value = round;
            NetWinner.Value = (int)winner;
            NetWinLine.Value = winLine;
            NetIsDraw.Value = isDraw;
            NetWaitingForOpponent.Value = waitingForOpponent;
            if (!string.IsNullOrEmpty(joinCode)) NetJoinCode.Value = new FixedString32Bytes(joinCode);
            NetBoardPacked.Value = new FixedString64Bytes(boardPacked ?? "000000000||");
            NetStatusBanner.Value = new FixedString128Bytes(banner ?? string.Empty);
        }

        private void PushToLoop()
        {
            TicTacToeGameLoop.Instance?.ApplyNetworkSnapshot(
                (TttGameState)NetState.Value,
                (TttRuleMode)NetRuleMode.Value,
                (TttSeriesFormat)NetSeriesFormat.Value,
                (TttMark)NetTurn.Value,
                NetTimerEnabled.Value,
                NetTimeRemaining.Value,
                NetXWins.Value,
                NetOWins.Value,
                NetDraws.Value,
                (TttMark)NetStreakMark.Value,
                NetStreakCount.Value,
                NetRound.Value,
                (TttMark)NetWinner.Value,
                NetWinLine.Value,
                NetIsDraw.Value,
                NetWaitingForOpponent.Value,
                NetJoinCode.Value.ToString(),
                NetBoardPacked.Value.ToString(),
                NetStatusBanner.Value.ToString());
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitMoveRpc(int cellIndex)
        {
            if (!IsServer) return;
            var loop = TicTacToeGameLoop.Instance;
            if (loop == null || loop.State != TttGameState.Playing) return;
            if (loop.CurrentTurn != TttMark.O) return; // Client is O
            loop.TryPlaceMove(cellIndex, TttMark.O);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRematchRpc()
        {
            if (!IsServer) return;
            TicTacToeGameLoop.Instance?.StartNextRound();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRuleModeRpc(int ruleModeInt)
        {
            if (!IsServer) return;
            var loop = TicTacToeGameLoop.Instance;
            if (loop == null || loop.State == TttGameState.Paused) return;
            loop.SetRuleMode((TttRuleMode)ruleModeInt, fromNetworkRequest: true);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestSeriesFormatRpc(int formatInt)
        {
            if (!IsServer) return;
            var loop = TicTacToeGameLoop.Instance;
            if (loop == null || loop.State == TttGameState.Paused) return;
            loop.SetSeriesFormat((TttSeriesFormat)formatInt, fromNetworkRequest: true);
        }

        [Rpc(SendTo.NotServer)]
        public void NotifyMoveEffectsRpc(int cellIndex, int markInt, int expiredCell)
        {
            TicTacToeGameLoop.Instance?.PlayNetworkMoveEffects(cellIndex, (TttMark)markInt, expiredCell);
        }

        [Rpc(SendTo.NotServer)]
        public void NotifyRoundEndRpc(int winnerInt, int winLine, bool isDraw)
        {
            TicTacToeGameLoop.Instance?.PlayNetworkRoundEndEffects((TttMark)winnerInt, winLine, isDraw);
        }
    }
}
