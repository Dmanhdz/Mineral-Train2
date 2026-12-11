using UnityEngine;

/// <summary>
/// Procedural 3D curved pipe tunnel visual placed on a '0' track cell (Video 1 style).
/// Zero colliders; color-coded per pairColorIndex (Blue, Yellow, Purple) using TrackStructurePalette.
/// </summary>
public sealed class TunnelPortalObstacleVisual3D : MonoBehaviour
{
    private static readonly Color[] PairBaseColors =
    {
        TrackStructurePalette.TunnelBlue,   // Pair 0: Blue
        TrackStructurePalette.TunnelYellow, // Pair 1: Yellow
        TrackStructurePalette.TunnelPurple  // Pair 2: Purple
    };

    private static readonly Color[] PairEmissionColors =
    {
        TrackStructurePalette.TunnelBlue * 0.55f,
        TrackStructurePalette.TunnelYellow * 0.50f,
        TrackStructurePalette.TunnelPurple * 0.60f
    };

    private Renderer rimRenderer;
    private Renderer boreRenderer;
    private MaterialPropertyBlock mpb;
    private int colorIndex;
    private int openingRotationY;
    private float pulseTimer;

    private const float PulseDuration = 0.45f;

    public int PairColorIndex => colorIndex;
    public int OpeningRotationY => openingRotationY;

    public void Configure(int pairColorIndex, int openingRotY)
    {
        colorIndex = Mathf.Abs(pairColorIndex) % PairBaseColors.Length;
        openingRotationY = openingRotY >= 0 ? ((openingRotY % 360) + 360) % 360 : 0;
        BuildStructure(openingRotationY);
    }

    public void PlayTransitPulse()
    {
        pulseTimer = PulseDuration;
    }

    private void BuildStructure(int rotY)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }

        Color baseCol = PairBaseColors[colorIndex];
        Color emCol = PairEmissionColors[colorIndex];

        Material shadowMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.RoadSandShade, 0f, 0.14f);
        Material pipeMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.TunnelPipeStone, 0.05f, 0.36f);
        Material boreMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.TunnelPipeDarkInner, 0f, 0.08f);
        Material rimMat = TrackStructurePalette.GetMaterial(baseCol, 0.08f, 0.52f, emCol * 0.45f);

        GameObject pivotGo = new GameObject("TunnelPivot");
        pivotGo.transform.SetParent(transform, false);
        pivotGo.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
        Transform pivot = pivotGo.transform;

        CreatePart(
            pivot,
            "GroundShadowPad",
            DockVisualMeshLibrary.GetRoundedBeveledBox(0.76f, 0.010f, 0.86f, 0.14f, 0.003f),
            new Vector3(0f, 0.003f, -0.02f),
            Quaternion.identity,
            shadowMat);

        CreatePart(
            pivot,
            "PipeBody",
            TrackStructureMeshLibrary.GetCurvedTunnelPipeMesh(0.35f, 0.27f, 0.35f, 12, 18),
            Vector3.zero,
            Quaternion.identity,
            pipeMat);

        rimRenderer = CreatePart(
            pivot,
            "MouthCollar",
            TrackStructureMeshLibrary.GetTunnelLipRingMesh(0.415f, 0.265f, 0.16f, 20),
            new Vector3(0f, 0.35f, 0.21f),
            Quaternion.identity,
            rimMat);

        boreRenderer = CreatePart(
            pivot,
            "DarkBore",
            TrackStructureMeshLibrary.GetCylinderDiscMesh(0.26f, 0.04f, 20),
            new Vector3(0f, 0.35f, 0.14f),
            Quaternion.Euler(90f, 0f, 0f),
            boreMat);
    }

    private static Renderer CreatePart(Transform parent, string partName, Mesh mesh, Vector3 localPos, Quaternion localRot, Material mat)
    {
        GameObject go = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return mr;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        if (pulseTimer > 0f)
            pulseTimer = Mathf.Max(0f, pulseTimer - Time.deltaTime);

        float pulse = pulseTimer > 0f ? Mathf.Sin((pulseTimer / PulseDuration) * Mathf.PI) : 0f;
        float idle = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.6f + colorIndex * 1.3f);
        float intensity = Mathf.Lerp(0.30f, 0.55f, idle) + pulse * 1.15f;

        if (mpb == null) mpb = new MaterialPropertyBlock();
        Color baseCol = PairBaseColors[colorIndex];
        Color emCol = PairEmissionColors[colorIndex] * intensity;

        if (rimRenderer != null)
            TrackStructurePalette.ApplyEmission(rimRenderer, Color.Lerp(baseCol, Color.white, pulse * 0.25f), emCol, mpb);
        if (boreRenderer != null && pulse > 0f)
            TrackStructurePalette.ApplyEmission(boreRenderer, TrackStructurePalette.TunnelPipeDarkInner, emCol * 0.35f, mpb);
    }
}
