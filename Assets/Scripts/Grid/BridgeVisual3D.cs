using UnityEngine;

/// <summary>
/// Clean, rail-free 2-tier wooden-and-stone Bridge visual (cell '3'):
/// - Lower tier (local X): shaded tunnel roadbed + twin cut-stone arch portals with coping & keystones,
///   sized so loaded underpass wagons pass underneath without clipping minerals through the deck.
/// - Upper tier (local Z): alternating golden-oak planks over a dark-oak under-deck (top y = 0.748f),
///   symmetrical stepped wooden approach ramps (+Z/-Z), and dark-oak guardrails & capped posts.
/// Contains zero solid colliders and zero rails/sleepers.
/// </summary>
public class BridgeVisual3D : MonoBehaviour
{
    [SerializeField] private Transform visualRoot;

    public Transform VisualRoot => visualRoot;

    private void Awake()
    {
        EnsureStructure();
    }

    public void EnsureStructure(bool forceRebuild = false)
    {
        DisableLegacyPlaceholders();

        if (!forceRebuild && visualRoot != null && visualRoot.childCount > 0 && HasValidVisualAssets(visualRoot))
            return;

        if (visualRoot == null)
        {
            Transform existing = transform.Find("BridgeVisual");
            if (existing == null)
            {
                GameObject go = new GameObject("BridgeVisual");
                go.transform.SetParent(transform, false);
                existing = go.transform;
            }
            visualRoot = existing;
        }

        visualRoot.localPosition = Vector3.zero;
        visualRoot.localRotation = Quaternion.identity;
        visualRoot.localScale = Vector3.one;

        ClearChildren(visualRoot);
        BuildStructure();
    }

