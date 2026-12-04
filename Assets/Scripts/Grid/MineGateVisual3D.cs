using UnityEngine;

/// <summary>
/// Minimalist, rail-free 3D visual builder for the One-Way MineGate (cell '5'):
/// - Flush sand threshold inlay + coral stop line on the blocked (-Z) side.
/// - Two low-profile rounded wooden bollards hugging the grass banks with gentle one-way flipper tabs.
/// - Two bold, clean beveled mint-emerald road chevrons pointing along +Z (transform.forward).
/// Preserves root MineGate, RailTag, trigger BoxCollider, and child names "Barrier" / "Arrow".
/// </summary>
public class MineGateVisual3D : MonoBehaviour
{
    [SerializeField] private Transform barrierRoot;
    [SerializeField] private Transform arrowRoot;
    [SerializeField] private Renderer[] waveChevronRenderers = new Renderer[2];
    [SerializeField] private Transform leftArmPivot;
    [SerializeField] private Transform rightArmPivot;

    private MaterialPropertyBlock _mpb;
    private float _passFlashTimer;

    private const float PassFlashDuration = 0.45f;

    public Transform BarrierRoot => barrierRoot;
    public Transform ArrowRoot => arrowRoot;
    public int AnimatedChevronCount => waveChevronRenderers != null ? waveChevronRenderers.Length : 0;

    private void Awake()
    {
        EnsureStructure();
    }

    public void EnsureStructure(bool forceRebuild = false)
    {
        RemoveLegacyArrowBody();
        DisableRootAndRailTileVisuals();

        barrierRoot = EnsureDirectChild("Barrier");
        arrowRoot = EnsureDirectChild("Arrow");

        StripVisualOnlyComponents(barrierRoot);
        StripVisualOnlyComponents(arrowRoot);

        barrierRoot.localPosition = Vector3.zero;
        barrierRoot.localRotation = Quaternion.identity;
        barrierRoot.localScale = Vector3.one;

        arrowRoot.localPosition = Vector3.zero;
        arrowRoot.localRotation = Quaternion.identity;
        arrowRoot.localScale = Vector3.one;

        Transform archVisual = barrierRoot.Find("GateArchVisual");
        Transform arrowVisual = arrowRoot.Find("GateArrowVisual");

        if (!forceRebuild &&
            archVisual != null && archVisual.childCount > 0 &&
            arrowVisual != null && arrowVisual.childCount > 0 &&
            HasValidVisualAssets(archVisual) &&
            HasValidVisualAssets(arrowVisual) &&
            waveChevronRenderers != null && waveChevronRenderers.Length == 2 &&
            waveChevronRenderers[0] != null)
        {
            return;
        }

        if (archVisual == null)
            archVisual = CreateGroup(barrierRoot, "GateArchVisual");
        else
            ClearChildren(archVisual);

        if (arrowVisual == null)
            arrowVisual = CreateGroup(arrowRoot, "GateArrowVisual");
        else
            ClearChildren(arrowVisual);

        for (int i = arrowRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = arrowRoot.GetChild(i);
            if (child != arrowVisual)
                DestroyObjectSafe(child.gameObject);
        }

        BuildMinimalGateBarrier(archVisual);
        BuildRoadChevrons(arrowVisual);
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

    /// <summary>Triggers a subtle emerald pulse and flipper swing when a train passes through.</summary>
    public void PlayPassFeedback()
    {
        _passFlashTimer = PassFlashDuration;
    }

    private void Update()
    {
        if (!Application.isPlaying)
            return;

        if (_passFlashTimer > 0f)
            _passFlashTimer = Mathf.Max(0f, _passFlashTimer - Time.deltaTime);

        float passBoost = _passFlashTimer > 0f ? Mathf.Sin((_passFlashTimer / PassFlashDuration) * Mathf.PI) : 0f;

        if (waveChevronRenderers != null)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float phase = Time.time * 2.8f;
            for (int i = 0; i < waveChevronRenderers.Length; i++)
            {
                Renderer r = waveChevronRenderers[i];
                if (r == null) continue;

                float wave = 0.5f + 0.5f * Mathf.Sin(phase - i * 1.25f);
                float intensity = Mathf.Lerp(0.75f, 1.30f, wave) + passBoost * 1.10f;
                Color baseCol = Color.Lerp(TrackStructurePalette.GateMintBase, Color.white, passBoost * 0.22f);
                Color emCol = TrackStructurePalette.GateMintEmission * intensity;
                TrackStructurePalette.ApplyEmission(r, baseCol, emCol, _mpb);
            }
        }

        if (leftArmPivot != null)
        {
            float swing = passBoost * 18f;
            leftArmPivot.localRotation = Quaternion.Euler(0f, 26f + swing, 0f);
        }

        if (rightArmPivot != null)
        {
            float swing = passBoost * 18f;
            rightArmPivot.localRotation = Quaternion.Euler(0f, -26f - swing, 0f);
        }
    }

    private void RemoveLegacyArrowBody()
    {
        Transform legacy = transform.Find("ArrowBody");
        if (legacy != null)
            DestroyObjectSafe(legacy.gameObject);
    }

