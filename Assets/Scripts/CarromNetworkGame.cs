using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Host-authoritative NGO state & RPC bridge for 2-player online Carrom.
    /// </summary>
    public class CarromNetworkGame : NetworkBehaviour
    {
        public static CarromNetworkGame Instance { get; private set; }

        public NetworkVariable<int> NetState = new NetworkVariable<int>((int)GameState.Title);
        public NetworkVariable<int> NetPhase = new NetworkVariable<int>((int)TurnPhase.Positioning);
        public NetworkVariable<bool> NetIsHostTurn = new NetworkVariable<bool>(true);
        public NetworkVariable<int> NetWhiteRemaining = new NetworkVariable<int>(9);
        public NetworkVariable<int> NetBlackRemaining = new NetworkVariable<int>(9);
        public NetworkVariable<int> NetQueenOwner = new NetworkVariable<int>(0);
        public NetworkVariable<bool> NetPlayerWon = new NetworkVariable<bool>(false);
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
                NetStatusBanner.OnValueChanged += (_, __) => SyncToLocalLoop();
                SyncToLocalLoop();
            }
        }

        public void PublishHostState(
            GameState state, TurnPhase phase, bool isHostTurn,
            int whiteRem, int blackRem, int queenOwner, bool hostWon, string banner)
        {
            if (!IsSpawned || !IsServer) return;
            NetState.Value = (int)state;
            NetPhase.Value = (int)phase;
            NetIsHostTurn.Value = isHostTurn;
            NetWhiteRemaining.Value = whiteRem;
            NetBlackRemaining.Value = blackRem;
            NetQueenOwner.Value = queenOwner;
            NetPlayerWon.Value = hostWon;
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
                NetStatusBanner.Value.ToString());
        }

        private float _lastClackRpcTime;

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
        public void SubmitShotRpc(Vector3 direction, float power01)
        {
            if (!IsServer) return;
            var loop = CarromGameLoop.Instance;
            if (loop == null || loop.State != GameState.Playing || loop.Phase != TurnPhase.Positioning) return;
            if (loop.IsPlayerTurn) return; // Client owns Black (IsPlayerTurn == false)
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
        public void NotifyClackRpc(float intensity)
        {
            if (Time.unscaledTime - _lastClackRpcTime < 0.045f) return;
            _lastClackRpcTime = Time.unscaledTime;
            AudioSynth.Instance?.PlayWoodClack(intensity);
        }
    }
}
