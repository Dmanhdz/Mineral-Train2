using System.Collections.Generic;
using UnityEngine;

/// <summary>Inward chamfer of a unit cube. All six outer support planes stay +/- .5.</summary>
public static class TrainBevelGeometry
{
    public readonly struct Data
    {
        public readonly Vector3[] vertices;
        public readonly int[] triangles;
        public readonly Vector2[] uv;
        public Data(Vector3[] vertices, int[] triangles, Vector2[] uv)
        { this.vertices = vertices; this.triangles = triangles; this.uv = uv; }
    }

    public static Vector3 BevelForSize(Vector3 size, float fraction)
    {
        size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        float width = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * Mathf.Clamp(fraction, .02f, .25f);
        return new Vector3(width / Mathf.Max(size.x, .0001f), width / Mathf.Max(size.y, .0001f), width / Mathf.Max(size.z, .0001f));
    }

    public static Data Build(Vector3 bevel)
    {
        bevel = new Vector3(Mathf.Clamp(bevel.x, .001f, .25f), Mathf.Clamp(bevel.y, .001f, .25f), Mathf.Clamp(bevel.z, .001f, .25f));
        Vector3 inner = Vector3.one * .5f - bevel;
        var vertices = new List<Vector3>(96);
        var triangles = new List<int>(132);
        var uv = new List<Vector2>(96);
        for (int axis = 0; axis < 3; axis++)
        {
            int b = (axis + 1) % 3, c = (axis + 2) % 3;
            foreach (float sign in new[] { -1f, 1f })
            {
                Vector3 normal = Vector3.zero; normal[axis] = sign;
                var face = new Vector3[4];
                for (int i = 0; i < 4; i++)
                {
                    face[i][axis] = sign * .5f;
                    face[i][b] = (i == 0 || i == 3 ? -1 : 1) * inner[b];
                    face[i][c] = (i < 2 ? -1 : 1) * inner[c];
                }
                AddFace(vertices, triangles, uv, face, normal);
            }
        }
        for (int along = 0; along < 3; along++)
        {
            int b = (along + 1) % 3, c = (along + 2) % 3;
            foreach (float sb in new[] { -1f, 1f })
                foreach (float sc in new[] { -1f, 1f })
                {
                    var face = new Vector3[4];
                    for (int i = 0; i < 4; i++)
                    {
                        face[i][along] = (i < 2 ? -1 : 1) * inner[along];
                        face[i][b] = sb * (i == 0 || i == 3 ? .5f : inner[b]);
                        face[i][c] = sc * (i == 0 || i == 3 ? inner[c] : .5f);
                    }
                    Vector3 normal = Vector3.zero; normal[b] = sb; normal[c] = sc;
                    AddFace(vertices, triangles, uv, face, normal);
                }
        }
        foreach (float x in new[] { -1f, 1f })
            foreach (float y in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    AddFace(vertices, triangles, uv, new[] {
                        new Vector3(x * .5f, y * inner.y, z * inner.z),
                        new Vector3(x * inner.x, y * .5f, z * inner.z),
                        new Vector3(x * inner.x, y * inner.y, z * .5f)
                    }, new Vector3(x, y, z));
        return new Data(vertices.ToArray(), triangles.ToArray(), uv.ToArray());
    }

    private static void AddFace(List<Vector3> vertices, List<int> triangles, List<Vector2> uv, Vector3[] face, Vector3 outward)
    {
        int start = vertices.Count;
        foreach (Vector3 v in face) { vertices.Add(v); uv.Add(new Vector2(v.x + .5f, v.z + .5f)); }
        bool reverse = Vector3.Dot(Vector3.Cross(face[1] - face[0], face[2] - face[0]), outward) < 0f;
        for (int i = 1; i < face.Length - 1; i++)
        {
            triangles.Add(start); triangles.Add(start + (reverse ? i + 1 : i)); triangles.Add(start + (reverse ? i : i + 1));
        }
    }
}
