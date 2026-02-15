using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class DestructionVFX : MonoBehaviour
    {
        public static DestructionVFX Instance { get; private set; }

        private ParticleSystem _debrisSystem;
        private ParticleSystem _dustSystem;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            _debrisSystem = CreateDebrisSystem("VoxelDebrisVFX", transform);
            _dustSystem = CreateDustSystem("VoxelDustVFX", transform);
        }

        public void PlayVoxelRemovalBurst(Vector3Int centerVoxel, byte materialId, int removedVoxels)
        {
            if (_debrisSystem == null || removedVoxels <= 0)
            {
                return;
            }

            Color32 color = GetMaterialColor(materialId);
            Vector3 position = VoxelMath.VoxelToWorldCenter(centerVoxel);
            int count = Mathf.Clamp(removedVoxels / 2, 10, 30);
            EmitDebris(position, color, count, 1f);
        }

        public void PlayImpactBurst(Vector3 worldPosition, byte materialId, float impactSpeed)
        {
            if (_debrisSystem == null || _dustSystem == null)
            {
                return;
            }

            Color32 color = GetMaterialColor(materialId);
            int debrisCount = Mathf.Clamp(Mathf.RoundToInt(impactSpeed * 2.5f), 6, 18);
            EmitDebris(worldPosition, color, debrisCount, 0.75f);

            var dustEmit = new ParticleSystem.EmitParams
            {
                position = worldPosition,
                startColor = new Color32(130, 120, 110, 170),
                startSize = GameConfig.VoxelWorldSize * Mathf.Lerp(1.2f, 2.0f, Mathf.Clamp01(impactSpeed / 8f)),
                startLifetime = 0.45f,
                velocity = new Vector3(0f, 0.6f, 0f)
            };
            _dustSystem.Emit(dustEmit, Mathf.Clamp(Mathf.RoundToInt(impactSpeed), 1, 4));
        }

        private void EmitDebris(Vector3 position, Color32 color, int count, float speedScale)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                if (dir.y < 0f)
                {
                    dir.y *= -0.25f;
                }

                var emit = new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = dir * Random.Range(0.5f, 2.2f) * speedScale,
                    startSize = GameConfig.VoxelWorldSize * Random.Range(0.32f, 0.5f),
                    startLifetime = Random.Range(0.6f, 1.4f),
                    startColor = color
                };
                _debrisSystem.Emit(emit, 1);
            }
        }

        private static ParticleSystem CreateDebrisSystem(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            main.gravityModifier = 1.05f;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = false;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = GetCubeMesh();
            renderer.material = CreateParticleMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.Distance;

            return ps;
        }

        private static ParticleSystem CreateDustSystem(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1024;
            main.gravityModifier = 0.05f;
            main.startSpeed = 0f;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = false;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = CreateDustMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            return ps;
        }

        private static Mesh GetCubeMesh()
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temp);
            return cube;
        }

        private static Material CreateParticleMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Particles/Standard Unlit");
            }

            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            var mat = new Material(shader) { name = "VoxelDebrisMaterial" };
            return mat;
        }

        private static Material CreateDustMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Particles/Standard Unlit");
            }

            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            var mat = new Material(shader) { name = "VoxelDustMaterial" };
            return mat;
        }

        private static Color32 GetMaterialColor(byte materialId)
        {
            if (materialId < VoxelMaterialTable.Table.Length)
            {
                return VoxelMaterialTable.Table[materialId].Color;
            }

            return new Color32(210, 210, 210, 255);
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
