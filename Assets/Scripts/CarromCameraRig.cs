using Unity.Cinemachine;
using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Cinemachine 3.x camera controller: orbits on Title, frames the 3D board during play, shakes via Impulse.
    /// </summary>
    public class CarromCameraRig : MonoBehaviour
    {
        public static CarromCameraRig Instance { get; private set; }

        public CinemachineCamera titleCam;
        public CinemachineCamera playCam;
        public Transform orbitPivot;
        public float orbitSpeedDeg = 5f;

        private CinemachineImpulseSource _impulseSource;
        private bool _isPlaying;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _impulseSource = GetComponent<CinemachineImpulseSource>();
        }

        private void Update()
        {
            if (!_isPlaying && orbitPivot != null)
            {
                orbitPivot.Rotate(Vector3.up, orbitSpeedDeg * Time.unscaledDeltaTime, Space.World);
            }
        }

        public void SetGameplayMode(bool playing)
        {
            _isPlaying = playing;
            if (playCam != null) playCam.Priority = playing ? 20 : 5;
            if (titleCam != null) titleCam.Priority = playing ? 5 : 20;
        }

        public void TriggerImpactShake(float strength)
        {
            if (_impulseSource != null)
            {
                _impulseSource.GenerateImpulse(Mathf.Clamp(strength, 0.05f, 0.6f));
            }
        }
    }
}
