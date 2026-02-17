using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Suburbia.Voxel
{
    public static class ClusterFactory
    {
        private static readonly Vector3Int[] NeighborOffsets =
        {
            Vector3Int.right,
            Vector3Int.left,
            Vector3Int.up,
            Vector3Int.down,
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1)
        };

        private static readonly Vector3[] DirNormals =
        {
            Vector3.right,
            Vector3.left,
            Vector3.up,
            Vector3.down,
            Vector3.forward,
            Vector3.back
        };

        private static readonly Dictionary<byte, PhysicsMaterial> PhysicsMaterials = new();
        private static Material _clusterMaterial;

        public static DynamicVoxelCluster Create(List<WorldVoxelData> worldVoxels)
        {
            if (worldVoxels == null || worldVoxels.Count == 0)
            {
                return null;
            }

            BuildBounds(worldVoxels, out Vector3Int min, out Vector3Int max);
            ClusterVoxelData[] localVoxels = BuildLocalVoxelArray(worldVoxels, min);
            byte dominantMaterial = ComputeDominantMaterial(localVoxels);

            var clusterObject = new GameObject($"Cluster_{worldVoxels.Count}");
            int dynamicLayer = LayerMask.NameToLayer("DynamicVoxel");
            if (dynamicLayer >= 0)
            {
                clusterObject.layer = dynamicLayer;
            }

            clusterObject.transform.position = VoxelMath.VoxelToWorldCorner(min);
            clusterObject.transform.rotation = Quaternion.identity;

            MeshFilter meshFilter = clusterObject.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = clusterObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = GetClusterMaterial();

            Mesh mesh = BuildClusterMesh(localVoxels);
            meshFilter.sharedMesh = mesh;

            int colliderCount = BuildColliders(clusterObject, localVoxels, max - min + Vector3Int.one);

            Rigidbody rb = clusterObject.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.linearDamping = GameConfig.ClusterDrag;
            rb.angularDamping = GameConfig.ClusterAngularDrag;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ConfigureMassProperties(rb, localVoxels);

            DynamicVoxelCluster cluster = clusterObject.AddComponent<DynamicVoxelCluster>();
            cluster.Initialize(min, localVoxels, rb, colliderCount, dominantMaterial);
            cluster.SetRuntimeMesh(mesh);
            return cluster;
        }

        private static void BuildBounds(List<WorldVoxelData> worldVoxels, out Vector3Int min, out Vector3Int max)
        {
            min = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue);
            max = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
            for (int i = 0; i < worldVoxels.Count; i++)
            {
                Vector3Int v = worldVoxels[i].Voxel;
                min = Vector3Int.Min(min, v);
                max = Vector3Int.Max(max, v);
            }
        }

        private static ClusterVoxelData[] BuildLocalVoxelArray(List<WorldVoxelData> worldVoxels, Vector3Int origin)
        {
            var local = new ClusterVoxelData[worldVoxels.Count];
            for (int i = 0; i < worldVoxels.Count; i++)
            {
                Vector3Int localVoxel = worldVoxels[i].Voxel - origin;
                local[i] = new ClusterVoxelData(localVoxel, worldVoxels[i].MaterialId);
            }

            return local;
        }

        private static Mesh BuildClusterMesh(ClusterVoxelData[] voxels)
        {
            var occupied = new Dictionary<Vector3Int, byte>(voxels.Length);
            for (int i = 0; i < voxels.Length; i++)
            {
                occupied[voxels[i].LocalVoxel] = voxels[i].MaterialId;
            }

            var vertices = new List<Vector3>(voxels.Length * 24);
            var normals = new List<Vector3>(voxels.Length * 24);
            var colors = new List<Color32>(voxels.Length * 24);
            var uvs = new List<Vector2>(voxels.Length * 24);
            var triangles = new List<int>(voxels.Length * 36);

            for (int i = 0; i < voxels.Length; i++)
            {
                Vector3Int v = voxels[i].LocalVoxel;
                byte mat = voxels[i].MaterialId;
                Color32 color = VoxelMaterialTable.Table[mat].Color;
                color.a = VoxelMaterialTable.GetSurfaceResponse(mat);
                float opacity = VoxelMaterialTable.GetOpacity(mat) / 255f;

                for (int d = 0; d < NeighborOffsets.Length; d++)
                {
                    if (occupied.ContainsKey(v + NeighborOffsets[d]))
                    {
                        continue;
                    }

                    AddFace(vertices, normals, colors, uvs, triangles, v, d, color, opacity);
                }
            }

            var mesh = new Mesh
            {
                name = $"DynamicCluster_{voxels.Length}",
                indexFormat = IndexFormat.UInt32
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int BuildColliders(GameObject root, ClusterVoxelData[] voxels, Vector3Int extent)
        {
            var occupied = new Dictionary<Vector3Int, byte>(voxels.Length);
            for (int i = 0; i < voxels.Length; i++)
            {
                occupied[voxels[i].LocalVoxel] = voxels[i].MaterialId;
            }

            var consumed = new HashSet<Vector3Int>();
            float size = GameConfig.VoxelWorldSize;
            int colliderCount = 0;

            for (int y = 0; y < extent.y; y++)
            {
                for (int z = 0; z < extent.z; z++)
                {
                    for (int x = 0; x < extent.x; x++)
                    {
                        Vector3Int pos = new Vector3Int(x, y, z);
                        if (consumed.Contains(pos) || !occupied.TryGetValue(pos, out byte mat))
                        {
                            continue;
                        }

                        int run = 1;
                        while (x + run < extent.x)
                        {
                            Vector3Int next = new Vector3Int(x + run, y, z);
                            if (consumed.Contains(next) ||
                                !occupied.TryGetValue(next, out byte nextMat) ||
                                nextMat != mat)
                            {
                                break;
                            }

                            run++;
                        }

                        for (int i = 0; i < run; i++)
                        {
                            consumed.Add(new Vector3Int(x + i, y, z));
                        }

                        var box = root.AddComponent<BoxCollider>();
                        box.center = new Vector3((x + (run * 0.5f)) * size, (y + 0.5f) * size, (z + 0.5f) * size);
                        box.size = new Vector3(run * size, size, size);
                        box.material = GetPhysicsMaterial(mat);
                        colliderCount++;
                    }
                }
            }

            return colliderCount;
        }

        private static void ConfigureMassProperties(Rigidbody rb, ClusterVoxelData[] voxels)
        {
            float voxelSize = GameConfig.VoxelWorldSize;
            float totalMass = 0f;
            Vector3 weightedCenter = Vector3.zero;

            for (int i = 0; i < voxels.Length; i++)
            {
                byte mat = voxels[i].MaterialId;
                float density = mat < VoxelMaterialTable.Table.Length ? VoxelMaterialTable.Table[mat].Density : 1f;
                Vector3 center = new Vector3(
                    (voxels[i].LocalVoxel.x + 0.5f) * voxelSize,
                    (voxels[i].LocalVoxel.y + 0.5f) * voxelSize,
                    (voxels[i].LocalVoxel.z + 0.5f) * voxelSize);

                totalMass += density;
                weightedCenter += center * density;
            }

            if (totalMass <= 0.0001f)
            {
                totalMass = 1f;
            }

            rb.mass = Mathf.Max(0.1f, totalMass);
            rb.centerOfMass = weightedCenter / totalMass;
        }

        private static byte ComputeDominantMaterial(ClusterVoxelData[] voxels)
        {
            var counts = new int[VoxelMaterialTable.Table.Length];
            for (int i = 0; i < voxels.Length; i++)
            {
                byte mat = voxels[i].MaterialId;
                if (mat < counts.Length)
                {
                    counts[mat]++;
                }
            }

            int bestCount = 0;
            byte best = (byte)MaterialId.Air;
            for (byte i = 1; i < counts.Length; i++)
            {
                if (counts[i] > bestCount)
                {
                    bestCount = counts[i];
                    best = i;
                }
            }

            return best;
        }

        private static Material GetClusterMaterial()
        {
            if (_clusterMaterial != null)
            {
                return _clusterMaterial;
            }

            Shader shader = Shader.Find("Suburbia/VoxelVertexColor");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }

            _clusterMaterial = new Material(shader)
            {
                name = "DynamicVoxelClusterMaterial"
            };
            ConfigureClusterMaterial(_clusterMaterial);
            return _clusterMaterial;
        }

        private static void ConfigureClusterMaterial(Material material)
        {
            if (material == null)
            {
                return;
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 1.6f);
            }

            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0.06f);
            }

            if (material.HasProperty("_SpecularStrength"))
            {
                material.SetFloat("_SpecularStrength", 2.45f);
            }

            if (material.HasProperty("_ReflectionStrength"))
            {
                material.SetFloat("_ReflectionStrength", 1.95f);
            }

            if (material.HasProperty("_AmbientStrength"))
            {
                material.SetFloat("_AmbientStrength", 1.08f);
            }

            if (material.HasProperty("_MicroVariation"))
            {
                material.SetFloat("_MicroVariation", 0.58f);
            }

            if (material.HasProperty("_NormalMicroFacet"))
            {
                material.SetFloat("_NormalMicroFacet", 0.1f);
            }
        }

        private static PhysicsMaterial GetPhysicsMaterial(byte materialId)
        {
            if (PhysicsMaterials.TryGetValue(materialId, out PhysicsMaterial existing))
            {
                return existing;
            }

            MaterialProperties props = materialId < VoxelMaterialTable.Table.Length
                ? VoxelMaterialTable.Table[materialId]
                : new MaterialProperties("Fallback", 1f, 0.5f, 0.5f, 0.6f, 0.1f, new Color32(255, 255, 255, 255));

            var phys = new PhysicsMaterial($"Voxel_{props.Name}")
            {
                dynamicFriction = props.Friction,
                staticFriction = props.Friction,
                bounciness = props.Restitution,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Average
            };
            PhysicsMaterials[materialId] = phys;
            return phys;
        }

        private static void AddFace(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color32> colors,
            List<Vector2> uvs,
            List<int> triangles,
            Vector3Int voxel,
            int directionIndex,
            Color32 color,
            float opacity)
        {
            float s = GameConfig.VoxelWorldSize;
            int baseIndex = vertices.Count;
            Vector3 origin = new Vector3(voxel.x * s, voxel.y * s, voxel.z * s);

            switch (directionIndex)
            {
                case 0: // +X
                    AddQuad(vertices, origin + new Vector3(s, 0f, 0f), origin + new Vector3(s, s, 0f), origin + new Vector3(s, s, s), origin + new Vector3(s, 0f, s));
                    break;
                case 1: // -X
                    AddQuad(vertices, origin + new Vector3(0f, 0f, s), origin + new Vector3(0f, s, s), origin + new Vector3(0f, s, 0f), origin + new Vector3(0f, 0f, 0f));
                    break;
                case 2: // +Y
                    AddQuad(vertices, origin + new Vector3(0f, s, 0f), origin + new Vector3(0f, s, s), origin + new Vector3(s, s, s), origin + new Vector3(s, s, 0f));
                    break;
                case 3: // -Y
                    AddQuad(vertices, origin + new Vector3(0f, 0f, s), origin + new Vector3(0f, 0f, 0f), origin + new Vector3(s, 0f, 0f), origin + new Vector3(s, 0f, s));
                    break;
                case 4: // +Z
                    AddQuad(vertices, origin + new Vector3(s, 0f, s), origin + new Vector3(s, s, s), origin + new Vector3(0f, s, s), origin + new Vector3(0f, 0f, s));
                    break;
                default: // -Z
                    AddQuad(vertices, origin + new Vector3(0f, 0f, 0f), origin + new Vector3(0f, s, 0f), origin + new Vector3(s, s, 0f), origin + new Vector3(s, 0f, 0f));
                    break;
            }

            Vector3 normal = DirNormals[directionIndex];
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

        private static void AddQuad(List<Vector3> vertices, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
        }
    }
}
