using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public class SetupLayers
{
    static SetupLayers()
    {
        CreateLayer("Overpass");
        CreateLayer("Underpass");

        // Tắt va chạm giữa Overpass (trên cầu) và Underpass (dưới cầu)
        int overpassLayer = LayerMask.NameToLayer("Overpass");
        int underpassLayer = LayerMask.NameToLayer("Underpass");
        
        if (overpassLayer != -1 && underpassLayer != -1)
        {
            Physics.IgnoreLayerCollision(overpassLayer, underpassLayer, true);
        }
    }

    static void CreateLayer(string layerName)
    {
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        
        for (int i = 8; i < layers.arraySize; i++)
        {
            SerializedProperty layerSP = layers.GetArrayElementAtIndex(i);
            if (layerSP.stringValue == layerName) return; // Đã tồn tại
            
            if (string.IsNullOrEmpty(layerSP.stringValue))
            {
                layerSP.stringValue = layerName;
                tagManager.ApplyModifiedProperties();
                return;
            }
        }
    }
}
