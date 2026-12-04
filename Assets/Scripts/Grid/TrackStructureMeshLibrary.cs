using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Shared URP PBR material palette for procedural track structures (Bridge and MineGate).</summary>
public static class TrackStructurePalette
{
    public static readonly Color StoneLight = new Color(0.620f, 0.590f, 0.540f, 1f);
    public static readonly Color StoneMid = new Color(0.460f, 0.440f, 0.410f, 1f);
    public static readonly Color StoneDark = new Color(0.300f, 0.290f, 0.280f, 1f);

    public static readonly Color WoodDark = new Color(0.329f, 0.224f, 0.176f, 1f);
    public static readonly Color WoodMid = new Color(0.573f, 0.376f, 0.263f, 1f);
    public static readonly Color WoodLight = new Color(0.843f, 0.678f, 0.463f, 1f);

    public static readonly Color IronDark = new Color(0.210f, 0.240f, 0.280f, 1f);
    public static readonly Color SteelRail = new Color(0.640f, 0.680f, 0.730f, 1f);
    public static readonly Color CopperGold = new Color(0.850f, 0.600f, 0.220f, 1f);

    public static readonly Color LanternGlowBase = new Color(1.000f, 0.860f, 0.480f, 1f);
    public static readonly Color LanternGlowEmission = new Color(1.850f, 1.180f, 0.320f, 1f);

    public static readonly Color OneWayEmeraldBase = new Color(0.140f, 0.940f, 0.640f, 1f);
    public static readonly Color OneWayEmeraldEmission = new Color(0.240f, 1.450f, 0.920f, 1f);

    public static readonly Color OneWayGoldBase = new Color(1.000f, 0.800f, 0.260f, 1f);
    public static readonly Color OneWayGoldEmission = new Color(0.550f, 0.380f, 0.080f, 1f);

    public static readonly Color StopCrimsonBase = new Color(0.880f, 0.200f, 0.180f, 1f);
    public static readonly Color StopCrimsonEmission = new Color(1.050f, 0.180f, 0.150f, 1f);

    public static readonly Color RoadSand = new Color(0.945f, 0.875f, 0.715f, 1f);
    public static readonly Color RoadSandShade = new Color(0.835f, 0.755f, 0.595f, 1f);
    public static readonly Color SandstoneWall = new Color(0.720f, 0.655f, 0.545f, 1f);
    public static readonly Color SandstoneCap = new Color(0.820f, 0.760f, 0.645f, 1f);
    public static readonly Color CozyWoodDark = new Color(0.445f, 0.300f, 0.195f, 1f);
    public static readonly Color CozyWoodMid = new Color(0.620f, 0.435f, 0.275f, 1f);
    public static readonly Color CozyWoodLight = new Color(0.785f, 0.595f, 0.395f, 1f);
    public static readonly Color GateMintBase = new Color(0.150f, 0.790f, 0.580f, 1f);
    public static readonly Color GateMintEmission = new Color(0.080f, 0.420f, 0.300f, 1f);
    public static readonly Color GateCoralStop = new Color(0.880f, 0.340f, 0.300f, 1f);

    public static readonly Color BridgePlankA = new Color(0.765f, 0.545f, 0.325f, 1f);
    public static readonly Color BridgePlankB = new Color(0.700f, 0.485f, 0.278f, 1f);
    public static readonly Color BridgeStone = new Color(0.565f, 0.540f, 0.505f, 1f);
    public static readonly Color BridgeStoneCap = new Color(0.765f, 0.735f, 0.680f, 1f);
    public static readonly Color TunnelShadow = new Color(0.640f, 0.565f, 0.435f, 1f);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int SpecularHighlightsId = Shader.PropertyToID("_SpecularHighlights");

