using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Suburbia.Voxel
{
    public static class ChunkSerializer
    {
        private const uint FileMagic = 0x4C585653; // SVXL
        private const int FileVersion = 1;

        public static string DefaultSavePath => Path.Combine(Application.persistentDataPath, "voxel-world-delta.bin");

        public static bool Save(VoxelWorld world, string path, out int changedVoxelCount, out long fileSize)
        {
            changedVoxelCount = 0;
            fileSize = 0;

            if (world == null || !world.HasOriginalTemplate)
            {
                return false;
            }

            List<Vector3Int> orderedCoords = GetOrderedChunkCoords(world);
            var entries = new List<ChunkDeltaEntry>(orderedCoords.Count);

            foreach (Vector3Int coord in orderedCoords)
            {
                if (!world.TryGetOriginalChunkInterior(coord, out byte[] original))
                {
                    continue;
                }

                int deltaCount = 0;
                using var rawStream = new MemoryStream(256);
                using (var writer = new BinaryWriter(rawStream))
                {
                    for (int i = 0; i < GameConfig.ChunkVoxelCount; i++)
                    {
                        byte current = world.GetChunkVoxelByInteriorIndex(coord, i);
                        byte baseline = original[i];
                        if (current == baseline)
                        {
                            continue;
                        }

                        writer.Write((ushort)i);
                        writer.Write(current);
                        deltaCount++;
                    }
                }

                if (deltaCount == 0)
                {
                    continue;
                }

                changedVoxelCount += deltaCount;
                byte[] compressed = CompressPackBits(rawStream.ToArray());
                entries.Add(new ChunkDeltaEntry
                {
                    Coord = coord,
                    DeltaCount = deltaCount,
                    CompressedBytes = compressed
                });
            }

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(FileMagic);
                bw.Write(FileVersion);
                bw.Write(entries.Count);

                for (int i = 0; i < entries.Count; i++)
                {
                    ChunkDeltaEntry entry = entries[i];
                    bw.Write(entry.Coord.x);
                    bw.Write(entry.Coord.y);
                    bw.Write(entry.Coord.z);
                    bw.Write(entry.DeltaCount);
                    bw.Write(entry.CompressedBytes.Length);
                    bw.Write(entry.CompressedBytes);
                }

                bw.Flush();
                fileSize = fs.Length;
            }

            return true;
        }

        public static bool Load(VoxelWorld world, string path, out int appliedVoxelCount)
        {
            appliedVoxelCount = 0;

            if (world == null || !world.HasOriginalTemplate || !File.Exists(path))
            {
                return false;
            }

            if (!world.RestoreFromOriginalTemplate())
            {
                return false;
            }

            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var br = new BinaryReader(fs))
            {
                uint magic = br.ReadUInt32();
                int version = br.ReadInt32();
                if (magic != FileMagic || version != FileVersion)
                {
                    Debug.LogWarning($"ChunkSerializer: unsupported file format ({magic:X8}, v{version})");
                    return false;
                }

                int entryCount = br.ReadInt32();
                for (int e = 0; e < entryCount; e++)
                {
                    var coord = new Vector3Int(br.ReadInt32(), br.ReadInt32(), br.ReadInt32());
                    int deltaCount = br.ReadInt32();
                    int compressedLength = br.ReadInt32();
                    byte[] compressed = br.ReadBytes(compressedLength);

                    byte[] raw = DecompressPackBits(compressed);
                    int expectedLength = deltaCount * 3;
                    if (raw.Length < expectedLength)
                    {
                        Debug.LogWarning($"ChunkSerializer: corrupted delta block for chunk {coord}");
                        continue;
                    }

                    int cursor = 0;
                    for (int i = 0; i < deltaCount; i++)
                    {
                        int interiorIndex = raw[cursor] | (raw[cursor + 1] << 8);
                        byte mat = raw[cursor + 2];
                        world.TrySetChunkVoxelByInteriorIndexSilently(coord, interiorIndex, mat);
                        cursor += 3;
                        appliedVoxelCount++;
                    }
                }
            }

            world.MarkAllDirty();
            return true;
        }

        private static List<Vector3Int> GetOrderedChunkCoords(VoxelWorld world)
        {
            var coords = new List<Vector3Int>(world.Chunks.Count);
            foreach (var pair in world.Chunks)
            {
                coords.Add(pair.Key);
            }

            coords.Sort(static (a, b) =>
            {
                int z = a.z.CompareTo(b.z);
                if (z != 0) return z;
                int y = a.y.CompareTo(b.y);
                if (y != 0) return y;
                return a.x.CompareTo(b.x);
            });
            return coords;
        }

        private static byte[] CompressPackBits(byte[] input)
        {
            if (input.Length == 0)
            {
                return Array.Empty<byte>();
            }

            using var output = new MemoryStream(input.Length);
            int i = 0;
            while (i < input.Length)
            {
                int runLength = CountRun(input, i);
                if (runLength >= 3)
                {
                    while (runLength > 0)
                    {
                        int chunk = Math.Min(128, runLength);
                        output.WriteByte((byte)(0x80 | (chunk - 1)));
                        output.WriteByte(input[i]);
                        i += chunk;
                        runLength -= chunk;
                    }

                    continue;
                }

                int literalStart = i;
                int literalCount = 0;
                while (i < input.Length)
                {
                    int nextRun = CountRun(input, i);
                    if (nextRun >= 3 || literalCount == 128)
                    {
                        break;
                    }

                    i++;
                    literalCount++;
                }

                output.WriteByte((byte)(literalCount - 1));
                output.Write(input, literalStart, literalCount);
            }

            return output.ToArray();
        }

        private static byte[] DecompressPackBits(byte[] compressed)
        {
            using var output = new MemoryStream(compressed.Length * 2);
            int i = 0;
            while (i < compressed.Length)
            {
                byte header = compressed[i++];
                bool isRun = (header & 0x80) != 0;
                int count = (header & 0x7F) + 1;

                if (isRun)
                {
                    if (i >= compressed.Length)
                    {
                        break;
                    }

                    byte value = compressed[i++];
                    for (int r = 0; r < count; r++)
                    {
                        output.WriteByte(value);
                    }
                }
                else
                {
                    int available = Math.Min(count, compressed.Length - i);
                    output.Write(compressed, i, available);
                    i += available;
                }
            }

            return output.ToArray();
        }

        private static int CountRun(byte[] data, int start)
        {
            byte value = data[start];
            int len = 1;
            for (int i = start + 1; i < data.Length && len < 128; i++)
            {
                if (data[i] != value)
                {
                    break;
                }

                len++;
            }

            return len;
        }

        private struct ChunkDeltaEntry
        {
            public Vector3Int Coord;
            public int DeltaCount;
            public byte[] CompressedBytes;
        }
    }
}
