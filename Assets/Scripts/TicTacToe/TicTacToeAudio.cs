using UnityEngine;

namespace TicTacToe
{
    /// <summary>
    /// Self-contained procedural audio synthesizer for Tic-Tac-Toe so it has zero dependencies on other games.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class TicTacToeAudio : MonoBehaviour
    {
        public static TicTacToeAudio Instance { get; private set; }

        [Range(0f, 1f)] public float sfxVolume = 0.8f;
        public bool isMuted;

        private AudioSource _source;
        private AudioClip _placeX;
        private AudioClip _placeO;
        private AudioClip _hover;
        private AudioClip _expire;
        private AudioClip _click;
        private AudioClip _win;
        private AudioClip _draw;
        private AudioClip _tick;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;

            _placeX = MakeTone("PlaceX", 0.11f, 340f, 220f, 0.55f);
            _placeO = MakeTone("PlaceO", 0.11f, 460f, 520f, 0.50f);
            _hover = MakeTone("Hover", 0.035f, 680f, 720f, 0.14f);
            _expire = MakeTone("Expire", 0.16f, 290f, 140f, 0.35f);
            _click = MakeTone("Click", 0.05f, 560f, 480f, 0.30f);
            _tick = MakeTone("Tick", 0.05f, 920f, 880f, 0.25f);
            _draw = MakeChord("Draw", 0.38f, new[] { 330f, 293.66f });
            _win = MakeChord("Win", 0.55f, new[] { 523.25f, 659.25f, 783.99f, 1046.5f });
        }

        public void SetVolume(float v) => sfxVolume = Mathf.Clamp01(v);
        public void SetMuted(bool muted) => isMuted = muted;

        public void PlayPlace(TttMark mark) => Play(mark == TttMark.X ? _placeX : _placeO, 1f);
        public void PlayHover() => Play(_hover, 0.65f);
        public void PlayExpire() => Play(_expire, 0.85f);
        public void PlayClick() => Play(_click, 0.75f);
        public void PlayWin() => Play(_win, 0.9f);
        public void PlayDraw() => Play(_draw, 0.8f);
        public void PlayTimerTick() => Play(_tick, 0.5f);

        private void Play(AudioClip clip, float scale)
        {
            if (isMuted || clip == null || _source == null) return;
            _source.PlayOneShot(clip, sfxVolume * scale);
        }

        private static AudioClip MakeTone(string name, float duration, float startHz, float endHz, float amp)
        {
            const int sr = 44100;
            int samples = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float hz = Mathf.Lerp(startHz, endHz, t);
                phase += (2f * Mathf.PI * hz) / sr;
                float env = Mathf.Sin(Mathf.Min(1f, t * 18f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 1.8f);
                data[i] = Mathf.Sin(phase) * env * amp;
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeChord(string name, float duration, float[] notes)
        {
            const int sr = 44100;
            int samples = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float sum = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float start = n * 0.08f;
                    if (t < start) continue;
                    float lt = Mathf.Clamp01((t - start) / Mathf.Max(0.05f, 1f - start));
                    float env = Mathf.Sin(Mathf.Min(1f, lt * 20f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - lt, 1.6f);
                    sum += Mathf.Sin(2f * Mathf.PI * notes[n] * (i / (float)sr)) * env;
                }
                data[i] = Mathf.Clamp((sum / Mathf.Max(1, notes.Length)) * 0.7f, -1f, 1f);
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
