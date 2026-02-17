using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class WorldRenderer : MonoBehaviour
    {
        [SerializeField] private VoxelWorld voxelWorld;
        [SerializeField] private Material chunkMaterial;
        [SerializeField] private Material glassMaterial;

        private readonly Dictionary<Vector3Int, ChunkRenderer> _chunkRenderers = new();
        private readonly List<Vector3Int> _dirtyBuffer = new();
        private readonly List<Vector3Int> _deferredDirtyBuffer = new();
        private readonly List<Vector3Int> _fullDirtyBuffer = new();
        private readonly List<Vector3Int> _lodToFull = new();
        private readonly List<Vector3Int> _lodToSimplified = new();
        private readonly List<Vector3Int> _lodToHidden = new();
        private readonly List<Vector3Int> _lodFullBorderBuffer = new();

        private NativeArray<Color32> _materialColors;
        private NativeArray<byte> _materialSurfaceResponse;
        private NativeArray<byte> _materialOpacity;
        private bool _ownsChunkMaterial;
        private bool _ownsGlassMaterial;
        private Transform _lodTarget;
        private float _nextLodUpdateTime;

        private void Awake()
        {
            voxelWorld ??= GetComponent<VoxelWorld>();
            if (voxelWorld == null)
            {
                voxelWorld = gameObject.AddComponent<VoxelWorld>();
            }

            if (chunkMaterial == null)
            {
                Shader shader = Shader.Find("Suburbia/VoxelVertexColor");
                if (shader == null)
                {
                    shader = Shader.Find("Universal Render Pipeline/Lit");
                }

                chunkMaterial = new Material(shader)
                {
                    name = "VoxelChunkMaterial"
                };
                _ownsChunkMaterial = true;
            }

            ConfigureVoxelMaterial(chunkMaterial);
            EnsureGlassMaterial();

            _materialColors = VoxelMaterialTable.CreateColorArray(Allocator.Persistent);
            _materialSurfaceResponse = VoxelMaterialTable.CreateSurfaceResponseArray(Allocator.Persistent);
            _materialOpacity = VoxelMaterialTable.CreateOpacityArray(Allocator.Persistent);
        }

        private void Start()
        {
            voxelWorld.Initialize();
            voxelWorld.PopulateTestScene();

            CreateChunkRenderers();
            voxelWorld.ConsumeDirtyChunks(_deferredDirtyBuffer);
            RebuildChunkList(_deferredDirtyBuffer);
            _deferredDirtyBuffer.Clear();
            _nextLodUpdateTime = Time.time + GameConfig.LODUpdateIntervalSeconds;
        }

        private void Update()
        {
            if (_deferredDirtyBuffer.Count > 0)
            {
                RebuildChunkList(_deferredDirtyBuffer);
                _deferredDirtyBuffer.Clear();
            }

            voxelWorld.ConsumeDirtyChunks(_dirtyBuffer);
            if (_dirtyBuffer.Count > 0)
            {
                _deferredDirtyBuffer.AddRange(_dirtyBuffer);
                _dirtyBuffer.Clear();
            }

            if (Time.time >= _nextLodUpdateTime)
            {
                UpdateChunkLodModes();
                _nextLodUpdateTime = Time.time + GameConfig.LODUpdateIntervalSeconds;
            }
        }

        private void CreateChunkRenderers()
        {
            foreach (var pair in voxelWorld.Chunks)
            {
                Vector3Int coord = pair.Key;
                if (_chunkRenderers.ContainsKey(coord))
                {
                    continue;
                }

                var chunkObject = new GameObject($"Chunk_{coord.x}_{coord.y}_{coord.z}");
                chunkObject.transform.SetParent(transform, false);
                chunkObject.transform.localPosition = new Vector3(
                    coord.x * GameConfig.ChunkSize * GameConfig.VoxelWorldSize,
                    coord.y * GameConfig.ChunkSize * GameConfig.VoxelWorldSize,
                    coord.z * GameConfig.ChunkSize * GameConfig.VoxelWorldSize);
                chunkObject.transform.localScale = Vector3.one * GameConfig.VoxelWorldSize;

                ChunkRenderer chunkRenderer = chunkObject.AddComponent<ChunkRenderer>();
                chunkRenderer.Initialize(coord, chunkMaterial, glassMaterial);
                _chunkRenderers.Add(coord, chunkRenderer);
            }
        }

        private void EnsureGlassMaterial()
        {
            if (glassMaterial != null)
            {
                return;
            }

            Shader glassShader = Shader.Find("Suburbia/VoxelGlass");
            if (glassShader == null)
            {
                glassMaterial = chunkMaterial;
                return;
            }

            glassMaterial = new Material(glassShader)
            {
                name = "VoxelGlassMaterial"
            };
            _ownsGlassMaterial = true;
            ConfigureGlassMaterial(glassMaterial);
        }

        private void RebuildChunkList(List<Vector3Int> chunksToRebuild)
        {
            if (chunksToRebuild.Count == 0)
            {
                return;
            }

            _fullDirtyBuffer.Clear();
            for (int i = 0; i < chunksToRebuild.Count; i++)
            {
                Vector3Int coord = chunksToRebuild[i];
                if (_chunkRenderers.TryGetValue(coord, out ChunkRenderer renderer) &&
                    renderer.CurrentLodMode == ChunkLodMode.Full)
                {
                    _fullDirtyBuffer.Add(coord);
                }
            }

            if (_fullDirtyBuffer.Count > 0)
            {
                voxelWorld.UpdateBordersForChunks(_fullDirtyBuffer);
            }

            foreach (Vector3Int coord in chunksToRebuild)
            {
                if (!voxelWorld.TryGetChunk(coord, out ChunkData chunkData))
                {
                    continue;
                }

                if (_chunkRenderers.TryGetValue(coord, out ChunkRenderer renderer))
                {
                    bool rebuildMesh = chunkData.IsDirtyMesh;
                    bool rebuildCollider = chunkData.IsDirtyCollider;
                    if (!rebuildMesh && !rebuildCollider)
                    {
                        continue;
                    }

                    switch (renderer.CurrentLodMode)
                    {
                        case ChunkLodMode.Hidden:
                            voxelWorld.ClearDirtyFlags(coord, true, true, false);
                            break;
                        case ChunkLodMode.Simplified:
                            renderer.RebuildSimplified(chunkData, _materialColors, _materialSurfaceResponse, _materialOpacity);
                            voxelWorld.ClearDirtyFlags(coord, true, true, false);
                            break;
                        default:
                            renderer.Rebuild(
                                chunkData,
                                _materialColors,
                                _materialSurfaceResponse,
                                _materialOpacity,
                                rebuildMesh,
                                rebuildCollider);
                            voxelWorld.ClearDirtyFlags(coord, rebuildMesh, rebuildCollider, false);
                            break;
                    }
                }
            }
        }

        private void UpdateChunkLodModes()
        {
            _lodToFull.Clear();
            _lodToSimplified.Clear();
            _lodToHidden.Clear();

            Transform target = ResolveLodTarget();
            bool hasTarget = target != null;
            Vector3 chunkSpaceTarget = hasTarget
                ? target.position / (GameConfig.ChunkSize * GameConfig.VoxelWorldSize)
                : Vector3.zero;

            foreach (var pair in _chunkRenderers)
            {
                Vector3Int coord = pair.Key;
                ChunkRenderer renderer = pair.Value;
                ChunkLodMode desiredMode = ChunkLodMode.Full;
                if (hasTarget)
                {
                    Vector3 center = new Vector3(coord.x + 0.5f, coord.y + 0.5f, coord.z + 0.5f);
                    float distance = Vector3.Distance(center, chunkSpaceTarget);
                    if (distance > GameConfig.LODFarDistanceChunks)
                    {
                        desiredMode = ChunkLodMode.Hidden;
                    }
                    else if (distance > GameConfig.LODNearDistanceChunks)
                    {
                        desiredMode = ChunkLodMode.Simplified;
                    }
                }

                if (desiredMode == renderer.CurrentLodMode)
                {
                    continue;
                }

                if (desiredMode == ChunkLodMode.Full)
                {
                    _lodToFull.Add(coord);
                }
                else if (desiredMode == ChunkLodMode.Simplified)
                {
                    _lodToSimplified.Add(coord);
                }
                else
                {
                    _lodToHidden.Add(coord);
                }
            }

            for (int i = 0; i < _lodToHidden.Count; i++)
            {
                Vector3Int coord = _lodToHidden[i];
                if (_chunkRenderers.TryGetValue(coord, out ChunkRenderer renderer))
                {
                    renderer.SetLodMode(ChunkLodMode.Hidden);
                    voxelWorld.ClearDirtyFlags(coord, true, true, false);
                }
            }

            for (int i = 0; i < _lodToSimplified.Count; i++)
            {
                Vector3Int coord = _lodToSimplified[i];
                if (!_chunkRenderers.TryGetValue(coord, out ChunkRenderer renderer))
                {
                    continue;
                }

                if (voxelWorld.TryGetChunk(coord, out ChunkData data))
                {
                    renderer.RebuildSimplified(data, _materialColors, _materialSurfaceResponse, _materialOpacity);
                    voxelWorld.ClearDirtyFlags(coord, true, true, false);
                }
                else
                {
                    renderer.SetLodMode(ChunkLodMode.Simplified);
                }
            }

            _lodFullBorderBuffer.Clear();
            _lodFullBorderBuffer.AddRange(_lodToFull);
            if (_lodFullBorderBuffer.Count > 0)
            {
                voxelWorld.UpdateBordersForChunks(_lodFullBorderBuffer);
            }

            for (int i = 0; i < _lodToFull.Count; i++)
            {
                Vector3Int coord = _lodToFull[i];
                if (!_chunkRenderers.TryGetValue(coord, out ChunkRenderer renderer))
                {
                    continue;
                }

                if (voxelWorld.TryGetChunk(coord, out ChunkData data))
                {
                    renderer.Rebuild(data, _materialColors, _materialSurfaceResponse, _materialOpacity, true, true);
                    voxelWorld.ClearDirtyFlags(coord, true, true, false);
                }
                else
                {
                    renderer.SetLodMode(ChunkLodMode.Full);
                }
            }
        }

        private Transform ResolveLodTarget()
        {
            if (_lodTarget != null)
            {
                return _lodTarget;
            }

            FirstPersonController fp = Object.FindFirstObjectByType<FirstPersonController>();
            if (fp != null)
            {
                _lodTarget = fp.transform;
                return _lodTarget;
            }

            QuickFlyController fly = Object.FindFirstObjectByType<QuickFlyController>();
            if (fly != null)
            {
                _lodTarget = fly.transform;
                return _lodTarget;
            }

            Camera main = Camera.main;
            if (main != null)
            {
                _lodTarget = main.transform;
            }

            return _lodTarget;
        }

        private static void ConfigureVoxelMaterial(Material material)
        {
            if (material == null)
            {
                return;
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 1.52f);
            }

            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0.05f);
            }

            if (material.HasProperty("_SpecularStrength"))
            {
                material.SetFloat("_SpecularStrength", 2.35f);
            }

            if (material.HasProperty("_ReflectionStrength"))
            {
                material.SetFloat("_ReflectionStrength", 1.8f);
            }

            if (material.HasProperty("_AmbientStrength"))
            {
                material.SetFloat("_AmbientStrength", 1.08f);
            }

            if (material.HasProperty("_MicroVariation"))
            {
                material.SetFloat("_MicroVariation", 0.55f);
            }

            if (material.HasProperty("_NormalMicroFacet"))
            {
                material.SetFloat("_NormalMicroFacet", 0.095f);
            }
        }

        private static void ConfigureGlassMaterial(Material material)
        {
            if (material == null)
            {
                return;
            }

            if (material.HasProperty("_BaseAlpha"))
            {
                material.SetFloat("_BaseAlpha", 0.42f);
            }

            if (material.HasProperty("_TintStrength"))
            {
                material.SetFloat("_TintStrength", 0.78f);
            }

            if (material.HasProperty("_TintColor"))
            {
                material.SetColor("_TintColor", new Color(0.62f, 0.78f, 0.95f, 1f));
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.96f);
            }

            if (material.HasProperty("_SpecularStrength"))
            {
                material.SetFloat("_SpecularStrength", 1.55f);
            }

            if (material.HasProperty("_ReflectionStrength"))
            {
                material.SetFloat("_ReflectionStrength", 1.35f);
            }
        }

        private void OnDestroy()
        {
            if (_materialColors.IsCreated)
            {
                _materialColors.Dispose();
            }

            if (_materialSurfaceResponse.IsCreated)
            {
                _materialSurfaceResponse.Dispose();
            }

            if (_materialOpacity.IsCreated)
            {
                _materialOpacity.Dispose();
            }

            if (_ownsChunkMaterial && chunkMaterial != null)
            {
                Destroy(chunkMaterial);
            }

            if (_ownsGlassMaterial && glassMaterial != null)
            {
                Destroy(glassMaterial);
            }
        }
    }
}
