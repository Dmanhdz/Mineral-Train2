using UnityEngine;
using UnityEditor;

public static class MineGatePrefabFactory
{
    public const string PrefabPath = "Assets/Prefabs/MineGatePrefab.prefab";

    public static void EnsurePrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        bool needsRepair = false;

        if (existing != null)
        {
            MineGate mg = existing.GetComponent<MineGate>();
            RailTag rt = existing.GetComponent<RailTag>();
            BoxCollider bc = existing.GetComponent<BoxCollider>();
            MineGateVisual3D visual = existing.GetComponent<MineGateVisual3D>();

            if (mg == null || rt == null || bc == null || !bc.isTrigger || visual == null)
                needsRepair = true;

            Transform barrier = existing.transform.Find("Barrier");
            if (barrier == null) needsRepair = true;
            else if (barrier.GetComponentsInChildren<Collider>(true).Length > 0) needsRepair = true;

            Transform arrow = existing.transform.Find("Arrow");
            if (arrow == null) needsRepair = true;
            else if (arrow.GetComponentsInChildren<Collider>(true).Length > 0) needsRepair = true;

            if (existing.transform.Find("ArrowBody") != null) needsRepair = true;

            if (!needsRepair) return;
            Debug.LogWarning("MineGatePrefab needs visual/structural upgrade. Rebuilding...");
        }

        CreatePrefab();
    }

    public static void CreatePrefab()
    {
        GameObject root = new GameObject("MineGatePrefab_Temp");

        if (root.GetComponent<RailTag>() == null) root.AddComponent<RailTag>();
        BoxCollider box = root.GetComponent<BoxCollider>();
        if (box == null) box = root.AddComponent<BoxCollider>();
        box.size = new Vector3(0.5f, 0.1f, 0.5f);
        box.center = Vector3.zero;
        box.isTrigger = true;

        if (root.GetComponent<MineGate>() == null)
            root.AddComponent<MineGate>();

        GameObject railPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/RailTile.prefab");
        if (railPrefab != null)
        {
            GameObject rail = (GameObject)PrefabUtility.InstantiatePrefab(railPrefab);
            rail.name = "RailTile";
            rail.transform.SetParent(root.transform, false);
            rail.transform.localPosition = Vector3.zero;
            if (rail.GetComponent<Collider>() != null) Object.DestroyImmediate(rail.GetComponent<Collider>());
            if (rail.GetComponent<RailTag>() != null) Object.DestroyImmediate(rail.GetComponent<RailTag>());
            MeshRenderer railMr = rail.GetComponent<MeshRenderer>();
            if (railMr != null) railMr.enabled = false;
        }

        GameObject barrier = new GameObject("Barrier");
        barrier.transform.SetParent(root.transform, false);

        GameObject arrow = new GameObject("Arrow");
        arrow.transform.SetParent(root.transform, false);

        if (root.GetComponent<MineGateVisual3D>() == null)
            root.AddComponent<MineGateVisual3D>();

        AssetDatabase.SaveAssets();
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
    }
}
