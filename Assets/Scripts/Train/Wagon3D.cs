using UnityEngine;

public class Wagon3D : MonoBehaviour
{
    public MineralType mineralType;
    public Color mineralColor;
    public MeshRenderer mineralRenderer;
    
    private Material _originalMaterial;

    private struct MatKey : System.IEquatable<MatKey>
    {
        public Material baseMat;
        public Color color;
        public bool Equals(MatKey other) => baseMat == other.baseMat && color == other.color;
        public override int GetHashCode() => (baseMat != null ? baseMat.GetHashCode() : 0) ^ color.GetHashCode();
    }

    private static System.Collections.Generic.Dictionary<MatKey, Material> _materialCache = new System.Collections.Generic.Dictionary<MatKey, Material>();

    private void Awake()
    {
        if (mineralRenderer != null) _originalMaterial = mineralRenderer.sharedMaterial;
    }

    public void SetMineral(MineralType type, Color color)
    {
        mineralType = type;
        mineralColor = color;
        if (mineralRenderer != null)
        {
            if (_originalMaterial == null) _originalMaterial = mineralRenderer.sharedMaterial;
            
            MatKey key = new MatKey { baseMat = _originalMaterial, color = color };
            if (!_materialCache.TryGetValue(key, out Material mat))
            {
                mat = new Material(_originalMaterial);
                mat.color = color;
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", color);
                _materialCache[key] = mat;
            }
            mineralRenderer.sharedMaterial = mat;
        }
    }
}