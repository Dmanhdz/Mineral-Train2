using System.Collections;
using UnityEngine;

public enum BoostTargetMarkerStyle
{
    ShovelExit,
    BoomerangStation
}

public sealed class BoostTargetMarkerView : MonoBehaviour
{
    private const int RingSegments = 32;
    private const float ShowDuration = 0.20f;
    private const float DismissDuration = 0.14f;

    private BoostTargetMarkerStyle style;
    private Transform centerFill;
    private Transform outerRing;
    private Transform innerRing;
    private Transform directionArrow;
    private BoxCollider hitArea;
    private ParticleSystem sparkles;
    private Material primaryMaterial;
    private Material secondaryMaterial;
    private Material fillMaterial;
    private Material arrowMaterial;
    private Material sparkleMaterial;
    private Mesh outerMesh;
    private Mesh innerMesh;
    private Mesh fillMesh;
    private Mesh arrowMesh;
    private Coroutine animationRoutine;
    private bool isDismissing;
    private float idleTime;
    private MaterialPropertyBlock propertyBlock;

    public BoostTargetMarkerStyle Style => style;
    public Collider HitArea => hitArea;

    public void Initialize(
        BoostTargetMarkerStyle markerStyle,
        Color primaryColor,
        Color secondaryColor,
        Vector3 direction,
        Sprite icon)
    {
        style = markerStyle;
        isDismissing = false;
        idleTime = 0f;
        StopAnimation();
        ClearGeneratedChildren();

        primaryMaterial = CreateTransparentMaterial("BoostTargetPrimary", WithAlpha(primaryColor, 0.82f));
        secondaryMaterial = CreateTransparentMaterial("BoostTargetSecondary", WithAlpha(secondaryColor, 0.96f));
        fillMaterial = CreateTransparentMaterial(
            "BoostTargetFill",
            WithAlpha(primaryColor, markerStyle == BoostTargetMarkerStyle.ShovelExit ? 0.24f : 0.18f));
        arrowMaterial = CreateTransparentMaterial("BoostTargetArrow", WithAlpha(Color.Lerp(Color.white, secondaryColor, 0.35f), 0.96f));
        sparkleMaterial = CreateParticleMaterial("BoostTargetSparkles", WithAlpha(secondaryColor, 0.85f));

        float outerRadius = markerStyle == BoostTargetMarkerStyle.BoomerangStation ? 0.72f : 0.58f;
        float innerRadius = markerStyle == BoostTargetMarkerStyle.BoomerangStation ? 0.50f : 0.40f;
        if (fillMaterial != null) fillMaterial.renderQueue = 2999;
        if (primaryMaterial != null) primaryMaterial.renderQueue = 3000;
        if (secondaryMaterial != null) secondaryMaterial.renderQueue = 3002;

        centerFill = CreateMeshChild(
            "CenterFill",
            BoostWorldFxMeshUtility.CreateEllipse(innerRadius - 0.025f, innerRadius - 0.025f, RingSegments, 0f),
            fillMaterial,
            ref fillMesh);
        centerFill.localPosition = new Vector3(0f, 0.050f, 0f);
        outerRing = CreateMeshChild("OuterRing", BoostWorldFxMeshUtility.CreateAnnulus(
            outerRadius, innerRadius, RingSegments, 0f), primaryMaterial, ref outerMesh);
        innerRing = CreateMeshChild("InnerRing", BoostWorldFxMeshUtility.CreateAnnulus(
            innerRadius + 0.020f, innerRadius - 0.060f, RingSegments, 0f), secondaryMaterial, ref innerMesh);
        outerRing.localPosition = new Vector3(0f, 0.070f, 0f);
        innerRing.localPosition = new Vector3(0f, 0.090f, 0f);

        if (markerStyle == BoostTargetMarkerStyle.ShovelExit)
        {
            if (arrowMaterial != null)
            {
                arrowMaterial.renderQueue = 3005;
                arrowMaterial.color = WithAlpha(new Color(1f, 1f, 0.88f, 1f), 0.98f);
                if (arrowMaterial.HasProperty("_BaseColor"))
                    arrowMaterial.SetColor("_BaseColor", arrowMaterial.color);
            }
            
            directionArrow = CreateMeshChild(
                "DirectionArrow",
                BoostWorldFxMeshUtility.CreateChevronArrow(0.46f, 0.32f, 0.090f),
                arrowMaterial,
                ref arrowMesh);
                
            Vector3 localDir = direction.sqrMagnitude > 0.01f
                ? transform.InverseTransformDirection(direction.normalized)
                : Vector3.forward;
            // Keep the arrow inside the filled center so it never cuts a gap
            // through the circular rim at gameplay scale.
            directionArrow.localPosition = new Vector3(localDir.x * 0.12f, 0.14f, localDir.z * 0.12f);
            directionArrow.rotation = direction.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(direction.normalized, Vector3.up)
                : Quaternion.identity;
        }

        // Target mode already communicates the active boost through the HUD and
        // instruction banner. Detailed world-space icons become illegible at the
        // full-map camera scale, so both marker styles intentionally use only a
        // large, high-contrast pad (plus the Shovel direction arrow).
        _ = icon;

        GameObject hitAreaObject = new GameObject("HitArea", typeof(BoxCollider));
        hitAreaObject.transform.SetParent(transform, false);
        hitArea = hitAreaObject.GetComponent<BoxCollider>();
        hitArea.isTrigger = true;
        float hitSize = markerStyle == BoostTargetMarkerStyle.BoomerangStation ? 1.55f : 1.25f;
        hitArea.size = new Vector3(hitSize, 0.28f, hitSize);
        hitArea.center = new Vector3(0f, 0.12f, 0f);

        GameObject sparkleObject = new GameObject("Sparkles", typeof(ParticleSystem));
        sparkleObject.transform.SetParent(transform, false);
        sparkleObject.transform.localPosition = new Vector3(0f, 0.10f, 0f);
        sparkleObject.SetActive(false);
        sparkles = sparkleObject.GetComponent<ParticleSystem>();
        ConfigureSparkles(sparkles, secondaryColor, outerRadius * 0.82f);
        sparkleObject.SetActive(true);
    }

