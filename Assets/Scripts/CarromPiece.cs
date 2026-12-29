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

        [Header("Sliding Friction (Coulomb)")]
        [Tooltip("Constant deceleration in m/s² simulating carrom powder friction.")]
        [Range(0.5f, 12f)] public float slidingDeceleration = 3.8f;
        [Tooltip("Speed below which the piece snaps cleanly to a stop.")]
        [Range(0.01f, 0.3f)] public float stopSpeedThreshold = 0.06f;
        [Tooltip("Constant angular deceleration in rad/s².")]
        [Range(0.5f, 15f)] public float angularDeceleration = 4.5f;

        public Rigidbody Rb { get; private set; }
        public Vector3 BaseScale => _baseScale == Vector3.zero ? transform.localScale : _baseScale;
        private Collider _collider;
        private Vector3 _baseScale;
        private Coroutine _sinkRoutine;
        private int _sinkVersion;

        public void RestoreScale()
        {
            if (_baseScale != Vector3.zero && !IsPocketed)
            {
                transform.localScale = _baseScale;
            }
        }

        private void Awake()
        {
            Rb = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
            _baseScale = transform.localScale;
        }

        private void FixedUpdate()
        {
            if (IsPocketed || Rb == null || Rb.isKinematic) return;

            Vector3 v = Rb.linearVelocity;
            v.y = 0f;
            float speed = v.magnitude;
            if (speed > 0f)
            {
                if (speed <= stopSpeedThreshold)
                {
                    Rb.linearVelocity = Vector3.zero;
                }
                else
                {
                    float newSpeed = Mathf.Max(0f, speed - slidingDeceleration * Time.fixedDeltaTime);
                    Rb.linearVelocity = v * (newSpeed / speed);
                }
            }

            Vector3 av = Rb.angularVelocity;
            float angSpeed = av.magnitude;
            if (angSpeed > 0f)
            {
                if (angSpeed <= 0.08f)
                {
                    Rb.angularVelocity = Vector3.zero;
                }
                else
                {
                    float newAng = Mathf.Max(0f, angSpeed - angularDeceleration * Time.fixedDeltaTime);
                    Rb.angularVelocity = av * (newAng / angSpeed);
                }
            }
        }

        public void SetPlacementGhostMode(bool isGhost)
        {
            if (_collider == null) _collider = GetComponent<Collider>();
            if (Rb == null) Rb = GetComponent<Rigidbody>();
            if (_collider != null) _collider.enabled = !isGhost && !IsPocketed;
            if (isGhost && Rb != null)
            {
                Rb.linearVelocity = Vector3.zero;
                Rb.angularVelocity = Vector3.zero;
                Rb.isKinematic = true;
            }
        }

        public void SetRemoteVisualMode(bool isRemote)
        {
            if (Rb == null) Rb = GetComponent<Rigidbody>();
            if (Rb == null) return;
            Rb.isKinematic = isRemote;
            Rb.interpolation = isRemote ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            if (isRemote)
            {
                Rb.linearVelocity = Vector3.zero;
                Rb.angularVelocity = Vector3.zero;
            }
        }

        public void ResetPiece(Vector3 position)
        {
            _sinkVersion++;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (_sinkRoutine != null)
            {
                StopCoroutine(_sinkRoutine);
                _sinkRoutine = null;
            }
            StopAllCoroutines();
            IsPocketed = false;
            transform.position = position;
            transform.rotation = Quaternion.identity;
            transform.localScale = _baseScale == Vector3.zero ? transform.localScale : _baseScale;
            if (Rb != null)
            {
                Rb.position = position;
                Rb.rotation = Quaternion.identity;
            }
            if (_collider == null) _collider = GetComponent<Collider>();
            if (_collider != null) _collider.enabled = true;
            bool isRemoteClient = NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient && !NetworkManager.Singleton.IsServer;
            SetRemoteVisualMode(isRemoteClient);
            if (!isRemoteClient && Rb != null)
            {
                Rb.linearVelocity = Vector3.zero;
                Rb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }

        public void Pocket(Vector3 pocketCenter, bool fromNetwork = false)
        {
            if (IsPocketed) return;
            IsPocketed = true;
            int version = ++_sinkVersion;
            if (_sinkRoutine != null)
            {
                StopCoroutine(_sinkRoutine);
                _sinkRoutine = null;
            }
            if (_collider == null) _collider = GetComponent<Collider>();
            if (_collider != null) _collider.enabled = false;
            if (Rb != null)
            {
                Rb.linearVelocity = Vector3.zero;
                Rb.angularVelocity = Vector3.zero;
                Rb.isKinematic = true;
            }

            Color fxColor = pieceType switch
            {
                PieceType.White => Palette.CoinWhite,
                PieceType.Black => Palette.CoinBlack,
                PieceType.Queen => Palette.QueenRed,
                _ => Palette.StrikerGold
            };

            CarromVfx.Instance?.EmitPocketBurst(pocketCenter, fxColor);
            AudioSynth.Instance?.PlayPocketDrop();
            if (!fromNetwork && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && NetworkManager.Singleton.IsListening)
            {
                int coinIdx = CarromGameLoop.Instance != null ? CarromGameLoop.Instance.coins.IndexOf(this) : -1;
                if (coinIdx >= 0)
                    CarromNetworkGame.Instance?.NotifyPiecePocketedRpc(coinIdx, pocketCenter);
                else
                    CarromNetworkGame.Instance?.NotifyPocketEffectsRpc(pocketCenter, (int)pieceType);
            }
            if (gameObject.activeInHierarchy)
            {
                _sinkRoutine = StartCoroutine(SinkRoutine(pocketCenter, version));
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private IEnumerator SinkRoutine(Vector3 pocketCenter, int version)
        {
            Vector3 startPos = transform.position;
            Vector3 endPos = new Vector3(pocketCenter.x, startPos.y - 0.35f, pocketCenter.z);
            const float duration = 0.22f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                if (version != _sinkVersion || !IsPocketed) yield break;
                float t = Ease.OutCubic(elapsed / duration);
                transform.position = Vector3.Lerp(startPos, endPos, t);
                transform.localScale = Vector3.Lerp(_baseScale, Vector3.zero, t);
                yield return null;
            }

            if (version != _sinkVersion || !IsPocketed) yield break;
            _sinkRoutine = null;
            gameObject.SetActive(false);
        }

        private static float _lastNetClackTime;

        private void OnCollisionEnter(Collision collision)
        {
            if (IsPocketed || (Rb != null && Rb.isKinematic)) return;

            float speed = collision.relativeVelocity.magnitude;
            if (collision.contactCount > 0)
            {
                Vector3 normal = collision.GetContact(0).normal;
                speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
            }
            if (speed < 0.3f) return;

            float intensity = Mathf.Clamp01(speed / 12f);
            AudioSynth.Instance?.PlayWoodClack(intensity);
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && NetworkManager.Singleton.IsListening
                && Time.unscaledTime - _lastNetClackTime >= 0.045f)
            {
                _lastNetClackTime = Time.unscaledTime;
                CarromNetworkGame.Instance?.NotifyClackRpc(intensity);
            }

            if (pieceType == PieceType.Striker && speed > 5.0f && collision.contactCount > 0)
            {
                Vector3 pt = collision.GetContact(0).point;
                CarromVfx.Instance?.EmitImpactSparks(pt, Palette.StrikerGold);
                CarromCameraRig.Instance?.TriggerImpactShake(intensity * 0.35f);
                if (speed > 7.5f)
                {
                    CarromGameLoop.Instance?.TriggerHitstop(0.032f);
                }
            }
        }
    }
}
