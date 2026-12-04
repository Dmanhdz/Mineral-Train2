using UnityEngine;

public class CargoTrayVisual : MonoBehaviour
{
    [SerializeField] private Transform bobPivot;
    [SerializeField] private Transform orientationRoot;
    [SerializeField] private Renderer[] hullRenderers;
    [SerializeField] private Renderer[] tintRenderers;
    [SerializeField] private Renderer[] rimRenderers;
    [SerializeField] private Renderer[] shadeRenderers;
    [SerializeField] private Transform cargoLanding;
    [SerializeField] private Transform[] slotLandings = new Transform[10];
    [SerializeField] private GameObject[] landedOres = new GameObject[10];
    [SerializeField] private MeshFilter[] landedOreFilters = new MeshFilter[10];
    [SerializeField] private MeshRenderer[] landedOreRenderers = new MeshRenderer[10];
    [SerializeField] private GameObject placeholderVisual;

    private MaterialPropertyBlock _mpb;
    private MineralType _mineralType = MineralType.Gold;
    private bool _hasMineralType;
    private readonly bool[] _slotVisible = new bool[10];
    private bool _initialized;

    public const int SlotCapacity = 10;

    public Transform BobPivot => bobPivot != null ? bobPivot : transform;
    public Renderer[] HullRenderers => hullRenderers;
    public int SlotCount => slotLandings != null ? slotLandings.Length : 0;

    private void Awake()
    {
        EnsureStructure();
    }

    public void EnsureStructure()
    {
        if (_initialized && bobPivot != null && orientationRoot != null && hullRenderers != null && hullRenderers.Length > 0)
            return;

        Transform existingVisual = transform.Find("Visual");
        if (existingVisual != null && existingVisual != bobPivot)
            placeholderVisual = existingVisual.gameObject;

        if (placeholderVisual != null)
        {
            MeshRenderer[] placeholderRenderers = placeholderVisual.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < placeholderRenderers.Length; i++)
            {
                if (placeholderRenderers[i] != null)
                    placeholderRenderers[i].enabled = false;
            }
        }

        if (bobPivot == null)
        {
            Transform found = transform.Find("BobPivot");
            if (found == null)
            {
                GameObject go = new GameObject("BobPivot");
                go.transform.SetParent(transform, false);
                found = go.transform;
            }
            bobPivot = found;
        }
        bobPivot.localPosition = Vector3.zero;
        bobPivot.localRotation = Quaternion.identity;
        bobPivot.localScale = Vector3.one;

        if (orientationRoot == null)
        {
            Transform found = bobPivot.Find("TrayOrientation");
            if (found == null)
            {
                GameObject go = new GameObject("TrayOrientation");
                go.transform.SetParent(bobPivot, false);
                found = go.transform;
            }
            orientationRoot = found;
        }
        orientationRoot.localPosition = Vector3.zero;
        orientationRoot.localScale = Vector3.one;

        bool needsBuild = hullRenderers == null || hullRenderers.Length == 0 ||
                          tintRenderers == null || tintRenderers.Length == 0 ||
                          slotLandings == null || slotLandings.Length < SlotCapacity ||
                          slotLandings[0] == null;

        if (needsBuild)
            BuildHierarchy();

        HideAllLandedSlotsImmediate();
        if (_hasMineralType)
            ApplyMineralVisuals(_mineralType);

