using UnityEditor;
using UnityEngine;
using GiantGrey.TileWorldCreator;

public class TWCPathSetup : Editor
{
    [MenuItem("Tools/Mineral Train/Legacy/Prototype/2. Lưu Bố Cục & Mở Lớp Vẽ Đường Mòn")]
    public static void SetupPathDrawing()
    {
        // 1. Save Camera settings
        var cam = Camera.main;
        if (cam == null) cam = GameObject.Find("Main Camera")?.GetComponent<Camera>();
        
        if (cam != null)
        {
            EditorPrefs.SetFloat("TWP_Cam_X", cam.transform.position.x);
            EditorPrefs.SetFloat("TWP_Cam_Y", cam.transform.position.y);
            EditorPrefs.SetFloat("TWP_Cam_Z", cam.transform.position.z);
            EditorPrefs.SetFloat("TWP_Cam_RotX", cam.transform.eulerAngles.x);
            EditorPrefs.SetFloat("TWP_Cam_RotY", cam.transform.eulerAngles.y);
            EditorPrefs.SetFloat("TWP_Cam_RotZ", cam.transform.eulerAngles.z);
            EditorPrefs.SetFloat("TWP_Cam_Size", cam.orthographicSize);
            
            // CREATE CAMERA SAFE ZONE GIZMO
            var root = GameObject.Find("TileWorldPrototypeRoot");
            if (root == null) root = new GameObject("TileWorldPrototypeRoot");
            
            var safeZone = GameObject.Find("CameraSafeZone");
            if (safeZone != null) DestroyImmediate(safeZone);
            safeZone = new GameObject("CameraSafeZone");
            safeZone.transform.SetParent(root.transform);
            
            // CameraSafeZoneGizmo lives in Assets/Scripts/ (NOT Editor), 
            // so it can be added as a component to a scene GameObject.
            safeZone.AddComponent<CameraSafeZoneGizmo>();
        }

        // 2. Add 'Rails' Blueprint Layer to config & AUTO-SELECT it for painting
        string configPath = "Assets/TileWorldPrototype/Config/Level1TileWorldConfiguration.asset";
        var config = AssetDatabase.LoadAssetAtPath<GiantGrey.TileWorldCreator.Configuration>(configPath);
        if (config != null)
        {
            BlueprintLayer railsLayer = null;
            foreach (var folder in config.blueprintLayerFolders)
            {
                foreach (var layer in folder.blueprintLayers)
                {
                    if (layer.layerName == "Rails") railsLayer = layer;
                }
            }

            if (railsLayer == null && config.blueprintLayerFolders.Count > 0)
            {
                railsLayer = ScriptableObject.CreateInstance<BlueprintLayer>();
                railsLayer.name = "Rails";
                railsLayer.layerName = "Rails";
                railsLayer.guid = System.Guid.NewGuid().ToString();
                
                var field = typeof(BlueprintLayer).GetField("configuration", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null) field.SetValue(railsLayer, config);
                
                AssetDatabase.AddObjectToAsset(railsLayer, config);
                config.blueprintLayerFolders[0].blueprintLayers.Add(railsLayer);
            }
            
            if (railsLayer != null)
            {
                railsLayer.layerColor = new Color(1f, 0.4f, 0f, 1f); // Orange (dễ nhìn, không chói mắt)
                railsLayer.defaultLayerHeight = 1.05f;
                
                // ★ AUTO-SELECT Rails as the active paint layer ★
                // This is the KEY fix — without this, user has to manually
                // click on "Rails" button in Inspector before they can draw.
                config.selectedPaintLayerGuid = railsLayer.guid;
                config.paintLayer = railsLayer;
                
                EditorUtility.SetDirty(railsLayer);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            
            // Also select the TileWorldCreatorManager in Inspector
            // so the TWC paint overlay becomes active
            var mgrObj = GameObject.Find("TileWorldCreatorManager");
            if (mgrObj != null) Selection.activeGameObject = mgrObj;
        }

        EditorUtility.DisplayDialog("Thành công!", 
            "✅ Đã bật cọ vẽ đường ray (màu CAM) trên mặt cát.\n\n" +
            "✅ Đã tạo Khung Xanh Lá (Gizmo) giới hạn vùng Camera.\n\n" +
            "👉 Hãy ĐẢM BẢO nút 'Gizmos' trong Scene View đang BẬT.\n" +
            "👉 Bây giờ hãy KÉO CHUỘT trên mặt cát để vẽ đường ray!", "OK");
    }
}
