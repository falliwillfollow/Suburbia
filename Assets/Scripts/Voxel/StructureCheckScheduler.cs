using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class StructureCheckScheduler : MonoBehaviour
    {
        private VoxelWorld _world;
        private ClusterSpawner _clusterSpawner;

        private readonly List<Vector3Int> _dirtySeedChunks = new();
        private readonly List<Vector3Int> _regionChunks = new();
        private readonly HashSet<Vector3Int> _regionSet = new();

        private NativeArray<int3> _positions;
        private NativeArray<byte> _materials;
        private NativeArray<byte> _anchors;
        private NativeParallelHashMap<int3, int> _positionLookup;
        private NativeList<int> _detachedIndices;
        private NativeList<int2> _componentRanges;

        private readonly List<Vector3Int> _activeRegionChunks = new();

        private JobHandle _jobHandle;
        private bool _jobRunning;
        private bool _rerunRequested;
        private int _delayFrames;

        private void Awake()
        {
            _world = GetComponent<VoxelWorld>();
            if (_world == null)
            {
                _world = Object.FindFirstObjectByType<VoxelWorld>();
            }

            _clusterSpawner = GetComponent<ClusterSpawner>();
            if (_clusterSpawner == null)
            {
                _clusterSpawner = Object.FindFirstObjectByType<ClusterSpawner>();
            }
        }

        private void Update()
        {
            if (_world == null)
            {
                _world = Object.FindFirstObjectByType<VoxelWorld>();
                if (_world == null)
                {
                    return;
                }
            }

            if (_clusterSpawner == null)
            {
                _clusterSpawner = GetComponent<ClusterSpawner>();
                if (_clusterSpawner == null)
                {
                    _clusterSpawner = Object.FindFirstObjectByType<ClusterSpawner>();
                }
            }

            if (_jobRunning)
            {
                if (HasDirtyStructureChunks(null))
                {
                    _rerunRequested = true;
                }

                if (!_jobHandle.IsCompleted)
                {
                    return;
                }

                CompleteJobAndApply();
                if (_rerunRequested)
                {
                    _rerunRequested = false;
                    _delayFrames = 1;
                }

                return;
            }

            if (_delayFrames > 0)
            {
                _delayFrames--;
                if (_delayFrames == 0)
                {
                    TryScheduleStructureJob();
                }

                return;
            }

            if (HasDirtyStructureChunks(_dirtySeedChunks))
            {
                _delayFrames = 1;
            }
        }

        private void TryScheduleStructureJob()
        {
            if (!HasDirtyStructureChunks(_dirtySeedChunks))
            {
                return;
            }

            BuildRegion(_dirtySeedChunks, _regionChunks);
            for (int i = 0; i < _dirtySeedChunks.Count; i++)
            {
                _world.ClearDirtyFlags(_dirtySeedChunks[i], false, false, true);
            }

            if (!BuildSolidVoxelArrays(_regionChunks, out List<int3> positions, out List<byte> materials, out List<byte> anchors))
            {
                ClearDetachedInRegion(_regionChunks);
                return;
            }

            AllocateJobData(positions, materials, anchors);

            _activeRegionChunks.Clear();
            _activeRegionChunks.AddRange(_regionChunks);

            var job = new StructuralIntegrityJob
            {
                Positions = _positions,
                IsAnchor = _anchors,
                PositionLookup = _positionLookup,
                DetachedVoxelIndices = _detachedIndices,
                ComponentRanges = _componentRanges
            };

            _jobHandle = job.Schedule();
            _jobRunning = true;
        }

        private void CompleteJobAndApply()
        {
            _jobHandle.Complete();
            _jobRunning = false;

            ClearDetachedInRegion(_activeRegionChunks);

            bool spawned = false;
            if (_detachedIndices.Length > 0 && _clusterSpawner != null)
            {
                spawned = _clusterSpawner.SpawnDetachedComponents(_positions, _materials, _detachedIndices, _componentRanges);
            }

            if (!spawned)
            {
                for (int i = 0; i < _detachedIndices.Length; i++)
                {
                    int idx = _detachedIndices[i];
                    int3 w = _positions[idx];
                    _world.SetDetached(w.x, w.y, w.z, true);
                }
            }

            DisposeJobData();
            _activeRegionChunks.Clear();
        }

        private void ClearDetachedInRegion(List<Vector3Int> regionChunks)
        {
            for (int i = 0; i < regionChunks.Count; i++)
            {
                _world.ClearDetachedForChunk(regionChunks[i]);
            }
        }

        private bool HasDirtyStructureChunks(List<Vector3Int> output)
        {
            if (output != null)
            {
                output.Clear();
            }

            bool any = false;
            foreach (var pair in _world.Chunks)
            {
                if (!pair.Value.IsDirtyStructure)
                {
                    continue;
                }

                any = true;
                output?.Add(pair.Key);
            }

            return any;
        }

        private void BuildRegion(List<Vector3Int> seeds, List<Vector3Int> output)
        {
            output.Clear();
            _regionSet.Clear();

            int r = GameConfig.StructureCheckRadiusChunks;
            for (int i = 0; i < seeds.Count; i++)
            {
                Vector3Int seed = seeds[i];
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        for (int dx = -r; dx <= r; dx++)
                        {
                            Vector3Int coord = new(seed.x + dx, seed.y + dy, seed.z + dz);
                            if (_regionSet.Contains(coord))
                            {
                                continue;
                            }

                            if (_world.TryGetChunk(coord, out _))
                            {
                                _regionSet.Add(coord);
                                output.Add(coord);
                            }
                        }
                    }
                }
            }
        }

        private bool BuildSolidVoxelArrays(
            List<Vector3Int> regionChunks,
            out List<int3> positions,
            out List<byte> materials,
            out List<byte> anchors)
        {
            positions = new List<int3>(1024);
            materials = new List<byte>(1024);
            anchors = new List<byte>(1024);

            for (int i = 0; i < regionChunks.Count; i++)
            {
                Vector3Int chunkCoord = regionChunks[i];
                if (!_world.TryGetChunk(chunkCoord, out ChunkData chunk))
                {
                    continue;
                }

                int baseX = chunkCoord.x * GameConfig.ChunkSize;
                int baseY = chunkCoord.y * GameConfig.ChunkSize;
                int baseZ = chunkCoord.z * GameConfig.ChunkSize;

                for (int z = 0; z < GameConfig.ChunkSize; z++)
                {
                    for (int y = 0; y < GameConfig.ChunkSize; y++)
                    {
                        for (int x = 0; x < GameConfig.ChunkSize; x++)
                        {
                            byte mat = chunk.GetVoxel(x, y, z);
                            if (mat == (byte)MaterialId.Air)
                            {
                                continue;
                            }

                            int wx = baseX + x;
                            int wy = baseY + y;
                            int wz = baseZ + z;

                            positions.Add(new int3(wx, wy, wz));
                            materials.Add(mat);
                            anchors.Add(IsAnchorVoxel(wx, wy, wz) ? (byte)1 : (byte)0);
                        }
                    }
                }
            }

            return positions.Count > 0;
        }

        private static bool IsAnchorVoxel(int worldX, int worldY, int worldZ)
        {
            if (worldY == 0)
            {
                return true;
            }

            return worldY <= 1;
        }

        private void AllocateJobData(List<int3> positions, List<byte> materials, List<byte> anchors)
        {
            int count = positions.Count;

            _positions = new NativeArray<int3>(count, Allocator.Persistent);
            _materials = new NativeArray<byte>(count, Allocator.Persistent);
            _anchors = new NativeArray<byte>(count, Allocator.Persistent);
            _positionLookup = new NativeParallelHashMap<int3, int>(math.max(16, count * 2), Allocator.Persistent);
            _detachedIndices = new NativeList<int>(Allocator.Persistent);
            _componentRanges = new NativeList<int2>(Allocator.Persistent);

            for (int i = 0; i < count; i++)
            {
                _positions[i] = positions[i];
                _materials[i] = materials[i];
                _anchors[i] = anchors[i];
                _positionLookup.TryAdd(positions[i], i);
            }
        }

        private void DisposeJobData()
        {
            if (_positions.IsCreated)
            {
                _positions.Dispose();
            }

            if (_anchors.IsCreated)
            {
                _anchors.Dispose();
            }

            if (_materials.IsCreated)
            {
                _materials.Dispose();
            }

            if (_positionLookup.IsCreated)
            {
                _positionLookup.Dispose();
            }

            if (_detachedIndices.IsCreated)
            {
                _detachedIndices.Dispose();
            }

            if (_componentRanges.IsCreated)
            {
                _componentRanges.Dispose();
            }
        }

        private void OnDestroy()
        {
            if (_jobRunning)
            {
                _jobHandle.Complete();
                _jobRunning = false;
            }

            DisposeJobData();
        }
    }
}