    public void PlayShow()
    {
        if (isDismissing) return;
        if (hitArea != null) hitArea.enabled = true;
        if (sparkles != null)
        {
            sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            sparkles.Clear(true);
            sparkles.Play(true);
        }

        StopAnimation();
        if (!Application.isPlaying)
        {
            transform.localScale = Vector3.one;
            SetVisualAlpha(1f);
            return;
        }

        animationRoutine = StartCoroutine(AnimateShow());
    }

    public void DisableInteraction()
    {
        if (hitArea != null) hitArea.enabled = false;
    }

    public void DismissAndDestroy()
    {
        DisableInteraction();
        isDismissing = true;
        StopAnimation();

        if (!Application.isPlaying || !isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
            return;
        }

        animationRoutine = StartCoroutine(AnimateDismiss());
    }

    private IEnumerator AnimateShow()
    {
        transform.localScale = Vector3.one * 0.65f;
        SetVisualAlpha(0f);
        float elapsed = 0f;
        while (elapsed < ShowDuration && this != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / ShowDuration);
            float eased = t < 0.72f
                ? Mathf.Lerp(0f, 1.07f, t / 0.72f)
                : Mathf.Lerp(1.07f, 1f, (t - 0.72f) / 0.28f);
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

    private IEnumerator AnimateDismiss()
    {
        Vector3 startScale = transform.localScale;
        float elapsed = 0f;
        while (elapsed < DismissDuration && this != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / DismissDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            transform.localScale = Vector3.Lerp(startScale, Vector3.one * 0.75f, eased);
            SetVisualAlpha(1f - eased);
            yield return null;
        }

        if (this != null)
            Destroy(gameObject);
    }

    private void Update()
    {
        if (isDismissing) return;

        float delta = Time.unscaledDeltaTime;
        idleTime += delta;
        float pulse = 0.99f + Mathf.Sin(idleTime * Mathf.PI * 2f / 0.90f) * 0.07f;
        if (outerRing != null) outerRing.localScale = Vector3.one * pulse;
        if (innerRing != null)
        {
            innerRing.localScale = Vector3.one * (1.01f + Mathf.Sin(idleTime * Mathf.PI * 2f / 0.90f + 1.4f) * 0.045f);
            innerRing.Rotate(0f, delta * 14f, 0f, Space.Self);
        }

        if (directionArrow != null)
        {
            float arrowPulse = 1f + Mathf.Sin(idleTime * Mathf.PI * 2f / 0.80f + 0.6f) * 0.055f;
            directionArrow.localScale = Vector3.one * arrowPulse;
        }

    }

    private void ConfigureSparkles(ParticleSystem particles, Color color, float radius)
    {
        if (particles.isPlaying)
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.55f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
        main.startColor = WithAlpha(color, 0.85f);
        main.maxParticles = 18;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = true;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8, 12, 1, 0.02f) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;

        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.material = sparkleMaterial;
    }

