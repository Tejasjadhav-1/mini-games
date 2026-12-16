using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Carrom
{
    public enum PieceType
    {
        White,
        Black,
        Queen,
        Striker
    }

    [RequireComponent(typeof(Rigidbody))]
    public class CarromPiece : MonoBehaviour
    {
        public PieceType pieceType;
        public bool IsPocketed { get; private set; }

        public Rigidbody Rb { get; private set; }
        private Collider _collider;
        private Vector3 _baseScale;

        private void Awake()
        {
            Rb = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
            _baseScale = transform.localScale;
        }

        public void ResetPiece(Vector3 position)
        {
            StopAllCoroutines();
            IsPocketed = false;
            gameObject.SetActive(true);
            transform.position = position;
            transform.rotation = Quaternion.identity;
            transform.localScale = _baseScale;
            if (_collider != null) _collider.enabled = true;
            bool isRemoteClient = NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient && !NetworkManager.Singleton.IsServer;
            Rb.isKinematic = isRemoteClient;
            Rb.linearVelocity = Vector3.zero;
            Rb.angularVelocity = Vector3.zero;
        }

        public void Pocket(Vector3 pocketCenter)
        {
            if (IsPocketed) return;
            IsPocketed = true;
            if (_collider != null) _collider.enabled = false;
            Rb.linearVelocity = Vector3.zero;
            Rb.angularVelocity = Vector3.zero;
            Rb.isKinematic = true;

            Color fxColor = pieceType switch
            {
                PieceType.White => Palette.CoinWhite,
                PieceType.Black => Palette.CoinBlack,
                PieceType.Queen => Palette.QueenRed,
                _ => Palette.StrikerGold
            };

            CarromVfx.Instance?.EmitPocketBurst(pocketCenter, fxColor);
            AudioSynth.Instance?.PlayPocketDrop();
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && NetworkManager.Singleton.IsListening)
            {
                CarromNetworkGame.Instance?.NotifyPocketEffectsRpc(pocketCenter, (int)pieceType);
            }
            StartCoroutine(SinkRoutine(pocketCenter));
        }

        private IEnumerator SinkRoutine(Vector3 pocketCenter)
        {
            Vector3 startPos = transform.position;
            Vector3 endPos = new Vector3(pocketCenter.x, startPos.y - 0.35f, pocketCenter.z);
            yield return Ease.Tween(0.22f, t =>
            {
                transform.position = Vector3.Lerp(startPos, endPos, t);
                transform.localScale = Vector3.Lerp(_baseScale, Vector3.zero, t);
            }, Ease.OutCubic, unscaled: false);

            gameObject.SetActive(false);
        }

        private void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (speed < 0.35f) return;

            float intensity = Mathf.Clamp01(speed / 14f);
            AudioSynth.Instance?.PlayWoodClack(intensity);
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && NetworkManager.Singleton.IsListening)
            {
                CarromNetworkGame.Instance?.NotifyClackRpc(intensity);
            }

            if (pieceType == PieceType.Striker && speed > 5.5f && collision.contactCount > 0)
            {
                Vector3 pt = collision.GetContact(0).point;
                CarromVfx.Instance?.EmitImpactSparks(pt, Palette.StrikerGold);
                CarromCameraRig.Instance?.TriggerImpactShake(intensity * 0.35f);
            }
        }
    }
}
