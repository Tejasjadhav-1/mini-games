using System.Collections;
using UnityEngine;

namespace TicTacToe
{
    /// <summary>
    /// Self-contained pooled particle bursts for Tic-Tac-Toe placements, Infinite Mode expirations,
    /// round wins, and Best-of-3 / Best-of-5 Champion celebrations. Zero dependencies on other games.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class TicTacToeVfx : MonoBehaviour
    {
        public static TicTacToeVfx Instance { get; private set; }

        private ParticleSystem _burstSystem;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildSystem();
        }

        private void BuildSystem()
        {
            var go = new GameObject("TTT_PooledBurstVFX");
            go.transform.SetParent(transform, false);
            _burstSystem = go.AddComponent<ParticleSystem>();

            var main = _burstSystem.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.55f;
            main.startSpeed = 2.4f;
            main.startSize = 0.14f;
            main.gravityModifier = 0.72f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 320;

            var emission = _burstSystem.emission;
            emission.enabled = false;

            var sizeOverLife = _burstSystem.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        }

        public int ActiveParticleCount => _burstSystem != null ? _burstSystem.particleCount : 0;

        public void EmitPlaceBurst(Vector3 pos, Color color)
        {
            EmitRadial(pos, color, count: 14, speed: 2.3f, size: 0.12f, upBias: 0.9f, life: 0.42f);
            EmitRadial(pos, new Color(1f, 0.95f, 0.80f, 1f), count: 5, speed: 1.5f, size: 0.08f, upBias: 1.1f, life: 0.30f);
        }

        public void EmitExpirePuff(Vector3 pos)
        {
            EmitRadial(pos, new Color(1.0f, 0.76f, 0.36f, 1f), count: 10, speed: 1.4f, size: 0.15f, upBias: 1.2f, life: 0.48f);
            EmitRadial(pos, new Color(0.84f, 0.82f, 0.78f, 0.9f), count: 8, speed: 1.0f, size: 0.19f, upBias: 1.5f, life: 0.56f);
        }

        public void EmitWinBurst(Vector3 center, bool isChampion)
        {
            EmitConfettiWave(center + Vector3.up * 0.32f, isChampion ? 1.35f : 0.95f);
            if (isChampion && gameObject.activeInHierarchy)
            {
                StartCoroutine(ExtraChampionWaves(center));
            }
        }

        private IEnumerator ExtraChampionWaves(Vector3 center)
        {
            yield return new WaitForSeconds(0.26f);
            EmitConfettiWave(center + new Vector3(-1.1f, 0.55f, 0f), 1.25f);
            yield return new WaitForSeconds(0.22f);
            EmitConfettiWave(center + new Vector3(1.1f, 0.55f, 0f), 1.25f);
        }

        private void EmitConfettiWave(Vector3 origin, float scale)
        {
            Color gold = new Color(1.0f, 0.82f, 0.22f, 1f);
            Color crimson = new Color(0.95f, 0.28f, 0.28f, 1f);
            Color sky = new Color(0.26f, 0.68f, 1.0f, 1f);
            Color cream = new Color(0.98f, 0.96f, 0.88f, 1f);

            int perColor = Mathf.RoundToInt(12 * scale);
            float spd = 3.8f * scale;
            EmitRadial(origin, gold, perColor, spd, 0.17f, 1.35f, 0.82f);
            EmitRadial(origin, crimson, perColor, spd * 0.95f, 0.16f, 1.25f, 0.78f);
            EmitRadial(origin, sky, perColor, spd * 0.95f, 0.16f, 1.25f, 0.78f);
            EmitRadial(origin, cream, Mathf.RoundToInt(8 * scale), spd * 0.9f, 0.14f, 1.2f, 0.70f);
        }

        private void EmitRadial(Vector3 pos, Color color, int count, float speed, float size, float upBias, float life)
        {
            if (_burstSystem == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (Random.onUnitSphere + Vector3.up * upBias).normalized;
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos,
                    velocity = dir * Random.Range(speed * 0.55f, speed * 1.2f),
                    startColor = color,
                    startSize = size * Random.Range(0.7f, 1.3f),
                    startLifetime = Random.Range(life * 0.72f, life * 1.22f)
                };
                _burstSystem.Emit(ep, 1);
            }
        }
    }
}