    private void DisableRootAndRailTileVisuals()
    {
        MeshRenderer rootMr = GetComponent<MeshRenderer>();
        if (rootMr != null) rootMr.enabled = false;

        Transform railTile = transform.Find("RailTile");
        if (railTile != null)
        {
            MeshRenderer[] mrs = railTile.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                if (mrs[i] != null) mrs[i].enabled = false;
            }
        }
    }

    private Transform EnsureDirectChild(string childName)
    {
        Transform existing = transform.Find(childName);
        if (existing != null)
            return existing;

        GameObject go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        return go.transform;
    }

    private static void StripVisualOnlyComponents(Transform target)
    {
        if (target == null) return;

        MeshRenderer directMr = target.GetComponent<MeshRenderer>();
        if (directMr != null) directMr.enabled = false;

        Collider[] cols = target.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null)
                DestroyObjectSafe(cols[i]);
        }
    }

    private void BuildMinimalGateBarrier(Transform parent)
    {
        Material roadShadeMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.RoadSandShade, 0f, 0.12f);
        Material woodDarkMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.CozyWoodDark, 0f, 0.22f);
        Material woodMidMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.CozyWoodMid, 0f, 0.24f);
        Material woodLightMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.CozyWoodLight, 0f, 0.28f);
        Material coralStopMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.GateCoralStop, 0f, 0.25f);

        // 1. Flush sand inlay pad + clean coral stop line on blocked (-Z) edge
        AddBox(parent, "ThresholdPad", new Vector3(0f, 0.001f, 0f), Quaternion.identity,
            new Vector3(0.82f, 0.010f, 0.66f), 0.06f, 0.003f, roadShadeMat);
        AddBox(parent, "BlockedStopLine", new Vector3(0f, 0.005f, -0.29f), Quaternion.identity,
            new Vector3(0.64f, 0.012f, 0.042f), 0.015f, 0.004f, coralStopMat);

        // 2. Two low-profile rounded wooden side bollards hugging the grass banks (flush with 0.20f bank top)
        float[] sideSigns = { -1f, 1f };
        for (int s = 0; s < sideSigns.Length; s++)
        {
            float sx = sideSigns[s];
            string sideTag = sx < 0f ? "L" : "R";

            AddBox(parent, $"SideBollard_{sideTag}", new Vector3(sx * 0.42f, 0.10f, 0f), Quaternion.identity,
                new Vector3(0.13f, 0.20f, 0.22f), 0.035f, 0.010f, woodMidMat);
            AddBox(parent, $"BollardCap_{sideTag}", new Vector3(sx * 0.42f, 0.205f, 0f), Quaternion.identity,
                new Vector3(0.145f, 0.036f, 0.235f), 0.04f, 0.010f, woodLightMat);
        }

        // 3. Two neat small one-way wooden flipper tabs
        leftArmPivot = CreateGroup(parent, "LeftArmPivot");
        leftArmPivot.localPosition = new Vector3(-0.35f, 0.10f, 0.02f);
        leftArmPivot.localRotation = Quaternion.Euler(0f, 26f, 0f);
        AddBox(leftArmPivot, "LeftFlipperTab", new Vector3(0.032f, 0f, 0.075f), Quaternion.identity,
            new Vector3(0.042f, 0.075f, 0.15f), 0.012f, 0.005f, woodDarkMat);

        rightArmPivot = CreateGroup(parent, "RightArmPivot");
        rightArmPivot.localPosition = new Vector3(0.35f, 0.10f, 0.02f);
        rightArmPivot.localRotation = Quaternion.Euler(0f, -26f, 0f);
        AddBox(rightArmPivot, "RightFlipperTab", new Vector3(-0.032f, 0f, 0.075f), Quaternion.identity,
            new Vector3(0.042f, 0.075f, 0.15f), 0.012f, 0.005f, woodDarkMat);
    }

    private void BuildRoadChevrons(Transform parent)
    {
        Material woodDarkMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.CozyWoodDark, 0f, 0.22f);
        Material mintMat = TrackStructurePalette.GetMaterial(
            TrackStructurePalette.GateMintBase,
            0f,
            0.45f,
            TrackStructurePalette.GateMintEmission);

        Mesh chevronMesh = TrackStructureMeshLibrary.GetBeveledChevronMesh(0.38f, 0.20f, 0.018f, 0.095f);
        Mesh borderMesh = TrackStructureMeshLibrary.GetBeveledChevronMesh(0.42f, 0.23f, 0.010f, 0.110f);

        waveChevronRenderers = new Renderer[2];

        CreateMeshPart(parent, "ChevronBorder_Rear", borderMesh,
            new Vector3(0f, 0.009f, -0.10f), Quaternion.identity, woodDarkMat);
        waveChevronRenderers[0] = CreateMeshPart(parent, "Chevron_Rear", chevronMesh,
            new Vector3(0f, 0.015f, -0.10f), Quaternion.identity, mintMat);

        CreateMeshPart(parent, "ChevronBorder_Front", borderMesh,
            new Vector3(0f, 0.009f, 0.15f), Quaternion.identity, woodDarkMat);
        waveChevronRenderers[1] = CreateMeshPart(parent, "Chevron_Front", chevronMesh,
            new Vector3(0f, 0.015f, 0.15f), Quaternion.identity, mintMat);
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

    private static Renderer CreateMeshPart(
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
        return mr;
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
            DestroyObjectSafe(parent.GetChild(i).gameObject);
    }

    private static void DestroyObjectSafe(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying)
            Destroy(obj);
        else
            DestroyImmediate(obj);
    }
}
