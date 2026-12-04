using UnityEngine;
using UnityEditor;

public class Level3DArchitect : EditorWindow
{
    private LevelData currentData;
    private LevelRuntimeReferences refs;
    private float railHeightOffset = 0.03f;

    public static void ShowWindow()
    {
        GetWindow<Level3DArchitect>("3D Architect");
    }

    private void OnEnable()
    {
        refs = AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>("Assets/Scripts/LevelRuntimeReferences.asset");
    }

    private void OnGUI()
    {
        GUILayout.Label("=== XEM TRƯỚC BẢN ĐỒ 3D ===", EditorStyles.boldLabel);
        currentData = (LevelData)EditorGUILayout.ObjectField("Level Data Asset", currentData, typeof(LevelData), false);
        
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("LOAD PREVIEW", GUILayout.Height(30))) LoadPreview();
        if (GUILayout.Button("CLEAR PREVIEW", GUILayout.Height(30))) ClearScene();
        GUILayout.EndHorizontal();
    }

    private void LoadPreview()
    {
        if (currentData == null) { EditorUtility.DisplayDialog("Lỗi", "Chưa gán LevelData", "OK"); return; }
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Gameplay")
        {
            EditorUtility.DisplayDialog("Lỗi", "Không được preview trong Gameplay.unity! Hãy mở Create levels.unity.", "OK");
            return;
        }
        
        // Schema validation only for preview
        var errors = LevelDataValidation.ValidateSchema(currentData);
        if (errors.Count > 0)
        {
            Debug.LogError("Schema validation failed: " + string.Join(", ", errors));
            return;
        }
        
        ClearScene();
        GameObject root = LevelGridUtility.BuildLevel(currentData, refs, railHeightOffset, 0.03f, 0f, TerrainMode.Legacy, null, null, null, null, null, null, (p) => (GameObject)PrefabUtility.InstantiatePrefab(p));
        // GeneratedLevelMarker is already added by BuildLevel, do NOT add again
        if (root != null) root.SetActive(true);
    }

    private void ClearScene()
    {
        var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (var root in roots)
        {
            if (root.GetComponent<GeneratedLevelMarker>() != null || root.name.StartsWith("GeneratedLevel")) Object.DestroyImmediate(root);
        }
    }
}
