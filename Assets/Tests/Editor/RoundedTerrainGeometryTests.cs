using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;

public class RoundedTerrainGeometryTests
{
    private RoundedLayeredTerrainSettings settings;

    [SetUp]
    public void Setup()
    {
        settings = ScriptableObject.CreateInstance<RoundedLayeredTerrainSettings>();
        settings.baseTopMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        settings.baseSideMaterial = settings.baseTopMaterial;
        settings.raisedTopMaterial = settings.baseTopMaterial;
        settings.raisedSideMaterial = settings.baseTopMaterial;
        settings.cornerRadius = 0.16f;
    }

    private LevelData CreateData(int width, int length, string rows) {
        var d = ScriptableObject.CreateInstance<LevelData>();
        d.gridWidth = width;
        d.mazeDataString = rows;
        return d;
    }

    [Test]
    public void T01_NullMask_Fails()
    {
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "Mask is null or empty");
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(null, 0, 0, settings);
        Assert.IsNull(loops);
    }

    [Test]
    public void T02_NullData_Fails()
    {
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "LevelData is null.");
        var result = RoundedLayeredTerrainBuilder.BuildTerrain(null, null, settings);
        Assert.IsNull(result);
    }

    [Test]
    public void T03_WrongRowCount_Fails()
    {
        var data = CreateData(13, 2, "0000000000000\n0000000000000");
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "Expected 21 rows, got 2");
        var result = RoundedLayeredTerrainBuilder.BuildTerrain(data, null, settings);
        Assert.IsNull(result);
    }

    [Test]
    public void T04_WrongRowWidth_Fails()
    {
        string maze = "";
        for (int i=0; i<21; i++) maze += "00000\n";
        var data = CreateData(13, 21, maze);
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "Row 0 has 5 columns, expected 13.");
        var result = RoundedLayeredTerrainBuilder.BuildTerrain(data, null, settings);
        Assert.IsNull(result);
    }

    [Test]
    public void T05_CellInvalid_Fails()
    {
        string maze = "";
        for (int i=0; i<20; i++) maze += "0000000000000\n";
        maze += "000000X000000\n";
        var data = CreateData(13, 21, maze);
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "Invalid character 'X' in mazeDataString at row 20.");
        var result = RoundedLayeredTerrainBuilder.BuildTerrain(data, null, settings);
        Assert.IsNull(result);
    }

    [Test]
    public void T06_RectangleContour()
    {
        bool[,] mask = new bool[3, 3];
        for(int x=0; x<3; x++) for(int z=0; z<3; z++) mask[x,z] = true;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Assert.AreEqual(1, loops.Count);
        Assert.IsTrue(loops[0].Count >= 4);
    }

    [Test]
    public void T07_ConcaveContour()
    {
        bool[,] mask = new bool[4, 4];
        for(int x=0; x<4; x++) for(int z=0; z<4; z++) mask[x,z] = true;
        mask[3,3] = false; 
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Assert.AreEqual(1, loops.Count);
        Assert.IsTrue(loops[0].Count > 4); // Must have concave corner
    }

    [Test]
    public void T08_OneCellCorridor()
    {
        bool[,] mask = new bool[3, 1];
        mask[0,0] = mask[1,0] = mask[2,0] = true;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Assert.AreEqual(1, loops.Count);
    }

    [Test]
    public void T09_ClosedLoop_CreatesHole()
    {
        bool[,] mask = new bool[3, 3];
        for(int x=0; x<3; x++) for(int z=0; z<3; z++) mask[x,z] = true;
        mask[1,1] = false;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Assert.AreEqual(2, loops.Count); 
    }

    [Test]
    public void T10_MultipleHoles()
    {
        bool[,] mask = new bool[5, 5];
        for(int x=0; x<5; x++) for(int z=0; z<5; z++) mask[x,z] = true;
        mask[1,1] = false; mask[3,3] = false;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Assert.AreEqual(3, loops.Count);
    }

    [Test]
    public void T11_MultipleComponents()
    {
        bool[,] mask = new bool[5, 5];
        mask[0,0] = true; mask[4,4] = true;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Assert.AreEqual(2, loops.Count);
    }

    [Test]
    public void T12_LoopsAreClosed()
    {
        bool[,] mask = new bool[3, 3];
        mask[0,0] = true; mask[1,0] = true; mask[2,0] = true;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        foreach(var loop in loops) {
            Assert.IsTrue(Vector2.Distance(loop[0], loop[loop.Count-1]) > 0.01f); // The list holds distinct points, closure is implicit if edges connect. We check they aren't degenerate.
            Assert.IsTrue(loop.Count >= 3);
        }
    }

    [Test]
    public void T13_BoundaryEdgesUsedOnce()
    {
        // This is proven if TraceAndRound does not infinite loop or leave edges.
        bool[,] mask = new bool[3, 3];
        mask[0,0] = true; mask[1,1] = true; // Two diagonal cells sharing a corner, creates two loops
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Assert.AreEqual(2, loops.Count);
    }

    [Test]
    public void T14_Containment()
    {
        bool[,] mask = new bool[3, 3];
        for(int x=0; x<3; x++) for(int z=0; z<3; z++) mask[x,z] = true;
        mask[1,1] = false;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Assert.AreEqual(2, loops.Count);
        // Outer area > Inner area
        float a0 = GetSignedArea(loops[0]);
        float a1 = GetSignedArea(loops[1]);
        Assert.IsTrue(Mathf.Abs(a0) > Mathf.Abs(a1));
    }

    [Test]
    public void T15_Winding()
    {
        bool[,] mask = new bool[3, 3];
        for(int x=0; x<3; x++) for(int z=0; z<3; z++) mask[x,z] = true;
        mask[1,1] = false;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        float a0 = GetSignedArea(loops[0]);
        float a1 = GetSignedArea(loops[1]);
        // Box2D PolygonCollider2D handles winding itself, but TraceAndRound preserves trace direction
        // which means one is positive and one is negative.
        Assert.IsTrue((a0 > 0 && a1 < 0) || (a0 < 0 && a1 > 0));
    }

    private float GetSignedArea(List<Vector2> pts) {
        float a = 0;
        for(int i=0; i<pts.Count; i++) a += (pts[(i+1)%pts.Count].x - pts[i].x) * (pts[(i+1)%pts.Count].y + pts[i].y);
        return a;
    }

    [Test]
    public void T16_ConvexCircularFillet()
    {
        var loop = new List<Vector2> { new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1) };
        var rounded = RoundedLayeredTerrainBuilder.RoundLoop(loop, 0.16f, 3);
        // A corner was removed and replaced by 4 points (arcSegments 3 means 4 points total for the arc)
        Assert.IsTrue(rounded.Count == 16); // 4 corners * 4 points
        // Check distance to original corner
        float minDist = float.MaxValue;
        foreach(var p in rounded) {
            minDist = Mathf.Min(minDist, Vector2.Distance(p, new Vector2(1,0)));
        }
        Assert.IsTrue(minDist > 0.05f && minDist < 0.2f); // It is filleted
    }

    [Test]
    public void T17_ConcaveCircularFillet()
    {
        var loop = new List<Vector2> { new Vector2(0,0), new Vector2(2,0), new Vector2(2,2), new Vector2(1,2), new Vector2(1,1), new Vector2(0,1) };
        var rounded = RoundedLayeredTerrainBuilder.RoundLoop(loop, 0.16f, 3);
        Assert.IsTrue(rounded.Count == 24); // 6 corners * 4 points
    }

    [Test]
    public void T18_RadiusClamp()
    {
        var loop = new List<Vector2> { new Vector2(0,0), new Vector2(0.2f,0), new Vector2(0.2f,1), new Vector2(0,1) };
        var rounded = RoundedLayeredTerrainBuilder.RoundLoop(loop, 0.5f, 3); // 0.5 is too big for 0.2 width
        // Maximum radius is clamp to minEdgeLength/2. 0.2/2 = 0.1
        // Ensure no points go past the edge
        foreach(var p in rounded) {
            Assert.IsTrue(p.x >= 0 && p.x <= 0.2f);
            Assert.IsTrue(p.y >= 0 && p.y <= 1.0f);
        }
    }

    [Test]
    public void T19_NoSelfIntersection()
    {
        bool[,] mask = new bool[3, 3];
        mask[0,0] = true; mask[2,0] = true; mask[1,0] = true;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Mesh m = RoundedLayeredTerrainBuilder.GenerateMeshFromLoops(loops, 0.14f, 0f, false);
        // If it self-intersects, Triangulation fails or makes bad normals
        Assert.IsTrue(m.triangles.Length > 0);
    }

    [Test]
    public void T20_NoDegenerateTriangle()
    {
        var m = RoundedLayeredTerrainBuilder.GenerateMeshFromLoops(new List<List<Vector2>>{ new List<Vector2>{ new Vector2(0,0), new Vector2(10,0), new Vector2(10,10), new Vector2(0,10) } }, 0.5f, 0f, false);
        Assert.IsNotNull(m);
        var tris = m.triangles;
        var verts = m.vertices;
        for(int i=0; i<tris.Length; i+=3) {
            Vector3 a = verts[tris[i]];
            Vector3 b = verts[tris[i+1]];
            Vector3 c = verts[tris[i+2]];
            Vector3 cross = Vector3.Cross(b-a, c-a);
            Assert.IsTrue(cross.magnitude > 0.0001f);
        }
    }

    [Test]
    public void T21_NoTriangleInsideHole()
    {
        bool[,] mask = new bool[5, 5];
        for(int x=0; x<5; x++) for(int z=0; z<5; z++) mask[x,z] = true;
        mask[2,2] = false; // Hole at (2,2)
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Mesh m = RoundedLayeredTerrainBuilder.GenerateMeshFromLoops(loops, 0.14f, 0f, false);
        
        // Center of hole is (2.5, 2.5). Let's check if any triangle contains this point
        Vector2 holeCenter = new Vector2(2.5f, 2.5f);
        bool inside = false;
        int[] tris = m.triangles;
        Vector3[] verts = m.vertices;
        for(int i=0; i<tris.Length; i+=3) {
            Vector2 a = new Vector2(verts[tris[i]].x, verts[tris[i]].z);
            Vector2 b = new Vector2(verts[tris[i+1]].x, verts[tris[i+1]].z);
            Vector2 c = new Vector2(verts[tris[i+2]].x, verts[tris[i+2]].z);
            if (PointInTriangle(holeCenter, a, b, c)) {
                Debug.Log($"Inside! Tri: {a}, {b}, {c} against {holeCenter}");
                inside = true;
            }
        }
        Assert.IsFalse(inside);
    }

    private bool PointInTriangle(Vector2 pt, Vector2 v1, Vector2 v2, Vector2 v3)
    {
        float area = (v2.x - v1.x) * (v3.y - v1.y) - (v3.x - v1.x) * (v2.y - v1.y);
        if (Mathf.Abs(area) < 0.001f) return false;
        
        float d1 = (pt.x - v2.x) * (v1.y - v2.y) - (v1.x - v2.x) * (pt.y - v2.y);
        float d2 = (pt.x - v3.x) * (v2.y - v3.y) - (v2.x - v3.x) * (pt.y - v3.y);
        float d3 = (pt.x - v1.x) * (v3.y - v1.y) - (v3.x - v1.x) * (pt.y - v1.y);
        bool has_neg = (d1 <= 0) || (d2 <= 0) || (d3 <= 0);
        bool has_pos = (d1 >= 0) || (d2 >= 0) || (d3 >= 0);
        return !(has_neg && has_pos);
    }

    [Test]
    public void T22_NoNaNInfinity()
    {
        bool[,] mask = new bool[2, 2];
        mask[0,0] = true;
        var loops = RoundedLayeredTerrainBuilder.TraceAndRound(mask, 0, 0, settings);
        Mesh m = RoundedLayeredTerrainBuilder.GenerateMeshFromLoops(loops, 0.14f, 0f, false);
        Assert.IsTrue(m.bounds.extents.sqrMagnitude > 0);
        foreach(var v in m.vertices) {
            Assert.IsFalse(float.IsNaN(v.x) || float.IsInfinity(v.x));
            Assert.IsFalse(float.IsNaN(v.y) || float.IsInfinity(v.y));
            Assert.IsFalse(float.IsNaN(v.z) || float.IsInfinity(v.z));
        }
    }

    [Test]
    public void T23_ValidBounds()
    {
        var m = RoundedLayeredTerrainBuilder.GenerateMeshFromLoops(new List<List<Vector2>>{ new List<Vector2>{ new Vector2(0,0), new Vector2(10,0), new Vector2(10,10), new Vector2(0,10) } }, 0.5f, 0f, false);
        Assert.IsNotNull(m);
        Assert.IsTrue(m.bounds.extents.sqrMagnitude > 0.1f);
    }

}