using System.Collections;
using UnityEngine;

public sealed class TunnelPortalView : MonoBehaviour
{
    private const int RimSegments = 12;
    private const float OpenDuration = 0.18f;
    private const float CloseDuration = 0.16f;

    private Transform darkOpening;
    private Transform outerRim;
    private Transform innerGlow;
    private ParticleSystem dustParticles;
    private Material openingMaterial;
    private Material rimMaterial;
    private Material glowMaterial;
    private Material dustMaterial;
    private Mesh openingMesh;
    private Mesh rimMesh;
    private Mesh glowMesh;
    private readonly Mesh[] rockMeshes = new Mesh[RimSegments];
    private MaterialPropertyBlock propertyBlock;
    private Coroutine animationRoutine;
    private bool isClosing;

    public Transform DarkOpening => darkOpening;
    public Transform OuterRim => outerRim;
    public Transform InnerGlow => innerGlow;
    public ParticleSystem DustParticles => dustParticles;

    public static GameObject Create(
        string objectName,
        Vector3 position,
        float pathTopY,
        Color openingColor,
        Color rimColor,
        Color glowColor)
    {
        GameObject root = new GameObject(objectName);
        root.transform.position = new Vector3(position.x, pathTopY, position.z);
        TunnelPortalView view = root.AddComponent<TunnelPortalView>();
        view.Initialize(openingColor, rimColor, glowColor);
        view.PlayOpen();
        return root;
    }

    public void Initialize(Color openingColor, Color rimColor, Color glowColor)
    {
        StopAnimation();
        ClearGeneratedChildren();

        openingMaterial = CreateTransparentMaterial("TunnelOpening", WithAlpha(openingColor, 0.96f));
        rimMaterial = CreateTransparentMaterial("TunnelRim", WithAlpha(rimColor, 0.98f));
        glowMaterial = CreateTransparentMaterial("TunnelGlow", WithAlpha(glowColor, 0.35f));
        dustMaterial = CreateParticleMaterial("TunnelDust", new Color(0.78f, 0.56f, 0.34f, 0.52f));

        darkOpening = CreateMeshChild(
            "DarkOpening",
            BoostWorldFxMeshUtility.CreateEllipse(0.43f, 0.30f, 32, 0.026f),
            openingMaterial,
            ref openingMesh);
        outerRim = CreateMeshChild(
            "OuterRim",
            BoostWorldFxMeshUtility.CreateEllipseAnnulus(0.62f, 0.44f, 0.45f, 0.33f, 32, 0.050f),
            rimMaterial,
            ref rimMesh);
        innerGlow = CreateMeshChild(
            "InnerGlow",
            BoostWorldFxMeshUtility.CreateEllipseAnnulus(0.48f, 0.35f, 0.44f, 0.31f, 32, 0.067f),
            glowMaterial,
            ref glowMesh);

        CreateRockSegments(rimColor);
        CreateDustParticles();
    }

    public void PlayOpen()
    {
        isClosing = false;
        StopAnimation();
        if (dustParticles != null)
        {
            dustParticles.Clear(true);
            dustParticles.Play(true);
        }

        if (!Application.isPlaying)
        {
            transform.localScale = Vector3.one;
            SetVisualAlpha(1f);
            return;
        }

        animationRoutine = StartCoroutine(AnimateOpen());
    }

    public void DismissAndDestroy()
    {
        if (isClosing) return;
        isClosing = true;
        StopAnimation();
        
        if (!Application.isPlaying || !isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
            return;
        }

        animationRoutine = StartCoroutine(AnimateClose());
    }

    private IEnumerator AnimateOpen()
    {
        transform.localScale = Vector3.one * 0.72f;
        SetVisualAlpha(0f);
        float elapsed = 0f;
        while (elapsed < OpenDuration && this != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / OpenDuration);
            float eased = t < 0.75f
                ? Mathf.Lerp(0.72f, 1.04f, t / 0.75f)
                : Mathf.Lerp(1.04f, 1f, (t - 0.75f) / 0.25f);
            transform.localScale = Vector3.one * eased;
            SetVisualAlpha(Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        if (this != null)
        {
            transform.localScale = Vector3.one;
            SetVisualAlpha(1f);
            animationRoutine = null;
        }
    }

    private IEnumerator AnimateClose()
    {
        Vector3 startScale = transform.localScale;
        float elapsed = 0f;
        while (elapsed < CloseDuration && this != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / CloseDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, eased);
            SetVisualAlpha(1f - eased);
            yield return null;
        }

        if (this != null)
            Destroy(gameObject);
    }

