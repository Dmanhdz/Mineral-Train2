using System.Collections.Generic;
using UnityEngine;

/// <summary>Explicit prefab cube targets only; cargo/wheels and transforms stay authored.</summary>
[DisallowMultipleComponent]
public sealed class TrainBodyBevel3D : MonoBehaviour
{
    public MeshFilter[] targets;
    public Mesh sourceCube;
    [Range(.02f, .25f)] public float bevelFraction = .16f;
    private sealed class Shared { public Mesh mesh; public int users; }
    private struct Applied { public MeshFilter filter; public Mesh original; public Vector3 key; }
    private static readonly Dictionary<Vector3, Shared> meshes = new Dictionary<Vector3, Shared>();
    private readonly List<Applied> applied = new List<Applied>(9);

    private void OnEnable() { if (Application.isPlaying) Apply(); }
    private void OnDisable() { Restore(); }
    private void OnDestroy() { Restore(); }

    public void Apply()
    {
        if (applied.Count != 0 || targets == null || sourceCube == null) return;
        foreach (MeshFilter target in targets)
        {
            if (target == null || target.sharedMesh == null) continue;
            Mesh original = target.sharedMesh;
            // This is not a generic mesh override. Refuse a changed authored asset.
            if (original != sourceCube || original.bounds.center.sqrMagnitude > .00000001f ||
                (original.bounds.size - Vector3.one).sqrMagnitude > .00000001f) continue;
            Vector3 key = TrainBevelGeometry.BevelForSize(target.transform.localScale, bevelFraction);
            if (!meshes.TryGetValue(key, out Shared entry))
            {
                TrainBevelGeometry.Data data = TrainBevelGeometry.Build(key);
                var mesh = new Mesh { name = "TrainChamfer_UnitCube", hideFlags = HideFlags.DontSave };
                mesh.vertices = data.vertices; mesh.triangles = data.triangles; mesh.uv = data.uv;
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                if ((mesh.bounds.center - original.bounds.center).sqrMagnitude > .00000001f ||
                    (mesh.bounds.size - original.bounds.size).sqrMagnitude > .00000001f)
                { DestroyMesh(mesh); continue; }
                entry = new Shared { mesh = mesh }; meshes.Add(key, entry);
            }
            entry.users++;
            applied.Add(new Applied { filter = target, original = original, key = key });
            target.sharedMesh = entry.mesh;
        }
    }

    public void Restore()
    {
        foreach (Applied item in applied)
        {
            if (!meshes.TryGetValue(item.key, out Shared entry)) continue;
            if (item.filter != null && item.filter.sharedMesh == entry.mesh) item.filter.sharedMesh = item.original;
            if (--entry.users == 0) { meshes.Remove(item.key); DestroyMesh(entry.mesh); }
        }
        applied.Clear();
    }

    private static void DestroyMesh(Mesh mesh)
    {
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
    }
}