        _initialized = true;
    }

    public void SetMineralType(MineralType type)
    {
        _mineralType = type;
        _hasMineralType = true;
        EnsureStructure();
        ApplyMineralVisuals(type);
    }

    public void SetAwayFromRailDirection(Vector3 worldAwayDir)
    {
        EnsureStructure();
        worldAwayDir.y = 0f;
        if (worldAwayDir.sqrMagnitude < 0.0001f || orientationRoot == null)
            return;

        Quaternion worldLook = Quaternion.LookRotation(worldAwayDir.normalized, Vector3.up);
        orientationRoot.localRotation = Quaternion.Inverse(transform.rotation) * worldLook;
    }

    public Transform GetSlotLandingTransform(int slotIndex)
    {
        EnsureStructure();
        if (slotLandings != null && slotIndex >= 0 && slotIndex < slotLandings.Length && slotLandings[slotIndex] != null)
            return slotLandings[slotIndex];
        return cargoLanding != null ? cargoLanding : BobPivot;
    }

    public Vector3 GetSlotLandingWorldPosition(int slotIndex)
    {
        Transform t = GetSlotLandingTransform(slotIndex);
        return t != null ? t.position : transform.position;
    }

    public Quaternion GetSlotLandingWorldRotation(int slotIndex)
    {
        if (landedOres != null && slotIndex >= 0 && slotIndex < landedOres.Length && landedOres[slotIndex] != null)
            return landedOres[slotIndex].transform.rotation;
        return orientationRoot != null ? orientationRoot.rotation : transform.rotation;
    }

    public float GetLandedOreScale()
    {
        return 0.185f;
    }

    public void SetLandedSlot(int slotIndex, bool visible)
    {
        EnsureStructure();
        if (slotIndex < 0 || slotIndex >= SlotCapacity)
            return;

        _slotVisible[slotIndex] = visible;
        if (landedOres != null && slotIndex < landedOres.Length && landedOres[slotIndex] != null)
            landedOres[slotIndex].SetActive(visible);
    }

    public bool IsSlotLanded(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slotVisible.Length) return false;
        return _slotVisible[slotIndex];
    }

    public void SyncLandedCount(int count)
    {
        EnsureStructure();
        int clamped = Mathf.Clamp(count, 0, SlotCapacity);
        for (int i = 0; i < SlotCapacity; i++)
            SetLandedSlot(i, i < clamped);
    }

    public void SetIconVisible(bool visible)
    {
        // Obsolete 3D top icon removed in Snacky Dash tray style; kept as no-op for API compatibility.
    }

    public void ConfigureAsPreviewOnly(MineralType type, Vector3 worldAwayDir)
    {
        SetMineralType(type);
        SetAwayFromRailDirection(worldAwayDir);
        HideAllLandedSlotsImmediate();
        Transform slotsRoot = orientationRoot != null ? orientationRoot.Find("CargoSlots") : null;
        if (slotsRoot != null) slotsRoot.gameObject.SetActive(false);
    }

    private void HideAllLandedSlotsImmediate()
    {
        if (landedOres == null) return;
        for (int i = 0; i < landedOres.Length; i++)
        {
            _slotVisible[i] = false;
            if (landedOres[i] != null)
                landedOres[i].SetActive(false);
        }
    }

    private void ApplyMineralVisuals(MineralType type)
    {
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        Color bodyColor = DockVisualPalette.GetTrayAccentColor(type);
        if (tintRenderers != null)
        {
            for (int i = 0; i < tintRenderers.Length; i++)
                DockVisualPalette.ApplyColor(tintRenderers[i], bodyColor, _mpb);
        }

        Color rimColor = DockVisualPalette.GetTrayRimColor(type);
        if (rimRenderers != null)
        {
            for (int i = 0; i < rimRenderers.Length; i++)
                DockVisualPalette.ApplyColor(rimRenderers[i], rimColor, _mpb);
        }

        Color shadeColor = DockVisualPalette.GetTrayShadeColor(type);
        if (shadeRenderers != null)
        {
            for (int i = 0; i < shadeRenderers.Length; i++)
                DockVisualPalette.ApplyColor(shadeRenderers[i], shadeColor, _mpb);
        }

        Mesh oreMesh = DockVisualMeshLibrary.GetMineralMesh(type);
        Color iconColor = DockVisualPalette.GetIconColor(type);
        Material iconMat = DockVisualPalette.GetOpaqueMaterial(iconColor);

        if (landedOreFilters != null && landedOreRenderers != null)
        {
            int len = Mathf.Min(landedOreFilters.Length, landedOreRenderers.Length);
            for (int i = 0; i < len; i++)
            {
                if (landedOreFilters[i] != null) landedOreFilters[i].sharedMesh = oreMesh;
                if (landedOreRenderers[i] != null)
                {
                    if (iconMat != null) landedOreRenderers[i].sharedMaterial = iconMat;
                    DockVisualPalette.ApplyColor(landedOreRenderers[i], iconColor, _mpb);
                }
            }
        }
    }

    private void BuildHierarchy()
    {
        ClearChildren(orientationRoot);

        var hullList = new System.Collections.Generic.List<Renderer>(6);
        var tintList = new System.Collections.Generic.List<Renderer>(4);
        var rimList = new System.Collections.Generic.List<Renderer>(2);
        var shadeList = new System.Collections.Generic.List<Renderer>(2);

        Color bodyColor = DockVisualPalette.GetTrayAccentColor(_mineralType);
        Color rimColor = DockVisualPalette.GetTrayRimColor(_mineralType);
        Color shadeColor = DockVisualPalette.GetTrayShadeColor(_mineralType);

        GameObject hullGroup = CreateGroup("TrayShell", orientationRoot);
        MeshRenderer bodyMr = CreateBoxPart("TrayBody", hullGroup.transform, new Vector3(0f, -0.045f, 0f), new Vector3(1.42f, 0.16f, 1.42f), 0.21f, 0.036f, bodyColor);
        hullList.Add(bodyMr);
        tintList.Add(bodyMr);

        GameObject rimGo = CreateGroup("TrayRim", hullGroup.transform);
        rimGo.transform.localPosition = new Vector3(0f, 0.085f, 0f);
        MeshFilter rimMf = rimGo.AddComponent<MeshFilter>();
        MeshRenderer rimMr = rimGo.AddComponent<MeshRenderer>();
        rimMf.sharedMesh = DockVisualMeshLibrary.GetRoundedFrameRing(1.42f, 0.145f, 0.135f, 0.21f, 0.095f, 0.025f);
        rimMr.sharedMaterial = DockVisualPalette.GetOpaqueMaterial(rimColor);
        ConfigureStaticRenderer(rimMr, true);
        hullList.Add(rimMr);
        rimList.Add(rimMr);

        MeshRenderer notchMr = CreateBoxPart("TrayHandleNotch", hullGroup.transform, new Vector3(0f, -0.035f, -0.706f), new Vector3(0.34f, 0.044f, 0.04f), 0.02f, 0.007f, shadeColor);
        shadeList.Add(notchMr);

        MeshRenderer innerMr = CreateBoxPart("TrayInner", hullGroup.transform, new Vector3(0f, 0.035f, 0f), new Vector3(1.16f, 0.045f, 1.16f), 0.10f, 0.008f, DockVisualPalette.DeckCream);
        hullList.Add(innerMr);

        // CargoLanding fallback
        GameObject landingGo = CreateGroup("CargoLanding", orientationRoot);
        landingGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
        cargoLanding = landingGo.transform;

        // CargoSlots: 2 rows x 5 columns filling the full cream deck (10 slots).
        GameObject slotsRoot = CreateGroup("CargoSlots", orientationRoot);
        slotLandings = new Transform[SlotCapacity];
        landedOres = new GameObject[SlotCapacity];
        landedOreFilters = new MeshFilter[SlotCapacity];
        landedOreRenderers = new MeshRenderer[SlotCapacity];

        float[] rowZs = { 0.21f, -0.21f };
        float pitchX = 0.205f;
        Mesh slotPadMesh = DockVisualMeshLibrary.GetRoundedBeveledBox(0.18f, 0.016f, 0.24f, 0.055f, 0.004f);
        Material slotPadMat = DockVisualPalette.GetOpaqueMaterial(DockVisualPalette.SlotRecess);
        Mesh initialOreMesh = DockVisualMeshLibrary.GetMineralMesh(_mineralType);
        Material initialOreMat = DockVisualPalette.GetOpaqueMaterial(DockVisualPalette.GetIconColor(_mineralType));

        for (int i = 0; i < SlotCapacity; i++)
        {
            int row = i / 5;
            int col = i % 5;
            float x = (col - 2) * pitchX;
            float z = rowZs[row];

            GameObject slotObj = CreateGroup($"Slot_{i:00}", slotsRoot.transform);
            slotObj.transform.localPosition = new Vector3(x, 0.060f, z);

            GameObject socket = CreateGroup("Socket", slotObj.transform);
            MeshFilter sf = socket.AddComponent<MeshFilter>();
            MeshRenderer sr = socket.AddComponent<MeshRenderer>();
            sf.sharedMesh = slotPadMesh;
            sr.sharedMaterial = slotPadMat;
            ConfigureStaticRenderer(sr, false);

            GameObject lp = CreateGroup("LandingPoint", slotObj.transform);
            lp.transform.localPosition = new Vector3(0f, 0.052f, 0f);
            slotLandings[i] = lp.transform;

            GameObject ore = CreateGroup("LandedOre", slotObj.transform);
            ore.transform.localPosition = new Vector3(0f, 0.052f, 0f);
            ore.transform.localRotation = Quaternion.Euler(14f, 20f + (i * 17f % 45f), 0f);
            ore.transform.localScale = Vector3.one * 0.185f;
            MeshFilter of = ore.AddComponent<MeshFilter>();
            MeshRenderer orr = ore.AddComponent<MeshRenderer>();
            of.sharedMesh = initialOreMesh;
            orr.sharedMaterial = initialOreMat;
            ConfigureStaticRenderer(orr, true);
            ore.SetActive(false);

            landedOres[i] = ore;
            landedOreFilters[i] = of;
            landedOreRenderers[i] = orr;
        }

        hullRenderers = hullList.ToArray();
        tintRenderers = tintList.ToArray();
        rimRenderers = rimList.ToArray();
        shadeRenderers = shadeList.ToArray();
    }

    private static MeshRenderer CreateBoxPart(string name, Transform parent, Vector3 localPos, Vector3 size, float cornerRadius, float bevel, Color color)
    {
        GameObject go = CreateGroup(name, parent);
        go.transform.localPosition = localPos;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mf.sharedMesh = DockVisualMeshLibrary.GetRoundedBeveledBox(size.x, size.y, size.z, cornerRadius, bevel);
        mr.sharedMaterial = DockVisualPalette.GetOpaqueMaterial(color);
        ConfigureStaticRenderer(mr, true);
        return mr;
    }

    private static GameObject CreateGroup(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void ConfigureStaticRenderer(MeshRenderer mr, bool castShadows)
    {
        if (mr == null) return;
        mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;
    }

    private static void ClearChildren(Transform parent)
    {
        if (parent == null) return;
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            GameObject child = parent.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
    }
}
