using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SuburbiaModelPreviewTools
{
    private const string DefaultModelPath = "Assets/Models/model.obj";
    private const string FallbackModel2Path = "Assets/Models/model2.obj";
    private const string FallbackModel3Path = "Assets/Models/model3.obj";

    [MenuItem("Tools/Suburbia/Place Default Model Preview")]
    public static void PlaceDefaultModelPreview()
    {
        GameObject sourcePrefab = LoadModelPrefab(DefaultModelPath)
            ?? LoadModelPrefab(FallbackModel2Path)
            ?? LoadModelPrefab(FallbackModel3Path);

        if (sourcePrefab == null)
        {
            EditorUtility.DisplayDialog(
                "Place Model Preview",
                "Could not load a model prefab from Assets/Models/model.obj (or model2/model3).",
                "OK");
            return;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(sourcePrefab) as GameObject;
        if (instance == null)
        {
            instance = Object.Instantiate(sourcePrefab);
        }

        instance.name = "ModelPreview";
        instance.transform.position = new Vector3(6f, 2f, 14f);
        instance.transform.rotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one * 2f;

        EnsurePreviewPhysics(instance);

        Selection.activeGameObject = instance;
        EditorGUIUtility.PingObject(instance);
        EditorSceneManager.MarkSceneDirty(instance.scene);

        Debug.Log("[SuburbiaModelPreviewTools] Placed ModelPreview at (6,2,14), scale (2,2,2).");
    }

    [MenuItem("Tools/Suburbia/Place Default Model Preview", true)]
    private static bool ValidatePlaceDefaultModelPreview()
    {
        return LoadModelPrefab(DefaultModelPath) != null
               || LoadModelPrefab(FallbackModel2Path) != null
               || LoadModelPrefab(FallbackModel3Path) != null;
    }

    private static GameObject LoadModelPrefab(string path)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static void EnsurePreviewPhysics(GameObject root)
    {
        if (root.GetComponentInChildren<Collider>() == null)
        {
            root.AddComponent<BoxCollider>();
        }

        Rigidbody rb = root.GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = root.AddComponent<Rigidbody>();
        }

        // Keep the preview visible/stable by default; user can toggle gravity in Inspector.
        rb.useGravity = false;
        rb.isKinematic = true;
    }
}

