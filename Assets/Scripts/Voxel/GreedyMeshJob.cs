using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Suburbia.Voxel
{
    [BurstCompile]
    public struct GreedyMeshJob : IJob
    {
        private const int DetachedEncodeOffset = 64;

        [ReadOnly] public NativeArray<byte> PaddedVoxels;
        [ReadOnly] public NativeArray<byte> PaddedDetached;
        [ReadOnly] public NativeArray<Color32> MaterialColors;
        [ReadOnly] public NativeArray<byte> MaterialSurfaceResponse;
        [ReadOnly] public NativeArray<byte> MaterialOpacity;
        public Color32 DetachedColor;
        public byte DetachedSurfaceResponse;
        public NativeList<Vector3> Vertices;
        public NativeList<Vector3> Normals;
        public NativeList<int> Triangles;
        public NativeList<Color32> Colors;
        public NativeList<Vector2> UVs;
        public NativeArray<int> Mask;

        public void Execute()
        {
            int size = GameConfig.ChunkSize;

            for (int d = 0; d < 3; d++)
            {
                int u = (d + 1) % 3;
                int v = (d + 2) % 3;

                int3 q = int3.zero;
                q[d] = 1;

                int3 x = int3.zero;

                for (x[d] = -1; x[d] < size;)
                {
                    int n = 0;

                    for (x[v] = 0; x[v] < size; x[v]++)
                    {
                        for (x[u] = 0; x[u] < size; x[u]++)
                        {
                            byte a = SampleVoxel(x.x, x.y, x.z);
                            byte b = SampleVoxel(x.x + q.x, x.y + q.y, x.z + q.z);

                            int c = 0;
                            if (a != (byte)MaterialId.Air && b == (byte)MaterialId.Air)
                            {
                                bool detached = SampleDetached(x.x, x.y, x.z);
                                c = EncodeMaskValue(a, detached, false);
                            }
                            else if (a == (byte)MaterialId.Air && b != (byte)MaterialId.Air)
                            {
                                bool detached = SampleDetached(x.x + q.x, x.y + q.y, x.z + q.z);
                                c = EncodeMaskValue(b, detached, true);
                            }

                            Mask[n++] = c;
                        }
                    }

                    x[d]++;
                    n = 0;

                    for (int j = 0; j < size; j++)
                    {
                        for (int i = 0; i < size;)
                        {
                            int c = Mask[n];
                            if (c == 0)
                            {
                                i++;
                                n++;
                                continue;
                            }

                            int width = 1;
                            while (i + width < size && Mask[n + width] == c)
                            {
                                width++;
                            }

                            int height = 1;
                            bool stop = false;
                            while (j + height < size && !stop)
                            {
                                for (int k = 0; k < width; k++)
                                {
                                    if (Mask[n + k + (height * size)] != c)
                                    {
                                        stop = true;
                                        break;
                                    }
                                }

                                if (!stop)
                                {
                                    height++;
                                }
                            }

                            int3 du = int3.zero;
                            int3 dv = int3.zero;
                            du[u] = width;
                            dv[v] = height;

                            int3 pos = x;
                            pos[u] = i;
                            pos[v] = j;

                            DecodeMaskValue(c, out byte materialId, out bool detached, out bool backFace);
                            EmitQuad(pos, du, dv, backFace, materialId, detached);

                            for (int l = 0; l < height; l++)
                            {
                                for (int k = 0; k < width; k++)
                                {
                                    Mask[n + k + (l * size)] = 0;
                                }
                            }

                            i += width;
                            n += width;
                        }
                    }
                }
            }
        }

        private byte SampleVoxel(int x, int y, int z)
        {
            if (x < -1 || y < -1 || z < -1 ||
                x > GameConfig.ChunkSize || y > GameConfig.ChunkSize || z > GameConfig.ChunkSize)
            {
                return (byte)MaterialId.Air;
            }

            int px = x + 1;
            int py = y + 1;
            int pz = z + 1;

            int idx = px + GameConfig.PaddedChunkSize * (py + GameConfig.PaddedChunkSize * pz);
            return PaddedVoxels[idx];
        }

        private bool SampleDetached(int x, int y, int z)
        {
            if (x < -1 || y < -1 || z < -1 ||
                x > GameConfig.ChunkSize || y > GameConfig.ChunkSize || z > GameConfig.ChunkSize)
            {
                return false;
            }

            int px = x + 1;
            int py = y + 1;
            int pz = z + 1;

            int idx = px + GameConfig.PaddedChunkSize * (py + GameConfig.PaddedChunkSize * pz);
            return PaddedDetached[idx] != 0;
        }

        private static int EncodeMaskValue(byte material, bool detached, bool backFace)
        {
            int value = material + (detached ? DetachedEncodeOffset : 0);
            return backFace ? -value : value;
        }

        private static void DecodeMaskValue(int encoded, out byte material, out bool detached, out bool backFace)
        {
            backFace = encoded < 0;
            int abs = math.abs(encoded);
            detached = abs >= DetachedEncodeOffset;
            material = (byte)(detached ? abs - DetachedEncodeOffset : abs);
        }

        private void EmitQuad(int3 pos, int3 du, int3 dv, bool backFace, byte materialId, bool detached)
        {
            int baseIndex = Vertices.Length;

            Vector3 p0 = ToVector3(pos);
            Vector3 p1 = ToVector3(pos + du);
            Vector3 p2 = ToVector3(pos + du + dv);
            Vector3 p3 = ToVector3(pos + dv);

            float3 n = math.normalize(math.cross((float3)du, (float3)dv));
            if (backFace)
            {
                n = -n;
                AddVertex(p0, n, materialId, detached);
                AddVertex(p3, n, materialId, detached);
                AddVertex(p2, n, materialId, detached);
                AddVertex(p1, n, materialId, detached);
            }
            else
            {
                AddVertex(p0, n, materialId, detached);
                AddVertex(p1, n, materialId, detached);
                AddVertex(p2, n, materialId, detached);
                AddVertex(p3, n, materialId, detached);
            }

            Triangles.Add(baseIndex + 0);
            Triangles.Add(baseIndex + 1);
            Triangles.Add(baseIndex + 2);
            Triangles.Add(baseIndex + 0);
            Triangles.Add(baseIndex + 2);
            Triangles.Add(baseIndex + 3);
        }

        private void AddVertex(Vector3 position, float3 normal, byte materialId, bool detached)
        {
            Vertices.Add(position);
            Normals.Add(normal);
            if (detached)
            {
                Colors.Add(new Color32(DetachedColor.r, DetachedColor.g, DetachedColor.b, DetachedSurfaceResponse));
                UVs.Add(new Vector2(1f, 0f));
            }
            else
            {
                Color32 c = GetMaterialColor(materialId);
                c.a = GetMaterialSurface(materialId);
                Colors.Add(c);
                UVs.Add(new Vector2(GetMaterialOpacity(materialId) / 255f, 0f));
            }
        }

        private Color32 GetMaterialColor(byte materialId)
        {
            if (materialId < MaterialColors.Length)
            {
                return MaterialColors[materialId];
            }

            return new Color32(255, 0, 255, 255);
        }

        private byte GetMaterialSurface(byte materialId)
        {
            if (materialId < MaterialSurfaceResponse.Length)
            {
                return MaterialSurfaceResponse[materialId];
            }

            return 64;
        }

        private byte GetMaterialOpacity(byte materialId)
        {
            if (materialId < MaterialOpacity.Length)
            {
                return MaterialOpacity[materialId];
            }

            return 255;
        }

        private static Vector3 ToVector3(int3 v)
        {
            return new Vector3(v.x, v.y, v.z);
        }
    }
}
