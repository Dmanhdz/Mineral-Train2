using System.Collections.Generic;
using UnityEngine;

public static class DockVisualMeshLibrary
{
    private readonly struct RoundedBoxKey : System.IEquatable<RoundedBoxKey>
    {
        public readonly int w, h, d, r, b;
        public RoundedBoxKey(float width, float height, float depth, float cornerRadius, float bevelY)
        {
            w = Mathf.RoundToInt(width * 1000f);
            h = Mathf.RoundToInt(height * 1000f);
            d = Mathf.RoundToInt(depth * 1000f);
            r = Mathf.RoundToInt(cornerRadius * 1000f);
            b = Mathf.RoundToInt(bevelY * 1000f);
        }
        public bool Equals(RoundedBoxKey other) => w == other.w && h == other.h && d == other.d && r == other.r && b == other.b;
        public override int GetHashCode() => System.HashCode.Combine(w, h, d, r, b);
    }

    private static readonly Dictionary<RoundedBoxKey, Mesh> BoxCache = new Dictionary<RoundedBoxKey, Mesh>();
    private static readonly Dictionary<string, Mesh> FrameCache = new Dictionary<string, Mesh>();
    private static readonly Dictionary<MineralType, Mesh> MineralCache = new Dictionary<MineralType, Mesh>();
    private static Mesh _shadowQuadMesh;

    public static Mesh GetRoundedFrameRing(float outerSize, float wallThickness, float height, float outerRadius, float innerRadius, float bevelY)
    {
        float outer = Mathf.Max(0.2f, outerSize);
        float thick = Mathf.Clamp(wallThickness, 0.03f, outer * 0.42f);
        float h = Mathf.Max(0.02f, height);
        float inner = outer - thick * 2f;
        float rOut = Mathf.Clamp(outerRadius, 0.01f, outer * 0.45f);
        float rIn = Mathf.Clamp(innerRadius, 0.005f, inner * 0.45f);
        float bev = Mathf.Clamp(bevelY, 0.002f, Mathf.Min(h * 0.35f, thick * 0.3f));

        string key = $"{Mathf.RoundToInt(outer * 1000)}_{Mathf.RoundToInt(thick * 1000)}_{Mathf.RoundToInt(h * 1000)}_{Mathf.RoundToInt(rOut * 1000)}_{Mathf.RoundToInt(rIn * 1000)}_{Mathf.RoundToInt(bev * 1000)}";
        if (FrameCache.TryGetValue(key, out Mesh cached) && cached != null)
            return cached;

        Mesh mesh = BuildRoundedFrameRing(outer, inner, h, rOut, rIn, bev, 4);
        mesh.name = $"RoundedFrame_{key}";
        mesh.hideFlags = HideFlags.HideAndDontSave;
        FrameCache[key] = mesh;
        return mesh;
    }

    public static Mesh GetRoundedBeveledBox(float width, float height, float depth, float cornerRadiusXZ, float bevelY)
    {
        float w = Mathf.Max(0.01f, width);
        float h = Mathf.Max(0.01f, height);
        float d = Mathf.Max(0.01f, depth);
        float maxR = Mathf.Min(w, d) * 0.45f;
        float r = Mathf.Clamp(cornerRadiusXZ, 0.002f, maxR);
        float maxB = Mathf.Min(h * 0.4f, r * 0.85f);
        float b = Mathf.Clamp(bevelY, 0.001f, maxB);

        var key = new RoundedBoxKey(w, h, d, r, b);
        if (BoxCache.TryGetValue(key, out Mesh cached) && cached != null)
            return cached;

        Mesh mesh = BuildRoundedBeveledBox(w, h, d, r, b, 3);
        mesh.name = $"RoundedBox_{key.w}_{key.h}_{key.d}";
        mesh.hideFlags = HideFlags.HideAndDontSave;
        BoxCache[key] = mesh;
        return mesh;
    }

