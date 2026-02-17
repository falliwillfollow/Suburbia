using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace Suburbia.Voxel
{
    public enum ChunkLodMode
    {
        Full,
        Simplified,
        Hidden
    }

    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class ChunkRenderer : MonoBehaviour
    {
        private Mesh _mesh;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private MeshCollider _meshCollider;
        private Material[] _opaqueOnlyMaterials;
        private Material[] _opaqueGlassMaterials;

        public Vector3Int ChunkCoord { get; private set; }
        public ChunkLodMode CurrentLodMode { get; private set; } = ChunkLodMode.Full;

        public void Initialize(Vector3Int chunkCoord, Material opaqueMaterial, Material glassMaterial)
        {
            ChunkCoord = chunkCoord;
            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
            _meshCollider = GetComponent<MeshCollider>();
            _opaqueOnlyMaterials = new[] { opaqueMaterial };
            _opaqueGlassMaterials = glassMaterial != null
                ? new[] { opaqueMaterial, glassMaterial }
                : _opaqueOnlyMaterials;
            _meshRenderer.sharedMaterials = _opaqueGlassMaterials;
            _meshCollider.convex = false;

            _mesh = new Mesh
            {
                name = $"ChunkMesh_{chunkCoord.x}_{chunkCoord.y}_{chunkCoord.z}",
                indexFormat = IndexFormat.UInt32
            };
            _mesh.MarkDynamic();
            _meshFilter.sharedMesh = _mesh;
            _meshCollider.sharedMesh = null;
        }

        public void Rebuild(
            ChunkData data,
            NativeArray<Color32> materialColors,
            NativeArray<byte> materialSurfaceResponse,
            NativeArray<byte> materialOpacity,
            bool rebuildMesh,
            bool rebuildCollider)
        {
            SetLodMode(ChunkLodMode.Full);
            if (rebuildMesh)
            {
                using var vertices = new NativeList<Vector3>(Allocator.TempJob);
                using var normals = new NativeList<Vector3>(Allocator.TempJob);
                using var triangles = new NativeList<int>(Allocator.TempJob);
                using var colors = new NativeList<Color32>(Allocator.TempJob);
                using var uvs = new NativeList<Vector2>(Allocator.TempJob);
                using var mask = new NativeArray<int>(GameConfig.ChunkSize * GameConfig.ChunkSize, Allocator.TempJob);

                var meshJob = new GreedyMeshJob
                {
                    PaddedVoxels = data.Voxels,
                    PaddedDetached = data.DetachedFlags,
                    MaterialColors = materialColors,
                    MaterialSurfaceResponse = materialSurfaceResponse,
                    MaterialOpacity = materialOpacity,
                    DetachedColor = new Color32(215, 40, 40, 255),
                    DetachedSurfaceResponse = 188,
                    Vertices = vertices,
                    Normals = normals,
                    Triangles = triangles,
                    Colors = colors,
                    UVs = uvs,
                    Mask = mask
                };

                JobHandle handle = meshJob.Schedule();
                handle.Complete();

                _mesh.Clear();
                if (vertices.Length > 0)
                {
                    _mesh.SetVertices(vertices.AsArray());
                    _mesh.SetNormals(normals.AsArray());
                    _mesh.SetColors(colors.AsArray());
                    _mesh.SetUVs(0, uvs.AsArray());

                    if (_opaqueGlassMaterials.Length > 1)
                    {
                        var opaqueTriangles = new List<int>(triangles.Length);
                        var glassTriangles = new List<int>(triangles.Length / 4);
                        SplitTrianglesByOpacity(triangles, uvs, opaqueTriangles, glassTriangles);

                        if (glassTriangles.Count > 0)
                        {
                            _mesh.subMeshCount = 2;
                            _mesh.SetIndices(opaqueTriangles, MeshTopology.Triangles, 0, true);
                            _mesh.SetIndices(glassTriangles, MeshTopology.Triangles, 1, true);
                            _meshRenderer.sharedMaterials = _opaqueGlassMaterials;
                        }
                        else
                        {
                            _mesh.subMeshCount = 1;
                            _mesh.SetIndices(opaqueTriangles, MeshTopology.Triangles, 0, true);
                            _meshRenderer.sharedMaterials = _opaqueOnlyMaterials;
                        }
                    }
                    else
                    {
                        _mesh.subMeshCount = 1;
                        _mesh.SetIndices(triangles.AsArray(), MeshTopology.Triangles, 0, true);
                        _meshRenderer.sharedMaterials = _opaqueOnlyMaterials;
                    }

                    _mesh.RecalculateBounds();
                }
            }

            if (rebuildCollider)
            {
                ApplyColliderFromMesh();
            }
        }

        public void RebuildSimplified(
            ChunkData data,
            NativeArray<Color32> materialColors,
            NativeArray<byte> materialSurfaceResponse,
            NativeArray<byte> materialOpacity)
        {
            SetLodMode(ChunkLodMode.Simplified);
            _meshRenderer.sharedMaterials = _opaqueOnlyMaterials;
            _meshCollider.sharedMesh = null;

            if (!TryBuildInteriorBounds(data, out Vector3Int min, out Vector3Int max, out byte dominantMaterial))
            {
                _mesh.Clear();
                return;
            }

            Color32 color = dominantMaterial < materialColors.Length
                ? materialColors[dominantMaterial]
                : new Color32(170, 170, 170, 255);
            color.a = dominantMaterial < materialSurfaceResponse.Length
                ? materialSurfaceResponse[dominantMaterial]
                : (byte)64;

            _mesh.Clear();
            using var vertices = new NativeList<Vector3>(Allocator.Temp);
            using var normals = new NativeList<Vector3>(Allocator.Temp);
            using var triangles = new NativeList<int>(Allocator.Temp);
            using var colors = new NativeList<Color32>(Allocator.Temp);
            using var uvs = new NativeList<Vector2>(Allocator.Temp);

            float opacity = dominantMaterial < materialOpacity.Length
                ? materialOpacity[dominantMaterial] / 255f
                : 1f;

            EmitSimplifiedBox(vertices, normals, triangles, colors, uvs, min, max, color, opacity);

            if (vertices.Length > 0)
            {
                _mesh.SetVertices(vertices.AsArray());
                _mesh.SetNormals(normals.AsArray());
                _mesh.SetColors(colors.AsArray());
                _mesh.SetUVs(0, uvs.AsArray());
                _mesh.SetIndices(triangles.AsArray(), MeshTopology.Triangles, 0, true);
                _mesh.RecalculateBounds();
            }
        }

        public void SetLodMode(ChunkLodMode lodMode)
        {
            CurrentLodMode = lodMode;
            switch (lodMode)
            {
                case ChunkLodMode.Full:
                    _meshRenderer.enabled = true;
                    _meshCollider.enabled = true;
                    break;
                case ChunkLodMode.Simplified:
                    _meshRenderer.enabled = true;
                    _meshCollider.enabled = false;
                    break;
                default:
                    _meshRenderer.enabled = false;
                    _meshCollider.enabled = false;
                    _meshCollider.sharedMesh = null;
                    break;
            }
        }

        private static bool TryBuildInteriorBounds(ChunkData data, out Vector3Int min, out Vector3Int max, out byte dominantMaterial)
        {
            min = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue);
            max = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
            dominantMaterial = (byte)MaterialId.Air;

            int[] counts = new int[VoxelMaterialTable.Table.Length];
            bool any = false;

            for (int z = 0; z < GameConfig.ChunkSize; z++)
            {
                for (int y = 0; y < GameConfig.ChunkSize; y++)
                {
                    for (int x = 0; x < GameConfig.ChunkSize; x++)
                    {
                        byte mat = data.GetVoxel(x, y, z);
                        if (mat == (byte)MaterialId.Air)
                        {
                            continue;
                        }

                        any = true;
                        if (mat < counts.Length)
                        {
                            counts[mat]++;
                        }

                        Vector3Int v = new Vector3Int(x, y, z);
                        min = Vector3Int.Min(min, v);
                        max = Vector3Int.Max(max, v);
                    }
                }
            }

            if (!any)
            {
                return false;
            }

            int best = 0;
            byte bestMat = 1;
            for (byte i = 1; i < counts.Length; i++)
            {
                if (counts[i] > best)
                {
                    best = counts[i];
                    bestMat = i;
                }
            }

            dominantMaterial = bestMat;
            return true;
        }

        private static void EmitSimplifiedBox(
            NativeList<Vector3> vertices,
            NativeList<Vector3> normals,
            NativeList<int> triangles,
            NativeList<Color32> colors,
            NativeList<Vector2> uvs,
            Vector3Int min,
            Vector3Int max,
            Color32 color,
            float opacity)
        {
            int minX = min.x;
            int minY = min.y;
            int minZ = min.z;
            int maxX = max.x + 1;
            int maxY = max.y + 1;
            int maxZ = max.z + 1;

            AddQuad(vertices, normals, triangles, colors, color,
                uvs, opacity,
                new Vector3(maxX, minY, minZ), new Vector3(maxX, maxY, minZ), new Vector3(maxX, maxY, maxZ), new Vector3(maxX, minY, maxZ), Vector3.right);
            AddQuad(vertices, normals, triangles, colors, color,
                uvs, opacity,
                new Vector3(minX, minY, maxZ), new Vector3(minX, maxY, maxZ), new Vector3(minX, maxY, minZ), new Vector3(minX, minY, minZ), Vector3.left);
            AddQuad(vertices, normals, triangles, colors, color,
                uvs, opacity,
                new Vector3(minX, maxY, minZ), new Vector3(minX, maxY, maxZ), new Vector3(maxX, maxY, maxZ), new Vector3(maxX, maxY, minZ), Vector3.up);
            AddQuad(vertices, normals, triangles, colors, color,
                uvs, opacity,
                new Vector3(minX, minY, maxZ), new Vector3(minX, minY, minZ), new Vector3(maxX, minY, minZ), new Vector3(maxX, minY, maxZ), Vector3.down);
            AddQuad(vertices, normals, triangles, colors, color,
                uvs, opacity,
                new Vector3(maxX, minY, maxZ), new Vector3(maxX, maxY, maxZ), new Vector3(minX, maxY, maxZ), new Vector3(minX, minY, maxZ), Vector3.forward);
            AddQuad(vertices, normals, triangles, colors, color,
                uvs, opacity,
                new Vector3(minX, minY, minZ), new Vector3(minX, maxY, minZ), new Vector3(maxX, maxY, minZ), new Vector3(maxX, minY, minZ), Vector3.back);
        }

        private static void AddQuad(
            NativeList<Vector3> vertices,
            NativeList<Vector3> normals,
            NativeList<int> triangles,
            NativeList<Color32> colors,
            Color32 color,
            NativeList<Vector2> uvs,
            float opacity,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 d,
            Vector3 normal)
        {
            int baseIndex = vertices.Length;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);

            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);

            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);

            Vector2 uv = new Vector2(opacity, 0f);
            uvs.Add(uv);
            uvs.Add(uv);
            uvs.Add(uv);
            uvs.Add(uv);

            triangles.Add(baseIndex + 0);
            triangles.Add(baseIndex + 1);
            triangles.Add(baseIndex + 2);
            triangles.Add(baseIndex + 0);
            triangles.Add(baseIndex + 2);
            triangles.Add(baseIndex + 3);
        }

        private static void SplitTrianglesByOpacity(
            NativeList<int> triangles,
            NativeList<Vector2> uvs,
            List<int> opaqueTriangles,
            List<int> glassTriangles)
        {
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                int i0 = triangles[i];
                int i1 = triangles[i + 1];
                int i2 = triangles[i + 2];

                bool isGlass = i0 >= 0 &&
                               i0 < uvs.Length &&
                               uvs[i0].x < 0.995f;

                if (isGlass)
                {
                    glassTriangles.Add(i0);
                    glassTriangles.Add(i1);
                    glassTriangles.Add(i2);
                }
                else
                {
                    opaqueTriangles.Add(i0);
                    opaqueTriangles.Add(i1);
                    opaqueTriangles.Add(i2);
                }
            }
        }

        private void ApplyColliderFromMesh()
        {
            _meshCollider.sharedMesh = null;
            if (_mesh == null || _mesh.vertexCount == 0)
            {
                return;
            }

            _meshCollider.sharedMesh = _mesh;
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
                _mesh = null;
            }
        }
    }
}
