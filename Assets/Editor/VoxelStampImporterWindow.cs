using System.Collections.Generic;
using Suburbia.Voxel;
using UnityEditor;
using UnityEngine;

public sealed class VoxelStampImporterWindow : EditorWindow
{
    [SerializeField] private Mesh sourceMesh;
    [SerializeField] private MaterialId defaultMaterial = MaterialId.Brick;
    [SerializeField] private float voxelsPerUnit;
    [SerializeField] private bool fillInterior = false;
    [SerializeField] private float shellThicknessVoxels = 0.35f;
    [SerializeField] private int maxVoxelCount = 250000;

    [MenuItem("Tools/Suburbia/Voxel/Blockbench Mesh To Stamp")]
    public static void OpenWindow()
    {
        var window = GetWindow<VoxelStampImporterWindow>("Mesh To Voxel Stamp");
        window.minSize = new Vector2(420f, 300f);
        window.TryAdoptSelectionMesh();
        window.Show();
    }

    [MenuItem("Assets/Suburbia/Convert Mesh To Voxel Stamp", true)]
    private static bool ValidateConvertSelection()
    {
        return ResolveMeshFromSelection(Selection.activeObject) != null;
    }

    [MenuItem("Assets/Suburbia/Convert Mesh To Voxel Stamp")]
    private static void ConvertSelection()
    {
        var window = GetWindow<VoxelStampImporterWindow>("Mesh To Voxel Stamp");
        window.minSize = new Vector2(420f, 300f);
        window.sourceMesh = ResolveMeshFromSelection(Selection.activeObject);
        if (window.voxelsPerUnit <= 0f)
        {
            window.voxelsPerUnit = 1f / GameConfig.VoxelWorldSize;
        }

        window.Show();
        window.Focus();
    }

    private void OnEnable()
    {
        if (voxelsPerUnit <= 0f)
        {
            voxelsPerUnit = 1f / GameConfig.VoxelWorldSize;
        }

        TryAdoptSelectionMesh();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Blockbench Mesh -> Voxel Stamp", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Converts a mesh into a VoxelStampAsset. Place that stamp with VoxelStampPlacer so it follows the same destruction rules as the world.",
            MessageType.Info);

        EditorGUILayout.Space(6f);
        sourceMesh = (Mesh)EditorGUILayout.ObjectField("Source Mesh", sourceMesh, typeof(Mesh), false);
        defaultMaterial = (MaterialId)EditorGUILayout.EnumPopup("Default Material", defaultMaterial);
        voxelsPerUnit = Mathf.Max(0.01f, EditorGUILayout.FloatField("Voxels Per Unit", voxelsPerUnit));
        fillInterior = EditorGUILayout.Toggle("Fill Interior", fillInterior);
        shellThicknessVoxels = Mathf.Clamp(EditorGUILayout.FloatField("Surface Thickness (vox)", shellThicknessVoxels), 0.01f, 4f);
        maxVoxelCount = Mathf.Max(1, EditorGUILayout.IntField("Max Output Voxels", maxVoxelCount));

        if (sourceMesh != null)
        {
            Bounds b = sourceMesh.bounds;
            Vector3 scaled = b.size * voxelsPerUnit;
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(
                "Approx Grid Span",
                $"{Mathf.CeilToInt(scaled.x)} x {Mathf.CeilToInt(scaled.y)} x {Mathf.CeilToInt(scaled.z)} vox");
        }

