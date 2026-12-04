using UnityEngine;

/// <summary>Reusable closed octagonal tube with socket collars and end caps.
/// Vertex radii are the same values used by the coupling certificate.</summary>
public static class TrainCouplerMeshGeometry
{
    public const int Sides = 8;
    public sealed class Buffer
    {
        public readonly Vector3[] vertices, normals;
        public readonly int[] triangles;
        public Buffer(int rings)
        {
            vertices = new Vector3[rings * Sides + 2]; normals = new Vector3[vertices.Length];
            triangles = new int[(rings - 1) * Sides * 6 + Sides * 6];
            int n = 0;
            for (int r = 0; r < rings - 1; r++) for (int s = 0; s < Sides; s++)
            {
                int a = r * Sides + s, b = r * Sides + (s + 1) % Sides, c = a + Sides, d = b + Sides;
                triangles[n++] = a; triangles[n++] = b; triangles[n++] = c;
                triangles[n++] = b; triangles[n++] = d; triangles[n++] = c;
            }
            for (int s = 0; s < Sides; s++)
            {
                triangles[n++] = rings * Sides; triangles[n++] = (s + 1) % Sides; triangles[n++] = s;
                triangles[n++] = rings * Sides + 1; triangles[n++] = (rings - 1) * Sides + s; triangles[n++] = (rings - 1) * Sides + (s + 1) % Sides;
            }
        }
    }

    public static bool Build(Vector3[] points, float gridSize, Buffer buffer)
    {
        if (points == null || points.Length != TrainPresentationGeometry.CertifiedLinkPoints || buffer == null ||
            buffer.vertices.Length != points.Length * Sides + 2) return false;
        Vector3 firstTangent = Vector3.forward, lastTangent = Vector3.forward;
        for (int r = 0; r < points.Length; r++)
        {
            Vector3 tangent = Vector3.zero;
            for (int j = r + 1; j < points.Length; j++) if ((points[j] - points[r]).sqrMagnitude > .00000001f) { tangent = points[j] - points[r]; break; }
            if (tangent.sqrMagnitude < .00000001f)
                for (int j = r - 1; j >= 0; j--) if ((points[r] - points[j]).sqrMagnitude > .00000001f) { tangent = points[r] - points[j]; break; }
            if (tangent.sqrMagnitude < .00000001f) return false;
            tangent.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
            if (right.sqrMagnitude < .00000001f) right = Vector3.right;
            Vector3 up = Vector3.Cross(tangent, right).normalized;
            if (r == 0) firstTangent = tangent; if (r == points.Length - 1) lastTangent = tangent;
            float radius = TrainPresentationGeometry.RenderRadius(r, points.Length, gridSize);
            for (int s = 0; s < Sides; s++)
            {
                float angle = s * (2f * Mathf.PI / Sides);
                Vector3 normal = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                int index = r * Sides + s; buffer.vertices[index] = points[r] + normal * radius; buffer.normals[index] = normal;
            }
        }
        buffer.vertices[points.Length * Sides] = points[0]; buffer.normals[points.Length * Sides] = -firstTangent;
        buffer.vertices[points.Length * Sides + 1] = points[points.Length - 1]; buffer.normals[points.Length * Sides + 1] = lastTangent;
        return true;
    }
}
