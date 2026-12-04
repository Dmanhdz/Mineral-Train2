using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class BoostWorldFxEditModeTests
{
    private GameObject markerObject;
    private GameObject portalObject;
    private Sprite icon;

    [SetUp]
    public void SetUp()
    {
        markerObject = new GameObject("TargetMarkerRoot");
        icon = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
    }

    [TearDown]
    public void TearDown()
    {
        if (markerObject != null) Object.DestroyImmediate(markerObject);
        if (portalObject != null) Object.DestroyImmediate(portalObject);
        if (icon != null) Object.DestroyImmediate(icon);
    }

    [Test]
    public void TargetMarker_HierarchyAndColliderAreCorrect()
    {
        BoostTargetMarkerView view = markerObject.AddComponent<BoostTargetMarkerView>();
        view.Initialize(
            BoostTargetMarkerStyle.ShovelExit,
            Color.yellow,
            Color.white,
            Vector3.forward,
            icon);

        Assert.IsNull(markerObject.GetComponent<Renderer>(), "Marker root must not render directly.");
        Transform hitArea = markerObject.transform.Find("HitArea");
        Assert.IsNotNull(hitArea);
        BoxCollider collider = hitArea.GetComponent<BoxCollider>();
        Assert.IsNotNull(collider);
        Assert.IsTrue(collider.isTrigger);
        Assert.That(collider.size.x, Is.InRange(1.10f, 1.30f));
        Assert.That(collider.size.z, Is.InRange(1.10f, 1.30f));
        Assert.IsNotNull(markerObject.transform.Find("CenterFill"));
        Assert.IsNull(markerObject.transform.Find("Icon"),
            "Target markers should prioritize a large readable pad, not a tiny repeated icon.");

        Mesh shovelRing = markerObject.transform.Find("OuterRing").GetComponent<MeshFilter>().sharedMesh;
        Assert.That(shovelRing.bounds.size.x, Is.GreaterThanOrEqualTo(1.10f));
        Assert.That(shovelRing.bounds.size.z, Is.GreaterThanOrEqualTo(1.10f));

        foreach (Transform child in markerObject.transform)
        {
            if (child == hitArea) continue;
            Assert.IsEmpty(child.GetComponentsInChildren<Collider>(true),
                child.name + " must not block physics.");
        }
    }

    [Test]
    public void ShovelMarker_UsesDirectionArrow()
    {
        BoostTargetMarkerView view = markerObject.AddComponent<BoostTargetMarkerView>();
        Vector3[] directions = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        foreach (Vector3 direction in directions)
        {
            view.Initialize(BoostTargetMarkerStyle.ShovelExit, Color.yellow, Color.white, direction, null);
            Transform arrow = markerObject.transform.Find("DirectionArrow");
            Assert.IsNotNull(arrow);
            Assert.That(Vector3.Dot(arrow.forward, direction), Is.GreaterThan(0.99f));
        }
    }

    [Test]
    public void BoomerangMarker_UsesLargeHaloWithoutTinyIcon()
    {
        BoostTargetMarkerView view = markerObject.AddComponent<BoostTargetMarkerView>();
        Color primary = new Color(0.08f, 0.78f, 0.96f, 1f);
        view.Initialize(BoostTargetMarkerStyle.BoomerangStation, primary, Color.yellow, Vector3.zero, icon);

        Assert.AreEqual(BoostTargetMarkerStyle.BoomerangStation, view.Style);
        Assert.IsNull(markerObject.transform.Find("DirectionArrow"));
        Assert.IsNull(markerObject.transform.Find("Icon"));
        Assert.That(markerObject.transform.Find("HitArea").GetComponent<BoxCollider>().size.x,
            Is.GreaterThanOrEqualTo(1.50f));
        Mesh boomerangRing = markerObject.transform.Find("OuterRing").GetComponent<MeshFilter>().sharedMesh;
        Assert.That(boomerangRing.bounds.size.x, Is.GreaterThanOrEqualTo(1.40f));
        Color materialColor = markerObject.transform.Find("OuterRing").GetComponent<MeshRenderer>().sharedMaterial.color;
        Assert.That(materialColor.r, Is.EqualTo(primary.r).Within(0.001f));
        Assert.That(materialColor.g, Is.EqualTo(primary.g).Within(0.001f));
        Assert.That(materialColor.b, Is.EqualTo(primary.b).Within(0.001f));
    }

    [Test]
    public void MarkerVisuals_DoNotBlockPhysics()
    {
        BoostTargetMarkerView view = markerObject.AddComponent<BoostTargetMarkerView>();
        view.Initialize(BoostTargetMarkerStyle.BoomerangStation, Color.cyan, Color.yellow, Vector3.zero, null);

        Assert.IsEmpty(markerObject.GetComponentsInChildren<Rigidbody>(true));
        Assert.AreEqual(1, markerObject.GetComponentsInChildren<Collider>(true).Length);
        Assert.AreEqual("HitArea", markerObject.GetComponentsInChildren<Collider>(true)[0].name);
    }

    [Test]
    public void TunnelPortal_HasNoCollider()
    {
        portalObject = TunnelPortalView.Create(
            "TunnelPortalRoot",
            Vector3.zero,
            0f,
            new Color(0.1f, 0.06f, 0.04f, 1f),
            new Color(0.6f, 0.3f, 0.1f, 1f),
            new Color(1f, 0.3f, 0.05f, 0.3f));

        Assert.IsNotNull(portalObject.transform.Find("DarkOpening"));
        Assert.IsNotNull(portalObject.transform.Find("OuterRim"));
        Assert.IsNotNull(portalObject.transform.Find("InnerGlow"));
        Assert.IsNotNull(portalObject.transform.Find("DustParticles"));
        Assert.IsEmpty(portalObject.GetComponentsInChildren<Collider>(true));
        Assert.IsNotNull(portalObject.transform.Find("DustParticles").GetComponent<ParticleSystem>());
        Mesh portalRim = portalObject.transform.Find("OuterRim").GetComponent<MeshFilter>().sharedMesh;
        Assert.That(portalRim.bounds.size.x, Is.GreaterThanOrEqualTo(1.20f));
        Assert.That(portalRim.bounds.size.z, Is.GreaterThanOrEqualTo(0.85f));
    }

    [Test]
    public void ThemeColors_AreSerialized()
    {
        GameplayUITheme theme = AssetDatabase.LoadAssetAtPath<GameplayUITheme>(
            "Assets/UI/CommonUI/GameplayUITheme.asset");
        Assert.IsNotNull(theme);
        SerializedObject serialized = new SerializedObject(theme);
        string[] properties =
        {
            "shovelTargetPrimary", "shovelTargetSecondary",
            "boomerangTargetPrimary", "boomerangTargetSecondary",
            "tunnelOpeningColor", "tunnelRimColor", "tunnelGlowColor"
        };
        foreach (string propertyName in properties)
            Assert.IsNotNull(serialized.FindProperty(propertyName), propertyName + " is not serialized.");
    }

    [Test]
    public void NoLegacyPrimitiveVisualCode()
    {
        string shovel = File.ReadAllText("Assets/Scripts/ShovelBoostController.cs");
        string boomerang = File.ReadAllText("Assets/Scripts/BoomerangBoostController.cs");
        Assert.IsFalse(shovel.Contains("CreatePrimitive(PrimitiveType.Cylinder)"));
        Assert.IsFalse(boomerang.Contains("CreatePrimitive(PrimitiveType.Cylinder)"));
        Assert.IsFalse(shovel.Contains("CreateTunnelHole"));
        Assert.IsFalse(shovel.Contains("GetMarkerMaterial"));
        Assert.IsFalse(boomerang.Contains("GetMarkerMaterial"));
    }

    [Test]
    public void ShovelMarker_DirectionArrow_IsOffsetFromCenter()
    {
        BoostTargetMarkerView view = markerObject.AddComponent<BoostTargetMarkerView>();
        Vector3[] directions = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        foreach (Vector3 direction in directions)
        {
            view.Initialize(BoostTargetMarkerStyle.ShovelExit, Color.yellow, Color.white, direction, null);
            Transform arrow = markerObject.transform.Find("DirectionArrow");
            Assert.IsNotNull(arrow);
            float distance = new Vector2(arrow.localPosition.x, arrow.localPosition.z).magnitude;
            Assert.That(distance, Is.GreaterThanOrEqualTo(0.10f).And.LessThanOrEqualTo(0.16f));
            Vector3 planarArrow = new Vector3(
                arrow.localPosition.x,
                0f,
                arrow.localPosition.z).normalized;
            Vector3 expectedLocal = new Vector3(direction.x, 0f, direction.z).normalized;
            Assert.That(Vector3.Dot(planarArrow, expectedLocal), Is.GreaterThan(0.99f));
        }
    }

    private Mesh InvokeCreateAnnulus(float outerRadius, float innerRadius, int segments, float depth)
    {
        var type = typeof(BoostTargetMarkerView).Assembly.GetType("BoostWorldFxMeshUtility") ?? typeof(BoostTargetMarkerView).GetNestedType("BoostWorldFxMeshUtility", System.Reflection.BindingFlags.NonPublic);
        return (Mesh)type.GetMethod("CreateAnnulus", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { outerRadius, innerRadius, segments, depth });
    }

    private Mesh InvokeCreateEllipse(float radiusX, float radiusZ, int segments, float depth)
    {
        var type = typeof(BoostTargetMarkerView).Assembly.GetType("BoostWorldFxMeshUtility") ?? typeof(BoostTargetMarkerView).GetNestedType("BoostWorldFxMeshUtility", System.Reflection.BindingFlags.NonPublic);
        return (Mesh)type.GetMethod("CreateEllipse", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { radiusX, radiusZ, segments, depth });
    }

    private Mesh InvokeCreateChevronArrow(float length, float width, float depth)
    {
        var type = typeof(BoostTargetMarkerView).Assembly.GetType("BoostWorldFxMeshUtility") ?? typeof(BoostTargetMarkerView).GetNestedType("BoostWorldFxMeshUtility", System.Reflection.BindingFlags.NonPublic);
        return (Mesh)type.GetMethod("CreateChevronArrow", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { length, width, depth });
    }

    private Mesh InvokeCreateRockSegment(float startAngle, float sweepAngle, float outerRadius, float innerRadius, int index)
    {
        var type = typeof(BoostTargetMarkerView).Assembly.GetType("BoostWorldFxMeshUtility") ?? typeof(BoostTargetMarkerView).GetNestedType("BoostWorldFxMeshUtility", System.Reflection.BindingFlags.NonPublic);
        return (Mesh)type.GetMethod("CreateRockSegment", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { startAngle, sweepAngle, outerRadius, innerRadius, index });
    }

    [Test]
    public void AnnulusNormalsFaceUp()
    {
        Mesh mesh = InvokeCreateAnnulus(0.5f, 0.3f, 16, 0f);
        int upwardCount = 0;
        foreach (Vector3 normal in mesh.normals) if (normal.y > 0) upwardCount++;
        Assert.That((float)upwardCount / mesh.normals.Length, Is.GreaterThan(0.49f));
    }

    [Test]
    public void EllipseNormalsFaceUp()
    {
        Mesh mesh = InvokeCreateEllipse(0.5f, 0.5f, 16, 0f);
        int upwardCount = 0;
        foreach (Vector3 normal in mesh.normals) if (normal.y > 0) upwardCount++;
        Assert.That((float)upwardCount / mesh.normals.Length, Is.GreaterThan(0.49f));
    }

    [Test]
    public void ArrowTopFacesUp()
    {
        Mesh mesh = InvokeCreateChevronArrow(0.3f, 0.2f, 0.1f);
        int upwardCount = 0;
        foreach (Vector3 normal in mesh.normals) if (normal.y > 0) upwardCount++;
        Assert.That((float)upwardCount / mesh.normals.Length, Is.GreaterThan(0.2f));
    }

    [Test]
    public void TunnelRockTopFacesUp()
    {
        Mesh mesh = InvokeCreateRockSegment(0f, 0.2f, 0.5f, 0.4f, 0);
        int upwardCount = 0;
        foreach (Vector3 normal in mesh.normals) if (normal.y > 0) upwardCount++;
        Assert.That(upwardCount, Is.GreaterThan(0));
    }
}