    private void CreateRockSegments(Color rimColor)
    {
        for (int i = 0; i < RimSegments; i++)
        {
            float angle = i * Mathf.PI * 2f / RimSegments;
            GameObject rock = new GameObject("RockSegment" + i, typeof(MeshFilter), typeof(MeshRenderer));
            rock.transform.SetParent(transform, false);
            rock.transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
            rock.transform.localScale = new Vector3(
                1f + Mathf.Sin(i * 1.37f) * 0.07f,
                1f + Mathf.Cos(i * 1.91f) * 0.10f,
                1f + Mathf.Sin(i * 2.17f) * 0.06f);
            MeshFilter filter = rock.GetComponent<MeshFilter>();
            rockMeshes[i] = BoostWorldFxMeshUtility.CreateRockSegment(
                angle, Mathf.PI * 2f / RimSegments * 0.84f, 0.62f, 0.44f, i);
            filter.sharedMesh = rockMeshes[i];
            MeshRenderer renderer = rock.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = rimMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }

    private void CreateDustParticles()
    {
        GameObject dustObject = new GameObject("DustParticles", typeof(ParticleSystem));
        dustObject.transform.SetParent(transform, false);
        dustObject.transform.localPosition = new Vector3(0f, 0.10f, 0f);
        dustObject.SetActive(false);
        dustParticles = dustObject.GetComponent<ParticleSystem>();

        ParticleSystem.MainModule main = dustParticles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.72f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.58f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
        main.startColor = new Color(0.78f, 0.56f, 0.34f, 0.55f);
        main.maxParticles = 14;

        ParticleSystem.EmissionModule emission = dustParticles.emission;
        emission.enabled = true;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 7, 11, 1, 0.03f) });

        ParticleSystem.ShapeModule shape = dustParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.40f;

        ParticleSystemRenderer renderer = dustParticles.GetComponent<ParticleSystemRenderer>();
        renderer.material = dustMaterial;
        dustObject.SetActive(true);
    }

    private Transform CreateMeshChild(string objectName, Mesh mesh, Material material, ref Mesh meshReference)
    {
        GameObject child = new GameObject(objectName, typeof(MeshFilter), typeof(MeshRenderer));
        child.transform.SetParent(transform, false);
        child.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = child.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        meshReference = mesh;
        return child.transform;
    }

    private void SetVisualAlpha(float alpha)
    {
        SetRendererAlpha(darkOpening, 0.96f * alpha);
        SetRendererAlpha(outerRim, 0.98f * alpha);
        SetRendererAlpha(innerGlow, 0.35f * alpha);

        for (int i = 0; i < RimSegments; i++)
        {
            Transform rock = transform.Find("RockSegment" + i);
            SetRendererAlpha(rock, 0.98f * alpha);
        }
    }

    private void SetRendererAlpha(Transform visual, float alpha)
    {
        if (visual == null) return;
        Renderer renderer = visual.GetComponent<Renderer>();
        if (renderer == null) return;
        Material material = renderer.sharedMaterial;
        Color color = material != null && material.HasProperty("_BaseColor")
            ? material.GetColor("_BaseColor")
            : material != null ? material.color : Color.white;
        color.a = alpha;
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
        propertyBlock.Clear();
        propertyBlock.SetColor("_BaseColor", color);
        propertyBlock.SetColor("_Color", color);
        renderer.SetPropertyBlock(propertyBlock);
    }

    private void ClearGeneratedChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }

        DestroyOwnedResources();
        darkOpening = null;
        outerRim = null;
        innerGlow = null;
        dustParticles = null;
        openingMesh = null;
        rimMesh = null;
        glowMesh = null;
        for (int i = 0; i < rockMeshes.Length; i++) rockMeshes[i] = null;
    }

    private void StopAnimation()
    {
        if (animationRoutine != null)
        {
            StopCoroutine(animationRoutine);
            animationRoutine = null;
        }
    }

    private void OnDestroy()
    {
        StopAnimation();
        DestroyOwnedResources();
    }

    private void DestroyOwnedResources()
    {
        DestroyResource(openingMaterial);
        DestroyResource(rimMaterial);
        DestroyResource(glowMaterial);
        DestroyResource(dustMaterial);
        DestroyResource(openingMesh);
        DestroyResource(rimMesh);
        DestroyResource(glowMesh);
        for (int i = 0; i < rockMeshes.Length; i++)
            DestroyResource(rockMeshes[i]);
        openingMaterial = null;
        rimMaterial = null;
        glowMaterial = null;
        dustMaterial = null;
        openingMesh = null;
        rimMesh = null;
        glowMesh = null;
        for (int i = 0; i < rockMeshes.Length; i++) rockMeshes[i] = null;
    }

    private static Material CreateTransparentMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        Material material = new Material(shader) { name = name, color = color };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", Texture2D.whiteTexture);
        ConfigureTransparent(material);
        return material;
    }

    private static Material CreateParticleMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        Material material = new Material(shader) { name = name, color = color };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", Texture2D.whiteTexture);
        ConfigureTransparent(material);
        return material;
    }

    private static void ConfigureTransparent(Material material)
    {
        if (material == null) return;
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        material.renderQueue = 3000;
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private static void DestroyResource(Object resource)
    {
        if (resource == null) return;
        if (Application.isPlaying) Destroy(resource);
        else DestroyImmediate(resource);
    }
}
