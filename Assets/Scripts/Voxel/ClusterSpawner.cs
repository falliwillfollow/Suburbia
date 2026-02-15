using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class ClusterSpawner : MonoBehaviour
    {
        private VoxelWorld _world;
        private ClusterManager _clusterManager;

        private void Awake()
        {
            _world = GetComponent<VoxelWorld>();
            if (_world == null)
            {
                _world = Object.FindFirstObjectByType<VoxelWorld>();
            }

            _clusterManager = GetComponent<ClusterManager>();
            if (_clusterManager == null)
            {
                _clusterManager = Object.FindFirstObjectByType<ClusterManager>();
            }
        }

        public bool SpawnDetachedComponents(
            NativeArray<int3> positions,
            NativeArray<byte> materials,
            NativeList<int> detachedIndices,
            NativeList<int2> componentRanges)
        {
            if (_world == null || _clusterManager == null)
            {
                return false;
            }

            bool spawnedAny = false;
            for (int r = 0; r < componentRanges.Length; r++)
            {
                int2 range = componentRanges[r];
                if (range.y <= 0)
                {
                    continue;
                }

                var component = new List<WorldVoxelData>(range.y);
                for (int i = 0; i < range.y; i++)
                {
                    int idx = detachedIndices[range.x + i];
                    int3 p = positions[idx];
                    byte mat = materials[idx];
                    component.Add(new WorldVoxelData(new Vector3Int(p.x, p.y, p.z), mat));
                }

                for (int i = 0; i < component.Count; i++)
                {
                    Vector3Int v = component[i].Voxel;
                    _world.SetVoxel(v.x, v.y, v.z, (byte)MaterialId.Air);
                }

                List<List<WorldVoxelData>> pieces = FracturePass.Fracture(component);
                for (int i = 0; i < pieces.Count; i++)
                {
                    List<WorldVoxelData> piece = pieces[i];
                    if (piece.Count < GameConfig.MinClusterVoxels)
                    {
                        continue;
                    }

                    DynamicVoxelCluster cluster = ClusterFactory.Create(piece);
                    if (cluster == null)
                    {
                        continue;
                    }

                    _clusterManager.Register(cluster);
                    spawnedAny = true;
                }
            }

            return spawnedAny;
        }
    }
}
