using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class DeliveryDockVisual : MonoBehaviour
{
    [SerializeField] private Transform dockVisualRoot;
    [SerializeField] private Transform trackMarkerRoot;
    [SerializeField] private Transform dockPadRoot;
    [SerializeField] private Transform contactShadowRoot;
    [SerializeField] private Renderer[] markerOuterRenderers;
    [SerializeField] private Renderer[] markerInnerRenderers;
    [SerializeField] private Renderer[] markerHighlightRenderers;

    private UnloadStation3D _station;
    private BoatQueue3D _queue;
    private MaterialPropertyBlock _mpb;
    private bool _hasFinishedState;
    private bool _lastFinishedState;
    private bool _isCompactPad;
    private bool _hasBuilt;

    public bool IsCompactPad => _isCompactPad;
    public Transform DockVisualRoot => dockVisualRoot;
    public Transform TrackMarkerRoot => trackMarkerRoot;
    public Transform DockPadRoot => dockPadRoot;
    public Transform ContactShadowRoot => contactShadowRoot;

    public void Bind(
        UnloadStation3D station,
        BoatQueue3D queue,
        float pathSurfaceY,
        float raisedSurfaceY,
        float dockSurfaceY,
        bool hasWaterHole,
        bool compactPad,
        Vector3 worldAwayDir,
        bool hasRaisedGroundUnderPark = true)
    {
        _station = station;
        _queue = queue;
        _isCompactPad = compactPad;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        HidePlaceholderStationRenderer(station);
        EnsureRoot();
        BuildVisuals(station, queue, pathSurfaceY, raisedSurfaceY, dockSurfaceY, hasWaterHole, compactPad, worldAwayDir, hasRaisedGroundUnderPark);
        RefreshState(force: true);
    }

    private void LateUpdate()
    {
        if (_queue != null)
            RefreshState(force: false);
    }

    public void RefreshState(bool force = false)
    {
        bool finished = _queue != null && _queue.IsFinished();
        if (!force && _hasFinishedState && finished == _lastFinishedState)
            return;

        _hasFinishedState = true;
        _lastFinishedState = finished;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        Color outer = finished ? DockVisualPalette.TrackMarkerDimOuter : DockVisualPalette.TrackMarkerOuter;
        Color inner = finished ? DockVisualPalette.TrackMarkerDimInner : DockVisualPalette.TrackMarkerInner;
        Color highlight = finished ? DockVisualPalette.TrackMarkerDimInner : DockVisualPalette.TrackMarkerHighlight;

        ApplyGroupColor(markerOuterRenderers, outer);
        ApplyGroupColor(markerInnerRenderers, inner);
        ApplyGroupColor(markerHighlightRenderers, highlight);
    }

    private void ApplyGroupColor(Renderer[] renderers, Color color)
    {
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
            DockVisualPalette.ApplyColor(renderers[i], color, _mpb);
    }

    private static void HidePlaceholderStationRenderer(UnloadStation3D station)
    {
        if (station == null) return;
        MeshRenderer mr = station.GetComponent<MeshRenderer>();
        if (mr != null)
            mr.enabled = false;
    }

    private void EnsureRoot()
    {
        if (dockVisualRoot == null)
        {
            Transform existing = transform.Find("DockVisual");
            if (existing == null)
            {
                GameObject go = new GameObject("DockVisual");
                go.transform.SetParent(transform, false);
                existing = go.transform;
            }
            dockVisualRoot = existing;
        }
        dockVisualRoot.localPosition = Vector3.zero;
        dockVisualRoot.localRotation = Quaternion.identity;
        dockVisualRoot.localScale = Vector3.one;
    }

    private void BuildVisuals(
        UnloadStation3D station,
        BoatQueue3D queue,
        float pathSurfaceY,
        float raisedSurfaceY,
        float dockSurfaceY,
        bool hasWaterHole,
        bool compactPad,
        Vector3 worldAwayDir,
        bool hasRaisedGroundUnderPark)
    {
        ClearChildren(dockVisualRoot);

        Vector3 stationWorldPos = station != null ? station.transform.position : transform.position;
        Vector3 parkWorldPos = (queue != null && queue.parkPosition != null)
            ? queue.parkPosition.position
            : (stationWorldPos + Vector3.forward * 1.8f);

        Vector3 awayXZ = worldAwayDir;
        awayXZ.y = 0f;
        if (awayXZ.sqrMagnitude < 0.0001f)
        {
            awayXZ = parkWorldPos - stationWorldPos;
            awayXZ.y = 0f;
            if (awayXZ.sqrMagnitude < 0.0001f)
                awayXZ = transform.forward;
        }
        awayXZ.Normalize();
        Quaternion awayRot = Quaternion.LookRotation(awayXZ, Vector3.up);

        // 1. TrackMarker (hollow 4-corner bracket frame seated cleanly above pathSurfaceY)
        GameObject markerGo = new GameObject("TrackMarker");
        markerGo.transform.SetParent(dockVisualRoot, false);
        markerGo.transform.position = new Vector3(stationWorldPos.x, pathSurfaceY + 0.012f, stationWorldPos.z);
        markerGo.transform.rotation = Quaternion.identity;
        markerGo.transform.localScale = Vector3.one;
        trackMarkerRoot = markerGo.transform;

        var outerList = new List<Renderer>(8);
        var innerList = new List<Renderer>(8);
        var highlightList = new List<Renderer>(4);

        const float halfFootprint = 0.33f;
        const float armLen = 0.20f;
        const float outerThick = 0.070f;
        const float innerThick = 0.042f;

        int[] signs = { -1, 1 };
        for (int sx = 0; sx < 2; sx++)
        {
            for (int sz = 0; sz < 2; sz++)
            {
                float xSign = signs[sx];
                float zSign = signs[sz];
                float cornerX = xSign * halfFootprint;
                float cornerZ = zSign * halfFootprint;

                Vector3 xArmCenter = new Vector3(cornerX - xSign * (armLen * 0.5f - outerThick * 0.5f), 0f, cornerZ);
                Vector3 zArmCenter = new Vector3(cornerX, 0f, cornerZ - zSign * (armLen * 0.5f - outerThick * 0.5f));

                outerList.Add(CreatePart($"OuterX_{sx}_{sz}", trackMarkerRoot, xArmCenter, new Vector3(armLen, 0.010f, outerThick), 0.018f, 0.003f, DockVisualPalette.TrackMarkerOuter, false));
                outerList.Add(CreatePart($"OuterZ_{sx}_{sz}", trackMarkerRoot, zArmCenter, new Vector3(outerThick, 0.010f, armLen), 0.018f, 0.003f, DockVisualPalette.TrackMarkerOuter, false));

                Vector3 innerXCenter = new Vector3(cornerX - xSign * ((armLen - 0.025f) * 0.5f - innerThick * 0.5f), 0.004f, cornerZ);
                Vector3 innerZCenter = new Vector3(cornerX, 0.004f, cornerZ - zSign * ((armLen - 0.025f) * 0.5f - innerThick * 0.5f));

                innerList.Add(CreatePart($"InnerX_{sx}_{sz}", trackMarkerRoot, innerXCenter, new Vector3(armLen - 0.025f, 0.010f, innerThick), 0.012f, 0.003f, DockVisualPalette.TrackMarkerInner, false));
                innerList.Add(CreatePart($"InnerZ_{sx}_{sz}", trackMarkerRoot, innerZCenter, new Vector3(innerThick, 0.010f, armLen - 0.025f), 0.012f, 0.003f, DockVisualPalette.TrackMarkerInner, false));

                highlightList.Add(CreatePart($"CornerDot_{sx}_{sz}", trackMarkerRoot, new Vector3(cornerX, 0.006f, cornerZ), new Vector3(0.052f, 0.010f, 0.052f), 0.015f, 0.003f, DockVisualPalette.TrackMarkerHighlight, false));
            }
        }

        markerOuterRenderers = outerList.ToArray();
        markerInnerRenderers = innerList.ToArray();
        markerHighlightRenderers = highlightList.ToArray();

        // 2. DockPad (oriented along station -> ParkPosition; hidden when tight/compact)
        GameObject padGo = new GameObject("DockPad");
        padGo.transform.SetParent(dockVisualRoot, false);
        dockPadRoot = padGo.transform;

        if (!compactPad)
        {
            float parkDist = Vector2.Distance(
                new Vector2(stationWorldPos.x, stationWorldPos.z),
                new Vector2(parkWorldPos.x, parkWorldPos.z));
            float padCenterDist = Mathf.Clamp((0.50f + (parkDist - 0.70f)) * 0.5f, 0.68f, 0.86f);
            float baseSurfaceY = hasWaterHole ? Mathf.Min(raisedSurfaceY, dockSurfaceY) : raisedSurfaceY;
            float deckTopY = raisedSurfaceY + 0.055f;

            Vector3 padCenter = new Vector3(stationWorldPos.x, deckTopY - 0.032f, stationWorldPos.z) + awayXZ * padCenterDist;
            padGo.transform.position = padCenter;
            padGo.transform.rotation = awayRot;
            padGo.transform.localScale = Vector3.one;

            CreatePart("PadFrameDark", dockPadRoot, new Vector3(0f, -0.008f, 0f), new Vector3(0.76f, 0.060f, 0.36f), 0.04f, 0.012f, DockVisualPalette.WoodDark, true);
            CreatePart("PadWoodMid", dockPadRoot, new Vector3(0f, 0.010f, 0f), new Vector3(0.71f, 0.042f, 0.30f), 0.03f, 0.010f, DockVisualPalette.WoodMid, true);
            CreatePart("PadPlankTopL", dockPadRoot, new Vector3(-0.16f, 0.028f, 0f), new Vector3(0.30f, 0.016f, 0.25f), 0.02f, 0.004f, DockVisualPalette.WoodLight, false);
            CreatePart("PadPlankTopR", dockPadRoot, new Vector3(0.16f, 0.028f, 0f), new Vector3(0.30f, 0.016f, 0.25f), 0.02f, 0.004f, DockVisualPalette.WoodLight, false);
            CreatePart("PadSteelStrapL", dockPadRoot, new Vector3(-0.27f, 0.032f, 0f), new Vector3(0.055f, 0.018f, 0.33f), 0.015f, 0.004f, DockVisualPalette.HullSlate, false);
            CreatePart("PadSteelStrapR", dockPadRoot, new Vector3(0.27f, 0.032f, 0f), new Vector3(0.055f, 0.018f, 0.33f), 0.015f, 0.004f, DockVisualPalette.HullSlate, false);

            if (hasWaterHole && deckTopY - baseSurfaceY > 0.08f)
            {
                float postHeight = (deckTopY - baseSurfaceY) + 0.08f;
                float postLocalY = -0.02f - (postHeight * 0.5f);
                CreatePart("WaterPilingL", dockPadRoot, new Vector3(-0.26f, postLocalY, 0.09f), new Vector3(0.08f, postHeight, 0.08f), 0.02f, 0.008f, DockVisualPalette.WoodDark, true);
                CreatePart("WaterPilingR", dockPadRoot, new Vector3(0.26f, postLocalY, 0.09f), new Vector3(0.08f, postHeight, 0.08f), 0.02f, 0.008f, DockVisualPalette.WoodDark, true);
            }
        }
        else
        {
            padGo.SetActive(false);
        }

        // 3. ContactShadow (soft translucent quad below parked boat, omitted on compact or water-hole docks)
        GameObject shadowGo = new GameObject("ContactShadow");
        shadowGo.transform.SetParent(dockVisualRoot, false);
        contactShadowRoot = shadowGo.transform;

        if (!compactPad && !hasWaterHole && hasRaisedGroundUnderPark)
        {
            shadowGo.transform.position = new Vector3(parkWorldPos.x, raisedSurfaceY + 0.008f, parkWorldPos.z);
            shadowGo.transform.rotation = awayRot;
            shadowGo.transform.localScale = new Vector3(1.62f, 1f, 1.38f);
            MeshFilter smf = shadowGo.AddComponent<MeshFilter>();
            MeshRenderer smr = shadowGo.AddComponent<MeshRenderer>();
            smf.sharedMesh = DockVisualMeshLibrary.GetShadowQuadMesh();
            smr.sharedMaterial = DockVisualPalette.GetShadowMaterial();
            smr.shadowCastingMode = ShadowCastingMode.Off;
            smr.receiveShadows = false;
        }
        else
        {
            shadowGo.SetActive(false);
        }

        _hasBuilt = true;
    }

    private static MeshRenderer CreatePart(string name, Transform parent, Vector3 localPos, Vector3 size, float cornerRadius, float bevel, Color color, bool castShadows)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mf.sharedMesh = DockVisualMeshLibrary.GetRoundedBeveledBox(size.x, size.y, size.z, cornerRadius, bevel);
        mr.sharedMaterial = DockVisualPalette.GetOpaqueMaterial(color);
        mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = true;
        return mr;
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

    public bool HasBuilt => _hasBuilt;
}
