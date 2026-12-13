using UnityEngine;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// Lightweight procedural looping BGM & Crystal Mountain Ambience player.
    /// Generates a seamless click-free 8-second stereo harmonic pad + soft crystal arpeggio
    /// and plays it on a looping 2D AudioSource governed by AudioListener.volume (Master Volume).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AmbientBgmController : MonoBehaviour
    {
        private static AudioClip s_CachedMenuClip;
        private static AudioClip s_CachedGameplayClip;

        [Header("BGM Configuration")]
        [SerializeField] private bool isGameplayTrack = true;
        [SerializeField, Range(0f, 0.5f)] private float baseTrackVolume = 0.15f;
        [SerializeField] private AudioSource bgmAudioSource;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            s_CachedMenuClip = null;
            s_CachedGameplayClip = null;
        }

        private void Awake()
        {
            if (bgmAudioSource == null)
            {
                bgmAudioSource = GetComponent<AudioSource>();
            }

            bgmAudioSource.playOnAwake = false;
            bgmAudioSource.loop = true;
            bgmAudioSource.spatialBlend = 0f;
            bgmAudioSource.priority = 180; // Lower priority than urgent gameplay SFX (default 128)
            bgmAudioSource.volume = baseTrackVolume;

            AudioClip clip = isGameplayTrack ? GetOrCreateGameplayClip() : GetOrCreateMenuClip();
            bgmAudioSource.clip = clip;
        }

        private void Start()
        {
            if (bgmAudioSource != null && bgmAudioSource.clip != null && !bgmAudioSource.isPlaying)
            {
                bgmAudioSource.Play();
            }
        }

        public void Configure(bool gameplayMode, float volume = 0.15f)
        {
            isGameplayTrack = gameplayMode;
            baseTrackVolume = Mathf.Clamp(volume, 0f, 0.5f);
            if (bgmAudioSource == null)
            {
                bgmAudioSource = GetComponent<AudioSource>();
            }

            if (bgmAudioSource != null)
            {
                bgmAudioSource.loop = true;
                bgmAudioSource.spatialBlend = 0f;
                bgmAudioSource.volume = baseTrackVolume;
            }
        }

        private static AudioClip GetOrCreateMenuClip()
        {
            if (s_CachedMenuClip == null)
            {
                s_CachedMenuClip = SynthesizeSeamlessAmbience("BGM_MenuCrystalPad", includeArpeggioPulse: false);
            }

            return s_CachedMenuClip;
        }

        private static AudioClip GetOrCreateGameplayClip()
        {
            if (s_CachedGameplayClip == null)
            {
                s_CachedGameplayClip = SynthesizeSeamlessAmbience("BGM_LevelCrystalPulse", includeArpeggioPulse: true);
            }

            return s_CachedGameplayClip;
        }

        private static AudioClip SynthesizeSeamlessAmbience(string clipName, bool includeArpeggioPulse)
        {
            const int sampleRate = 22050; // Warm low-pass character & half memory footprint
            const float durationSec = 8.0f; // 4 bars x 2.0s each
            int sampleCount = Mathf.RoundToInt(sampleRate * durationSec);
            float[] samples = new float[sampleCount];

            // 4-chord progression: Am9 -> Fmaj7 -> Cmaj7 -> G6 (frequencies in Hz)
            float[][] chords =
            {
                new[] { 110.00f, 164.81f, 220.00f, 261.63f, 329.63f },
                new[] { 87.31f,  130.81f, 174.61f, 220.00f, 261.63f },
                new[] { 130.81f, 196.00f, 246.94f, 293.66f, 329.63f },
                new[] { 98.00f,  146.83f, 196.00f, 246.94f, 329.63f }
            };

            float[] arpNotes =
            {
                440.00f, 523.25f, 659.25f, 587.33f,
                349.23f, 440.00f, 523.25f, 659.25f,
                392.00f, 493.88f, 587.33f, 659.25f,
                392.00f, 440.00f, 493.88f, 587.33f
            };

            const float twoPi = Mathf.PI * 2f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float barFloat = t / 2.0f;
                int chordIdx = Mathf.Clamp((int)barFloat, 0, 3);
                float barLocal = t - chordIdx * 2.0f; // 0..2.0s

                // Smooth raised-cosine bar envelope so every chord fades cleanly at bar boundaries (zero seam click)
                float barEnv = Mathf.Sin(Mathf.Clamp01(barLocal / 2.0f) * Mathf.PI);
                barEnv = Mathf.Pow(barEnv, 0.45f);

                // Continuous sub-drone on A1/E2 quantized to exact 8s loop cycles for uninterrupted warmth
                float droneF1 = QuantizeToLoop(55.0f, durationSec);
                float droneF2 = QuantizeToLoop(82.5f, durationSec);
                float shimmer = 0.85f + 0.15f * Mathf.Sin(twoPi * (0.25f * t));
                float sample = (Mathf.Sin(twoPi * droneF1 * t) * 0.22f + Mathf.Sin(twoPi * droneF2 * t) * 0.12f) * shimmer;

                float[] chord = chords[chordIdx];
                for (int n = 0; n < chord.Length; n++)
                {
                    float freq = QuantizeToLoop(chord[n], durationSec);
                    float voiceAmp = n == 0 ? 0.16f : 0.09f;
                    sample += Mathf.Sin(twoPi * freq * t) * voiceAmp * barEnv;
                }

                if (includeArpeggioPulse)
                {
                    // 16 gentle crystal plucks across 8.0s (one every 0.5s)
                    int stepIdx = Mathf.Clamp((int)(t / 0.5f), 0, 15);
                    float stepLocal = t - stepIdx * 0.5f;
                    float pluckEnv = Mathf.Exp(-stepLocal * 7.5f) * Mathf.Clamp01(stepLocal / 0.012f);
                    float arpFreq = QuantizeToLoop(arpNotes[stepIdx], durationSec);
                    sample += (Mathf.Sin(twoPi * arpFreq * t) * 0.14f + Mathf.Sin(twoPi * arpFreq * 2f * t) * 0.04f) * pluckEnv;
                }

                samples[i] = Mathf.Clamp(sample * 0.65f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float QuantizeToLoop(float freqHz, float loopDurationSec)
        {
            float cycles = Mathf.Max(1f, Mathf.Round(freqHz * loopDurationSec));
            return cycles / loopDurationSec;
        }
    }
}
