using System.Collections;
using UnityEngine;

namespace TicTacToe
{
    /// <summary>
    /// Individual 3D Tic-Tac-Toe tile holding swappable placeholder piece prefabs/anchors,
    /// hover ghost preview, drop-in bounce, Infinite Mode expiring-mark pulse, and win celebration.
    /// </summary>
    public class TicTacToeCell : MonoBehaviour
    {
        public int cellIndex;
        public Transform pieceAnchor;
        public Renderer tileRenderer;
        public Color baseTileColor = new Color(0.89f, 0.80f, 0.64f, 1f);
        public Color hoverTileColor = new Color(0.98f, 0.90f, 0.72f, 1f);
        public Color winTileColor = new Color(0.96f, 0.74f, 0.25f, 1f);

        private GameObject _activePiece;
        private TttMark _currentMark = TttMark.None;
        private bool _isHovered;
        private bool _isWinning;
        private bool _isExpiringWarning;
        private Vector3 _baseTilePos;
        private Material _tileMatInstance;
        private Coroutine _popRoutine;

        private void Awake()
        {
            _baseTilePos = transform.localPosition;
            if (tileRenderer != null)
            {
                _tileMatInstance = tileRenderer.material;
                _tileMatInstance.color = baseTileColor;
            }
        }

        public void SetMarkVisual(TttMark mark, GameObject xPrefab, GameObject oPrefab, bool animateDrop)
        {
            if (_popRoutine != null)
            {
                StopCoroutine(_popRoutine);
                _popRoutine = null;
            }

            if (_activePiece != null)
            {
                Destroy(_activePiece);
                _activePiece = null;
            }

            _currentMark = mark;
            _isExpiringWarning = false;

            if (mark == TttMark.None)
            {
                RefreshTileTint();
                return;
            }

            GameObject prefab = mark == TttMark.X ? xPrefab : oPrefab;
            if (prefab == null) return;

            Transform parent = pieceAnchor != null ? pieceAnchor : transform;
            _activePiece = Instantiate(prefab, parent, false);
            _activePiece.transform.localPosition = Vector3.zero;
            _activePiece.transform.localRotation = Quaternion.identity;

            if (animateDrop && gameObject.activeInHierarchy)
            {
                _popRoutine = StartCoroutine(DropPopRoutine(_activePiece.transform));
            }
            RefreshTileTint();
        }

        public void ClearVisual()
        {
            _isWinning = false;
            _isExpiringWarning = false;
            _isHovered = false;
            transform.localPosition = _baseTilePos;
            SetMarkVisual(TttMark.None, null, null, false);
        }

        public void SetHovered(bool hovered)
        {
            if (_isHovered == hovered) return;
            _isHovered = hovered;
            RefreshTileTint();
        }

        public void SetWinning(bool winning)
        {
            _isWinning = winning;
            RefreshTileTint();
        }

        public void SetExpiringWarning(bool warning)
        {
            _isExpiringWarning = warning;
            if (!warning && _activePiece != null && _popRoutine == null)
            {
                _activePiece.transform.localScale = Vector3.one;
                _activePiece.transform.localPosition = Vector3.zero;
            }
        }

        private void Update()
        {
            // Subtle tactile hover lift on empty open tiles
            float targetY = _baseTilePos.y + ((_isHovered && _currentMark == TttMark.None && !_isWinning) ? 0.055f : 0f);
            if (!Mathf.Approximately(transform.localPosition.y, targetY))
            {
                float ny = Mathf.Lerp(transform.localPosition.y, targetY, Mathf.Clamp01(Time.deltaTime * 14f));
                transform.localPosition = new Vector3(_baseTilePos.x, ny, _baseTilePos.z);
            }

            if (_activePiece == null) return;

            if (_isWinning)
            {
                float bounce = 0.08f + 0.08f * Mathf.Abs(Mathf.Sin(Time.time * 5.2f));
                _activePiece.transform.localPosition = new Vector3(0f, bounce, 0f);
                float s = 1.04f + 0.08f * Mathf.Abs(Mathf.Sin(Time.time * 5.2f));
                _activePiece.transform.localScale = Vector3.one * s;
            }
            else if (_isExpiringWarning && _popRoutine == null)
            {
                // Pulse & gently shrink oldest mark in Infinite Mode so player sees it's about to vanish!
                float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 7.5f);
                _activePiece.transform.localScale = Vector3.one * Mathf.Lerp(0.70f, 0.90f, p);
                _activePiece.transform.localPosition = new Vector3(0f, Mathf.Lerp(0f, 0.05f, p), 0f);
            }
        }

        private void RefreshTileTint()
        {
            if (_tileMatInstance == null) return;
            if (_isWinning) _tileMatInstance.color = winTileColor;
            else if (_isHovered && _currentMark == TttMark.None) _tileMatInstance.color = hoverTileColor;
            else _tileMatInstance.color = baseTileColor;
        }

        private IEnumerator DropPopRoutine(Transform target)
        {
            const float dur = 0.22f;
            Vector3 startPos = new Vector3(0f, 0.65f, 0f);
            for (float e = 0f; e < dur; e += Time.deltaTime)
            {
                if (target == null) yield break;
                float t = Mathf.Clamp01(e / dur);
                const float c1 = 1.70158f;
                const float c3 = c1 + 1f;
                float p = t - 1f;
                float outBack = 1f + c3 * p * p * p + c1 * p * p;

                target.localPosition = Vector3.LerpUnclamped(startPos, Vector3.zero, Mathf.Clamp01(t * 1.15f));
                target.localScale = Vector3.one * Mathf.Max(0.05f, outBack);
                yield return null;
            }
            if (target != null)
            {
                target.localPosition = Vector3.zero;
                target.localScale = Vector3.one;
            }
            _popRoutine = null;
        }
    }
}
