using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Suburbia.Voxel
{
    public sealed class GoldenHourAestheticController : MonoBehaviour
    {
        [SerializeField] private bool animateSun = true;
        [SerializeField] private float reflectionRefreshInterval = 1.6f;

        private Light _sun;
        private ReflectionProbe _reflectionProbe;
        private Material _skyboxMaterial;
        private Volume _globalVolume;
        private VolumeProfile _volumeProfile;
        private float _nextProbeRefreshTime;
        private float _nextCameraRefreshTime;

        private void Start()
        {
            EnsureSun();
            ConfigureEnvironment();
            ConfigureReflectionProbe();
            ConfigurePostProcessing();
            RefreshAllCameras();
        }

        private void Update()
        {
            if (animateSun && _sun != null)
            {
                AnimateSunPose();
            }

            if (_reflectionProbe != null && Time.time >= _nextProbeRefreshTime)
            {
                _reflectionProbe.RenderProbe();
                _nextProbeRefreshTime = Time.time + reflectionRefreshInterval;
            }

            if (Time.time >= _nextCameraRefreshTime)
            {
                RefreshAllCameras();
                _nextCameraRefreshTime = Time.time + 1.0f;
            }
        }

        private void EnsureSun()
        {
            _sun = RenderSettings.sun;
            if (_sun == null)
            {
                Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional)
                    {
                        _sun = lights[i];
                        break;
                    }
                }
            }

            if (_sun == null)
            {
                var sunGo = new GameObject("GoldenHourSun");
                sunGo.transform.SetParent(transform, false);
                _sun = sunGo.AddComponent<Light>();
                _sun.type = LightType.Directional;
            }

            _sun.color = new Color(1.0f, 0.82f, 0.62f);
            _sun.intensity = 1.4f;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 0.82f;
            _sun.shadowBias = 0.04f;
            _sun.shadowNormalBias = 0.25f;
            _sun.transform.rotation = Quaternion.Euler(18f, -34f, 0f);
            RenderSettings.sun = _sun;
        }

        private void ConfigureEnvironment()
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                _skyboxMaterial = new Material(skyShader)
                {
                    name = "GoldenHourProceduralSky"
                };
                _skyboxMaterial.SetFloat("_SunSize", 0.045f);
                _skyboxMaterial.SetFloat("_SunSizeConvergence", 4.0f);
                _skyboxMaterial.SetFloat("_AtmosphereThickness", 1.18f);
                _skyboxMaterial.SetColor("_SkyTint", new Color(0.64f, 0.74f, 0.92f));
                _skyboxMaterial.SetColor("_GroundColor", new Color(0.44f, 0.31f, 0.23f));
                _skyboxMaterial.SetFloat("_Exposure", 1.3f);
                RenderSettings.skybox = _skyboxMaterial;
                DynamicGI.UpdateEnvironment();
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.57f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.71f, 0.52f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.31f, 0.24f, 0.18f);
            RenderSettings.ambientIntensity = 1.2f;
            RenderSettings.reflectionIntensity = 1.55f;
            RenderSettings.defaultReflectionResolution = 512;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.97f, 0.79f, 0.63f);
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 180f;
        }

        private void ConfigureReflectionProbe()
        {
            if (_reflectionProbe == null)
            {
                var probeGo = new GameObject("GoldenHourReflectionProbe");
                probeGo.transform.SetParent(transform, false);
                _reflectionProbe = probeGo.AddComponent<ReflectionProbe>();
            }

            float worldWidth = GameConfig.WorldSizeX * GameConfig.VoxelWorldSize;
            float worldHeight = GameConfig.WorldSizeY * GameConfig.VoxelWorldSize;
            float worldDepth = GameConfig.WorldSizeZ * GameConfig.VoxelWorldSize;

            _reflectionProbe.mode = ReflectionProbeMode.Realtime;
            _reflectionProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _reflectionProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _reflectionProbe.boxProjection = true;
            _reflectionProbe.resolution = 512;
            _reflectionProbe.intensity = 1.55f;
            _reflectionProbe.hdr = true;
            _reflectionProbe.size = new Vector3(worldWidth + 8f, worldHeight + 8f, worldDepth + 8f);
            _reflectionProbe.transform.position = new Vector3(worldWidth * 0.5f, (worldHeight * 0.5f) + 2f, worldDepth * 0.5f);
            _reflectionProbe.RenderProbe();
            _nextProbeRefreshTime = Time.time + reflectionRefreshInterval;
        }

        private void ConfigurePostProcessing()
        {
            _globalVolume = GetComponent<Volume>();
            if (_globalVolume == null)
            {
                _globalVolume = gameObject.AddComponent<Volume>();
            }

            _globalVolume.isGlobal = true;
            _globalVolume.priority = 10f;

            if (_volumeProfile == null)
            {
                _volumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                _volumeProfile.name = "GoldenHourRuntimeProfile";
            }

            _globalVolume.sharedProfile = _volumeProfile;

            Bloom bloom = GetOrAdd<Bloom>(_volumeProfile);
            bloom.active = true;
            bloom.threshold.Override(0.68f);
            bloom.intensity.Override(0.66f);
            bloom.scatter.Override(0.78f);
            bloom.tint.Override(new Color(1f, 0.84f, 0.66f));

            ColorAdjustments color = GetOrAdd<ColorAdjustments>(_volumeProfile);
            color.active = true;
            color.postExposure.Override(0.32f);
            color.contrast.Override(7f);
            color.colorFilter.Override(new Color(1.0f, 0.93f, 0.85f));
            color.saturation.Override(-2f);

            WhiteBalance whiteBalance = GetOrAdd<WhiteBalance>(_volumeProfile);
            whiteBalance.active = true;
            whiteBalance.temperature.Override(12f);
            whiteBalance.tint.Override(-4f);

            Vignette vignette = GetOrAdd<Vignette>(_volumeProfile);
            vignette.active = true;
            vignette.color.Override(new Color(0.25f, 0.16f, 0.12f, 1f));
            vignette.intensity.Override(0.19f);
            vignette.smoothness.Override(0.62f);
            vignette.rounded.Override(false);

            FilmGrain grain = GetOrAdd<FilmGrain>(_volumeProfile);
            grain.active = true;
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.15f);
            grain.response.Override(0.72f);

            ChromaticAberration chroma = GetOrAdd<ChromaticAberration>(_volumeProfile);
            chroma.active = true;
            chroma.intensity.Override(0.01f);

            Tonemapping tone = GetOrAdd<Tonemapping>(_volumeProfile);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);
        }

        private void RefreshAllCameras()
        {
            Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera == null)
                {
                    continue;
                }

                camera.allowHDR = true;
                camera.farClipPlane = Mathf.Max(camera.farClipPlane, 350f);
                UniversalAdditionalCameraData cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
                if (cameraData == null)
                {
                    cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
                }

                cameraData.renderPostProcessing = true;
                cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cameraData.antialiasingQuality = AntialiasingQuality.High;
            }
        }

        private void AnimateSunPose()
        {
            float t = Time.time * 0.05f;
            float pitch = 16.5f + Mathf.Sin(t) * 1.75f;
            float yaw = -33f + Mathf.Cos(t * 0.7f) * 2.2f;
            _sun.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            _sun.intensity = 1.36f + (Mathf.Sin(t * 0.9f) * 0.11f);
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component))
            {
                return component;
            }

            return profile.Add<T>(true);
        }

        private void OnDestroy()
        {
            if (_volumeProfile != null)
            {
                Destroy(_volumeProfile);
                _volumeProfile = null;
            }

            if (_skyboxMaterial != null)
            {
                Destroy(_skyboxMaterial);
                _skyboxMaterial = null;
            }
        }
    }
}
