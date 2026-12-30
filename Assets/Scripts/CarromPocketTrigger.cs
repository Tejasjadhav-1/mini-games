using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Realistic pocket behavior: deep/centered hits drop in, slow lip-hits get pulled inward,
    /// and fast edge-grazes rim back out instead of vanishing on contact.
    /// </summary>
    public class CarromPocketTrigger : MonoBehaviour
    {
        [Header("Rim-Out & Capture Tuning")]
        [Tooltip("Distance from pocket center where coins are captured.")]
        public float coinCaptureRadius = 0.28f;
        [Tooltip("Distance from pocket center where the larger striker is captured.")]
        public float strikerCaptureRadius = 0.25f;
        [Tooltip("Very tight dead-center zone that captures even on full-power shots.")]
        public float centerSureDropRadius = 0.12f;
        [Tooltip("Maximum speed (m/s) for an off-center rim hit to drop in; faster shots can rim out.")]
        public float maxRimCaptureSpeed = 8.5f;
        [Tooltip("Maximum speed (m/s) for a piece on the outer lip to experience inward funnel pull.")]
        public float funnelMaxSpeed = 4.2f;
        [Tooltip("Gentle inward acceleration (m/s²) simulating tipping over the pocket lip.")]
        public float funnelPullStrength = 10f;

        private void OnTriggerEnter(Collider other)
        {
            EvaluatePiece(other, applyFunnel: false);
        }

        private void OnTriggerStay(Collider other)
        {
            EvaluatePiece(other, applyFunnel: true);
        }

        private void EvaluatePiece(Collider other, bool applyFunnel)
        {
            var piece = other.GetComponentInParent<CarromPiece>();
            if (piece == null || piece.IsPocketed || piece.Rb == null || piece.Rb.isKinematic) return;

            Vector3 pocketPos = transform.position;
            Vector3 piecePos = piece.transform.position;
            Vector3 toCenter = new Vector3(pocketPos.x - piecePos.x, 0f, pocketPos.z - piecePos.z);
            float dist = toCenter.magnitude;

            Vector3 vel = piece.Rb.linearVelocity;
            vel.y = 0f;
            float speed = vel.magnitude;

            bool isStriker = piece.pieceType == PieceType.Striker;
            float captureRadius = isStriker ? strikerCaptureRadius : coinCaptureRadius;
            float maxSpeed = isStriker ? maxRimCaptureSpeed - 1.0f : maxRimCaptureSpeed;

            if (dist <= centerSureDropRadius || (dist <= captureRadius && speed <= maxSpeed))
            {
                if (piece.usePhysicalPocketDrop)
                {
                    piece.BeginPhysicalPocketDrop(pocketPos);
                }
                else if (CarromGameLoop.Instance != null)
                {
                    CarromGameLoop.Instance.NotifyPiecePocketed(piece, pocketPos);
                }
                else
                {
                    piece.Pocket(pocketPos);
                }
                return;
            }

            if (applyFunnel && dist > 0.001f && speed <= funnelMaxSpeed)
            {
                float t = Mathf.InverseLerp(0.42f, captureRadius, dist);
                float pull = funnelPullStrength * (0.4f + 0.6f * t);
                piece.Rb.AddForce((toCenter / dist) * pull, ForceMode.Acceleration);
            }
        }
    }
}
