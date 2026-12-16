using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Procedural audio synthesizer and volume-controlled playback layer (MusicVol, SFXVol, Pause ducking).
    /// </summary>
    public class AudioSynth : MonoBehaviour
    {
        public static AudioSynth Instance { get; private set; }

        [Range(0f, 1f)] public float musicVolume = 0.65f;
        [Range(0f, 1f)] public float sfxVolume = 0.85f;

        private AudioSource _sfxSource;
        private AudioSource _ambientSource;

        private AudioClip _woodClackClip;
        private AudioClip _pocketDropClip;
        private AudioClip _milestoneClip;
        private AudioClip _uiClickClip;
        private AudioClip _ambientBedClip;

        private bool _isDucked;
        private float _lastClackTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.playOnAwake = false;
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;

            GenerateClips();
            ApplyVolumes();

            _ambientSource.clip = _ambientBedClip;
            _ambientSource.Play();
        }

        public void SetMusicVolume(float value)
        {
            musicVolume = Mathf.Clamp01(value);
            ApplyVolumes();
        }

        public void SetSfxVolume(float value)
        {
            sfxVolume = Mathf.Clamp01(value);
            ApplyVolumes();
        }

        public void SetPausedDuck(bool paused)
        {
            _isDucked = paused;
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            float duckFactor = _isDucked ? 0.5f : 1f; // -6 dB duck when paused
            if (_ambientSource != null)
            {
                _ambientSource.volume = musicVolume * 0.25f * duckFactor;
            }
            if (_sfxSource != null)
            {
                _sfxSource.volume = sfxVolume;
            }
        }

        public void PlayWoodClack(float intensity = 0.7f)
        {
            if (Time.unscaledTime - _lastClackTime < 0.03f) return;
            _lastClackTime = Time.unscaledTime;
            _sfxSource.pitch = Random.Range(0.92f, 1.08f);
            _sfxSource.PlayOneShot(_woodClackClip, Mathf.Clamp01(intensity) * sfxVolume);
        }

        public void PlayPocketDrop()
        {
            _sfxSource.pitch = Random.Range(0.95f, 1.05f);
            _sfxSource.PlayOneShot(_pocketDropClip, sfxVolume);
        }

        public void PlayMilestone()
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_milestoneClip, sfxVolume);
        }

        public void PlayUiClick()
        {
            _sfxSource.pitch = Random.Range(0.96f, 1.04f);
            _sfxSource.PlayOneShot(_uiClickClip, 0.7f * sfxVolume);
        }

        public float GetEffectiveAmbientVolume() => _ambientSource != null ? _ambientSource.volume : 0f;
        public bool IsAmbientPlaying() => _ambientSource != null && _ambientSource.isPlaying;
        public bool HasClips() => _woodClackClip != null && _pocketDropClip != null && _milestoneClip != null;

        private void GenerateClips()
        {
            const int sr = 44100;
            _woodClackClip = CreateWoodClack(sr);
            _pocketDropClip = CreatePocketDrop(sr);
            _milestoneClip = CreateMilestoneSting(sr);
            _uiClickClip = CreateUiClick(sr);
            _ambientBedClip = CreateAmbientBed(sr);
        }

        private static AudioClip CreateWoodClack(int sr)
        {
            int len = (int)(0.075f * sr);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 65f) * FadeEnvelope(i, len, sr);
                float body = Mathf.Sin(2f * Mathf.PI * 380f * t) * 0.55f
                           + Mathf.Sin(2f * Mathf.PI * 920f * t) * 0.35f;
                float snap = (Random.value * 2f - 1f) * Mathf.Exp(-t * 140f) * 0.35f;
                data[i] = Mathf.Clamp((body + snap) * env, -1f, 1f);
            }
            var clip = AudioClip.Create("WoodClack", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreatePocketDrop(int sr)
        {
            int len = (int)(0.22f * sr);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 14f) * FadeEnvelope(i, len, sr);
                float freq = Mathf.Lerp(880f, 1320f, Mathf.Clamp01(t / 0.09f));
                float s = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.45f
                        + Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 24f) * 0.4f;
                data[i] = Mathf.Clamp(s * env, -1f, 1f);
            }
            var clip = AudioClip.Create("PocketDrop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateMilestoneSting(int sr)
        {
            int len = (int)(0.48f * sr);
            var data = new float[len];
            float[] freqs = { 523.25f, 659.25f, 783.99f };
            for (int n = 0; n < freqs.Length; n++)
            {
                float start = n * 0.11f;
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr - start;
                    if (t < 0f || t > 0.24f) continue;
                    float env = Mathf.Exp(-t * 9f) * Mathf.Clamp01(t / 0.008f);
                    data[i] += Mathf.Sin(2f * Mathf.PI * freqs[n] * t) * env * 0.38f;
                }
            }
            for (int i = 0; i < len; i++)
            {
                data[i] = Mathf.Clamp(data[i] * FadeEnvelope(i, len, sr), -1f, 1f);
            }
            var clip = AudioClip.Create("MilestoneSting", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateUiClick(int sr)
        {
            int len = (int)(0.025f * sr);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 160f) * FadeEnvelope(i, len, sr);
                data[i] = (Random.value * 2f - 1f) * env * 0.5f;
            }
            var clip = AudioClip.Create("UiClick", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateAmbientBed(int sr)
        {
            int len = 4 * sr;
            var data = new float[len];
            float brown = 0f;
            for (int i = 0; i < len; i++)
            {
                float white = Random.value * 2f - 1f;
                brown = Mathf.Clamp((brown + 0.02f * white) / 1.02f, -1f, 1f);
                float t = i / (float)sr;
                float swell = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
                data[i] = Mathf.Clamp(brown * 0.35f + Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.04f * swell, -1f, 1f);
            }
            // Crossfade loop seam (first/last 2000 samples)
            int seam = 2000;
            for (int i = 0; i < seam; i++)
            {
                float alpha = i / (float)seam;
                data[i] = Mathf.Lerp(data[len - seam + i], data[i], alpha);
            }
            var clip = AudioClip.Create("AmbientBed", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float FadeEnvelope(int sample, int totalSamples, int sr)
        {
            int fade = Mathf.Min((int)(0.005f * sr), totalSamples / 4);
            if (sample < fade) return sample / (float)fade;
            if (sample > totalSamples - fade) return (totalSamples - sample) / (float)fade;
            return 1f;
        }
    }
}
