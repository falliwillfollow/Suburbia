using System;
using System.IO;
using UnityEngine;

namespace Suburbia.Voxel
{
    public static class ChunkLoader
    {
        private const int CurrentVersion = 1;

        public static string GetChunkPath(string rootDirectory, Vector3Int chunkCoord)
        {
            return Path.Combine(rootDirectory, $"chunk_{chunkCoord.x}_{chunkCoord.y}_{chunkCoord.z}.bin");
        }

        public static bool SaveChunkToFile(string rootDirectory, Vector3Int chunkCoord, ChunkData chunk, out string path)
        {
            path = GetChunkPath(rootDirectory, chunkCoord);
            try
            {
                Directory.CreateDirectory(rootDirectory);
                byte[] payload = SerializeChunkInterior(chunk);
                File.WriteAllBytes(path, payload);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Chunk save failed for {chunkCoord}: {e.Message}");
                return false;
            }
        }

        public static bool TryLoadChunkFromFile(string rootDirectory, Vector3Int chunkCoord, ChunkData targetChunk)
        {
            string path = GetChunkPath(rootDirectory, chunkCoord);
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                byte[] payload = File.ReadAllBytes(path);
                return TryDeserializeChunkInterior(payload, targetChunk);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Chunk load failed for {chunkCoord}: {e.Message}");
                return false;
            }
        }

        public static byte[] SerializeChunkInterior(ChunkData chunk)
        {
            int len = GameConfig.ChunkVoxelCount;
            byte[] bytes = new byte[(len * 2) + 8];

            bytes[0] = (byte)CurrentVersion;
            bytes[1] = (byte)GameConfig.ChunkSize;
            bytes[2] = 0;
            bytes[3] = 0;
            int offset = 8;

            int index = 0;
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        bytes[offset + index] = chunk.GetVoxel(x, y, z);
                        index++;
                    }
                }
            }

            offset += len;
            index = 0;
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        bytes[offset + index] = chunk.GetDetached(x, y, z) ? (byte)1 : (byte)0;
                        index++;
                    }
                }
            }

            return bytes;
        }

        public static bool TryDeserializeChunkInterior(byte[] payload, ChunkData targetChunk)
        {
            if (payload == null || payload.Length < 8)
            {
                return false;
            }

            byte version = payload[0];
            byte chunkSize = payload[1];
            if (version != CurrentVersion || chunkSize != GameConfig.ChunkSize)
            {
                return false;
            }

            int len = GameConfig.ChunkVoxelCount;
            int required = (len * 2) + 8;
            if (payload.Length < required)
            {
                return false;
            }

            int offset = 8;
            int index = 0;
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        targetChunk.SetVoxel(x, y, z, payload[offset + index]);
                        index++;
                    }
                }
            }

            offset += len;
            index = 0;
            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        targetChunk.SetDetached(x, y, z, payload[offset + index] != 0);
                        index++;
                    }
                }
            }

            targetChunk.IsDirtyMesh = true;
            targetChunk.IsDirtyCollider = true;
            targetChunk.IsDirtyStructure = true;
            return true;
        }
    }
}
