using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Suburbia.Voxel
{
    public static class FracturePass
    {
        private readonly struct FractureProfile
        {
            public readonly int MinPieces;
            public readonly int MaxPieces;
            public readonly bool WoodAnisotropic;

            public FractureProfile(int minPieces, int maxPieces, bool woodAnisotropic = false)
            {
                MinPieces = minPieces;
                MaxPieces = maxPieces;
                WoodAnisotropic = woodAnisotropic;
            }
        }

        private static readonly Vector3Int[] NeighborOffsets =
        {
            Vector3Int.right,
            Vector3Int.left,
            Vector3Int.up,
            Vector3Int.down,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1)
        };

        public static List<List<WorldVoxelData>> Fracture(List<WorldVoxelData> component)
        {
            var pieces = new List<List<WorldVoxelData>>();
            if (component == null || component.Count == 0)
            {
                return pieces;
            }

            if (component.Count <= GameConfig.FractureThresholdVoxels)
            {
                pieces.Add(component);
                return pieces;
            }

            byte dominantMaterial = FindDominantMaterial(component);
            FractureProfile profile = GetProfile(dominantMaterial);
            if (profile.MaxPieces <= 1)
            {
                pieces.Add(component);
                return pieces;
            }

            float avgBrittleness = ComputeAverageBrittleness(component);
            int targetPieces = Mathf.Clamp(
                Mathf.RoundToInt(Mathf.Lerp(profile.MinPieces, profile.MaxPieces, avgBrittleness)),
                profile.MinPieces,
                profile.MaxPieces);

            if (targetPieces <= 1)
            {
                pieces.Add(component);
                return pieces;
            }

            BuildBounds(component, out int3 min, out int3 max);
            float3 center = ((float3)min + (float3)max + new float3(1f, 1f, 1f)) * 0.5f;

            int planeCount = math.max(1, targetPieces - 1);
            uint seed = (uint)(
                component.Count * 73856093 ^
                min.x * 19349663 ^
                min.y * 83492791 ^
                min.z * 1299721);
            var random = new Unity.Mathematics.Random(seed == 0 ? 1u : seed);
            var normals = new float3[planeCount];
            float3 shortestAxis = FindShortestAxis(min, max);
            for (int i = 0; i < planeCount; i++)
            {
                float3 randomDir = random.NextFloat3Direction();
                if (profile.WoodAnisotropic)
                {
                    float sign = random.NextBool() ? 1f : -1f;
                    normals[i] = math.normalize((shortestAxis * sign * 0.8f) + (randomDir * 0.2f));
                }
                else
                {
                    normals[i] = randomDir;
                }
            }

            var partitions = new Dictionary<int, List<WorldVoxelData>>(16);
            for (int i = 0; i < component.Count; i++)
            {
                WorldVoxelData voxel = component[i];
                float3 p = (float3)new int3(voxel.Voxel.x, voxel.Voxel.y, voxel.Voxel.z) + new float3(0.5f, 0.5f, 0.5f);
                int key = 0;
                for (int n = 0; n < planeCount; n++)
                {
                    if (math.dot(p - center, normals[n]) >= 0f)
                    {
                        key |= 1 << n;
                    }
                }

                if (!partitions.TryGetValue(key, out List<WorldVoxelData> list))
                {
                    list = new List<WorldVoxelData>();
                    partitions[key] = list;
                }

                list.Add(voxel);
            }

            var fractured = new List<List<WorldVoxelData>>();
            foreach (var partition in partitions.Values)
            {
                SplitConnected(partition, fractured);
            }

            if (fractured.Count == 0)
            {
                pieces.Add(component);
                return pieces;
            }

            for (int i = 0; i < fractured.Count; i++)
            {
                if (fractured[i].Count >= GameConfig.MinClusterVoxels)
                {
                    pieces.Add(fractured[i]);
                }
            }

            if (pieces.Count == 0)
            {
                List<WorldVoxelData> largest = fractured[0];
                for (int i = 1; i < fractured.Count; i++)
                {
                    if (fractured[i].Count > largest.Count)
                    {
                        largest = fractured[i];
                    }
                }

                pieces.Add(largest);
            }

            return pieces;
        }

        private static byte FindDominantMaterial(List<WorldVoxelData> component)
        {
            var counts = new int[VoxelMaterialTable.Table.Length];
            for (int i = 0; i < component.Count; i++)
            {
                byte mat = component[i].MaterialId;
                if (mat < counts.Length)
                {
                    counts[mat]++;
                }
            }

            int bestCount = 0;
            byte bestMat = (byte)MaterialId.Air;
            for (byte i = 1; i < counts.Length; i++)
            {
                if (counts[i] > bestCount)
                {
                    bestCount = counts[i];
                    bestMat = i;
                }
            }

            return bestMat;
        }

        private static FractureProfile GetProfile(byte materialId)
        {
            return materialId switch
            {
                (byte)MaterialId.Brick => new FractureProfile(3, 6),
                (byte)MaterialId.Wood => new FractureProfile(1, 3, woodAnisotropic: true),
                (byte)MaterialId.Metal => new FractureProfile(1, 1),
                (byte)MaterialId.Concrete => new FractureProfile(2, 4),
                (byte)MaterialId.Gravel => new FractureProfile(4, 6),
                (byte)MaterialId.Asphalt => new FractureProfile(2, 4),
                (byte)MaterialId.Dirt => new FractureProfile(2, 5),
                (byte)MaterialId.Grass => new FractureProfile(2, 5),
                (byte)MaterialId.Shingle => new FractureProfile(2, 4),
                (byte)MaterialId.Glass => new FractureProfile(6, 8),
                _ => new FractureProfile(1, GameConfig.MaxFracturePieces)
            };
        }

        private static float ComputeAverageBrittleness(List<WorldVoxelData> component)
        {
            float sum = 0f;
            for (int i = 0; i < component.Count; i++)
            {
                byte mat = component[i].MaterialId;
                if (mat < VoxelMaterialTable.Table.Length)
                {
                    sum += VoxelMaterialTable.Table[mat].Brittleness;
                }
            }

            return sum / math.max(1, component.Count);
        }

        private static void BuildBounds(List<WorldVoxelData> voxels, out int3 min, out int3 max)
        {
            min = new int3(int.MaxValue, int.MaxValue, int.MaxValue);
            max = new int3(int.MinValue, int.MinValue, int.MinValue);
            for (int i = 0; i < voxels.Count; i++)
            {
                Vector3Int v = voxels[i].Voxel;
                min = math.min(min, new int3(v.x, v.y, v.z));
                max = math.max(max, new int3(v.x, v.y, v.z));
            }
        }

        private static float3 FindShortestAxis(int3 min, int3 max)
        {
            int3 size = (max - min) + 1;
            if (size.x <= size.y && size.x <= size.z)
            {
                return new float3(1f, 0f, 0f);
            }

            if (size.y <= size.x && size.y <= size.z)
            {
                return new float3(0f, 1f, 0f);
            }

            return new float3(0f, 0f, 1f);
        }

        private static void SplitConnected(List<WorldVoxelData> voxels, List<List<WorldVoxelData>> output)
        {
            if (voxels.Count == 0)
            {
                return;
            }

            var map = new Dictionary<Vector3Int, byte>(voxels.Count);
            for (int i = 0; i < voxels.Count; i++)
            {
                map[voxels[i].Voxel] = voxels[i].MaterialId;
            }

            var visited = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();

            foreach (WorldVoxelData entry in voxels)
            {
                if (visited.Contains(entry.Voxel))
                {
                    continue;
                }

                var piece = new List<WorldVoxelData>();
                queue.Enqueue(entry.Voxel);
                visited.Add(entry.Voxel);

                while (queue.Count > 0)
                {
                    Vector3Int current = queue.Dequeue();
                    piece.Add(new WorldVoxelData(current, map[current]));

                    for (int n = 0; n < NeighborOffsets.Length; n++)
                    {
                        Vector3Int next = current + NeighborOffsets[n];
                        if (visited.Contains(next) || !map.ContainsKey(next))
                        {
                            continue;
                        }

                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }

                if (piece.Count > 0)
                {
                    output.Add(piece);
                }
            }
        }
    }
}
