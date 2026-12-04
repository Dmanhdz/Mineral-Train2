using System.Collections;
using System.Reflection;
using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class BoostWorldFxPlayModeTests
{
    private float originalTimeScale;
    private GameObject markerObject;
    private GameObject portalObject;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        originalTimeScale = Time.timeScale;
        Time.timeScale = 1f;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = originalTimeScale;
        if (markerObject != null) UnityEngine.Object.Destroy(markerObject);
        if (portalObject != null) UnityEngine.Object.Destroy(portalObject);
        foreach (BoostTargetMarkerView view in UnityEngine.Object.FindObjectsByType<BoostTargetMarkerView>(FindObjectsSortMode.None))
            if (view != null) UnityEngine.Object.Destroy(view.gameObject);
        foreach (TunnelPortalView view in UnityEngine.Object.FindObjectsByType<TunnelPortalView>(FindObjectsSortMode.None))
            if (view != null) UnityEngine.Object.Destroy(view.gameObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Animation_UsesUnscaledTime()
    {
        markerObject = new GameObject("TargetMarkerRoot", typeof(BoostTargetMarkerView));
        BoostTargetMarkerView marker = markerObject.GetComponent<BoostTargetMarkerView>();
        marker.Initialize(
            BoostTargetMarkerStyle.ShovelExit,
            Color.yellow,
            Color.white,
            Vector3.forward,
            null);
        Time.timeScale = 0f;
        marker.PlayShow();
        Vector3 initialScale = marker.transform.localScale;

        yield return new WaitForSecondsRealtime(0.24f);

        Assert.That(initialScale.x, Is.LessThan(0.8f));
        Assert.That(marker.transform.localScale.x, Is.EqualTo(1f).Within(0.02f));
        Transform outerRing = marker.transform.Find("OuterRing");
        Vector3 firstPulse = outerRing.localScale;
        yield return new WaitForSecondsRealtime(0.18f);
        Assert.That(Vector3.Distance(firstPulse, outerRing.localScale), Is.GreaterThan(0.001f));
    }

    [UnityTest]
    public IEnumerator CancelSelection_DisablesAndRemovesAllMarkers()
    {
        ShovelBoostController controller = new GameObject("ShovelController")
            .AddComponent<ShovelBoostController>();
        markerObject = AddResolvedExitMarker(controller);
        Collider collider = markerObject.transform.Find("HitArea").GetComponent<Collider>();

        controller.CancelSelection();

        Assert.IsFalse(collider.enabled, "Interaction must stop before the dismiss animation completes.");
        Assert.AreEqual(0, GetListCount(controller, "resolvedExits"));
        yield return new WaitForSecondsRealtime(0.18f);
        Assert.IsTrue(markerObject == null);
        UnityEngine.Object.Destroy(controller.gameObject);
    }

    [UnityTest]
    public IEnumerator BoomerangCancel_RemovesAllTargets()
    {
        BoomerangBoostController controller = new GameObject("BoomerangController")
            .AddComponent<BoomerangBoostController>();
        markerObject = AddStationTargetMarker(controller);
        Collider collider = markerObject.transform.Find("HitArea").GetComponent<Collider>();

        controller.CancelConfirmation();

        Assert.IsFalse(collider.enabled);
        Assert.AreEqual(0, GetListCount(controller, "stationTargets"));
        yield return new WaitForSecondsRealtime(0.18f);
        Assert.IsTrue(markerObject == null);
        UnityEngine.Object.Destroy(controller.gameObject);
    }

    [Test]
    public void MarkerTap_ChildColliderMatchesOriginalCommitContract()
    {
        markerObject = new GameObject("TargetMarkerRoot", typeof(BoostTargetMarkerView));
        BoostTargetMarkerView marker = markerObject.GetComponent<BoostTargetMarkerView>();
        marker.Initialize(BoostTargetMarkerStyle.ShovelExit, Color.yellow, Color.white, Vector3.right, null);
        Collider childCollider = markerObject.transform.Find("HitArea").GetComponent<Collider>();

        Assert.IsTrue(InvokeMarkerHit(typeof(ShovelBoostController), markerObject, childCollider));
        Assert.IsTrue(InvokeMarkerHit(typeof(BoomerangBoostController), markerObject, childCollider));
    }

    [UnityTest]
    public IEnumerator PortalLifecycle_ClosesAtOriginalCallbacks()
    {
        ShovelBoostController controller = new GameObject("ShovelController")
            .AddComponent<ShovelBoostController>();
        GameObject entry = CreatePortal(controller, "EntryPortal");
        GameObject exit = CreatePortal(controller, "ExitPortal");
        SetPrivateField(controller, "entryHole", entry);
        SetPrivateField(controller, "exitHole", exit);

        InvokePrivate(controller, "OnHeadEmerged");
        Assert.IsNull(GetPrivateField<GameObject>(controller, "entryHole"));
        Assert.IsNotNull(GetPrivateField<GameObject>(controller, "exitHole"));
        Assert.IsNotNull(entry);

        yield return new WaitForSecondsRealtime(0.19f);
        Assert.IsTrue(entry == null);

        InvokePrivate(controller, "OnAllWagonsEmerged");
        Assert.IsNull(GetPrivateField<GameObject>(controller, "exitHole"));
        yield return new WaitForSecondsRealtime(0.19f);
        Assert.IsTrue(exit == null);
        UnityEngine.Object.Destroy(controller.gameObject);
    }

    [UnityTest]
    public IEnumerator DestroyController_CleansMeshMaterialParticleAndCoroutine()
    {
        ShovelBoostController controller = new GameObject("ShovelController")
            .AddComponent<ShovelBoostController>();
        markerObject = AddResolvedExitMarker(controller);
        portalObject = CreatePortal(controller, "EntryPortal");
        SetPrivateField(controller, "entryHole", portalObject);
        markerObject.GetComponent<BoostTargetMarkerView>().PlayShow();

        UnityEngine.Object.Destroy(controller.gameObject);
        yield return null;
        yield return null;

        Assert.IsTrue(markerObject == null);
        Assert.IsTrue(portalObject == null);
        Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<BoostTargetMarkerView>(FindObjectsSortMode.None).Length);
        Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<TunnelPortalView>(FindObjectsSortMode.None).Length);
    }

    private static GameObject AddResolvedExitMarker(ShovelBoostController controller)
    {
        GameObject marker = CreateMarker(controller.transform, BoostTargetMarkerStyle.ShovelExit);
        FieldInfo field = typeof(ShovelBoostController).GetField(
            "resolvedExits",
            BindingFlags.Instance | BindingFlags.NonPublic);
        object list = field.GetValue(controller);
        Type itemType = typeof(ShovelBoostController).GetNestedType("ResolvedExit", BindingFlags.NonPublic);
        object item = System.Activator.CreateInstance(itemType, true);
        itemType.GetField("marker", BindingFlags.Instance | BindingFlags.Public).SetValue(item, marker);
        list.GetType().GetMethod("Add").Invoke(list, new[] { item });
        return marker;
    }

    private static GameObject AddStationTargetMarker(BoomerangBoostController controller)
    {
        GameObject marker = CreateMarker(controller.transform, BoostTargetMarkerStyle.BoomerangStation);
        FieldInfo field = typeof(BoomerangBoostController).GetField(
            "stationTargets",
            BindingFlags.Instance | BindingFlags.NonPublic);
        object list = field.GetValue(controller);
        Type itemType = typeof(BoomerangBoostController).GetNestedType("StationTarget", BindingFlags.NonPublic);
        object item = System.Activator.CreateInstance(itemType, true);
        itemType.GetField("marker", BindingFlags.Instance | BindingFlags.Public).SetValue(item, marker);
        list.GetType().GetMethod("Add").Invoke(list, new[] { item });
        return marker;
    }

    private static GameObject CreateMarker(Transform parent, BoostTargetMarkerStyle style)
    {
        GameObject marker = new GameObject("TargetMarkerRoot", typeof(BoostTargetMarkerView));
        marker.transform.SetParent(parent, false);
        marker.GetComponent<BoostTargetMarkerView>().Initialize(
            style,
            Color.yellow,
            Color.white,
            Vector3.forward,
            null);
        return marker;
    }

    private static GameObject CreatePortal(ShovelBoostController controller, string name)
    {
        GameObject portal = TunnelPortalView.Create(
            name,
            Vector3.zero,
            0f,
            new Color(0.1f, 0.06f, 0.04f, 1f),
            new Color(0.6f, 0.3f, 0.1f, 1f),
            new Color(1f, 0.3f, 0.05f, 0.3f));
        portal.transform.SetParent(controller.transform, true);
        return portal;
    }

    private static bool InvokeMarkerHit(Type controllerType, GameObject marker, Collider collider)
    {
        MethodInfo method = controllerType.GetMethod(
            "IsMarkerHit",
            BindingFlags.Static | BindingFlags.NonPublic);
        return (bool)method.Invoke(null, new object[] { marker, collider });
    }

    private static int GetListCount(object target, string fieldName)
    {
        object list = target.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        return (int)list.GetType().GetProperty("Count").GetValue(list);
    }

    private static void InvokePrivate(object target, string methodName)
    {
        target.GetType().GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }

    private static T GetPrivateField<T>(object target, string fieldName)
    {
        return (T)target.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        target.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
