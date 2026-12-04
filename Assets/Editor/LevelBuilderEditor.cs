using UnityEngine;
using UnityEditor;

public class LevelBuilderEditor : EditorWindow
{
    private LevelData selectedLevelData;
    private LevelBuilderSettings settings;
    private LevelRuntimeReferences refs;

    [MenuItem("Tools/Mineral Train/Level Design/3. Build Preview from Data")]
    public static void ShowWindow()
    {
        GetWindow<LevelBuilderEditor>("Level Builder");
    }

    private void OnEnable()
    {
        string path = "Assets/Scripts/LevelBuilderSettings.asset";
        settings = AssetDatabase.LoadAssetAtPath<LevelBuilderSettings>(path);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<LevelBuilderSettings>();
            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
        }

        refs = AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>("Assets/Scripts/LevelRuntimeReferences.asset");
    }

    private void OnGUI()
    {
        if (settings == null) OnEnable();

        GUILayout.Space(10);
        GUILayout.Label("CÔNG CỤ XÂY DỰNG MÊ CUNG TỪ DATA", EditorStyles.boldLabel);
        
        selectedLevelData = (LevelData)EditorGUILayout.ObjectField("Level Data Asset:", selectedLevelData, typeof(LevelData), false);

        if (refs == null)
        {
            EditorGUILayout.HelpBox("Cần tạo và gán Assets/Scripts/LevelRuntimeReferences.asset", MessageType.Warning);
            refs = (LevelRuntimeReferences)EditorGUILayout.ObjectField("Runtime References:", refs, typeof(LevelRuntimeReferences), false);
        }

        EditorGUI.BeginChangeCheck(); 

        EditorGUILayout.Space();
        GUILayout.Label("Cần chỉnh độ cao 3D (Khắc phục lỗi lơ lửng/chìm):", EditorStyles.boldLabel);
        settings.railHeightOffset = EditorGUILayout.Slider("Chiều cao mặt cắt (Y)", settings.railHeightOffset, 0f, 0.6f);
        
        EditorGUILayout.Space();
        GUILayout.Label("Cần chỉnh chi tiết Trạm nhận hàng:", EditorStyles.boldLabel);
        settings.unloadStationOffset = EditorGUILayout.Slider("Độ cao Hộp xám", settings.unloadStationOffset, -0.5f, 0.5f);
        settings.dockHeightOffset = EditorGUILayout.Slider("Độ cao Cầu gỗ", settings.dockHeightOffset, -0.5f, 0.5f);

        if (EditorGUI.EndChangeCheck())
        {
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        GUILayout.Space(20);
        if (GUILayout.Button("XÓA & XÂY DỰNG LẠI LEVEL 3D", GUILayout.Height(40)))
        {
            if (selectedLevelData != null && refs != null)
            {
                BuildLevelFromData(selectedLevelData);
            }
            else
            {
                EditorUtility.DisplayDialog("Lỗi", "Vui lòng chọn Level Data và đảm bảo có Runtime References!", "OK");
            }
        }
    }

    private bool BuildLevelFromData(LevelData data)
    {
        if (string.IsNullOrEmpty(data.mazeDataString)) return false;

        string[] rows = data.mazeDataString.Split(new char[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (LevelDataValidation.Validate(data).Count > 0) return false;

        // Cleanup old
        

        var lts = AssetDatabase.LoadAssetAtPath<LayeredTerrainSettings>("Assets/Settings/LayeredTerrainSettings.asset");
        if (lts == null)
        {
            Debug.LogError("Không tìm thấy LayeredTerrainSettings.asset tại Assets/Settings/. Hủy Build.");
            return false;
        }

        if (lts.baseTopMaterial == null || lts.baseSideMaterial == null || lts.raisedTopMaterial == null || lts.raisedSideMaterial == null)
        {
            Debug.LogError("LayeredTerrainSettings bị thiếu Material. Hủy Build.");
            return false;
        }

        // Build using shared utility
        GameObject root = LevelGridUtility.BuildLevel(
            data, 
            refs, 
            settings.railHeightOffset, 
            settings.unloadStationOffset, 
            settings.dockHeightOffset, 
            TerrainMode.Layered,
            null,
            null,
            null,
            null,
            lts, null,
            prefab => (GameObject)PrefabUtility.InstantiatePrefab(prefab)
        );

        if (root != null)
        {
            EditorUtility.SetDirty(root);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            return true;
        }
        return false;
    }
}
