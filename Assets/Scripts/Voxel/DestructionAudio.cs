using System.Collections.Generic;
using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class DestructionAudio : MonoBehaviour
    {
        private readonly struct ClipProfile
        {
            public readonly float Frequency;
            public readonly float NoiseMix;
            public readonly float Duration;

            public ClipProfile(float frequency, float noiseMix, float duration)
            {
                Frequency = frequency;
                NoiseMix = noiseMix;
                Duration = duration;
            }
        }

        public static DestructionAudio Instance { get; private set; }

        private readonly Dictionary<byte, AudioClip> _destroyClips = new();
        private readonly Dictionary<byte, AudioClip> _impactClips = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            BuildProceduralClips();
        }

        public void PlayVoxelDestroy(byte materialId, Vector3 worldPosition, float intensity = 1f)
        {
            if (!_destroyClips.TryGetValue(materialId, out AudioClip clip))
            {
                return;
            }

            float volume = Mathf.Clamp01(0.5f + (0.3f * intensity));
            float pitch = Random.Range(0.92f, 1.08f);
            PlaySpatialClip(clip, worldPosition, volume, pitch);
        }

        public void PlayImpact(byte materialId, Vector3 worldPosition, float impactSpeed)
        {
            if (!_impactClips.TryGetValue(materialId, out AudioClip clip))
            {
                return;
            }

            float volume = Mathf.Clamp(impactSpeed / 8f, 0.15f, 1f);
            float pitch = Random.Range(0.9f, 1.04f);
            PlaySpatialClip(clip, worldPosition, volume, pitch);
        }

        private void BuildProceduralClips()
        {
            for (byte mat = 1; mat < VoxelMaterialTable.Table.Length; mat++)
            {
                _destroyClips[mat] = CreateClip($"Destroy_{mat}", GetDestroyProfile(mat), mat * 137 + 11);
                _impactClips[mat] = CreateClip($"Impact_{mat}", GetImpactProfile(mat), mat * 251 + 29);
            }
        }

        private static ClipProfile GetDestroyProfile(byte materialId)
        {
            return materialId switch
            {
                (byte)MaterialId.Brick => new ClipProfile(210f, 0.65f, 0.16f),
                (byte)MaterialId.Concrete => new ClipProfile(190f, 0.7f, 0.18f),
                (byte)MaterialId.Wood => new ClipProfile(280f, 0.35f, 0.12f),
                (byte)MaterialId.Metal => new ClipProfile(620f, 0.2f, 0.16f),
                (byte)MaterialId.Dirt => new ClipProfile(130f, 0.55f, 0.14f),
                (byte)MaterialId.Gravel => new ClipProfile(160f, 0.75f, 0.16f),
                (byte)MaterialId.Asphalt => new ClipProfile(150f, 0.6f, 0.14f),
                (byte)MaterialId.Grass => new ClipProfile(145f, 0.5f, 0.13f),
                (byte)MaterialId.Shingle => new ClipProfile(230f, 0.45f, 0.13f),
                (byte)MaterialId.Glass => new ClipProfile(1180f, 0.18f, 0.11f),
                _ => new ClipProfile(220f, 0.5f, 0.14f)
            };
        }

        private static ClipProfile GetImpactProfile(byte materialId)
        {
            return materialId switch
            {
                (byte)MaterialId.Brick => new ClipProfile(165f, 0.65f, 0.22f),
                (byte)MaterialId.Concrete => new ClipProfile(145f, 0.7f, 0.24f),
                (byte)MaterialId.Wood => new ClipProfile(220f, 0.35f, 0.18f),
                (byte)MaterialId.Metal => new ClipProfile(460f, 0.2f, 0.2f),
                (byte)MaterialId.Dirt => new ClipProfile(115f, 0.55f, 0.2f),
                (byte)MaterialId.Gravel => new ClipProfile(145f, 0.7f, 0.2f),
                (byte)MaterialId.Asphalt => new ClipProfile(130f, 0.6f, 0.2f),
                (byte)MaterialId.Grass => new ClipProfile(120f, 0.5f, 0.18f),
                (byte)MaterialId.Shingle => new ClipProfile(175f, 0.45f, 0.18f),
                (byte)MaterialId.Glass => new ClipProfile(920f, 0.22f, 0.16f),
                _ => new ClipProfile(180f, 0.55f, 0.2f)
            };
        }

        private static AudioClip CreateClip(string clipName, ClipProfile profile, int seed)
        {
            const int sampleRate = 22050;
            int samples = Mathf.Max(256, Mathf.CeilToInt(profile.Duration * sampleRate));
            var data = new float[samples];
            var rng = new System.Random(seed);

            float phase = 0f;
            float phaseInc = 2f * Mathf.PI * profile.Frequency / sampleRate;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Exp(-6.5f * t) * (1f - t);
                float freqWarp = 1f + (0.04f * Mathf.Sin(t * 26f));
                phase += phaseInc * freqWarp;

                float tone = Mathf.Sin(phase);
                float noise = ((float)rng.NextDouble() * 2f) - 1f;
                float sample = ((tone * (1f - profile.NoiseMix)) + (noise * profile.NoiseMix)) * env;
                data[i] = Mathf.Clamp(sample * 0.85f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void PlaySpatialClip(AudioClip clip, Vector3 worldPosition, float volume, float pitch)
        {
            if (clip == null)
            {
                return;
            }

            var go = new GameObject("VoxelOneShotAudio");
            go.transform.position = worldPosition;
            AudioSource source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1f;
            source.volume = volume;
            source.pitch = pitch;
            source.minDistance = 1.5f;
            source.maxDistance = 18f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.Play();
            Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
