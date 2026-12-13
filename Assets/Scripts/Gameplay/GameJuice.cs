using System.Collections;
using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Centralized procedural Game Juice manager for Hit-Stop (Freeze Frame),
    /// procedural flat-square particle bursts, and synthesized arcade SFX.
    /// </summary>
    public class GameJuice : MonoBehaviour
    {
        private static GameJuice s_Instance;
        private static Material s_CachedFlatParticleMaterial;
        private static ParticleSystem s_PooledPogoParticleSystem;
        private static ParticleSystem s_PooledDeathParticleSystem;
        private static bool s_IsQuitting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnPlay()
        {
            s_Instance = null;
            s_CachedFlatParticleMaterial = null;
            s_PooledPogoParticleSystem = null;
            s_PooledDeathParticleSystem = null;
            s_FallbackUnitSquareSprite = null;
            s_IsQuitting = false;
        }

        [Header("Default Pogo Hit-Stop")]
        [SerializeField] private float defaultHitStopDuration = 0.04f;
        [SerializeField] private float defaultFrozenTimeScale = 0.05f;

        [Header("Procedural Particle Material (Optional)")]
        [SerializeField] private Material flatParticleMaterial;

        private Coroutine m_ActiveHitStopCoroutine;
        private float m_RestoredTimeScale = 1f;
        private bool m_IsFrozen;

        public static GameJuice Instance
        {
            get
            {
                if (s_Instance == null)
                {
                    s_Instance = FindFirstObjectByType<GameJuice>();
                    if (s_Instance == null)
                    {
                        var go = new GameObject("GameJuice");
                        s_Instance = go.AddComponent<GameJuice>();
                    }
                }

                return s_Instance;
            }
        }

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            if (flatParticleMaterial != null)
            {
                s_CachedFlatParticleMaterial = flatParticleMaterial;
            }

            EnsureEnvironmentPlatformSpritesValid();
        }

        private static Sprite s_FallbackUnitSquareSprite;

        public static Sprite GetFallbackUnitSquareSprite()
        {
            if (s_FallbackUnitSquareSprite == null)
            {
                Texture2D white = Texture2D.whiteTexture;
                s_FallbackUnitSquareSprite = Sprite.Create(
                    white,
                    new Rect(0f, 0f, white.width, white.height),
                    new Vector2(0.5f, 0.5f),
                    white.width,
                    0,
                    SpriteMeshType.FullRect);
                s_FallbackUnitSquareSprite.name = "Runtime_FlatSquare_1x1";
            }

            return s_FallbackUnitSquareSprite;
        }

        private static void EnsureEnvironmentPlatformSpritesValid()
        {
            SpriteRenderer[] renderers = FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None);
            foreach (SpriteRenderer sr in renderers)
            {
                if (sr == null ||
                    sr.sortingLayerName == "Background" ||
                    sr.GetComponent<PlayerController2D>() != null ||
                    sr.GetComponent<PlayerSpriteAnimator>() != null ||
                    sr.GetComponent<PogoShard>() != null ||
                    sr.GetComponent<EnemyBase>() != null ||
                    sr.GetComponent<EnemySpriteAnimator>() != null ||
                    sr.GetComponent<EnemyProjectile>() != null)
                {
                    continue;
                }

                // If a platform/shard/hazard sprite was imported with mismatched PPU (rendering < 0.9u instead of 1.0u),
                // replace with an exact 1.0 x 1.0 world-unit flat square sprite immediately.
                if (sr.sprite == null || sr.sprite.bounds.size.x < 0.9f || sr.sprite.bounds.size.y < 0.9f)
                {
                    if (s_FallbackUnitSquareSprite == null)
                    {
                        Texture2D white = Texture2D.whiteTexture;
                        s_FallbackUnitSquareSprite = Sprite.Create(
                            white,
                            new Rect(0f, 0f, white.width, white.height),
                            new Vector2(0.5f, 0.5f),
                            white.width,
                            0,
                            SpriteMeshType.FullRect);
                        s_FallbackUnitSquareSprite.name = "Runtime_FlatSquare_1x1";
                    }

                    sr.sprite = s_FallbackUnitSquareSprite;
                }
            }
        }

        private void OnApplicationQuit()
        {
            s_IsQuitting = true;
            RestoreTimeScaleImmediate();
        }

        private void OnDisable()
        {
            RestoreTimeScaleImmediate();
        }

        private void OnDestroy()
        {
            if (s_Instance == this)
            {
                RestoreTimeScaleImmediate();
                s_Instance = null;
            }
        }

        /// <summary>
        /// Freezes Time.timeScale briefly (default 0.05f for 0.04s realtime) then restores to 1.0f.
        /// </summary>
        public static void TriggerHitStop(float duration = 0.04f, float frozenTimeScale = 0.05f)
        {
            if (s_IsQuitting || !Application.isPlaying)
            {
                return;
            }

            Instance.StartHitStopInternal(duration, frozenTimeScale);
        }

        /// <summary>
        /// Spawns a flat 2D square burst ParticleSystem at the pogo contact point
        /// using a pre-configured pooled ParticleSystem (zero Instantiate/Destroy GC spikes).
        /// </summary>
        public static void SpawnPogoImpactFX(Vector3 contactPoint, ParticleSystem customTemplate = null)
        {
            if (s_IsQuitting || !Application.isPlaying)
            {
                return;
            }

            if (s_PooledPogoParticleSystem == null)
            {
                if (customTemplate != null)
                {
                    s_PooledPogoParticleSystem = Instantiate(customTemplate);
                    s_PooledPogoParticleSystem.name = "Pooled_PogoImpactBurst";
                    s_PooledPogoParticleSystem.gameObject.SetActive(true);
                }
                else
                {
                    var fxGo = new GameObject("Pooled_PogoImpactBurst");
                    s_PooledPogoParticleSystem = fxGo.AddComponent<ParticleSystem>();
                }

                ConfigurePogoBurstParticleSystem(s_PooledPogoParticleSystem, playOnAwake: false);
            }

            s_PooledPogoParticleSystem.transform.position = new Vector3(contactPoint.x, contactPoint.y, 0f);
            s_PooledPogoParticleSystem.Emit(15);
        }

        /// <summary>
        /// Spawns a 360-degree shatter particle burst when the Player dies and disappears.
        /// </summary>
        public static void SpawnPlayerDeathFX(Vector3 deathPosition)
        {
            if (s_IsQuitting || !Application.isPlaying)
            {
                return;
            }

            if (s_PooledDeathParticleSystem == null)
            {
                var fxGo = new GameObject("Pooled_PlayerDeathBurst");
                s_PooledDeathParticleSystem = fxGo.AddComponent<ParticleSystem>();
                ConfigurePogoBurstParticleSystem(s_PooledDeathParticleSystem, playOnAwake: false);

                ParticleSystem.MainModule main = s_PooledDeathParticleSystem.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.45f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(6.0f, 13.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
                main.gravityModifier = 0.8f;

                var startGradient = new Gradient();
                startGradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color32(0xFF, 0x6B, 0x4A, 0xFF), 0f),
                        new GradientColorKey(new Color32(0xFA, 0xCC, 0x15, 0xFF), 0.5f),
                        new GradientColorKey(Color.white, 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(1f, 1f)
                    });
                main.startColor = new ParticleSystem.MinMaxGradient(startGradient);
            }

            s_PooledDeathParticleSystem.transform.position = new Vector3(deathPosition.x, deathPosition.y, 0f);
            s_PooledDeathParticleSystem.Emit(30);
        }

        /// <summary>
        /// Configures a ParticleSystem with the exact procedural Pogo Bounce burst parameters.
        /// Used both at runtime and when building the Player prefab's particle template.
        /// </summary>
        public static void ConfigurePogoBurstParticleSystem(ParticleSystem ps, bool playOnAwake = false)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.playOnAwake = playOnAwake;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 9.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 0.5f);
            main.gravityModifier = 1.5f;
            main.maxParticles = 32;
            main.stopAction = ParticleSystemStopAction.None;

            Color electricCyan = new Color32(0x00, 0xF0, 0xFF, 0xFF); // #00F0FF
            main.startColor = new ParticleSystem.MinMaxGradient(electricCyan, Color.white);

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 15) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.12f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve shrinkCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.7f, 0.65f),
                new Keyframe(1f, 0f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, shrinkCurve);

            EnsureFlatSquareRendererMaterial(ps);
        }

        public static void EnsureFlatSquareRendererMaterial(ParticleSystem ps)
        {
            var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            if (psRenderer == null)
            {
                return;
            }

            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.sortingLayerName = "Default";
            psRenderer.sortingOrder = 10;

            if (s_CachedFlatParticleMaterial == null)
            {
                if (s_Instance != null && s_Instance.flatParticleMaterial != null)
                {
                    s_CachedFlatParticleMaterial = s_Instance.flatParticleMaterial;
                }
                else
                {
                    Shader shader = Shader.Find("Sprites/Default");
                    if (shader == null)
                    {
                        shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                    }

                    if (shader != null)
                    {
                        s_CachedFlatParticleMaterial = new Material(shader)
                        {
                            name = "Runtime_FlatSquareParticle_Mat",
                            mainTexture = Texture2D.whiteTexture
                        };
                    }
                }
            }

            if (s_CachedFlatParticleMaterial != null)
            {
                psRenderer.sharedMaterial = s_CachedFlatParticleMaterial;
            }
        }

        /// <summary>
        /// Synthesizes a lightweight procedural retro waveform AudioClip so AudioSource feedback works with zero external assets.
        /// </summary>
        public static AudioClip CreateProceduralTone(string clipName, float startFreq, float endFreq, float durationSec, float volume = 0.25f)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.Max(64, Mathf.RoundToInt(sampleRate * durationSec));
            float[] samples = new float[sampleCount];
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleCount;
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                float envelope = (1f - t) * (1f - t);
                float wave = Mathf.Sign(Mathf.Sin(phase)) * 0.6f + Mathf.Sin(phase) * 0.4f;
                samples[i] = wave * envelope * volume;
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void StartHitStopInternal(float duration, float frozenScale)
        {
            float useDuration = duration > 0f ? duration : defaultHitStopDuration;
            float baseScale = frozenScale > 0f ? frozenScale : defaultFrozenTimeScale;
            float useScale = Mathf.Clamp(baseScale, 0.001f, 1f);

            if (!m_IsFrozen)
            {
                m_RestoredTimeScale = Time.timeScale > 0.2f ? Time.timeScale : 1f;
            }

            if (m_ActiveHitStopCoroutine != null)
            {
                StopCoroutine(m_ActiveHitStopCoroutine);
            }

            m_ActiveHitStopCoroutine = StartCoroutine(HitStopRoutine(useDuration, useScale));
        }

        private IEnumerator HitStopRoutine(float duration, float frozenScale)
        {
            m_IsFrozen = true;
            Time.timeScale = frozenScale;
            yield return new WaitForSecondsRealtime(duration);
            RestoreTimeScaleImmediate();
        }

        private void RestoreTimeScaleImmediate()
        {
            if (m_IsFrozen)
            {
                Time.timeScale = m_RestoredTimeScale > 0.2f ? m_RestoredTimeScale : 1f;
                m_IsFrozen = false;
            }

            m_ActiveHitStopCoroutine = null;
        }
    }
}
