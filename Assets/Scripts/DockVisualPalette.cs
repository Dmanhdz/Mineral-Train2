using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class DockVisualPalette
{
    public static readonly Color TrackMarkerOuter = new Color(0.431f, 0.204f, 0.094f, 1f);
    public static readonly Color TrackMarkerInner = new Color(1.000f, 0.667f, 0.200f, 1f);
    public static readonly Color TrackMarkerHighlight = new Color(1.000f, 0.878f, 0.659f, 1f);
    public static readonly Color TrackMarkerDimOuter = new Color(0.435f, 0.384f, 0.333f, 1f);
    public static readonly Color TrackMarkerDimInner = new Color(0.710f, 0.659f, 0.596f, 1f);

    public static readonly Color WoodDark = new Color(0.329f, 0.224f, 0.176f, 1f);
    public static readonly Color WoodMid = new Color(0.573f, 0.376f, 0.263f, 1f);
    public static readonly Color WoodLight = new Color(0.843f, 0.678f, 0.463f, 1f);
    public static readonly Color HullSlate = new Color(0.204f, 0.275f, 0.345f, 1f);
    public static readonly Color DeckCream = new Color(0.965f, 0.910f, 0.796f, 1f);
    public static readonly Color SlotRecess = new Color(0.863f, 0.780f, 0.647f, 1f);
    public static readonly Color ShadowSoft = new Color(0.08f, 0.09f, 0.11f, 0.26f);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly Dictionary<Color32, Material> OpaqueMaterials = new Dictionary<Color32, Material>();
    private static Material _shadowMaterial;
    private static Texture2D _shadowTexture;

    public static Material GetOpaqueMaterial(Color color)
    {
        Color32 key = color;
        if (OpaqueMaterials.TryGetValue(key, out Material cached) && cached != null)
            return cached;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        Material mat = new Material(shader);
        mat.name = $"DockMat_{key.r}_{key.g}_{key.b}";
        mat.hideFlags = HideFlags.HideAndDontSave;
        mat.color = color;
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 1f);
        OpaqueMaterials[key] = mat;
        return mat;
    }

    public static Material GetShadowMaterial()
    {
        if (_shadowMaterial != null) return _shadowMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        Texture2D radialTex = GetOrCreateShadowTexture();
        Material mat = new Material(shader);
        mat.name = "DockContactShadowMat";
        mat.hideFlags = HideFlags.HideAndDontSave;
        mat.color = ShadowSoft;
        mat.mainTexture = radialTex;
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, ShadowSoft);
        if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, radialTex);
        if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, radialTex);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        _shadowMaterial = mat;
        return _shadowMaterial;
    }

    private static Texture2D GetOrCreateShadowTexture()
    {
        if (_shadowTexture != null) return _shadowTexture;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "DockContactShadowTex",
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size - 0.5f;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size - 0.5f;
                float dist = Mathf.Sqrt((u / 0.47f) * (u / 0.47f) + (v / 0.45f) * (v / 0.45f));
                float t = Mathf.Clamp01((dist - 0.25f) / 0.75f);
                float alpha = 1f - (t * t * (3f - 2f * t));
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        _shadowTexture = tex;
        return _shadowTexture;
    }

    public static Color GetTrayAccentColor(MineralType type)
    {
        switch (type)
        {
            case MineralType.Gold:
                return new Color(0.985f, 0.745f, 0.125f, 1f);
            case MineralType.Emerald:
                // Saturated emerald distinct from lighter grassy terrain
                return new Color(0.105f, 0.635f, 0.245f, 1f);
            case MineralType.Diamond:
                return new Color(0.145f, 0.560f, 0.960f, 1f);
            case MineralType.Ruby:
                return new Color(0.895f, 0.165f, 0.275f, 1f);
            case MineralType.Sapphire:
                return new Color(0.560f, 0.245f, 0.905f, 1f);
            default:
                return new Color(0.840f, 0.800f, 0.730f, 1f);
        }
    }

    public static Color GetTrayRimColor(MineralType type)
    {
        return Color.Lerp(GetTrayAccentColor(type), Color.white, 0.18f);
    }

    public static Color GetTrayShadeColor(MineralType type)
    {
        return Color.Lerp(GetTrayAccentColor(type), new Color(0.08f, 0.06f, 0.10f, 1f), 0.34f);
    }

    public static Color GetIconColor(MineralType type)
    {
        Color baseColor = MineralSpawner3D.GetMineralColor(type);
        switch (type)
        {
            case MineralType.Gold:
                return Color.Lerp(baseColor, new Color(1.000f, 0.790f, 0.160f, 1f), 0.50f);
            case MineralType.Emerald:
                return Color.Lerp(baseColor, new Color(0.180f, 0.820f, 0.360f, 1f), 0.45f);
            case MineralType.Diamond:
                return Color.Lerp(baseColor, new Color(0.240f, 0.880f, 1.000f, 1f), 0.45f);
            case MineralType.Ruby:
                return Color.Lerp(baseColor, new Color(0.960f, 0.270f, 0.330f, 1f), 0.45f);
            case MineralType.Sapphire:
                return Color.Lerp(baseColor, new Color(0.620f, 0.340f, 0.960f, 1f), 0.72f);
            default:
                return new Color(0.880f, 0.850f, 0.780f, 1f);
        }
    }

    public static void ApplyColor(Renderer renderer, Color color, MaterialPropertyBlock mpb = null)
    {
        if (renderer == null) return;
        MaterialPropertyBlock block = mpb ?? new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        block.SetColor(ColorId, color);
        renderer.SetPropertyBlock(block);
    }
}