    private static bool HasValidVisualAssets(Transform root)
    {
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        if (filters == null || filters.Length == 0)
            return false;
        for (int i = 0; i < filters.Length; i++)
        {
            if (filters[i] == null || filters[i].sharedMesh == null)
                return false;
        }

        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers == null || renderers.Length == 0)
            return false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || renderers[i].sharedMaterial == null)
                return false;
        }

        return true;
    }

    private void DisableLegacyPlaceholders()
    {
        MeshRenderer rootMr = GetComponent<MeshRenderer>();
        if (rootMr != null) rootMr.enabled = false;

        Collider rootCol = GetComponent<Collider>();
        if (rootCol != null) rootCol.enabled = false;

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null || child.name == "BridgeVisual")
                continue;

            MeshRenderer[] renderers = child.GetComponentsInChildren<MeshRenderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] != null) renderers[r].enabled = false;
            }

            Collider[] colliders = child.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < colliders.Length; c++)
            {
                if (colliders[c] != null) colliders[c].enabled = false;
            }
        }
    }

    private void BuildStructure()
    {
        Material tunnelShadowMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.TunnelShadow, 0f, 0.10f);
        Material stoneMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.BridgeStone, 0f, 0.18f);
        Material stoneCapMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.BridgeStoneCap, 0f, 0.22f);

        Material woodDarkMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.CozyWoodDark, 0f, 0.22f);
        Material woodMidMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.CozyWoodMid, 0f, 0.24f);
        Material woodLightMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.CozyWoodLight, 0f, 0.28f);
        Material plankAMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.BridgePlankA, 0f, 0.24f);
        Material plankBMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.BridgePlankB, 0f, 0.24f);

        // 1. Underpass Shaded Roadbed (along local X)
        Transform underpassGroup = CreateGroup(visualRoot, "UnderpassRoad");
        AddBox(underpassGroup, "TunnelShadowBed", new Vector3(0f, -0.004f, 0f), Quaternion.identity,
            new Vector3(1.00f, 0.012f, 0.68f), 0.04f, 0.004f, tunnelShadowMat);

        // 2. Twin Cut-Stone Tunnel Arch Portals (facing +X and -X)
        Transform portalsGroup = CreateGroup(visualRoot, "StoneArchPortals");
        Mesh archMesh = TrackStructureMeshLibrary.GetArchPortalMesh(0.94f, 0.725f, 0.14f, 0.62f, 0.645f, 10);

        float[] sideSigns = { -1f, 1f };
        for (int s = 0; s < sideSigns.Length; s++)
        {
            float sx = sideSigns[s];
            string sideLabel = sx < 0f ? "W" : "E";

            CreateMeshPart(portalsGroup, $"ArchPortal_{sideLabel}", archMesh,
                new Vector3(sx * 0.43f, -0.01f, 0f), Quaternion.Euler(0f, 90f, 0f), stoneMat);
            AddBox(portalsGroup, $"ArchCoping_{sideLabel}", new Vector3(sx * 0.43f, 0.720f, 0f), Quaternion.identity,
                new Vector3(0.165f, 0.032f, 0.96f), 0.025f, 0.008f, stoneCapMat);
            AddBox(portalsGroup, $"ArchKeystone_{sideLabel}", new Vector3(sx * 0.50f, 0.685f, 0f), Quaternion.identity,
                new Vector3(0.045f, 0.075f, 0.10f), 0.012f, 0.006f, stoneCapMat);
        }

        // 3. Elevated Wooden-Plank Overpass Deck (along local Z, top at y = 0.748f)
        Transform deckGroup = CreateGroup(visualRoot, "OverpassDeck");
        AddBox(deckGroup, "UnderDeckOak", new Vector3(0f, 0.712f, 0f), Quaternion.identity,
            new Vector3(0.80f, 0.036f, 0.84f), 0.04f, 0.010f, woodDarkMat);

        for (int i = 0; i < 5; i++)
        {
            float pz = -0.34f + i * 0.17f;
            Material plankMat = (i % 2 == 0) ? plankAMat : plankBMat;
            AddBox(deckGroup, $"DeckPlank_{i}", new Vector3(0f, 0.735f, pz), Quaternion.identity,
                new Vector3(0.74f, 0.026f, 0.148f), 0.022f, 0.007f, plankMat);
        }

        // 4. Symmetrical Sloped Wooden Ramps with Stepped Treads (+Z and -Z)
        Transform rampsGroup = CreateGroup(visualRoot, "ApproachRamps");
        Mesh rampDeckMesh = TrackStructureMeshLibrary.GetTaperedRampDeckMesh(0.72f, 0.44f, 0.742f, 0.006f, 0.042f);
        Mesh rampTrimMesh = TrackStructureMeshLibrary.GetTaperedRampDeckMesh(0.80f, 0.44f, 0.728f, 0.002f, 0.038f);
        float[] treadTs = { 0.22f, 0.50f, 0.76f };

        for (int endIdx = 0; endIdx < 2; endIdx++)
        {
            float zSign = endIdx == 0 ? 1f : -1f;
            Quaternion rampRot = endIdx == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            string endLabel = endIdx == 0 ? "N" : "S";

            CreateMeshPart(rampsGroup, $"RampOakTrim_{endLabel}", rampTrimMesh,
                new Vector3(0f, 0f, zSign * 0.38f), rampRot, woodDarkMat);
            CreateMeshPart(rampsGroup, $"RampWoodDeck_{endLabel}", rampDeckMesh,
                new Vector3(0f, 0f, zSign * 0.38f), rampRot, plankAMat);

            for (int tIdx = 0; tIdx < treadTs.Length; tIdx++)
            {
                float t = treadTs[tIdx];
                float zSlope = zSign * (0.38f + 0.44f * t);
                float ySlope = Mathf.Lerp(0.742f, 0.006f, t) + 0.008f;
                AddBox(rampsGroup, $"RampTread_{endLabel}_{tIdx}", new Vector3(0f, ySlope, zSlope), Quaternion.identity,
                    new Vector3(0.70f, 0.018f, 0.042f), 0.010f, 0.004f, plankBMat);
            }
        }

        // 5. Bold Dark-Oak Side Guardrails & Capped Posts
        Transform guardGroup = CreateGroup(visualRoot, "SideGuardrails");
        float[] postZs = { -0.38f, 0f, 0.38f };
        for (int sideIdx = 0; sideIdx < sideSigns.Length; sideIdx++)
        {
            float sx = sideSigns[sideIdx];
            float railX = sx * 0.385f;
            string sideTag = sx < 0f ? "L" : "R";

            AddBox(guardGroup, $"TopGuardrail_{sideTag}", new Vector3(railX, 0.802f, 0f), Quaternion.identity,
                new Vector3(0.068f, 0.058f, 0.88f), 0.018f, 0.008f, woodDarkMat);

            for (int p = 0; p < postZs.Length; p++)
            {
                float pz = postZs[p];
                AddBox(guardGroup, $"BridgePost_{sideTag}_{p}", new Vector3(railX, 0.788f, pz), Quaternion.identity,
                    new Vector3(0.090f, 0.115f, 0.090f), 0.022f, 0.008f, woodMidMat);
                AddBox(guardGroup, $"BridgePostCap_{sideTag}_{p}", new Vector3(railX, 0.848f, pz), Quaternion.identity,
                    new Vector3(0.102f, 0.028f, 0.102f), 0.024f, 0.008f, woodLightMat);
            }
        }
    }

    private static Transform CreateGroup(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void AddBox(
        Transform parent,
        string name,
        Vector3 localPos,
        Quaternion localRot,
        Vector3 size,
        float radiusXZ,
        float bevelY,
        Material mat)
    {
        Mesh mesh = DockVisualMeshLibrary.GetRoundedBeveledBox(size.x, size.y, size.z, radiusXZ, bevelY);
        CreateMeshPart(parent, name, mesh, localPos, localRot, mat);
    }

    private static void CreateMeshPart(
        Transform parent,
        string name,
        Mesh mesh,
        Vector3 localPos,
        Quaternion localRot,
        Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            GameObject child = parent.GetChild(i).gameObject;
            if (Application.isPlaying)
                Destroy(child);
            else
                DestroyImmediate(child);
        }
    }
}
