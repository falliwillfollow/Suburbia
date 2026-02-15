using UnityEngine;

namespace Suburbia.Voxel
{
    public readonly struct WorldVoxelData
    {
        public readonly Vector3Int Voxel;
        public readonly byte MaterialId;

        public WorldVoxelData(Vector3Int voxel, byte materialId)
        {
            Voxel = voxel;
            MaterialId = materialId;
        }
    }

    public readonly struct ClusterVoxelData
    {
        public readonly Vector3Int LocalVoxel;
        public readonly byte MaterialId;

        public ClusterVoxelData(Vector3Int localVoxel, byte materialId)
        {
            LocalVoxel = localVoxel;
            MaterialId = materialId;
        }
    }
}
