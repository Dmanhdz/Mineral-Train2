using UnityEditor;
using UnityEngine;

public static class BridgePrefabFactory
{
    public const string PrefabPath = "Assets/Prefabs/BridgeTile.prefab";

    [MenuItem("MineralTrain/Rebuild Bridge & MineGate Prefabs")]
    public static void RebuildAllPrefabs()
    {
        RebuildPrefab();
        MineGatePrefabFactory.CreatePrefab();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BridgePrefabFactory] Rebuilt BridgeTile.prefab and MineGatePrefab.prefab.");
    }

    public static void RebuildPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null)
        {
            root = new GameObject("BridgeTile");
        }

        try
        {
            if (root.GetComponent<RailTag>() == null)
                root.AddComponent<RailTag>();
            if (root.GetComponent<BridgeTag>() == null)
                root.AddComponent<BridgeTag>();

            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = root.transform.GetChild(i);
                if (child.name == "Cube" || child.name == "BridgeVisual")
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            BridgeVisual3D visual = root.GetComponent<BridgeVisual3D>();
            if (visual == null)
                visual = root.AddComponent<BridgeVisual3D>();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}

