using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Owned collider-free mesh on a pooled decoration node. No Update loop.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class TrainCouplerVisual3D : MonoBehaviour
{
    private Mesh mesh;
    private MeshFilter filter;
    private MeshRenderer meshRenderer;
    private readonly TrainCouplerMeshGeometry.Buffer buffer = new TrainCouplerMeshGeometry.Buffer(TrainPresentationGeometry.CertifiedLinkPoints);
    public bool Visible => meshRenderer != null && meshRenderer.enabled;

    public bool Show(Vector3[] points, float gridSize, Material material, int layer)
    {
        if (material == null || !TrainCouplerMeshGeometry.Build(points, gridSize, buffer)) { Hide(); return false; }
        if (filter == null) filter = GetComponent<MeshFilter>();
        if (filter == null) filter = gameObject.AddComponent<MeshFilter>();
        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer == null) meshRenderer = gameObject.AddComponent<MeshRenderer>();
        if (mesh == null)
        {
            mesh = new Mesh { name = "ArticulatedCoupler (owned)", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic(); mesh.vertices = buffer.vertices; mesh.triangles = buffer.triangles;
        }
        mesh.SetVertices(buffer.vertices); mesh.SetNormals(buffer.normals); mesh.RecalculateBounds();
        filter.sharedMesh = mesh; meshRenderer.sharedMaterial = material; meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false; gameObject.layer = layer; meshRenderer.enabled = true;
        return true;
    }
    public void Hide() { if (meshRenderer != null) meshRenderer.enabled = false; }
    private void OnDisable() { Release(); }
    private void OnDestroy() { Release(); }
    private void Release()
    {
        Hide();
        if (filter != null) filter.sharedMesh = null;
        if (meshRenderer != null) meshRenderer.sharedMaterial = null;
        if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
        mesh = null;
    }
}
