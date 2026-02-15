using System.Collections.Generic;
using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class ClusterManager : MonoBehaviour
    {
        private readonly List<DynamicVoxelCluster> _activeClusters = new();
        private readonly List<DynamicVoxelCluster> _freezeBuffer = new();

        private VoxelWorld _world;

        public int ActiveClusterCount => _activeClusters.Count;

        private void Awake()
        {
            _world = GetComponent<VoxelWorld>();
            if (_world == null)
            {
                _world = Object.FindFirstObjectByType<VoxelWorld>();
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

            PruneNullEntries();
            EnforceClusterBudget();

            _freezeBuffer.Clear();
            int totalColliderCount = 0;
            for (int i = 0; i < _activeClusters.Count; i++)
            {
                DynamicVoxelCluster cluster = _activeClusters[i];
                if (cluster == null)
                {
                    continue;
                }

                totalColliderCount += cluster.ColliderCount;

                if (cluster.Age > GameConfig.ClusterMaxAge && !cluster.Rigidbody.IsSleeping())
                {
                    cluster.ForceSleep();
                }

                if (cluster.IsReadyToFreeze(GameConfig.ClusterSleepFreezeDelay))
                {
                    _freezeBuffer.Add(cluster);
                }
            }

            for (int i = 0; i < _freezeBuffer.Count; i++)
            {
                FreezeCluster(_freezeBuffer[i]);
            }

            if (totalColliderCount > GameConfig.MaxTotalClusterColliders)
            {
                EnforceColliderBudget(totalColliderCount);
            }
        }

        public void Register(DynamicVoxelCluster cluster)
        {
            if (cluster == null)
            {
                return;
            }

            _activeClusters.Add(cluster);
        }

        private void FreezeCluster(DynamicVoxelCluster cluster)
        {
            if (cluster == null || _world == null)
            {
                return;
            }

            HashSet<Vector3Int> written = null;
            ClusterVoxelData[] voxels = cluster.Voxels;
            for (int i = 0; i < voxels.Length; i++)
            {
                ClusterVoxelData voxel = voxels[i];
                if (!cluster.TryMapLocalVoxelToWorld(voxel, out Vector3Int worldVoxel))
                {
                    continue;
                }

                written ??= new HashSet<Vector3Int>();
                if (!written.Add(worldVoxel))
                {
                    continue;
                }

                if (_world.GetVoxel(worldVoxel.x, worldVoxel.y, worldVoxel.z) == (byte)MaterialId.Air)
                {
                    _world.SetVoxel(worldVoxel.x, worldVoxel.y, worldVoxel.z, voxel.MaterialId);
                }
            }

            _activeClusters.Remove(cluster);
            Destroy(cluster.gameObject);
        }

        private void EnforceClusterBudget()
        {
            if (_activeClusters.Count <= GameConfig.MaxActiveClusters)
            {
                return;
            }

            for (int i = 0; i < _activeClusters.Count && _activeClusters.Count > GameConfig.MaxActiveClusters; i++)
            {
                DynamicVoxelCluster cluster = _activeClusters[i];
                if (cluster == null || (cluster.Rigidbody != null && !cluster.Rigidbody.IsSleeping()))
                {
                    continue;
                }

                _activeClusters.RemoveAt(i);
                i--;
                if (cluster != null)
                {
                    Destroy(cluster.gameObject);
                }
            }
        }

        private void EnforceColliderBudget(int totalColliderCount)
        {
            for (int i = 0; i < _activeClusters.Count && totalColliderCount > GameConfig.MaxTotalClusterColliders; i++)
            {
                DynamicVoxelCluster cluster = _activeClusters[i];
                if (cluster == null || (cluster.Rigidbody != null && !cluster.Rigidbody.IsSleeping()))
                {
                    continue;
                }

                totalColliderCount -= cluster.ColliderCount;
                _activeClusters.RemoveAt(i);
                i--;
                Destroy(cluster.gameObject);
            }
        }

        private void PruneNullEntries()
        {
            for (int i = _activeClusters.Count - 1; i >= 0; i--)
            {
                if (_activeClusters[i] == null)
                {
                    _activeClusters.RemoveAt(i);
                }
            }
        }
    }
}