    public static Mesh GetShadowQuadMesh()
    {
        if (_shadowQuadMesh != null) return _shadowQuadMesh;

        Mesh mesh = new Mesh
        {
            name = "DockShadowDisc",
            hideFlags = HideFlags.HideAndDontSave,
            vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f, -0.5f)
            },
            uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        _shadowQuadMesh = mesh;
        return _shadowQuadMesh;
    }

    public static Mesh GetMineralMesh(MineralType type)
    {
        if (MineralCache.TryGetValue(type, out Mesh cached) && cached != null)
            return cached;

        Mesh mesh = type switch
        {
            MineralType.Gold => BuildGoldIngotMesh(),
            MineralType.Emerald => BuildOctagonalGemMesh(0.46f, 0.34f, 0.28f),
            MineralType.Diamond => BuildDiamondMesh(),
            MineralType.Ruby => BuildCushionGemMesh(),
            MineralType.Sapphire => BuildCrystalClusterMesh(),
            _ => BuildBipyramidMesh()
        };
        mesh.name = $"MineralMesh_{type}";
        mesh.hideFlags = HideFlags.HideAndDontSave;
        MineralCache[type] = mesh;
        return mesh;
    }

    private static Mesh BuildRoundedBeveledBox(float width, float height, float depth, float radius, float bevelY, int arcSegments)
    {
        List<Vector2> outerLoop = BuildRoundedRectPerimeter(width * 0.5f, depth * 0.5f, radius, arcSegments);
        float innerScaleX = Mathf.Max(0.15f, (width * 0.5f - bevelY) / (width * 0.5f));
        float innerScaleZ = Mathf.Max(0.15f, (depth * 0.5f - bevelY) / (depth * 0.5f));

        List<Vector2> innerLoop = new List<Vector2>(outerLoop.Count);
        for (int i = 0; i < outerLoop.Count; i++)
            innerLoop.Add(new Vector2(outerLoop[i].x * innerScaleX, outerLoop[i].y * innerScaleZ));

        float halfH = height * 0.5f;
        float midTopY = halfH - bevelY;
        float midBotY = -halfH + bevelY;

        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();

        // Top flat cap
        AddCap(verts, tris, uvs, innerLoop, halfH, true);
        // Bottom flat cap
        AddCap(verts, tris, uvs, innerLoop, -halfH, false);
        // Top bevel ring
        AddRing(verts, tris, uvs, innerLoop, halfH, outerLoop, midTopY);
        // Vertical side band
        AddRing(verts, tris, uvs, outerLoop, midTopY, outerLoop, midBotY);
        // Bottom bevel ring
        AddRing(verts, tris, uvs, outerLoop, midBotY, innerLoop, -halfH);

        return FinalizeMesh(verts, tris, uvs);
    }

    private static Mesh BuildRoundedFrameRing(float outerSize, float innerSize, float height, float outerRadius, float innerRadius, float bevelY, int arcSegments)
    {
        float halfH = height * 0.5f;
        float topBevelY = halfH - bevelY;
        float outHalf = outerSize * 0.5f;
        float inHalf = innerSize * 0.5f;

        List<Vector2> outEdge = BuildRoundedRectPerimeter(outHalf, outHalf, outerRadius, arcSegments);
        List<Vector2> outRimTop = BuildRoundedRectPerimeter(outHalf - bevelY, outHalf - bevelY, Mathf.Max(0.005f, outerRadius - bevelY), arcSegments);
        List<Vector2> inEdge = BuildRoundedRectPerimeter(inHalf, inHalf, innerRadius, arcSegments);
        List<Vector2> inRimTop = BuildRoundedRectPerimeter(inHalf + bevelY, inHalf + bevelY, Mathf.Max(0.005f, innerRadius + bevelY), arcSegments);

        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();

        AddOrientedBand(verts, tris, uvs, inRimTop, halfH, outRimTop, halfH, Vector3.up, false);
        AddOrientedBand(verts, tris, uvs, outRimTop, halfH, outEdge, topBevelY, Vector3.up, true);
        AddOrientedBand(verts, tris, uvs, outEdge, topBevelY, outEdge, -halfH, Vector3.zero, true);
        AddOrientedBand(verts, tris, uvs, inEdge, halfH - bevelY, inRimTop, halfH, Vector3.up, false, flipRadial: true);
        AddOrientedBand(verts, tris, uvs, inEdge, -halfH, inEdge, halfH - bevelY, Vector3.zero, false, flipRadial: true);
        AddOrientedBand(verts, tris, uvs, outEdge, -halfH, inEdge, -halfH, Vector3.down, false);

        return FinalizeMesh(verts, tris, uvs);
    }

    private static void AddOrientedBand(
        List<Vector3> verts,
        List<int> tris,
        List<Vector2> uvs,
        List<Vector2> upper,
        float upperY,
        List<Vector2> lower,
        float lowerY,
        Vector3 verticalBias,
        bool radialOutward,
        bool flipRadial = false)
    {
        int n = upper.Count;
        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            Vector3 p0 = new Vector3(upper[i].x, upperY, upper[i].y);
            Vector3 p1 = new Vector3(upper[next].x, upperY, upper[next].y);
            Vector3 p2 = new Vector3(lower[next].x, lowerY, lower[next].y);
            Vector3 p3 = new Vector3(lower[i].x, lowerY, lower[i].y);

            Vector3 mid = (p0 + p1 + p2 + p3) * 0.25f;
            Vector3 radial = new Vector3(mid.x, 0f, mid.z);
            if (flipRadial) radial = -radial;
            Vector3 outward = verticalBias + (radialOutward || flipRadial || verticalBias == Vector3.zero ? radial * 0.6f : Vector3.zero);
            if (outward.sqrMagnitude < 0.0001f) outward = Vector3.up;

            AddQuadFace(verts, tris, uvs, p0, p1, p2, p3, outward);
        }
    }

    private static Mesh BuildRoundedPrism(float width, float height, float depth, float radius, int arcSegments)
    {
        List<Vector2> loop = BuildRoundedRectPerimeter(width * 0.5f, depth * 0.5f, radius, arcSegments);
        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();
        AddCap(verts, tris, uvs, loop, height * 0.5f, true);
        return FinalizeMesh(verts, tris, uvs);
    }

    private static List<Vector2> BuildRoundedRectPerimeter(float halfW, float halfD, float r, int arcSegments)
    {
        var pts = new List<Vector2>((arcSegments + 1) * 4);
        float cx = Mathf.Max(0.001f, halfW - r);
        float cz = Mathf.Max(0.001f, halfD - r);
        // Counter-clockwise when viewed from +Y: (+X,+Z) -> (-X,+Z) -> (-X,-Z) -> (+X,-Z)
        Vector2[] centers =
        {
            new Vector2(cx, cz),
            new Vector2(-cx, cz),
            new Vector2(-cx, -cz),
            new Vector2(cx, -cz)
        };
        float[] startAngles = { 0f, Mathf.PI * 0.5f, Mathf.PI, Mathf.PI * 1.5f };

        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 c = centers[corner];
            float a0 = startAngles[corner];
            for (int s = 0; s <= arcSegments; s++)
            {
                float a = a0 + (Mathf.PI * 0.5f) * (s / (float)arcSegments);
                pts.Add(new Vector2(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r));
            }
        }
        return pts;
    }

    private static void AddCap(List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector2> loop, float y, bool top)
    {
        int centerIdx = verts.Count;
        verts.Add(new Vector3(0f, y, 0f));
        uvs.Add(new Vector2(0.5f, 0.5f));

        int start = verts.Count;
        for (int i = 0; i < loop.Count; i++)
        {
            verts.Add(new Vector3(loop[i].x, y, loop[i].y));
            uvs.Add(new Vector2(loop[i].x + 0.5f, loop[i].y + 0.5f));
        }

        Vector3 outward = top ? Vector3.up : Vector3.down;
        for (int i = 0; i < loop.Count; i++)
        {
            int next = (i + 1) % loop.Count;
            AddVerifiedTri(verts, tris, centerIdx, start + i, start + next, outward);
        }
    }

    private static void AddRing(List<Vector3> verts, List<int> tris, List<Vector2> uvs, List<Vector2> upper, float upperY, List<Vector2> lower, float lowerY)
    {
        int n = upper.Count;
        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            Vector3 p0 = new Vector3(upper[i].x, upperY, upper[i].y);
            Vector3 p1 = new Vector3(upper[next].x, upperY, upper[next].y);
            Vector3 p2 = new Vector3(lower[next].x, lowerY, lower[next].y);
            Vector3 p3 = new Vector3(lower[i].x, lowerY, lower[i].y);

            Vector3 mid = (p0 + p1 + p2 + p3) * 0.25f;
            Vector3 outward = new Vector3(mid.x, (upperY - lowerY) >= 0f ? (mid.y * 0.5f) : 0f, mid.z);
            if (outward.sqrMagnitude < 0.0001f) outward = Vector3.up;

            AddQuadFace(verts, tris, uvs, p0, p1, p2, p3, outward);
        }
    }

    private static Mesh BuildGoldIngotMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();

        // Chamfered trapezoid gold bar: wide base, slightly narrower beveled top
        Vector3[] bot =
        {
            new Vector3(-0.46f, -0.26f, -0.30f),
            new Vector3(0.46f, -0.26f, -0.30f),
            new Vector3(0.46f, -0.26f, 0.30f),
            new Vector3(-0.46f, -0.26f, 0.30f)
        };
        Vector3[] mid =
        {
            new Vector3(-0.38f, 0.14f, -0.22f),
            new Vector3(0.38f, 0.14f, -0.22f),
            new Vector3(0.38f, 0.14f, 0.22f),
            new Vector3(-0.38f, 0.14f, 0.22f)
        };
        Vector3[] top =
        {
            new Vector3(-0.30f, 0.28f, -0.15f),
            new Vector3(0.30f, 0.28f, -0.15f),
            new Vector3(0.30f, 0.28f, 0.15f),
            new Vector3(-0.30f, 0.28f, 0.15f)
        };

        AddQuadFace(verts, tris, uvs, top[0], top[1], top[2], top[3], Vector3.up);
        AddQuadFace(verts, tris, uvs, bot[0], bot[3], bot[2], bot[1], Vector3.down);
        for (int i = 0; i < 4; i++)
        {
            int n = (i + 1) % 4;
            Vector3 sideOut = ((bot[i] + bot[n]) * 0.5f);
            sideOut.y = 0.2f;
            AddQuadFace(verts, tris, uvs, mid[i], mid[n], bot[n], bot[i], sideOut);
            AddQuadFace(verts, tris, uvs, top[i], top[n], mid[n], mid[i], sideOut + Vector3.up * 0.4f);
        }
        return FinalizeMesh(verts, tris, uvs);
    }

    private static Mesh BuildOctagonalGemMesh(float radius, float height, float tableScale)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();

        int sides = 8;
        var bot = new List<Vector2>(sides);
        var mid = new List<Vector2>(sides);
        var top = new List<Vector2>(sides);
        for (int i = 0; i < sides; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / sides;
            float rx = Mathf.Cos(a) * radius;
            float rz = Mathf.Sin(a) * radius * 0.85f;
            bot.Add(new Vector2(rx * 0.85f, rz * 0.85f));
            mid.Add(new Vector2(rx, rz));
            top.Add(new Vector2(rx * (1f - tableScale), rz * (1f - tableScale)));
        }
        AddCap(verts, tris, uvs, top, height, true);
        AddCap(verts, tris, uvs, bot, -height * 0.7f, false);
        AddRing(verts, tris, uvs, top, height, mid, height * 0.25f);
        AddRing(verts, tris, uvs, mid, height * 0.25f, bot, -height * 0.7f);
        return FinalizeMesh(verts, tris, uvs);
    }

    private static Mesh BuildDiamondMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();

        int sides = 8;
        var table = new List<Vector2>(sides);
        var girdle = new List<Vector2>(sides);
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            girdle.Add(new Vector2(Mathf.Cos(a) * 0.48f, Mathf.Sin(a) * 0.48f));
            table.Add(new Vector2(Mathf.Cos(a) * 0.28f, Mathf.Sin(a) * 0.28f));
        }

        AddCap(verts, tris, uvs, table, 0.34f, true);
        AddRing(verts, tris, uvs, table, 0.34f, girdle, 0.08f);

        // Pavilion down to pointed culet
        Vector3 culet = new Vector3(0f, -0.44f, 0f);
        for (int i = 0; i < sides; i++)
        {
            int n = (i + 1) % sides;
            Vector3 p0 = new Vector3(girdle[i].x, 0.08f, girdle[i].y);
            Vector3 p1 = new Vector3(girdle[n].x, 0.08f, girdle[n].y);
            Vector3 outward = ((p0 + p1) * 0.5f + Vector3.down * 0.5f).normalized;
            int idx = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(culet);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
            AddVerifiedTri(verts, tris, idx, idx + 1, idx + 2, outward);
        }

        return FinalizeMesh(verts, tris, uvs);
    }

    private static Mesh BuildCushionGemMesh()
    {
        return BuildRoundedBeveledBox(0.76f, 0.56f, 0.76f, 0.20f, 0.16f, 2);
    }

    private static Mesh BuildCrystalClusterMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();

        AddCrystalSpire(verts, tris, uvs, Vector3.zero, Quaternion.identity, 0.28f, 0.44f, 0.20f);
        AddCrystalSpire(verts, tris, uvs, new Vector3(-0.22f, -0.06f, 0.06f), Quaternion.Euler(0f, 15f, 18f), 0.17f, 0.28f, 0.14f);
        AddCrystalSpire(verts, tris, uvs, new Vector3(0.21f, -0.08f, -0.06f), Quaternion.Euler(-8f, -20f, -16f), 0.16f, 0.24f, 0.12f);
        return FinalizeMesh(verts, tris, uvs);
    }

    private static void AddCrystalSpire(List<Vector3> verts, List<int> tris, List<Vector2> uvs,
        Vector3 offset, Quaternion rot, float radius, float bodyHalfH, float tipH)
    {
        const int sides = 6;
        Vector3[] bot = new Vector3[sides];
        Vector3[] top = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            Vector3 xz = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            bot[i] = offset + rot * (xz + Vector3.down * bodyHalfH);
            top[i] = offset + rot * (xz + Vector3.up * (bodyHalfH * 0.5f));
        }
        Vector3 tip = offset + rot * (Vector3.up * (bodyHalfH * 0.5f + tipH));
        Vector3 baseCenter = offset + rot * (Vector3.down * bodyHalfH);

        for (int i = 0; i < sides; i++)
        {
            int n = (i + 1) % sides;
            Vector3 sideOut = rot * ((new Vector3(Mathf.Cos((i + 0.5f) * Mathf.PI * 2f / sides), 0f, Mathf.Sin((i + 0.5f) * Mathf.PI * 2f / sides))));
            AddQuadFace(verts, tris, uvs, top[i], top[n], bot[n], bot[i], sideOut);

            int idx = verts.Count;
            verts.Add(top[i]); verts.Add(top[n]); verts.Add(tip);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
            AddVerifiedTri(verts, tris, idx, idx + 1, idx + 2, sideOut + (rot * Vector3.up) * 0.5f);

            int bIdx = verts.Count;
            verts.Add(bot[i]); verts.Add(bot[n]); verts.Add(baseCenter);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
            AddVerifiedTri(verts, tris, bIdx, bIdx + 1, bIdx + 2, rot * Vector3.down);
        }
    }

    private static Mesh BuildBipyramidMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        var uvs = new List<Vector2>();

        const int sides = 6;
        Vector3[] ring = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            ring[i] = new Vector3(Mathf.Cos(a) * 0.44f, 0f, Mathf.Sin(a) * 0.44f);
        }
        Vector3 apexTop = new Vector3(0f, 0.45f, 0f);
        Vector3 apexBot = new Vector3(0f, -0.45f, 0f);

        for (int i = 0; i < sides; i++)
        {
            int n = (i + 1) % sides;
            Vector3 radial = (ring[i] + ring[n]).normalized;
            int tIdx = verts.Count;
            verts.Add(ring[i]); verts.Add(ring[n]); verts.Add(apexTop);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
            AddVerifiedTri(verts, tris, tIdx, tIdx + 1, tIdx + 2, radial + Vector3.up * 0.6f);

            int bIdx = verts.Count;
            verts.Add(ring[i]); verts.Add(ring[n]); verts.Add(apexBot);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
            AddVerifiedTri(verts, tris, bIdx, bIdx + 1, bIdx + 2, radial + Vector3.down * 0.6f);
        }
        return FinalizeMesh(verts, tris, uvs);
    }

    private static void AddQuadFace(List<Vector3> verts, List<int> tris, List<Vector2> uvs,
        Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outward)
    {
        int start = verts.Count;
        verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
        uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));

        AddVerifiedTri(verts, tris, start, start + 1, start + 2, outward);
        AddVerifiedTri(verts, tris, start, start + 2, start + 3, outward);
    }

    private static void AddVerifiedTri(List<Vector3> verts, List<int> tris, int i0, int i1, int i2, Vector3 outward)
    {
        Vector3 n = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
        if (Vector3.Dot(n, outward) >= 0f)
        {
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
        }
        else
        {
            tris.Add(i0); tris.Add(i2); tris.Add(i1);
        }
    }

    private static Mesh FinalizeMesh(List<Vector3> verts, List<int> tris, List<Vector2> uvs)
    {
        Mesh mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.SetUVs(0, uvs);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