    private Transform CreateMeshChild(string objectName, Mesh mesh, Material material, ref Mesh meshReference)
    {
        GameObject child = new GameObject(objectName, typeof(MeshFilter), typeof(MeshRenderer));
        child.transform.SetParent(transform, false);
        MeshFilter filter = child.GetComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = child.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        meshReference = mesh;
        return child.transform;
    }

    private void SetVisualAlpha(float alpha)
    {
        SetRendererAlpha(centerFill, (style == BoostTargetMarkerStyle.ShovelExit ? 0.24f : 0.18f) * alpha);
        SetRendererAlpha(outerRing, 0.82f * alpha);
        SetRendererAlpha(innerRing, 0.96f * alpha);
        SetRendererAlpha(directionArrow, 0.98f * alpha);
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
        centerFill = null;
        outerRing = null;
        innerRing = null;
        directionArrow = null;
        hitArea = null;
        sparkles = null;
        fillMesh = null;
        outerMesh = null;
        innerMesh = null;
        arrowMesh = null;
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
        DestroyResource(primaryMaterial);
        DestroyResource(secondaryMaterial);
        DestroyResource(fillMaterial);
        DestroyResource(arrowMaterial);
        DestroyResource(sparkleMaterial);
        DestroyResource(outerMesh);
        DestroyResource(innerMesh);
        DestroyResource(fillMesh);
        DestroyResource(arrowMesh);
        primaryMaterial = null;
        secondaryMaterial = null;
        fillMaterial = null;
        arrowMaterial = null;
        sparkleMaterial = null;
        outerMesh = null;
        innerMesh = null;
        fillMesh = null;
        arrowMesh = null;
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

internal static class BoostWorldFxMeshUtility
{
    public static Mesh CreateAnnulus(float outerRadius, float innerRadius, int segments, float y)
    {
        return CreateEllipseAnnulus(outerRadius, outerRadius, innerRadius, innerRadius, segments, y);
    }

    public static Mesh CreateEllipseAnnulus(
        float outerRadiusX,
        float outerRadiusZ,
        float innerRadiusX,
        float innerRadiusZ,
        int segments,
        float y)
    {
        segments = Mathf.Max(8, segments);
        Vector3[] vertices = new Vector3[segments * 2];
        int[] triangles = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            vertices[i * 2] = new Vector3(cos * outerRadiusX, y, sin * outerRadiusZ);
            vertices[i * 2 + 1] = new Vector3(cos * innerRadiusX, y, sin * innerRadiusZ);

            int next = (i + 1) % segments;
            int triangleIndex = i * 6;
            triangles[triangleIndex] = i * 2;
            triangles[triangleIndex + 1] = i * 2 + 1;
            triangles[triangleIndex + 2] = next * 2;
            triangles[triangleIndex + 3] = i * 2 + 1;
            triangles[triangleIndex + 4] = next * 2 + 1;
            triangles[triangleIndex + 5] = next * 2;
        }

        Mesh mesh = new Mesh { name = "ProceduralAnnulus" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        return mesh;
    }

    public static Mesh CreateEllipse(float radiusX, float radiusZ, int segments, float y)
    {
        segments = Mathf.Max(8, segments);
        Vector3[] vertices = new Vector3[segments + 1];
        int[] triangles = new int[segments * 3];
        vertices[0] = new Vector3(0f, y, 0f);
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radiusX, y, Mathf.Sin(angle) * radiusZ);
            int next = (i + 1) % segments;
            int triangleIndex = i * 3;
            triangles[triangleIndex] = 0;
            triangles[triangleIndex + 1] = next + 1;
            triangles[triangleIndex + 2] = i + 1;
        }

        Mesh mesh = new Mesh { name = "ProceduralEllipse" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        return mesh;
    }

    public static Mesh CreateChevronArrow(float length, float width, float thickness)
    {
        float halfWidth = width * 0.5f;
        float shaft = length * 0.22f;
        Vector3[] vertices =
        {
            new Vector3(-halfWidth, 0f, -length * 0.5f),
            new Vector3(halfWidth, 0f, -length * 0.5f),
            new Vector3(halfWidth, 0f, shaft),
            new Vector3(width * 0.72f, 0f, shaft),
            new Vector3(0f, 0f, length * 0.5f),
            new Vector3(-width * 0.72f, 0f, shaft),
            new Vector3(-halfWidth, 0f, shaft),
            new Vector3(-halfWidth, thickness, -length * 0.5f),
            new Vector3(halfWidth, thickness, -length * 0.5f),
            new Vector3(halfWidth, thickness, shaft),
            new Vector3(width * 0.72f, thickness, shaft),
            new Vector3(0f, thickness, length * 0.5f),
            new Vector3(-width * 0.72f, thickness, shaft),
            new Vector3(-halfWidth, thickness, shaft)
        };
        int[] triangles =
        {
            0, 1, 2, 0, 2, 6, 6, 2, 3, 6, 3, 4, 6, 4, 5,
            7, 9, 8, 7, 13, 9, 13, 10, 9, 13, 11, 10, 13, 12, 11,
            0, 7, 8, 0, 8, 1, 1, 8, 9, 1, 9, 2, 2, 9, 10, 2, 10, 3,
            3, 10, 11, 3, 11, 4, 4, 11, 12, 4, 12, 5, 5, 12, 13, 5, 13, 6,
            6, 13, 7, 6, 7, 0
        };
        Mesh mesh = new Mesh { name = "ProceduralChevronArrow" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        return mesh;
    }

    public static Mesh CreateRockSegment(float angle, float angleWidth, float radius, float radiusZ, int index)
    {
        float inner = radius * 0.78f;
        float innerZ = radiusZ * 0.78f;
        float left = angle - angleWidth * 0.5f;
        float right = angle + angleWidth * 0.5f;
        float center = angle + Mathf.Sin(index * 2.31f) * 0.025f;
        float topY = 0.065f + Mathf.Abs(Mathf.Sin(index * 1.71f)) * 0.035f;
        float outerVariationLeft = 0.98f + Mathf.Sin(index * 1.9f) * 0.04f;
        float outerVariationRight = 0.98f + Mathf.Cos(index * 1.3f) * 0.04f;
        Vector3[] vertices =
        {
            Point(inner, innerZ, left, 0f), Point(radius, radiusZ, left, 0f),
            Point(radius, radiusZ, right, 0f), Point(inner, innerZ, right, 0f),
            Point(inner, innerZ, left, topY),
            Point(radius * outerVariationLeft, radiusZ * outerVariationLeft, center - angleWidth * 0.42f, topY),
            Point(radius * outerVariationRight, radiusZ * outerVariationRight, center + angleWidth * 0.42f, topY),
            Point(inner, innerZ, right, topY)
        };
        int[] triangles =
        {
            0, 1, 2, 0, 2, 3,
            4, 6, 5, 4, 7, 6,
            0, 4, 5, 0, 5, 1,
            1, 5, 6, 1, 6, 2,
            2, 6, 7, 2, 7, 3,
            3, 7, 4, 3, 4, 0
        };
        Mesh mesh = new Mesh { name = "ProceduralTunnelRock" + index };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        return mesh;
    }

    private static Vector3 Point(float radiusX, float radiusZ, float angle, float y)
    {
        return new Vector3(Mathf.Cos(angle) * radiusX, y, Mathf.Sin(angle) * radiusZ);
    }
}