        EditorGUILayout.Space(10f);
        using (new EditorGUI.DisabledScope(sourceMesh == null))
        {
            if (GUILayout.Button("Create Voxel Stamp Asset", GUILayout.Height(32f)))
            {
                ConvertMeshToStampAsset();
            }
        }
    }

    private void ConvertMeshToStampAsset()
    {
        if (sourceMesh == null)
        {
            EditorUtility.DisplayDialog("Voxel Stamp Import", "Select a source mesh first.", "OK");
            return;
        }

        string defaultName = $"{sourceMesh.name}_Stamp.asset";
        string savePath = EditorUtility.SaveFilePanelInProject(
            "Save Voxel Stamp",
            defaultName,
            "asset",
            "Choose where to save the generated VoxelStampAsset.");
        if (string.IsNullOrWhiteSpace(savePath))
        {
            return;
        }

        if (!TryBuildStampVoxels(
                sourceMesh,
                defaultMaterial,
                voxelsPerUnit,
                fillInterior,
                shellThicknessVoxels,
                maxVoxelCount,
                out VoxelStampVoxel[] voxels,
                out Vector3Int minLocal,
                out Vector3Int maxLocal,
                out string error))
        {
            EditorUtility.DisplayDialog("Voxel Stamp Import Failed", error, "OK");
            return;
        }

        VoxelStampAsset asset = CreateInstance<VoxelStampAsset>();
        asset.SetData(voxels, minLocal, maxLocal);
        AssetDatabase.CreateAsset(asset, savePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);
        Debug.Log($"[VoxelStampImporter] Created stamp '{asset.name}' with {voxels.Length} voxels.");
    }

    private static bool TryBuildStampVoxels(
        Mesh mesh,
        MaterialId materialId,
        float voxelsPerUnitValue,
        bool includeInterior,
        float shellThicknessVoxelsValue,
        int maxOutputVoxels,
        out VoxelStampVoxel[] output,
        out Vector3Int minLocal,
        out Vector3Int maxLocal,
        out string error)
    {
        output = null;
        minLocal = Vector3Int.zero;
        maxLocal = Vector3Int.zero;
        error = null;

        if (mesh == null)
        {
            error = "Source mesh is null.";
            return false;
        }

        if (voxelsPerUnitValue <= 0f)
        {
            error = "Voxels Per Unit must be greater than zero.";
            return false;
        }

        Bounds bounds = mesh.bounds;
        if (bounds.size == Vector3.zero)
        {
            error = "Source mesh has zero bounds size.";
            return false;
        }

        int minX = Mathf.FloorToInt(bounds.min.x * voxelsPerUnitValue);
        int minY = Mathf.FloorToInt(bounds.min.y * voxelsPerUnitValue);
        int minZ = Mathf.FloorToInt(bounds.min.z * voxelsPerUnitValue);
        int maxX = Mathf.CeilToInt(bounds.max.x * voxelsPerUnitValue) - 1;
        int maxY = Mathf.CeilToInt(bounds.max.y * voxelsPerUnitValue) - 1;
        int maxZ = Mathf.CeilToInt(bounds.max.z * voxelsPerUnitValue) - 1;

        if (maxX < minX || maxY < minY || maxZ < minZ)
        {
            error = "Computed voxel bounds are invalid.";
            return false;
        }

        long sampleCells = (long)(maxX - minX + 1) * (maxY - minY + 1) * (maxZ - minZ + 1);
        if (sampleCells > 8_000_000)
        {
            error = $"Voxel sample region is too large ({sampleCells:N0} cells). Lower Voxels Per Unit.";
            return false;
        }

        float shellDistanceWorld = Mathf.Max(shellThicknessVoxelsValue / voxelsPerUnitValue, 0.0001f);
        float shellDistanceSqr = shellDistanceWorld * shellDistanceWorld;
        var temp = new GameObject("__VoxelStampTempCollider__")
        {
            hideFlags = HideFlags.HideAndDontSave
        };

        var collider = temp.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = false;
        Physics.SyncTransforms();

        var voxels = new List<VoxelStampVoxel>(Mathf.Min(maxOutputVoxels, (int)Mathf.Min(sampleCells, 200000)));
        bool hasAny = false;
        Vector3Int minFound = new(int.MaxValue, int.MaxValue, int.MaxValue);
        Vector3Int maxFound = new(int.MinValue, int.MinValue, int.MinValue);

        for (int z = minZ; z <= maxZ; z++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector3 sample = new(
                        (x + 0.5f) / voxelsPerUnitValue,
                        (y + 0.5f) / voxelsPerUnitValue,
                        (z + 0.5f) / voxelsPerUnitValue);

                    Vector3 closest = Physics.ClosestPoint(sample, collider, Vector3.zero, Quaternion.identity);
                    float distSqr = (closest - sample).sqrMagnitude;
                    bool nearSurface = distSqr <= shellDistanceSqr;
                    bool include = nearSurface || (includeInterior && IsPointInsideMesh(collider, bounds, sample, voxelsPerUnitValue));
                    if (!include)
                    {
                        continue;
                    }

                    var voxel = new VoxelStampVoxel
                    {
                        LocalPosition = new Vector3Int(x, y, z),
                        MaterialId = (byte)materialId
                    };

                    voxels.Add(voxel);
                    if (voxels.Count > maxOutputVoxels)
                    {
                        Object.DestroyImmediate(temp);
                        error = $"Output exceeded Max Output Voxels ({maxOutputVoxels}).";
                        return false;
                    }

                    if (!hasAny)
                    {
                        minFound = voxel.LocalPosition;
                        maxFound = voxel.LocalPosition;
                        hasAny = true;
                    }
                    else
                    {
                        minFound = Vector3Int.Min(minFound, voxel.LocalPosition);
                        maxFound = Vector3Int.Max(maxFound, voxel.LocalPosition);
                    }
                }
            }
        }

        Object.DestroyImmediate(temp);

        if (!hasAny)
        {
            error = "No voxels were generated. Increase Surface Thickness or Voxels Per Unit.";
            return false;
        }

        output = voxels.ToArray();
        minLocal = minFound;
        maxLocal = maxFound;
        return true;
    }

    private static bool IsPointInsideMesh(MeshCollider collider, Bounds bounds, Vector3 sample, float voxelsPerUnitValue)
    {
        // Ray parity test from outside bounds toward sample.
        float pad = Mathf.Max(2f / voxelsPerUnitValue, 0.01f);
        float startX = bounds.min.x - pad;
        float maxDist = (sample.x - startX) + (pad * 0.5f);
        if (maxDist <= 0f)
        {
            return false;
        }

        float eps = Mathf.Max(0.02f / voxelsPerUnitValue, 0.0005f);
        Vector3[] offsets =
        {
            Vector3.zero,
            new Vector3(0f, eps * 3f, eps * 2f),
            new Vector3(0f, -eps * 2f, eps * 3f)
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 origin = new(startX, sample.y + offsets[i].y, sample.z + offsets[i].z);
            int intersections = CountIntersections(collider, origin, maxDist, eps);
            if ((intersections & 1) == 1)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountIntersections(MeshCollider collider, Vector3 origin, float maxDist, float eps)
    {
        int count = 0;
        int safety = 128;
        float remaining = maxDist;
        Vector3 cursor = origin;
        while (remaining > 0f && safety-- > 0)
        {
            Ray ray = new(cursor, Vector3.right);
            if (!collider.Raycast(ray, out RaycastHit hit, remaining))
            {
                break;
            }

            count++;
            float advance = Mathf.Max(hit.distance + eps, eps);
            cursor += Vector3.right * advance;
            remaining -= advance;
        }

        return count;
    }

    private void TryAdoptSelectionMesh()
    {
        if (sourceMesh != null)
        {
            return;
        }

        Mesh fromSelection = ResolveMeshFromSelection(Selection.activeObject);
        if (fromSelection != null)
        {
            sourceMesh = fromSelection;
        }
    }

    private static Mesh ResolveMeshFromSelection(Object selected)
    {
        if (selected is Mesh mesh)
        {
            return mesh;
        }

        if (selected is GameObject go)
        {
            MeshFilter filter = go.GetComponentInChildren<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                return filter.sharedMesh;
            }

            SkinnedMeshRenderer skin = go.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin != null && skin.sharedMesh != null)
            {
                return skin.sharedMesh;
            }
        }

        return null;
    }
}
