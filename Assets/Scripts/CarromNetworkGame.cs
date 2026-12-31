using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Host-authoritative NGO state & RPC bridge for 2-player online Carrom.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class CarromNetworkGame : NetworkBehaviour
    {
        public static CarromNetworkGame Instance { get; private set; }

        public NetworkVariable<int> NetState = new NetworkVariable<int>((int)GameState.Title);
        public NetworkVariable<int> NetPhase = new NetworkVariable<int>((int)TurnPhase.Positioning);
        public NetworkVariable<bool> NetIsHostTurn = new NetworkVariable<bool>(true);
        public NetworkVariable<int> NetWhiteRemaining = new NetworkVariable<int>(9);
        public NetworkVariable<int> NetBlackRemaining = new NetworkVariable<int>(9);
        public NetworkVariable<int> NetQueenOwner = new NetworkVariable<int>(0);
        public NetworkVariable<bool> NetPlayerWon = new NetworkVariable<bool>(false);
        public NetworkVariable<bool> NetWaitingForOpponent = new NetworkVariable<bool>(false);
        public NetworkVariable<FixedString32Bytes> NetJoinCode = new NetworkVariable<FixedString32Bytes>(string.Empty);
        public NetworkVariable<FixedString128Bytes> NetStatusBanner = new NetworkVariable<FixedString128Bytes>("YOUR TURN");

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
                NetState.OnValueChanged += (_, __) => SyncToLocalLoop();
                NetPhase.OnValueChanged += (_, __) => SyncToLocalLoop();
                NetIsHostTurn.OnValueChanged += (_, __) => SyncToLocalLoop();
                NetWhiteRemaining.OnValueChanged += (_, __) => SyncToLocalLoop();
                NetBlackRemaining.OnValueChanged += (_, __) => SyncToLocalLoop();
                NetQueenOwner.OnValueChanged += (_, __) => SyncToLocalLoop();
                NetPlayerWon.OnValueChanged += (_, __) => SyncToLocalLoop();
                NetWaitingForOpponent.OnValueChanged += (_, __) => SyncToLocalLoop();
                NetJoinCode.OnValueChanged += (_, __) => SyncToLocalLoop();
                NetStatusBanner.OnValueChanged += (_, __) => SyncToLocalLoop();
                SyncToLocalLoop();
            }
        }

        public void ForceSyncToLocalLoop() => SyncToLocalLoop();

        public void PublishHostState(
            GameState state, TurnPhase phase, bool isHostTurn,
            int whiteRem, int blackRem, int queenOwner, bool hostWon, bool waitingForOpponent, string joinCode, string banner)
        {
            if (!IsSpawned || !IsServer) return;
            NetState.Value = (int)state;
            NetPhase.Value = (int)phase;
            NetIsHostTurn.Value = isHostTurn;
            NetWhiteRemaining.Value = whiteRem;
            NetBlackRemaining.Value = blackRem;
            NetQueenOwner.Value = queenOwner;
            NetPlayerWon.Value = hostWon;
            NetWaitingForOpponent.Value = waitingForOpponent;
            if (!string.IsNullOrEmpty(joinCode)) NetJoinCode.Value = new FixedString32Bytes(joinCode);
            NetStatusBanner.Value = new FixedString128Bytes(banner ?? string.Empty);
        }

        private void SyncToLocalLoop()
        {
            CarromGameLoop.Instance?.ApplyNetworkState(
                (GameState)NetState.Value,
                (TurnPhase)NetPhase.Value,
                NetIsHostTurn.Value,
                NetWhiteRemaining.Value,
                NetBlackRemaining.Value,
                NetQueenOwner.Value,
                NetPlayerWon.Value,
                NetWaitingForOpponent.Value,
                NetJoinCode.Value.ToString(),
                NetStatusBanner.Value.ToString());
        }

        private float _lastClackRpcTime;
        private float _lastImpactRpcTime;

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitBaselineRpc(float x)
        {
            if (!IsServer) return;
            var loop = CarromGameLoop.Instance;
            if (loop == null || loop.State != GameState.Playing || loop.Phase != TurnPhase.Positioning) return;
            if (loop.IsPlayerTurn) return; // Client owns Black (IsPlayerTurn == false)
            loop.SetBaselineX(x);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitBaselineReliableRpc(float x)
        {
            if (!IsServer) return;
            var loop = CarromGameLoop.Instance;
            if (loop == null || loop.State != GameState.Playing || loop.Phase != TurnPhase.Positioning) return;
            if (loop.IsPlayerTurn) return;
            loop.SetBaselineX(x);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitShotRpc(float baselineX, Vector3 direction, float power01)
        {
            if (!IsServer) return;
            var loop = CarromGameLoop.Instance;
            if (loop == null || loop.State != GameState.Playing || loop.Phase != TurnPhase.Positioning) return;
            if (loop.IsPlayerTurn) return; // Client owns Black (IsPlayerTurn == false)
            loop.SetBaselineX(baselineX);
            loop.FireShot(direction, power01);
        }

        [Rpc(SendTo.NotServer)]
        public void NotifyPiecePocketedRpc(int coinIndex, Vector3 pos)
        {
            CarromGameLoop.Instance?.ApplyNetworkPiecePocketed(coinIndex, pos);
        }

        [Rpc(SendTo.NotServer)]
        public void NotifyPieceReturnedRpc(int coinIndex, Vector3 pos)
        {
            CarromGameLoop.Instance?.ApplyNetworkPieceReturned(coinIndex, pos);
        }

        [Rpc(SendTo.NotServer)]
        public void NotifyPocketEffectsRpc(Vector3 pos, int pieceTypeInt)
        {
            Color fxColor = (PieceType)pieceTypeInt switch
            {
                PieceType.White => Palette.CoinWhite,
                PieceType.Black => Palette.CoinBlack,
                PieceType.Queen => Palette.QueenRed,
                _ => Palette.StrikerGold
            };
            CarromVfx.Instance?.EmitPocketBurst(pos, fxColor);
            AudioSynth.Instance?.PlayPocketDrop();
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        public void NotifyClackRpc(float intensity, bool isPieceHit = false)
        {
            if (Time.unscaledTime - _lastClackRpcTime < 0.045f) return;
            _lastClackRpcTime = Time.unscaledTime;
            if (isPieceHit)
                AudioSynth.Instance?.PlayPieceHit(intensity);
            else
                AudioSynth.Instance?.PlayWoodClack(intensity);
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        public void NotifyImpactEffectsRpc(Vector3 pt, float intensity)
        {
            if (Time.unscaledTime - _lastImpactRpcTime < 0.08f) return;
            _lastImpactRpcTime = Time.unscaledTime;
            CarromVfx.Instance?.EmitImpactSparks(pt, Palette.StrikerGold);
            CarromCameraRig.Instance?.TriggerImpactShake(intensity * 0.35f);
        }

        [Rpc(SendTo.NotServer)]
        public void NotifyCalloutRpc(FixedString64Bytes message, int colorKind)
        {
            Color col = colorKind switch
            {
                1 => new Color(1.0f, 0.36f, 0.28f), // Foul red
                2 => new Color(1.0f, 0.85f, 0.28f), // Queen covered gold
                3 => new Color(1.0f, 0.56f, 0.32f), // Cover queen amber
                4 => new Color(1.0f, 0.88f, 0.35f), // Double/combo bright gold
                _ => new Color(0.98f, 0.96f, 0.88f) // Nice shot cream
            };
            CarromGameLoop.Instance?.ShowCallout(message.ToString(), col);
        }
    }
}
