using System;
using Unity.Collections;
using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class ChunkData : IDisposable
    {
        public NativeArray<byte> Voxels;
        public NativeArray<byte> DetachedFlags;

        public bool IsDirtyMesh { get; set; }
        public bool IsDirtyCollider { get; set; }
        public bool IsDirtyStructure { get; set; }

        public ChunkData(Allocator allocator)
        {
            Voxels = new NativeArray<byte>(GameConfig.PaddedChunkVoxelCount, allocator, NativeArrayOptions.ClearMemory);
            DetachedFlags = new NativeArray<byte>(GameConfig.PaddedChunkVoxelCount, allocator, NativeArrayOptions.ClearMemory);
            IsDirtyMesh = true;
            IsDirtyCollider = true;
            IsDirtyStructure = true;
        }

        public void Dispose()
        {
            if (Voxels.IsCreated)
            {
                Voxels.Dispose();
            }

            if (DetachedFlags.IsCreated)
            {
                DetachedFlags.Dispose();
            }
        }

        public byte GetVoxel(int x, int y, int z)
        {
            return Voxels[ToPaddedIndex(x + 1, y + 1, z + 1)];
        }

        public void SetVoxel(int x, int y, int z, byte materialId)
        {
            int idx = ToPaddedIndex(x + 1, y + 1, z + 1);
            Voxels[idx] = materialId;
            DetachedFlags[idx] = 0;
        }

        public byte GetPaddedVoxel(int px, int py, int pz)
        {
            return Voxels[ToPaddedIndex(px, py, pz)];
        }

        public void SetPaddedVoxel(int px, int py, int pz, byte materialId)
        {
            Voxels[ToPaddedIndex(px, py, pz)] = materialId;
        }

        public bool GetDetached(int x, int y, int z)
        {
            return DetachedFlags[ToPaddedIndex(x + 1, y + 1, z + 1)] != 0;
        }

        public void SetDetached(int x, int y, int z, bool value)
        {
            DetachedFlags[ToPaddedIndex(x + 1, y + 1, z + 1)] = value ? (byte)1 : (byte)0;
        }

        public bool GetPaddedDetached(int px, int py, int pz)
        {
            return DetachedFlags[ToPaddedIndex(px, py, pz)] != 0;
        }

        public void SetPaddedDetached(int px, int py, int pz, bool value)
        {
            DetachedFlags[ToPaddedIndex(px, py, pz)] = value ? (byte)1 : (byte)0;
        }

        public void ClearDetachedInterior()
        {
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        SetDetached(x, y, z, false);
                    }
                }
            }
        }

        public bool IsInteriorAllAir()
        {
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        if (GetVoxel(x, y, z) != (byte)MaterialId.Air)
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        public bool TryGetUniformInteriorMaterial(out byte materialId)
        {
            materialId = GetVoxel(0, 0, 0);
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        if (GetVoxel(x, y, z) != materialId)
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        public void CopyBorderFrom(ChunkData neighbor, VoxelDirection direction)
        {
            bool hasNeighbor = neighbor != null;

            switch (direction)
            {
                case VoxelDirection.NegX:
                    for (int z = 0; z < GameConfig.ChunkSize; z++)
                    {
                        for (int y = 0; y < GameConfig.ChunkSize; y++)
                        {
                            SetPaddedVoxel(
                                0,
                                y + 1,
                                z + 1,
                                hasNeighbor ? neighbor.GetVoxel(GameConfig.ChunkSize - 1, y, z) : (byte)MaterialId.Air);
                        }
                    }
                    break;
                case VoxelDirection.PosX:
                    for (int z = 0; z < GameConfig.ChunkSize; z++)
                    {
                        for (int y = 0; y < GameConfig.ChunkSize; y++)
                        {
                            SetPaddedVoxel(
                                GameConfig.PaddedChunkSize - 1,
                                y + 1,
                                z + 1,
                                hasNeighbor ? neighbor.GetVoxel(0, y, z) : (byte)MaterialId.Air);
                        }
                    }
                    break;
                case VoxelDirection.NegY:
                    for (int z = 0; z < GameConfig.ChunkSize; z++)
                    {
                        for (int x = 0; x < GameConfig.ChunkSize; x++)
                        {
                            SetPaddedVoxel(
                                x + 1,
                                0,
                                z + 1,
                                hasNeighbor ? neighbor.GetVoxel(x, GameConfig.ChunkSize - 1, z) : (byte)MaterialId.Air);
                        }
                    }
                    break;
                case VoxelDirection.PosY:
                    for (int z = 0; z < GameConfig.ChunkSize; z++)
                    {
                        for (int x = 0; x < GameConfig.ChunkSize; x++)
                        {
                            SetPaddedVoxel(
                                x + 1,
                                GameConfig.PaddedChunkSize - 1,
                                z + 1,
                                hasNeighbor ? neighbor.GetVoxel(x, 0, z) : (byte)MaterialId.Air);
                        }
                    }
                    break;
                case VoxelDirection.NegZ:
                    for (int y = 0; y < GameConfig.ChunkSize; y++)
                    {
                        for (int x = 0; x < GameConfig.ChunkSize; x++)
                        {
                            SetPaddedVoxel(
                                x + 1,
                                y + 1,
                                0,
                                hasNeighbor ? neighbor.GetVoxel(x, y, GameConfig.ChunkSize - 1) : (byte)MaterialId.Air);
                        }
                    }
                    break;
                case VoxelDirection.PosZ:
                    for (int y = 0; y < GameConfig.ChunkSize; y++)
                    {
                        for (int x = 0; x < GameConfig.ChunkSize; x++)
                        {
                            SetPaddedVoxel(
                                x + 1,
                                y + 1,
                                GameConfig.PaddedChunkSize - 1,
                                hasNeighbor ? neighbor.GetVoxel(x, y, 0) : (byte)MaterialId.Air);
                        }
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(direction), direction, null);
            }

            CopyDetachedBorderFrom(neighbor, direction);
        }

        private void CopyDetachedBorderFrom(ChunkData neighbor, VoxelDirection direction)
        {
            bool hasNeighbor = neighbor != null;

            switch (direction)
            {
                case VoxelDirection.NegX:
                    for (int z = 0; z < GameConfig.ChunkSize; z++)
                    {
                        for (int y = 0; y < GameConfig.ChunkSize; y++)
                        {
                            SetPaddedDetached(
                                0,
                                y + 1,
                                z + 1,
                                hasNeighbor && neighbor.GetDetached(GameConfig.ChunkSize - 1, y, z));
                        }
                    }
                    break;
                case VoxelDirection.PosX:
                    for (int z = 0; z < GameConfig.ChunkSize; z++)
                    {
                        for (int y = 0; y < GameConfig.ChunkSize; y++)
                        {
                            SetPaddedDetached(
                                GameConfig.PaddedChunkSize - 1,
                                y + 1,
                                z + 1,
                                hasNeighbor && neighbor.GetDetached(0, y, z));
                        }
                    }
                    break;
                case VoxelDirection.NegY:
                    for (int z = 0; z < GameConfig.ChunkSize; z++)
                    {
                        for (int x = 0; x < GameConfig.ChunkSize; x++)
                        {
                            SetPaddedDetached(
                                x + 1,
                                0,
                                z + 1,
                                hasNeighbor && neighbor.GetDetached(x, GameConfig.ChunkSize - 1, z));
                        }
                    }
                    break;
                case VoxelDirection.PosY:
                    for (int z = 0; z < GameConfig.ChunkSize; z++)
                    {
                        for (int x = 0; x < GameConfig.ChunkSize; x++)
                        {
                            SetPaddedDetached(
                                x + 1,
                                GameConfig.PaddedChunkSize - 1,
                                z + 1,
                                hasNeighbor && neighbor.GetDetached(x, 0, z));
                        }
                    }
                    break;
                case VoxelDirection.NegZ:
                    for (int y = 0; y < GameConfig.ChunkSize; y++)
                    {
                        for (int x = 0; x < GameConfig.ChunkSize; x++)
                        {
                            SetPaddedDetached(
                                x + 1,
                                y + 1,
                                0,
                                hasNeighbor && neighbor.GetDetached(x, y, GameConfig.ChunkSize - 1));
                        }
                    }
                    break;
                case VoxelDirection.PosZ:
                    for (int y = 0; y < GameConfig.ChunkSize; y++)
                    {
                        for (int x = 0; x < GameConfig.ChunkSize; x++)
                        {
                            SetPaddedDetached(
                                x + 1,
                                y + 1,
                                GameConfig.PaddedChunkSize - 1,
                                hasNeighbor && neighbor.GetDetached(x, y, 0));
                        }
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(direction), direction, null);
            }
        }

        private static int ToPaddedIndex(int px, int py, int pz)
        {
            return px + GameConfig.PaddedChunkSize * (py + GameConfig.PaddedChunkSize * pz);
        }
    }
}
