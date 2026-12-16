using UnityEngine;

namespace Carrom
{
    public class CarromPocketTrigger : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            var piece = other.GetComponentInParent<CarromPiece>();
            if (piece != null && !piece.IsPocketed)
            {
                CarromGameLoop.Instance?.NotifyPiecePocketed(piece, transform.position);
            }
        }
    }
}
