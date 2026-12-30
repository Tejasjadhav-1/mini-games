using Unity.Cinemachine;
using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Cinemachine 3.x camera controller: orbits on Title, frames the 3D board during play, shakes via Impulse.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class CarromCameraRig : MonoBehaviour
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

        public void SetGameplayMode(bool playing, bool isBlackClient = false, bool topDown = false)
        {
            _isPlaying = playing;
            if (playCam != null)
            {
                if (playing)
                {
                    if (topDown)
                    {
                        playCam.transform.position = new Vector3(0f, 12.4f, 0f);
                        playCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    }
                    else
                    {
                        float zSign = isBlackClient ? 1f : -1f;
                        playCam.transform.position = new Vector3(0f, 9.6f, 4.4f * zSign);
                        playCam.transform.LookAt(new Vector3(0f, 0f, 0.15f * zSign));
                    }
                }
                playCam.Priority = playing ? 20 : 5;
            }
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