    private readonly struct MaterialKey : IEquatable<MaterialKey>
    {
        public readonly Color32 baseCol;
        public readonly int metallic;
        public readonly int smoothness;
        public readonly bool hasEmission;
        public readonly int emR, emG, emB;

        public MaterialKey(Color color, float metallicVal, float smoothnessVal, Color? emission)
        {
            baseCol = color;
            metallic = Mathf.RoundToInt(Mathf.Clamp01(metallicVal) * 100f);
            smoothness = Mathf.RoundToInt(Mathf.Clamp01(smoothnessVal) * 100f);
            hasEmission = emission.HasValue;
            if (emission.HasValue)
            {
                Color e = emission.Value;
                emR = Mathf.RoundToInt(e.r * 100f);
                emG = Mathf.RoundToInt(e.g * 100f);
                emB = Mathf.RoundToInt(e.b * 100f);
            }
            else
            {
                emR = emG = emB = 0;
            }
        }

        public bool Equals(MaterialKey other)
        {
            return baseCol.Equals(other.baseCol)
                && metallic == other.metallic
                && smoothness == other.smoothness
                && hasEmission == other.hasEmission
                && emR == other.emR
                && emG == other.emG
                && emB == other.emB;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(baseCol, metallic, smoothness, hasEmission, emR, emG, emB);
        }
    }

    private static readonly Dictionary<MaterialKey, Material> CachedMaterials = new Dictionary<MaterialKey, Material>();

    public static Material GetMaterial(Color color, float metallic = 0f, float smoothness = 0.28f, Color? emission = null)
    {
        var key = new MaterialKey(color, metallic, smoothness, emission);
        if (CachedMaterials.TryGetValue(key, out Material existing) && existing != null)
            return existing;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        Material mat = new Material(shader)
        {
            name = $"TrackStructMat_{key.baseCol.r}_{key.baseCol.g}_{key.baseCol.b}_{key.metallic}",
            hideFlags = HideFlags.HideAndDontSave,
            color = color
        };

        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
        if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
        if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, Mathf.Clamp01(metallic));
        if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, Mathf.Clamp01(smoothness));
        if (mat.HasProperty(SpecularHighlightsId)) mat.SetFloat(SpecularHighlightsId, 1f);

        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (mat.HasProperty(EmissionColorId))
                mat.SetColor(EmissionColorId, emission.Value);
        }

        CachedMaterials[key] = mat;
        return mat;
    }

    public static void ApplyEmission(Renderer renderer, Color baseColor, Color emissionColor, MaterialPropertyBlock mpb)
    {
        if (renderer == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        renderer.GetPropertyBlock(mpb);
        mpb.SetColor(BaseColorId, baseColor);
        mpb.SetColor(ColorId, baseColor);
        mpb.SetColor(EmissionColorId, emissionColor);
        renderer.SetPropertyBlock(mpb);
    }
}

/// <summary>Cached procedural 3D meshes with outward-normal verification for Bridges and MineGates.</summary>
public static class TrackStructureMeshLibrary
{
    private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

    public static Mesh GetArchPortalMesh(
        float width,
        float height,
        float depth,
        float openingWidth,
        float openingHeight,
        int archSegments = 10)
    {
        int segs = Mathf.Clamp(archSegments, 4, 24);
        string key = $"Arch_{Mm(width)}_{Mm(height)}_{Mm(depth)}_{Mm(openingWidth)}_{Mm(openingHeight)}_{segs}";
        if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null)
            return cached;

