using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class RoundedLayeredTerrainBuilder
{
    public static GameObject BuildTerrain(LevelData data, Transform parent, RoundedLayeredTerrainSettings settings)
    {
        if (settings == null || !settings.Validate())
        {
            Debug.LogError("RoundedLayeredTerrainSettings is invalid or null.");
            return null;
        }

        if (data == null) { Debug.LogError("LevelData is null."); return null; }
        if (string.IsNullOrEmpty(data.mazeDataString)) { Debug.LogError("mazeDataString is empty."); return null; }
        string[] rows = data.mazeDataString.Split(new char[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (rows.Length != 21) { Debug.LogError($"Expected 21 rows, got {rows.Length}"); return null; }
        for (int i = 0; i < rows.Length; i++) {
            if (rows[i].Length != 13) { Debug.LogError($"Row {i} has {rows[i].Length} columns, expected 13."); return null; }
            foreach (char c in rows[i]) {
                if (c != '0' && c != '1' && c != '2' && c != '3' && c != '4' && c != '5' && c != '8') {
                    Debug.LogError($"Invalid character '{c}' in mazeDataString at row {i}."); return null;
                }
            }
        }
        int width = 13;
        int length = 21;

        GameObject root = new GameObject("RoundedLayeredTerrain");
        root.transform.SetParent(parent, false);


        bool[,] pathMask = new bool[width, length];
        bool[,] raisedMask = new bool[width, length];

        for (int z = 0; z < length; z++)
        {
            for (int x = 0; x < width; x++)
            {
                if (x >= rows[z].Length) continue;
                char c = rows[z][x];
                // 0: Rail, 3: Bridge, 4: Station, 5: Gate, 8: TrainStart
                if (LevelGridCellRules.IsTrack(c))
                {
                    pathMask[x, z] = true;
                }
                // 1: Raised Grass
                else if (c == '1')
                {
                    raisedMask[x, z] = true;
                }
            }
        }

        // Add background padding to Raised Mask
        int pad = 10;
        bool[,] paddedRaisedMask = new bool[width + pad * 2, length + pad * 2];
        for (int z = 0; z < length + pad * 2; z++)
        {
            for (int x = 0; x < width + pad * 2; x++)
            {
                int ox = x - pad;
                int oz = z - pad;
                if (ox >= 0 && ox < width && oz >= 0 && oz < length)
                {
                    paddedRaisedMask[x, z] = raisedMask[ox, oz];
                }
                else
                {
                    paddedRaisedMask[x, z] = true; // Fill outside with grass
                }
            }
        }

        // Generate Path Mesh
        var pathLoops = TraceAndRound(pathMask, 0, 0, settings);
        Mesh pathMesh = GenerateMeshFromLoops(pathLoops, settings.pathTopY, settings.baseBottomY, false);
        if (pathMesh == null || !ValidateMesh(pathMesh)) {
            DestroyGeneratedObject(root);
            return null;
        }
        CreateChild(root, "BaseFloor", pathMesh, settings.baseTopMaterial, settings.baseSideMaterial);

        // Generate Raised Mesh (Grass)
        var raisedLoops = TraceAndRound(paddedRaisedMask, -pad, -pad, settings);
        Mesh raisedMesh = GenerateMeshFromLoops(raisedLoops, settings.raisedTopY, settings.pathTopY, false);
        if (raisedMesh == null || !ValidateMesh(raisedMesh)) {
            DestroyGeneratedObject(root);
            return null;
        }
        CreateChild(root, "RaisedGround", raisedMesh, settings.raisedTopMaterial, settings.raisedSideMaterial);

        return root;
    }

    private static void DestroyGeneratedObject(Object target)
    {
        if (target == null) return;
        if (Application.isPlaying) Object.Destroy(target);
        else Object.DestroyImmediate(target);
    }

        private static void CreateChild(GameObject root, string name, Mesh mesh, Material topMat, Material sideMat)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(root.transform, false);
        var mf = child.AddComponent<MeshFilter>();
        var mr = child.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;
        mr.sharedMaterials = new Material[] { topMat, sideMat };
        
        // --- ADD OUTLINE CHILD ---
        // Load the outline material from Resources or find it.
        // To be safe and avoid Resource loading issues, we will just use Shader.Find.
        Shader outlineShader = Shader.Find("Custom/URP_Outline");
        if (outlineShader != null && name == "RaisedGround") // Chỉ viền khối cỏ
        {
            Material outlineMat = new Material(outlineShader);
            // Có thể chỉnh màu xanh lá đậm ở đây
            outlineMat.SetColor("_OutlineColor", new Color(0f, 0.4f, 0f, 1f));
            outlineMat.SetFloat("_OutlineWidth", 0.04f);
            
            GameObject outlineChild = new GameObject(name + "_Outline");
            outlineChild.transform.SetParent(child.transform, false);
            var omf = outlineChild.AddComponent<MeshFilter>();
            var omr = outlineChild.AddComponent<MeshRenderer>();
            omf.sharedMesh = mesh;
            omr.sharedMaterials = new Material[] { outlineMat, outlineMat };
        }
    }

    public static List<List<Vector2>> TraceAndRound(bool[,] mask, int offsetX, int offsetZ, RoundedLayeredTerrainSettings settings, int originalWidth = 13, int originalLength = 21)
    {
        if (mask == null) { Debug.LogError("Mask is null or empty"); return null; }
        int w = mask.GetLength(0);
        int h = mask.GetLength(1);

        HashSet<Edge> edges = new HashSet<Edge>();

        for (int x = 0; x < w; x++)
        {
            for (int z = 0; z < h; z++)
            {
                if (mask[x, z])
                {
                    // Add 4 edges (CCW winding)
                    // Grid mapping: x is X, z is -Z. Cell size is 1.
                    // Wait, Mineral Train grid: X is right, Z is DOWN (in world, negative Z).
                    // Top-Left is (0,0) mapping to world (0, 0, 0). (x, z) -> world (x, 0, -z)
                    
                    Vector3 w0 = LevelGridUtility.GetWorldPosition(x + offsetX - 0.5f, z + offsetZ - 0.5f, 0, originalWidth, originalLength);
                    Vector2 p0 = new Vector2(w0.x, w0.z);
                    Vector3 w1 = LevelGridUtility.GetWorldPosition(x + offsetX + 0.5f, z + offsetZ - 0.5f, 0, originalWidth, originalLength);
                    Vector2 p1 = new Vector2(w1.x, w1.z);
                    Vector3 w2 = LevelGridUtility.GetWorldPosition(x + offsetX + 0.5f, z + offsetZ + 0.5f, 0, originalWidth, originalLength);
                    Vector2 p2 = new Vector2(w2.x, w2.z);
                    Vector3 w3 = LevelGridUtility.GetWorldPosition(x + offsetX - 0.5f, z + offsetZ + 0.5f, 0, originalWidth, originalLength);
                    Vector2 p3 = new Vector2(w3.x, w3.z);

                    AddEdge(edges, p0, p3); // Left edge (going down)
                    AddEdge(edges, p3, p2); // Bottom edge (going right)
                    AddEdge(edges, p2, p1); // Right edge (going up)
                    AddEdge(edges, p1, p0); // Top edge (going left)
                }
            }
        }

        // Link edges into loops
        Dictionary<Vector2, Edge> edgeMap = new Dictionary<Vector2, Edge>();
        foreach (var e in edges)
        {
            if (!edgeMap.ContainsKey(e.v1)) edgeMap.Add(e.v1, e);
        }

        List<List<Vector2>> loops = new List<List<Vector2>>();
        while (edgeMap.Count > 0)
        {
            var startEdge = edgeMap.Values.First();
            List<Vector2> loop = new List<Vector2>();
            Edge current = startEdge;

            while (true)
            {
                loop.Add(current.v1);
                edgeMap.Remove(current.v1);
                if (edgeMap.TryGetValue(current.v2, out Edge next))
                {
                    current = next;
                }
                else
                {
                    break;
                }
            }
            
            
            // Remove collinear points
            loop = SimplifyLoop(loop);
            if (loop.Count >= 3)
            {
                // Verify loop closure and unused edges implicitly by the traversal algorithm (which removes edges from map)
                loops.Add(RoundLoop(loop, settings.cornerRadius, settings.arcSegments));
            }
            else { Debug.LogError("Loop has less than 3 points."); }

        }

        return loops;
    }

    private static void AddEdge(HashSet<Edge> edges, Vector2 v1, Vector2 v2)
    {
        Edge e = new Edge(v1, v2);
        Edge rev = new Edge(v2, v1);
        if (edges.Contains(rev))
        {
            edges.Remove(rev);
        }
        else
        {
            edges.Add(e);
        }
    }

    private static List<Vector2> SimplifyLoop(List<Vector2> loop)
    {
        List<Vector2> simple = new List<Vector2>();
        for (int i = 0; i < loop.Count; i++)
        {
            Vector2 prev = loop[(i - 1 + loop.Count) % loop.Count];
            Vector2 curr = loop[i];
            Vector2 next = loop[(i + 1) % loop.Count];

            Vector2 dir1 = (curr - prev).normalized;
            Vector2 dir2 = (next - curr).normalized;

            if (Vector2.Dot(dir1, dir2) < 0.999f)
            {
                simple.Add(curr);
            }
        }
        return simple;
    }

    public static List<Vector2> RoundLoop(List<Vector2> loop, float maxRadius, int segments)
    {
        if (maxRadius <= 0.001f) return loop;

        List<Vector2> rounded = new List<Vector2>();
        int n = loop.Count;

        for (int i = 0; i < n; i++)
        {
            Vector2 prev = loop[(i - 1 + n) % n];
            Vector2 curr = loop[i];
            Vector2 next = loop[(i + 1) % n];

            Vector2 v1 = prev - curr;
            Vector2 v2 = next - curr;

            float d1 = v1.magnitude;
            float d2 = v2.magnitude;

            float r = Mathf.Min(maxRadius, d1 * 0.45f, d2 * 0.45f);

            if (r < 0.001f)
            {
                rounded.Add(curr);
                continue;
            }

            v1.Normalize();
            v2.Normalize();

            
            // Calculate tangent points
            Vector2 t1 = curr + v1 * r;
            Vector2 t2 = curr + v2 * r;
            
            // True Circular Fillet
            float angle = Vector2.Angle(v1, v2);
            float halfAngle = angle * 0.5f * Mathf.Deg2Rad;
            float distToCenter = r / Mathf.Cos(halfAngle);
            Vector2 dirToCenter = (v1 + v2).normalized;
            Vector2 center = curr + dirToCenter * distToCenter;
            
            float startAngle = Mathf.Atan2(t1.y - center.y, t1.x - center.x);
            float endAngle = Mathf.Atan2(t2.y - center.y, t2.x - center.x);
            
            // Ensure shortest arc
            float angleDiff = endAngle - startAngle;
            if (angleDiff > Mathf.PI) startAngle += 2 * Mathf.PI;
            if (angleDiff < -Mathf.PI) endAngle += 2 * Mathf.PI;
            
            for (int s = 0; s <= segments; s++)
            {
                float t = s / (float)segments;
                float currentAngle = Mathf.Lerp(startAngle, endAngle, t);
                Vector2 p = center + new Vector2(Mathf.Cos(currentAngle), Mathf.Sin(currentAngle)) * r * Mathf.Tan(halfAngle); 
                // Wait, the radius of the circle is NOT r. 
                // The distance from vertex to tangent is r.
                // The radius of the inscribed circle is R = r * tan(halfAngle).
                float trueRadius = r * Mathf.Tan(halfAngle);
                Vector2 pt = center + new Vector2(Mathf.Cos(currentAngle), Mathf.Sin(currentAngle)) * trueRadius;
                rounded.Add(pt);
            }

        }

        return rounded;
    }

    private static bool ValidateMesh(Mesh m)
    {
        if (m == null) return false;
        if (!m.isReadable) return false;
        if (m.vertexCount == 0 || m.triangles.Length == 0) return false;
        
        Vector3[] verts = m.vertices;
        int[] tris = m.triangles;
        
        for (int i=0; i<verts.Length; i++) {
            if (float.IsNaN(verts[i].x) || float.IsInfinity(verts[i].x)) return false;
            if (float.IsNaN(verts[i].y) || float.IsInfinity(verts[i].y)) return false;
            if (float.IsNaN(verts[i].z) || float.IsInfinity(verts[i].z)) return false;
        }
        
        for (int i=0; i<tris.Length; i+=3) {
            int i0 = tris[i];
            int i1 = tris[i+1];
            int i2 = tris[i+2];
            if (i0 < 0 || i0 >= verts.Length || i1 < 0 || i1 >= verts.Length || i2 < 0 || i2 >= verts.Length) return false;
            
            Vector3 v0 = verts[i0];
            Vector3 v1 = verts[i1];
            Vector3 v2 = verts[i2];
            
            Vector3 cross = Vector3.Cross(v1 - v0, v2 - v0);
            if (cross.magnitude < 0.0001f) return false; // degenerate
        }
        
        if (m.bounds.extents.sqrMagnitude < 0.001f) return false;
        
        return true;
    }

    public static Mesh GenerateMeshFromLoops(List<List<Vector2>> loops, float topY, float bottomY, bool flipNormals)
    {
        if (loops == null || loops.Count == 0) return null;

        GameObject temp = new GameObject("TempPoly");
        var poly = temp.AddComponent<PolygonCollider2D>();
        poly.pathCount = loops.Count;
        for (int i = 0; i < loops.Count; i++)
        {
            poly.SetPath(i, loops[i].ToArray());
        }

        Mesh polyMesh = poly.CreateMesh(false, false);
        DestroyGeneratedObject(temp);

        List<Vector3> verts = new List<Vector3>();
        List<Vector3> norms = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> topTris = new List<int>();
        List<int> sideTris = new List<int>();

        // Top surface
        int[] srcTris = polyMesh.triangles;
        Vector3[] srcVerts = polyMesh.vertices;

        for (int i = 0; i < srcVerts.Length; i++)
        {
            verts.Add(new Vector3(srcVerts[i].x, topY, srcVerts[i].y));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(srcVerts[i].x, srcVerts[i].y));
        }

        for (int i = 0; i < srcTris.Length; i+=3)
        {
            if (flipNormals)
            {
                topTris.Add(srcTris[i]);
                topTris.Add(srcTris[i + 2]);
                topTris.Add(srcTris[i + 1]);
            }
            else
            {
                topTris.Add(srcTris[i]);
                topTris.Add(srcTris[i + 1]);
                topTris.Add(srcTris[i + 2]);
            }
        }

        // Side walls
        foreach (var loop in loops)
        {
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 p1 = loop[i];
                Vector2 p2 = loop[(i + 1) % loop.Count];

                int baseIdx = verts.Count;

                verts.Add(new Vector3(p1.x, topY, p1.y));
                verts.Add(new Vector3(p2.x, topY, p2.y));
                verts.Add(new Vector3(p1.x, bottomY, p1.y));
                verts.Add(new Vector3(p2.x, bottomY, p2.y));

                Vector3 normal = Vector3.Cross(Vector3.up, new Vector3(p2.x - p1.x, 0, p2.y - p1.y)).normalized;
                
                // If it's a hole, normal flips. But actually Polygon winding dictates it.
                // We just rely on consistent winding. 
                // Since we want walls to face OUTWARD, and loop winding is CCW for outer, CW for hole.
                // Vector p1->p2 is CCW. Cross(p2-p1, up) points OUTWARD. Perfect!
                
                for (int j=0; j<4; j++) norms.Add(normal);
                
                // Simple UVs for sides
                float dist = Vector2.Distance(p1, p2);
                uvs.Add(new Vector2(0, 1));
                uvs.Add(new Vector2(dist, 1));
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(dist, 0));

                sideTris.Add(baseIdx);
                sideTris.Add(baseIdx + 1);
                sideTris.Add(baseIdx + 2);

                sideTris.Add(baseIdx + 1);
                sideTris.Add(baseIdx + 3);
                sideTris.Add(baseIdx + 2);
            }
        }

        Mesh m = new Mesh();
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.vertices = verts.ToArray();
        m.normals = norms.ToArray();
        m.uv = uvs.ToArray();
        m.subMeshCount = 2;
        m.SetTriangles(topTris, 0);
        m.SetTriangles(sideTris, 1);
        m.RecalculateBounds();
        return m;
    }

    struct Edge : System.IEquatable<Edge>
    {
        public Vector2 v1;
        public Vector2 v2;
        public Edge(Vector2 a, Vector2 b) { v1 = a; v2 = b; }
        public bool Equals(Edge other) { return v1 == other.v1 && v2 == other.v2; }
        public override int GetHashCode() { return v1.GetHashCode() ^ (v2.GetHashCode() << 2); }
    }
}
