using UnityEngine;

namespace Suburbia.Voxel
{
    public static class VoxelMath
    {
        public static Vector3Int WorldToVoxel(Vector3 worldPosition)
        {
            return new Vector3Int(
                Mathf.FloorToInt(worldPosition.x / GameConfig.VoxelWorldSize),
                Mathf.FloorToInt(worldPosition.y / GameConfig.VoxelWorldSize),
                Mathf.FloorToInt(worldPosition.z / GameConfig.VoxelWorldSize));
        }

        public static Vector3 VoxelToWorldCenter(Vector3Int voxel)
        {
            return new Vector3(
                (voxel.x + 0.5f) * GameConfig.VoxelWorldSize,
                (voxel.y + 0.5f) * GameConfig.VoxelWorldSize,
                (voxel.z + 0.5f) * GameConfig.VoxelWorldSize);
        }

        public static Vector3 VoxelToWorldCorner(Vector3Int voxel)
        {
            return new Vector3(
                voxel.x * GameConfig.VoxelWorldSize,
                voxel.y * GameConfig.VoxelWorldSize,
                voxel.z * GameConfig.VoxelWorldSize);
        }
    }
}
