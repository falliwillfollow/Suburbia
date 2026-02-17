using System;
using UnityEngine;

namespace Suburbia.Voxel
{
    [Serializable]
    public struct VoxelStampVoxel
    {
        public Vector3Int LocalPosition;
        public byte MaterialId;
    }

    [CreateAssetMenu(menuName = "Suburbia/Voxel Stamp", fileName = "VoxelStamp")]
    public sealed class VoxelStampAsset : ScriptableObject
    {
        [SerializeField] private Vector3Int minLocal;
        [SerializeField] private Vector3Int maxLocal;
        [SerializeField] private VoxelStampVoxel[] voxels = Array.Empty<VoxelStampVoxel>();

        public Vector3Int MinLocal => minLocal;
        public Vector3Int MaxLocal => maxLocal;
        public VoxelStampVoxel[] Voxels => voxels;
        public int VoxelCount => voxels != null ? voxels.Length : 0;

#if UNITY_EDITOR
        public void SetData(VoxelStampVoxel[] voxelData, Vector3Int min, Vector3Int max)
        {
            voxels = voxelData ?? Array.Empty<VoxelStampVoxel>();
            minLocal = min;
            maxLocal = max;
        }
#endif
    }
}
