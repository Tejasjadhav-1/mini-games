using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Pooled palette-tinted particle bursts for pockets, striker impacts, and win celebration.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class CarromVfx : MonoBehaviour
    {
        public static CarromVfx Instance { get; private set; }

        private ParticleSystem _burstSystem;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildBurstSystem();
        }

        private void BuildBurstSystem()
        {
            var go = new GameObject("PooledBurstVFX");
            go.transform.SetParent(transform, false);
            _burstSystem = go.AddComponent<ParticleSystem>();

            var main = _burstSystem.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.55f;
            main.startSpeed = 2.6f;
            main.startSize = 0.14f;
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 256;

            var emission = _burstSystem.emission;
            emission.enabled = false;

            var sizeOverLifetime = _burstSystem.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Sprites/Default"));
            renderer.sharedMaterial = mat;
        }

        public void EmitPocketBurst(Vector3 pos, Color color)
        {
            EmitBurst(pos + Vector3.up * 0.1f, color, 14, 2.4f, 0.16f);
        }

        public void EmitImpactSparks(Vector3 pos, Color color)
        {
            EmitBurst(pos + Vector3.up * 0.08f, color, 7, 1.8f, 0.09f);
        }

        public void EmitWinConfetti(Vector3 center)
        {
            EmitBurst(center + Vector3.up * 0.4f, Palette.StrikerGold, 18, 4.2f, 0.20f);
            EmitBurst(center + Vector3.up * 0.4f, Palette.QueenRed, 14, 4.0f, 0.18f);
            EmitBurst(center + Vector3.up * 0.4f, Palette.CoinWhite, 14, 3.8f, 0.18f);
        }

        public int ActiveParticleCount => _burstSystem != null ? _burstSystem.particleCount : 0;

        private void EmitBurst(Vector3 pos, Color color, int count, float speed, float size)
        {
            if (_burstSystem == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (Random.onUnitSphere + Vector3.up * 0.8f).normalized;
                var emitParams = new ParticleSystem.EmitParams
                {
                    position = pos,
                    velocity = dir * Random.Range(speed * 0.6f, speed * 1.2f),
                    startColor = color,
                    startSize = size * Random.Range(0.75f, 1.25f),
                    startLifetime = Random.Range(0.35f, 0.7f)
                };
                _burstSystem.Emit(emitParams, 1);
            }
        }
    }
}