        Mesh mesh = BuildArchPortalMesh(
            Mathf.Max(0.2f, width),
            Mathf.Max(0.15f, height),
            Mathf.Max(0.04f, depth),
            Mathf.Clamp(openingWidth, 0.1f, width * 0.88f),
            Mathf.Clamp(openingHeight, 0.08f, height * 0.90f),
            segs);
        mesh.name = key;
        mesh.hideFlags = HideFlags.HideAndDontSave;
        MeshCache[key] = mesh;
        return mesh;
    }

    public static Mesh GetBeveledChevronMesh(float width, float length, float thickness, float armWidth)
    {
        string key = $"Chevron_{Mm(width)}_{Mm(length)}_{Mm(thickness)}_{Mm(armWidth)}";
        if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null)
            return cached;

        Mesh mesh = BuildBeveledChevronMesh(
            Mathf.Max(0.08f, width),
            Mathf.Max(0.08f, length),
            Mathf.Max(0.01f, thickness),
            Mathf.Clamp(armWidth, 0.02f, width * 0.42f));
        mesh.name = key;
        mesh.hideFlags = HideFlags.HideAndDontSave;
        MeshCache[key] = mesh;
        return mesh;
    }

    public static Mesh GetTaperedRampDeckMesh(float width, float length, float startY, float endY, float thickness)
    {
        string key = $"Ramp_{Mm(width)}_{Mm(length)}_{Mm(startY)}_{Mm(endY)}_{Mm(thickness)}";
        if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null)
            return cached;

        Mesh mesh = BuildTaperedRampDeckMesh(
            Mathf.Max(0.02f, width),
            Mathf.Max(0.04f, length),
            startY,
            endY,
            Mathf.Max(0.008f, thickness));
        mesh.name = key;
        mesh.hideFlags = HideFlags.HideAndDontSave;
        MeshCache[key] = mesh;
        return mesh;
    }

    public static Mesh GetOctagonalLanternMesh(float radius, float height)
    {
        string key = $"Lantern_{Mm(radius)}_{Mm(height)}";
        if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null)
            return cached;

        Mesh mesh = BuildOctagonalLanternMesh(Mathf.Max(0.01f, radius), Mathf.Max(0.02f, height));
        mesh.name = key;
        mesh.hideFlags = HideFlags.HideAndDontSave;
        MeshCache[key] = mesh;
        return mesh;
    }

    private static int Mm(float v) => Mathf.RoundToInt(v * 1000f);

    private static Mesh BuildArchPortalMesh(
        float width,
        float height,
        float depth,
        float openingWidth,
        float openingHeight,
        int archSegments)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();

        float hw = width * 0.5f;
        float ho = openingWidth * 0.5f;
        float hz = depth * 0.5f;
        float springY = Mathf.Max(0.02f, openingHeight - openingWidth * 0.42f);
        float archRise = Mathf.Max(0.02f, openingHeight - springY);

        // Build inner arch profile points from right jamb (-Z/+X) over crown to left jamb (-X)
        // Profile order: right base (ho, 0) -> right spring (ho, springY) -> arch angles 0..PI -> left base (-ho, 0)
        var innerPts = new List<Vector2>(archSegments + 3);
        innerPts.Add(new Vector2(ho, 0f));
        for (int i = 0; i <= archSegments; i++)
        {
            float t = i / (float)archSegments;
            float angle = t * Mathf.PI; // 0 (right) -> PI (left)
            float ax = Mathf.Cos(angle) * ho;
            float ay = springY + Mathf.Sin(angle) * archRise;
            innerPts.Add(new Vector2(ax, ay));
        }
        innerPts.Add(new Vector2(-ho, 0f));

        // Corresponding outer perimeter points mapped cleanly onto the rectangular facade
        var outerPts = new List<Vector2>(innerPts.Count);
        for (int i = 0; i < innerPts.Count; i++)
        {
            Vector2 p = innerPts[i];
            if (i == 0)
                outerPts.Add(new Vector2(hw, 0f));
            else if (i == innerPts.Count - 1)
                outerPts.Add(new Vector2(-hw, 0f));
            else
            {
                float t = (i - 1) / (float)archSegments;
                // Map t=0..1 smoothly along right edge -> top edge -> left edge
                if (t < 0.25f)
                {
                    float u = t / 0.25f;
                    outerPts.Add(new Vector2(hw, Mathf.Lerp(springY, height, u)));
                }
                else if (t <= 0.75f)
                {
                    float u = (t - 0.25f) / 0.5f;
                    outerPts.Add(new Vector2(Mathf.Lerp(hw, -hw, u), height));
                }
                else
                {
                    float u = (t - 0.75f) / 0.25f;
                    outerPts.Add(new Vector2(-hw, Mathf.Lerp(height, springY, u)));
                }
            }
        }

        // Front (-Z) and Back (+Z) facade strips, plus inner tunnel soffit/jambs
        for (int i = 0; i < innerPts.Count - 1; i++)
        {
            Vector2 i0 = innerPts[i];
            Vector2 i1 = innerPts[i + 1];
            Vector2 o0 = outerPts[i];
            Vector2 o1 = outerPts[i + 1];

            // Front face (-Z)
            AddQuad(verts, tris,
                new Vector3(i0.x, i0.y, -hz),
                new Vector3(o0.x, o0.y, -hz),
                new Vector3(o1.x, o1.y, -hz),
                new Vector3(i1.x, i1.y, -hz),
                Vector3.back);

            // Back face (+Z)
            AddQuad(verts, tris,
                new Vector3(i0.x, i0.y, hz),
                new Vector3(i1.x, i1.y, hz),
                new Vector3(o1.x, o1.y, hz),
                new Vector3(o0.x, o0.y, hz),
                Vector3.forward);

            // Inner tunnel soffit / jamb wall (normal points inward toward tunnel center (0, springY * 0.5f))
            Vector2 mid = (i0 + i1) * 0.5f;
            Vector2 segDir = (i1 - i0).normalized;
            Vector3 inwardNormal = new Vector3(-segDir.y, segDir.x, 0f);
            if (Vector2.Dot(new Vector2(inwardNormal.x, inwardNormal.y), new Vector2(-mid.x, springY * 0.5f - mid.y)) < 0f)
                inwardNormal = -inwardNormal;

            AddQuad(verts, tris,
                new Vector3(i0.x, i0.y, -hz),
                new Vector3(i1.x, i1.y, -hz),
                new Vector3(i1.x, i1.y, hz),
                new Vector3(i0.x, i0.y, hz),
                inwardNormal);
        }

        // Outer left, right, top, and pier bottom caps
        AddQuad(verts, tris,
            new Vector3(hw, 0f, -hz),
            new Vector3(hw, 0f, hz),
            new Vector3(hw, height, hz),
            new Vector3(hw, height, -hz),
            Vector3.right);

        AddQuad(verts, tris,
            new Vector3(-hw, 0f, -hz),
            new Vector3(-hw, height, -hz),
            new Vector3(-hw, height, hz),
            new Vector3(-hw, 0f, hz),
            Vector3.left);

        AddQuad(verts, tris,
            new Vector3(-hw, height, -hz),
            new Vector3(hw, height, -hz),
            new Vector3(hw, height, hz),
            new Vector3(-hw, height, hz),
            Vector3.up);

        // Right pier bottom
        AddQuad(verts, tris,
            new Vector3(ho, 0f, -hz),
            new Vector3(hw, 0f, -hz),
            new Vector3(hw, 0f, hz),
            new Vector3(ho, 0f, hz),
            Vector3.down);

        // Left pier bottom
        AddQuad(verts, tris,
            new Vector3(-hw, 0f, -hz),
            new Vector3(-ho, 0f, -hz),
            new Vector3(-ho, 0f, hz),
            new Vector3(-hw, 0f, hz),
            Vector3.down);

        return FinalizeFlatMesh(verts, tris);
    }

    private static Mesh BuildBeveledChevronMesh(float width, float length, float thickness, float armWidth)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();

        float hw = width * 0.5f;
        float hl = length * 0.5f;
        float ht = thickness * 0.5f;
        float crownY = ht;
        float shoulderY = ht * 0.42f;
        float bottomY = -ht;

        // 6-point chevron polygon in XZ pointing toward +Z:
        // 0: Tip (+Z)
        // 1: Right outer wing
        // 2: Right inner wing
        // 3: Inner notch
        // 4: Left inner wing
        // 5: Left outer wing
        float notchZ = hl - armWidth * 1.15f;
        float wingBackZ = -hl;
        float innerBackZ = -hl + armWidth * 0.15f;
        float innerHalfW = Mathf.Max(0.01f, hw - armWidth * 1.15f);

        Vector2[] basePoly =
        {
            new Vector2(0f, hl),
            new Vector2(hw, wingBackZ),
            new Vector2(innerHalfW, innerBackZ),
            new Vector2(0f, notchZ),
            new Vector2(-innerHalfW, innerBackZ),
            new Vector2(-hw, wingBackZ)
        };

        float bevelScaleXZ = 0.84f;
        Vector2 centroid = new Vector2(0f, (hl + wingBackZ) * 0.35f);
        Vector2[] topPoly = new Vector2[basePoly.Length];
        for (int i = 0; i < basePoly.Length; i++)
            topPoly[i] = centroid + (basePoly[i] - centroid) * bevelScaleXZ;

        // Decompose chevron into two clean convex quads: Right arm (0,1,2,3) and Left arm (0,3,4,5)
        // Bottom cap (-Y)
        AddQuad(verts, tris,
            ToVec3(basePoly[0], bottomY),
            ToVec3(basePoly[3], bottomY),
            ToVec3(basePoly[2], bottomY),
            ToVec3(basePoly[1], bottomY),
            Vector3.down);
        AddQuad(verts, tris,
            ToVec3(basePoly[0], bottomY),
            ToVec3(basePoly[5], bottomY),
            ToVec3(basePoly[4], bottomY),
            ToVec3(basePoly[3], bottomY),
            Vector3.down);

        // Top crown cap (+Y)
        AddQuad(verts, tris,
            ToVec3(topPoly[0], crownY),
            ToVec3(topPoly[1], crownY),
            ToVec3(topPoly[2], crownY),
            ToVec3(topPoly[3], crownY),
            Vector3.up);
        AddQuad(verts, tris,
            ToVec3(topPoly[0], crownY),
            ToVec3(topPoly[3], crownY),
            ToVec3(topPoly[4], crownY),
            ToVec3(topPoly[5], crownY),
            Vector3.up);

        // Vertical sides + angled upper bevel skirt
        for (int i = 0; i < basePoly.Length; i++)
        {
            int next = (i + 1) % basePoly.Length;
            Vector2 b0 = basePoly[i];
            Vector2 b1 = basePoly[next];
            Vector2 t0 = topPoly[i];
            Vector2 t1 = topPoly[next];

            Vector2 edge = b1 - b0;
            Vector3 outward = new Vector3(edge.y, 0f, -edge.x).normalized;
            if (outward.sqrMagnitude < 0.0001f) outward = Vector3.forward;

            // Lower vertical wall
            AddQuad(verts, tris,
                ToVec3(b0, bottomY),
                ToVec3(b0, shoulderY),
                ToVec3(b1, shoulderY),
                ToVec3(b1, bottomY),
                outward);

            // Upper beveled chamfer
            Vector3 bevelNormal = (outward + Vector3.up * 0.65f).normalized;
            AddQuad(verts, tris,
                ToVec3(b0, shoulderY),
                ToVec3(t0, crownY),
                ToVec3(t1, crownY),
                ToVec3(b1, shoulderY),
                bevelNormal);
        }

        return FinalizeFlatMesh(verts, tris);
    }

    private static Mesh BuildTaperedRampDeckMesh(float width, float length, float startY, float endY, float thickness)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();

        float hw = width * 0.5f;
        float startBotY = startY - thickness;
        float endBotY = Mathf.Min(endY - thickness * 0.6f, startBotY);

        Vector3 stL = new Vector3(-hw, startY, 0f);
        Vector3 stR = new Vector3(hw, startY, 0f);
        Vector3 sbL = new Vector3(-hw, startBotY, 0f);
        Vector3 sbR = new Vector3(hw, startBotY, 0f);

        Vector3 etL = new Vector3(-hw, endY, length);
        Vector3 etR = new Vector3(hw, endY, length);
        Vector3 ebL = new Vector3(-hw, endBotY, length);
        Vector3 ebR = new Vector3(hw, endBotY, length);

        Vector3 slopeNormal = Vector3.Cross(etL - stL, stR - stL).normalized;
        if (slopeNormal.y < 0f) slopeNormal = -slopeNormal;

        // Top sloped surface
        AddQuad(verts, tris, stL, stR, etR, etL, slopeNormal);
        // Bottom surface
        AddQuad(verts, tris, sbL, ebL, ebR, sbR, Vector3.down);
        // Start cap (-Z)
        AddQuad(verts, tris, sbL, sbR, stR, stL, Vector3.back);
        // End cap (+Z)
        AddQuad(verts, tris, ebL, etL, etR, ebR, Vector3.forward);
        // Left side (-X)
        AddQuad(verts, tris, sbL, stL, etL, ebL, Vector3.left);
        // Right side (+X)
        AddQuad(verts, tris, sbR, ebR, etR, stR, Vector3.right);

        return FinalizeFlatMesh(verts, tris);
    }

    private static Mesh BuildOctagonalLanternMesh(float radius, float height)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();

        const int sides = 8;
        float hh = height * 0.5f;
        float midHalfH = hh * 0.62f;
        float capRadius = radius * 0.72f;

        Vector3[] topCap = new Vector3[sides];
        Vector3[] upperRing = new Vector3[sides];
        Vector3[] lowerRing = new Vector3[sides];
        Vector3[] botCap = new Vector3[sides];

        for (int i = 0; i < sides; i++)
        {
            float angle = (i / (float)sides) * Mathf.PI * 2f + Mathf.PI / sides;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            topCap[i] = new Vector3(cos * capRadius, hh, sin * capRadius);
            upperRing[i] = new Vector3(cos * radius, midHalfH, sin * radius);
            lowerRing[i] = new Vector3(cos * radius, -midHalfH, sin * radius);
            botCap[i] = new Vector3(cos * capRadius, -hh, sin * capRadius);
        }

        Vector3 topCenter = new Vector3(0f, hh, 0f);
        Vector3 botCenter = new Vector3(0f, -hh, 0f);

        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Vector3 radialDir = (upperRing[i] + upperRing[next]) * 0.5f;
            radialDir.y = 0f;
            radialDir.Normalize();

            AddTri(verts, tris, topCenter, topCap[next], topCap[i], Vector3.up);
            AddQuad(verts, tris, upperRing[i], topCap[i], topCap[next], upperRing[next], (radialDir + Vector3.up * 0.6f).normalized);
            AddQuad(verts, tris, lowerRing[i], upperRing[i], upperRing[next], lowerRing[next], radialDir);
            AddQuad(verts, tris, botCap[i], lowerRing[i], lowerRing[next], botCap[next], (radialDir + Vector3.down * 0.6f).normalized);
            AddTri(verts, tris, botCenter, botCap[i], botCap[next], Vector3.down);
        }

        return FinalizeFlatMesh(verts, tris);
    }

    private static Vector3 ToVec3(Vector2 p, float y) => new Vector3(p.x, y, p.y);

    private static void AddQuad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 expectedNormal)
    {
        AddTri(verts, tris, a, b, c, expectedNormal);
        AddTri(verts, tris, a, c, d, expectedNormal);
    }

    private static void AddTri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 expectedNormal)
    {
        Vector3 cross = Vector3.Cross(b - a, c - a);
        if (cross.sqrMagnitude < 1e-10f)
            return;

        int baseIdx = verts.Count;
        verts.Add(a);
        verts.Add(b);
        verts.Add(c);

        if (Vector3.Dot(cross, expectedNormal) >= 0f)
        {
            tris.Add(baseIdx);
            tris.Add(baseIdx + 1);
            tris.Add(baseIdx + 2);
        }
        else
        {
            tris.Add(baseIdx);
            tris.Add(baseIdx + 2);
            tris.Add(baseIdx + 1);
        }
    }

    private static Mesh FinalizeFlatMesh(List<Vector3> verts, List<int> tris)
    {
        Mesh mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}

