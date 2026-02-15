using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class VoxelWorld : MonoBehaviour
    {
        private readonly Dictionary<Vector3Int, ChunkData> _chunks = new();
        private readonly HashSet<Vector3Int> _dirtyChunks = new();
        private readonly Dictionary<Vector3Int, byte[]> _originalTemplate = new();

        public IReadOnlyDictionary<Vector3Int, ChunkData> Chunks => _chunks;
        public IReadOnlyDictionary<Vector3Int, byte[]> OriginalTemplate => _originalTemplate;

        public bool IsInitialized { get; private set; }
        public bool HasOriginalTemplate => _originalTemplate.Count > 0;

        public void Initialize()
        {
            DisposeChunks();
            _chunks.Clear();
            _dirtyChunks.Clear();
            _originalTemplate.Clear();

            for (int z = 0; z < GameConfig.WorldChunksZ; z++)
            {
                for (int y = 0; y < GameConfig.WorldChunksY; y++)
                {
                    for (int x = 0; x < GameConfig.WorldChunksX; x++)
                    {
                        var coord = new Vector3Int(x, y, z);
                        _chunks[coord] = new ChunkData(Allocator.Persistent);
                        _dirtyChunks.Add(coord);
                    }
                }
            }

            IsInitialized = true;
        }

        public void PopulateTestScene()
        {
            if (!IsInitialized)
            {
                Initialize();
            }

            ClearAllVoxels((byte)MaterialId.Air);
            TestSceneBuilder.Populate(this);
            CaptureOriginalTemplate();
            MarkAllDirty();
            ClearAllStructureDirtyFlags();
        }

        public void CaptureOriginalTemplate()
        {
            _originalTemplate.Clear();
            foreach (var pair in _chunks)
            {
                _originalTemplate[pair.Key] = CreateInteriorCopy(pair.Value);
            }
        }

        public bool RestoreFromOriginalTemplate()
        {
            if (!HasOriginalTemplate)
            {
                return false;
            }

            foreach (var pair in _chunks)
            {
                if (_originalTemplate.TryGetValue(pair.Key, out byte[] original))
                {
                    ApplyInteriorToChunk(pair.Value, original);
                }
                else
                {
                    FillChunkInterior(pair.Value, (byte)MaterialId.Air);
                }
            }

            MarkAllDirty();
            return true;
        }

        public byte GetVoxel(int worldX, int worldY, int worldZ)
        {
            if (!TryGetChunkAndLocal(worldX, worldY, worldZ, out var chunkCoord, out var localCoord))
            {
                return (byte)MaterialId.Air;
            }

            return _chunks[chunkCoord].GetVoxel(localCoord.x, localCoord.y, localCoord.z);
        }

        public bool SetVoxel(int worldX, int worldY, int worldZ, byte materialId)
        {
            if (!SetVoxelSilently(worldX, worldY, worldZ, materialId))
            {
                return false;
            }

            Vector3Int chunkCoord = new(
                worldX / GameConfig.ChunkSize,
                worldY / GameConfig.ChunkSize,
                worldZ / GameConfig.ChunkSize);
            MarkChunkAndNeighborsDirty(chunkCoord);
            return true;
        }

        public bool GetDetached(int worldX, int worldY, int worldZ)
        {
            if (!TryGetChunkAndLocal(worldX, worldY, worldZ, out var chunkCoord, out var localCoord))
            {
                return false;
            }

            return _chunks[chunkCoord].GetDetached(localCoord.x, localCoord.y, localCoord.z);
        }

        public bool SetDetached(int worldX, int worldY, int worldZ, bool detached)
        {
            if (!TryGetChunkAndLocal(worldX, worldY, worldZ, out var chunkCoord, out var localCoord))
            {
                return false;
            }

            ChunkData chunk = _chunks[chunkCoord];
            if (chunk.GetDetached(localCoord.x, localCoord.y, localCoord.z) == detached)
            {
                return false;
            }

            chunk.SetDetached(localCoord.x, localCoord.y, localCoord.z, detached);
            MarkChunkMeshDirty(chunkCoord, true);
            return true;
        }

        internal bool SetVoxelSilently(int worldX, int worldY, int worldZ, byte materialId)
        {
            if (!TryGetChunkAndLocal(worldX, worldY, worldZ, out var chunkCoord, out var localCoord))
            {
                return false;
            }

            ChunkData chunk = _chunks[chunkCoord];
            if (chunk.GetVoxel(localCoord.x, localCoord.y, localCoord.z) == materialId)
            {
                return false;
            }

            chunk.SetVoxel(localCoord.x, localCoord.y, localCoord.z, materialId);
            return true;
        }

        public bool TryGetChunk(Vector3Int chunkCoord, out ChunkData chunkData)
        {
            return _chunks.TryGetValue(chunkCoord, out chunkData);
        }

        public bool TryGetOriginalChunkInterior(Vector3Int chunkCoord, out byte[] originalInterior)
        {
            return _originalTemplate.TryGetValue(chunkCoord, out originalInterior);
        }

        public byte GetChunkVoxelByInteriorIndex(Vector3Int chunkCoord, int interiorIndex)
        {
            if (!_chunks.TryGetValue(chunkCoord, out ChunkData chunk))
            {
                return (byte)MaterialId.Air;
            }

            InteriorIndexToLocal(interiorIndex, out int lx, out int ly, out int lz);
            return chunk.GetVoxel(lx, ly, lz);
        }

        public bool TrySetChunkVoxelByInteriorIndexSilently(Vector3Int chunkCoord, int interiorIndex, byte materialId)
        {
            if (!_chunks.TryGetValue(chunkCoord, out ChunkData chunk))
            {
                return false;
            }

            InteriorIndexToLocal(interiorIndex, out int lx, out int ly, out int lz);
            if (chunk.GetVoxel(lx, ly, lz) == materialId)
            {
                return false;
            }

            chunk.SetVoxel(lx, ly, lz, materialId);
            return true;
        }

        public void UpdateDirtyBorders()
        {
            foreach (Vector3Int coord in _dirtyChunks)
            {
                CopyBordersForChunk(coord);
            }
        }

        public void UpdateBordersForChunks(List<Vector3Int> chunkCoords)
        {
            for (int i = 0; i < chunkCoords.Count; i++)
            {
                CopyBordersForChunk(chunkCoords[i]);
            }
        }

        public void ConsumeDirtyChunks(List<Vector3Int> output)
        {
            output.Clear();
            foreach (Vector3Int coord in _dirtyChunks)
            {
                output.Add(coord);
            }

            _dirtyChunks.Clear();
        }

        public void ClearDirtyFlags(Vector3Int chunkCoord, bool clearMesh, bool clearCollider, bool clearStructure)
        {
            if (!_chunks.TryGetValue(chunkCoord, out ChunkData chunk))
            {
                return;
            }

            if (clearMesh)
            {
                chunk.IsDirtyMesh = false;
            }

            if (clearCollider)
            {
                chunk.IsDirtyCollider = false;
            }

            if (clearStructure)
            {
                chunk.IsDirtyStructure = false;
            }
        }

        public void MarkChunkMeshDirty(Vector3Int chunkCoord, bool includeNeighbors)
        {
            SetChunkMeshDirty(chunkCoord);
            if (!includeNeighbors)
            {
                return;
            }

            SetChunkMeshDirty(chunkCoord + Vector3Int.left);
            SetChunkMeshDirty(chunkCoord + Vector3Int.right);
            SetChunkMeshDirty(chunkCoord + Vector3Int.up);
            SetChunkMeshDirty(chunkCoord + Vector3Int.down);
            SetChunkMeshDirty(chunkCoord + new Vector3Int(0, 0, -1));
            SetChunkMeshDirty(chunkCoord + new Vector3Int(0, 0, 1));
        }

        public void ClearDetachedForChunk(Vector3Int chunkCoord)
        {
            if (!_chunks.TryGetValue(chunkCoord, out ChunkData chunk))
            {
                return;
            }

            chunk.ClearDetachedInterior();
            MarkChunkMeshDirty(chunkCoord, true);
        }

        public void MarkAllDirty()
        {
            foreach (var entry in _chunks)
            {
                MarkChunkDirty(entry.Key);
            }
        }

        public static int LocalToInteriorIndex(int x, int y, int z)
        {
            return x + GameConfig.ChunkSize * (y + GameConfig.ChunkSize * z);
        }

        public static void InteriorIndexToLocal(int index, out int x, out int y, out int z)
        {
            int size = GameConfig.ChunkSize;
            x = index % size;
            int yz = index / size;
            y = yz % size;
            z = yz / size;
        }

        private void ClearAllVoxels(byte materialId)
        {
            foreach (var entry in _chunks)
            {
                NativeArray<byte> voxels = entry.Value.Voxels;
                NativeArray<byte> detached = entry.Value.DetachedFlags;
                for (int i = 0; i < voxels.Length; i++)
                {
                    voxels[i] = materialId;
                    detached[i] = 0;
                }
            }
        }

        private static void FillChunkInterior(ChunkData chunk, byte materialId)
        {
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        chunk.SetVoxel(x, y, z, materialId);
                    }
                }
            }
        }

        private static byte[] CreateInteriorCopy(ChunkData chunk)
        {
            byte[] copy = new byte[GameConfig.ChunkVoxelCount];
            int idx = 0;
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        copy[idx++] = chunk.GetVoxel(x, y, z);
                    }
                }
            }

            return copy;
        }

        private static void ApplyInteriorToChunk(ChunkData chunk, byte[] interior)
        {
            int idx = 0;
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        chunk.SetVoxel(x, y, z, interior[idx++]);
                    }
                }
            }
        }

        private void MarkChunkAndNeighborsDirty(Vector3Int chunkCoord)
        {
            MarkChunkDirty(chunkCoord);
            MarkChunkDirty(chunkCoord + Vector3Int.left);
            MarkChunkDirty(chunkCoord + Vector3Int.right);
            MarkChunkDirty(chunkCoord + Vector3Int.up);
            MarkChunkDirty(chunkCoord + Vector3Int.down);
            MarkChunkDirty(chunkCoord + new Vector3Int(0, 0, -1));
            MarkChunkDirty(chunkCoord + new Vector3Int(0, 0, 1));
        }

        private void MarkChunkDirty(Vector3Int chunkCoord)
        {
            if (!_chunks.TryGetValue(chunkCoord, out ChunkData chunk))
            {
                return;
            }

            chunk.IsDirtyMesh = true;
            chunk.IsDirtyCollider = true;
            chunk.IsDirtyStructure = true;
            _dirtyChunks.Add(chunkCoord);
        }

        private void ClearAllStructureDirtyFlags()
        {
            foreach (var entry in _chunks)
            {
                entry.Value.IsDirtyStructure = false;
            }
        }

        private void SetChunkMeshDirty(Vector3Int chunkCoord)
        {
            if (!_chunks.TryGetValue(chunkCoord, out ChunkData chunk))
            {
                return;
            }

            chunk.IsDirtyMesh = true;
            _dirtyChunks.Add(chunkCoord);
        }

        private ChunkData GetNeighborChunk(Vector3Int chunkCoord)
        {
            _chunks.TryGetValue(chunkCoord, out ChunkData chunkData);
            return chunkData;
        }

        private void CopyBordersForChunk(Vector3Int coord)
        {
            if (!_chunks.TryGetValue(coord, out ChunkData chunk))
            {
                return;
            }

            chunk.CopyBorderFrom(GetNeighborChunk(coord + Vector3Int.left), VoxelDirection.NegX);
            chunk.CopyBorderFrom(GetNeighborChunk(coord + Vector3Int.right), VoxelDirection.PosX);
            chunk.CopyBorderFrom(GetNeighborChunk(coord + Vector3Int.down), VoxelDirection.NegY);
            chunk.CopyBorderFrom(GetNeighborChunk(coord + Vector3Int.up), VoxelDirection.PosY);
            chunk.CopyBorderFrom(GetNeighborChunk(coord + new Vector3Int(0, 0, -1)), VoxelDirection.NegZ);
            chunk.CopyBorderFrom(GetNeighborChunk(coord + new Vector3Int(0, 0, 1)), VoxelDirection.PosZ);
        }

        private static bool TryGetChunkAndLocal(
            int worldX,
            int worldY,
            int worldZ,
            out Vector3Int chunkCoord,
            out Vector3Int localCoord)
        {
            chunkCoord = default;
            localCoord = default;

            if (worldX < 0 || worldY < 0 || worldZ < 0 ||
                worldX >= GameConfig.WorldSizeX ||
                worldY >= GameConfig.WorldSizeY ||
                worldZ >= GameConfig.WorldSizeZ)
            {
                return false;
            }

            chunkCoord = new Vector3Int(
                worldX / GameConfig.ChunkSize,
                worldY / GameConfig.ChunkSize,
                worldZ / GameConfig.ChunkSize);

            localCoord = new Vector3Int(
                worldX % GameConfig.ChunkSize,
                worldY % GameConfig.ChunkSize,
                worldZ % GameConfig.ChunkSize);

            return true;
        }

        private void OnDestroy()
        {
            DisposeChunks();
            _chunks.Clear();
            _dirtyChunks.Clear();
            _originalTemplate.Clear();
            IsInitialized = false;
        }

        private void DisposeChunks()
        {
            foreach (var entry in _chunks)
            {
                entry.Value?.Dispose();
            }
        }
    }
}
