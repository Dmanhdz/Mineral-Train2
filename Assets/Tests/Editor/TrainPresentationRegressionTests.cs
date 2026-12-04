using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public class TrainPresentationRegressionTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<Object> cleanup = new List<Object>();
    private bool previousSimulation;
    [SetUp]
    public void SetUp() { previousSimulation = SimulationClock.isSimulating; SimulationClock.isSimulating = true; }
    private static object Get(object owner, string field) => owner.GetType().GetField(field, Private).GetValue(owner);
    private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Private).SetValue(owner, value);
    private static object Call(object owner, string method, params object[] args) => owner.GetType().GetMethod(method, Private).Invoke(owner, args);
    private GameObject Instance(string path)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.That(prefab, Is.Not.Null, path);
        var result = Object.Instantiate(prefab); cleanup.Add(result); return result;
    }
    private GameObject Node(string name) { var node = new GameObject(name); cleanup.Add(node); return node; }
    private static (Vector2 extents, Vector3 center) FreshFootprint(TrainController3D train, Transform member, bool head)
    {
        ((IDictionary)Get(train, "_footprints")).Clear(); // No cache can conceal changed geometry.
        object fp = Call(train, "GetFootprint", member, head);
        return ((Vector2)fp.GetType().GetField("extents").GetValue(fp), (Vector3)fp.GetType().GetField("center").GetValue(fp));
    }
    [TearDown]
    public void TearDown()
    {
        SimulationClock.isSimulating = previousSimulation;
        for (int i = cleanup.Count - 1; i >= 0; i--) if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
        cleanup.Clear();
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RealPrefabsFreshFootprintsSurviveBevelDecorationAndRestore(bool compact)
    {
        GameObject head = Instance("Assets/Prefabs/TrainHead.prefab");
        GameObject body = Instance("Assets/Prefabs/WagonPrefab.prefab");
        TrainController3D train = head.GetComponent<TrainController3D>();
        train.bodySegmentPrefab = body;
        if (compact)
        {
            head.transform.localScale = Vector3.Scale(head.transform.localScale, train.compactHeadScaleMultiplier);
            body.transform.localScale = Vector3.Scale(body.transform.localScale, train.compactBodyScaleMultiplier);
        }
        body.transform.rotation = Quaternion.Euler(0, 37, 0); head.transform.rotation = Quaternion.Euler(0, 59, 0);
        var headBefore = FreshFootprint(train, head.transform, true);
        var bodyBefore = FreshFootprint(train, body.transform, false);
        Mesh payload = body.GetComponent<Wagon3D>().mineralRenderer.GetComponent<MeshFilter>().sharedMesh;
        Vector3 rootScale = body.transform.localScale;
        var bevel = body.GetComponent<TrainBodyBevel3D>();
        Assert.That(bevel.targets.Length, Is.EqualTo(9)); bevel.Apply();
        var decoration = GameObject.CreatePrimitive(PrimitiveType.Cube); cleanup.Add(decoration);
        decoration.transform.SetParent(body.transform, false);
        decoration.transform.localPosition = Vector3.right * 50; decoration.AddComponent<TrainDecoration3D>();
        var headDecoration = GameObject.CreatePrimitive(PrimitiveType.Cube); cleanup.Add(headDecoration);
        headDecoration.transform.SetParent(head.transform, false);
        headDecoration.transform.localPosition = Vector3.left * 50; headDecoration.AddComponent<TrainDecoration3D>();
        var bodyAfter = FreshFootprint(train, body.transform, false);
        var headAfter = FreshFootprint(train, head.transform, true);
        Assert.That(Vector2.Distance(bodyBefore.extents, bodyAfter.extents), Is.LessThan(.00001f));
        Assert.That(Vector3.Distance(bodyBefore.center, bodyAfter.center), Is.LessThan(.00001f));
        Assert.That(Vector2.Distance(headBefore.extents, headAfter.extents), Is.LessThan(.00001f));
        Assert.That(Vector3.Distance(headBefore.center, headAfter.center), Is.LessThan(.00001f));
        Assert.That(body.transform.localScale, Is.EqualTo(rootScale));
        Assert.That(body.GetComponent<Wagon3D>().mineralRenderer.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(payload));
        bevel.Restore();
        Assert.That(Vector2.Distance(bodyBefore.extents, FreshFootprint(train, body.transform, false).extents), Is.LessThan(.00001f));
        TestContext.WriteLine($"compact={compact}; head before/after={headBefore}/{headAfter}; body/prospective before/after={bodyBefore}/{bodyAfter}");
    }

    [Test]
    public void DecoratedTunnelMeasurementRestoresOriginalScaleWithoutShrinkingStructuralBounds()
    {
        GameObject head = Instance("Assets/Prefabs/TrainHead.prefab"); var train = head.GetComponent<TrainController3D>();
        GameObject body = Instance("Assets/Prefabs/WagonPrefab.prefab");
        body.GetComponent<TrainBodyBevel3D>().Apply();
        Vector3 authored = Vector3.Scale(body.transform.localScale, train.compactBodyScaleMultiplier);
        body.transform.localScale = authored;
        var before = FreshFootprint(train, body.transform, false);
        var type = typeof(TrainController3D).GetNestedType("TunnelWagonState", BindingFlags.NonPublic);
        object state = Activator.CreateInstance(type, true); type.GetField("originalScale").SetValue(state, authored);
        ((IDictionary)Get(train, "_tunnelWagons"))[body.transform] = state;
        body.transform.localScale = authored * .2f;
        var after = FreshFootprint(train, body.transform, false);
        Assert.That(Vector2.Distance(before.extents, after.extents), Is.LessThan(.00001f));
        Assert.That(body.transform.localScale, Is.EqualTo(authored * .2f));
    }

    [Test]
    public void CurvedLinkSamplesRouteAndVisibilityDoesNotCoverExcessOrCrossLayers()
    {
        var path = TrackGeometry.BuildPath(new List<Vector3> { Vector3.zero, Vector3.right, Vector3.right + Vector3.forward }, .42f);
        float s = TrackGeometry.PolylineDistanceToArcLength(path, 1f);
        TrackGeometry.EvaluateAtArcLength(path, s - .15f, out var from, out _);
        TrackGeometry.EvaluateAtArcLength(path, s + .15f, out var to, out _);
        var points = new Vector3[TrainPresentationGeometry.LinkPoints];
        Assert.That(TrainPresentationGeometry.SampleLink(path, s - .15f, s + .15f, from, to, 1, points), Is.True);
        Assert.That(Vector3.Distance(points[4], Vector3.Lerp(from, to, .5f)), Is.GreaterThan(.005f), "A chord would cut the corner.");
        Assert.That(TrainPresentationGeometry.CanShowLink(0, .3f, 1, true, 0, 0, 0, 0, 0), Is.False);
        Assert.That(TrainPresentationGeometry.CanShowLink(0, .3f, 1, false, 0, 1, 0, 0, 0), Is.False);
        Assert.That(TrainPresentationGeometry.CanShowLink(0, .3f, 1, false, 0, 0, 0, .4f, 0), Is.False);
        Assert.That(TrainPresentationGeometry.CanShowLink(0, 1f, 1, false, 0, 0, 0, 0, 0), Is.False);
        Assert.That(TrainPresentationGeometry.CanShowLink(0, .3f, 1, false, 0, 0, 0, 0, .2f), Is.False);
    }

    [Test]
    public void DeliveryCopyHasNoGameplayComponentAndReleasesReceiverMeshAndMaterial()
    {
        GameObject head = Instance("Assets/Prefabs/TrainHead.prefab"); var train = head.GetComponent<TrainController3D>();
        var presentation = head.GetComponent<TrainPresentation3D>();
        GameObject body = Instance("Assets/Prefabs/WagonPrefab.prefab");
        Boat3D boat = Node("Receiver").AddComponent<Boat3D>(); int before = (int)Get(boat, "currentLoad");
        presentation.PlayDelivery(body.GetComponent<Wagon3D>(), boat, 1);
        var root = (GameObject)Get(presentation, "visualRoot");
        Assert.That(root, Is.Not.Null);
        Assert.That(root.GetComponentsInChildren<Collider>(true), Is.Empty);
        Assert.That(root.GetComponentsInChildren<Wagon3D>(true), Is.Empty);
        Assert.That(root.GetComponentsInChildren<Mineral3D>(true), Is.Empty);
        Assert.That((int)Get(boat, "currentLoad"), Is.EqualTo(before), "FX cannot receive cargo again.");
        Object.DestroyImmediate(boat.gameObject);
        Call(presentation, "TickFlights", .016f);
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true)) Assert.That(filter.sharedMesh, Is.Null);
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true)) Assert.That(renderer.sharedMaterial, Is.Null);
        presentation.PlayDelivery(body.GetComponent<Wagon3D>(), Node("New receiver").AddComponent<Boat3D>(), 1);
        Set(train, "isUndoing", true); presentation.RenderCommitted(train, .016f);
        Assert.That(root.GetComponentsInChildren<MeshRenderer>(), Is.Empty, "Undo cancels active flight visuals.");
        Object.DestroyImmediate(head);
        Assert.That(root == null, Is.True, "Owner destruction must destroy its sibling visual root.");
    }

    [Test]
    public void PresentationRootDestroyedBeforeOwnerCanBeClearedAndRecreated()
    {
        var train = CreateTrainWithLink(out var presentation, out var wagon);
        object link = ((IList)Get(presentation, "links"))[0];
        object points = link.GetType().GetField("points").GetValue(link);
        var cargo = wagon.GetComponent<Wagon3D>();
        var boat = Node("Receiver").AddComponent<Boat3D>();
        presentation.PlayDelivery(cargo, boat, 1);
        object flight = ((Array)Get(presentation, "flights")).GetValue(0);
        ((List<Transform>)Get(train, "_bodySegments")).Clear();
        Object.DestroyImmediate((GameObject)Get(presentation, "visualRoot"));
        for (int i = 0; i < 20; i++)
        {
            Assert.DoesNotThrow(() => presentation.RenderCommitted(train, .016f));
            Assert.That(Get(presentation, "visualRoot"), Is.Null, "Empty train must not create replacement roots.");
            Assert.That(((IList)Get(presentation, "links")).Count, Is.EqualTo(1), "Retain bounded pooled record.");
        }
        Assert.That(link.GetType().GetField("renderer").GetValue(link), Is.Null);
        Assert.That(link.GetType().GetField("node").GetValue(link), Is.Null);
        Assert.That(flight.GetType().GetField("receiver").GetValue(flight), Is.Null);
        Assert.That((bool)flight.GetType().GetField("active").GetValue(flight), Is.False);
        ((List<Transform>)Get(train, "_bodySegments")).Add(wagon);
        Assert.DoesNotThrow(() => presentation.RenderCommitted(train, .016f));
        var root = (GameObject)Get(presentation, "visualRoot");
        Assert.That(root, Is.Not.Null);
        Assert.That(root.GetComponentsInChildren<LineRenderer>(true).Length, Is.EqualTo(1));
        var restored = ((IList)Get(presentation, "links"))[0];
        Assert.That(restored, Is.SameAs(link));
        Assert.That(restored.GetType().GetField("points").GetValue(restored), Is.SameAs(points));
        Assert.That(root.GetComponentsInChildren<MeshFilter>(true), Is.Empty, "No stale flight nodes from destroyed root.");
    }

    private TrainController3D CreateTrainWithLink(out TrainPresentation3D presentation, out Transform wagon)
    {
        var head = Instance("Assets/Prefabs/TrainHead.prefab");
        var train = head.GetComponent<TrainController3D>(); presentation = head.GetComponent<TrainPresentation3D>();
        wagon = Instance("Assets/Prefabs/WagonPrefab.prefab").transform;
        ((List<Transform>)Get(train, "_bodySegments")).Add(wagon);
        presentation.RenderCommitted(train, 0);
        var root = (GameObject)Get(presentation, "visualRoot");
        Assert.That(root, Is.Not.Null);
        Assert.That(root.GetComponentsInChildren<LineRenderer>(true).Length, Is.EqualTo(1), "Create coupler via actual presentation path, not just delivery FX.");
        return train;
    }

    [TestCase(false)]
    [TestCase(true)]
    public void LinkBindingDestroyedInsideLiveRootIsRepairedWithoutReplacingBuffer(bool destroyNode)
    {
        var train = CreateTrainWithLink(out var presentation, out _);
        var root = (GameObject)Get(presentation, "visualRoot");
        object link = ((IList)Get(presentation, "links"))[0];
        object points = link.GetType().GetField("points").GetValue(link);
        var renderer = (LineRenderer)link.GetType().GetField("renderer").GetValue(link);
        GameObject node = renderer.gameObject;
        Object.DestroyImmediate(destroyNode ? (Object)node : renderer);
        Assert.DoesNotThrow(() => presentation.RenderCommitted(train, .016f));
        var restored = (LineRenderer)link.GetType().GetField("renderer").GetValue(link);
        Assert.That(restored != null, Is.True, "Unity fake-null handle must be replaced.");
        Assert.That(Get(presentation, "visualRoot"), Is.SameAs(root));
        Assert.That(link.GetType().GetField("points").GetValue(link), Is.SameAs(points));
        if (!destroyNode) Assert.That(restored.gameObject, Is.SameAs(node));
        Assert.That(root.GetComponentsInChildren<LineRenderer>(true).Length, Is.EqualTo(1));
        Assert.DoesNotThrow(() => presentation.RenderCommitted(train, .016f));
        Assert.That(root.GetComponentsInChildren<LineRenderer>(true).Length, Is.EqualTo(1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void EmptyTrainWithMissingUnusedRendererStillExpiresFlights(bool missingClrRecord)
    {
        var train = CreateTrainWithLink(out var presentation, out var wagon);
        object link = ((IList)Get(presentation, "links"))[0];
        var rendererField = link.GetType().GetField("renderer");
        var renderer = (LineRenderer)rendererField.GetValue(link);
        if (missingClrRecord) rendererField.SetValue(link, null); else Object.DestroyImmediate(renderer);
        presentation.PlayDelivery(wagon.GetComponent<Wagon3D>(), Node("Receiver").AddComponent<Boat3D>(), 1);
        object flight = ((Array)Get(presentation, "flights")).GetValue(0);
        ((List<Transform>)Get(train, "_bodySegments")).Clear();
        Assert.DoesNotThrow(() => presentation.RenderCommitted(train, .5f));
        Assert.That(flight.GetType().GetField("receiver").GetValue(flight), Is.Null);
        Assert.That((bool)flight.GetType().GetField("active").GetValue(flight), Is.False);
        Assert.That(((MeshFilter)flight.GetType().GetField("filter").GetValue(flight)).sharedMesh, Is.Null);
        Assert.That(((MeshRenderer)flight.GetType().GetField("renderer").GetValue(flight)).sharedMaterial, Is.Null);
        ((List<Transform>)Get(train, "_bodySegments")).Add(wagon);
        Assert.DoesNotThrow(() => presentation.RenderCommitted(train, .016f));
        var restored = (LineRenderer)rendererField.GetValue(link);
        Assert.That(restored != null, Is.True);
        if (missingClrRecord) Assert.That(restored, Is.SameAs(renderer), "Rebind existing component without duplicate.");
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void CommittedRemovalRestoreAppendAndPruningNeverJoinStaleMemberIds(int removedIndex)
    {
        // Component/observer lifecycle, not execution of unload/Undo business.
        var head = Instance("Assets/Prefabs/TrainHead.prefab"); var train = head.GetComponent<TrainController3D>();
        head.transform.localScale = Vector3.Scale(head.transform.localScale, train.compactHeadScaleMultiplier);
        var presenter = head.GetComponent<TrainPresentation3D>();
        var members = (List<Transform>)Get(train, "_bodySegments");
        var distances = (Dictionary<Transform, float>)Get(train, "_wagonCurrentDistances");
        var path = TrackGeometry.BuildPath(new List<Vector3> { Vector3.zero, Vector3.right * 20 }, .42f);
        Set(train, "_currentPathSegments", path);
        head.transform.SetPositionAndRotation(Vector3.right * 10, Quaternion.LookRotation(Vector3.right));
        Set(train, "_headVisualPosition", head.transform.position); Set(train, "_headVisualRotation", head.transform.rotation);
        Set(train, "_visualInitialized", true); Set(train, "_lastCommittedHeadD", 10f);
        for (int i = 0; i < 3; i++) AddAtForecast();
        CommitCurrentTargets(); presenter.RenderCommitted(train, 0); AssertVisible(3);
        var original = new List<Transform>(members); members.RemoveAt(removedIndex);
        presenter.RenderCommitted(train, 0); AssertVisible(removedIndex);
        CommitCurrentTargets(); presenter.RenderCommitted(train, 0);
        if (removedIndex < members.Count)
        {
            object link = ((IList)Get(presenter, "links"))[removedIndex];
            Assert.That(((TrainCouplerVisual3D)link.GetType().GetField("solid").GetValue(link)).Visible, Is.False,
                "Actual excess after removal must not be hidden by a stretched connector.");
        }
        members.Clear(); members.AddRange(original); CommitCurrentTargets(); presenter.RenderCommitted(train, 0); AssertVisible(3);
        AddAtForecast(); CommitCurrentTargets(); presenter.RenderCommitted(train, 0); AssertVisible(4);
        // Rebase local S without altering physical poses or global stored D.
        path = TrackGeometry.BuildPath(new List<Vector3> { Vector3.right * 5, Vector3.right * 20 }, .42f);
        Set(train, "_currentPathSegments", path); Set(train, "_routeOriginD", 5f);
        CommitCurrentTargets(); presenter.RenderCommitted(train, 0); AssertVisible(4);
        Assert.That(((IList)Get(presenter, "links")).Count, Is.EqualTo(4), "Bounded pool follows maximum live count.");

        void AddAtForecast()
        {
            Transform wagon = Instance("Assets/Prefabs/WagonPrefab.prefab").transform;
            wagon.localScale = Vector3.Scale(wagon.localScale, train.compactBodyScaleMultiplier);
            Transform leader = members.Count == 0 ? head.transform : members[members.Count - 1];
            float leaderS = members.Count == 0 ? 10f : distances[leader];
            float target = Forecast(leaderS, leader, wagon, members.Count == 0);
            TrackGeometry.EvaluateAtArcLength(path, target, out var p, out var t); wagon.SetPositionAndRotation(p, Quaternion.LookRotation(t));
            members.Add(wagon); distances[wagon] = TrackGeometry.ArcLengthToPolylineDistance(path, target);
        }
        float Forecast(float s, Transform leader, Transform follower, bool headBody)
        {
            var fp = FreshFootprint(train, leader, headBody);
            object[] query = { s, leader.position + leader.rotation * fp.center, leader.rotation, leader, follower, headBody, false };
            float target = (float)Call(train, "AnticipatedTarget", query); Assert.That((bool)query[6], Is.True); return target;
        }
        void CommitCurrentTargets()
        {
            float origin = (float)Get(train, "_routeOriginD");
            for (int i = 0; i < members.Count; i++)
            {
                Transform leader = i == 0 ? head.transform : members[i - 1];
                float s = i == 0 ? TrackGeometry.PolylineDistanceToArcLength(path, 10f-origin) : TrackGeometry.PolylineDistanceToArcLength(path, distances[leader]-origin);
                Call(train, "RecordPresentationTarget", i, members[i], Forecast(s, leader, members[i], i == 0));
            }
            Call(train, "CaptureCommittedPresentationRoute");
        }
        void AssertVisible(int count)
        {
            var root = (GameObject)Get(presenter, "visualRoot"); int visible = 0;
            foreach (var solid in root.GetComponentsInChildren<TrainCouplerVisual3D>(true)) if (solid.Visible) visible++;
            Assert.That(visible, Is.EqualTo(count));
            Assert.That(root.GetComponentsInChildren<Collider>(true), Is.Empty);
        }
    }

    [TestCase(true, .42f, false, false)]
    [TestCase(false, .42f, false, false)]
    [TestCase(true, .1f, false, false)]
    [TestCase(false, .1f, false, false)]
    [TestCase(true, .42f, false, true)]
    [TestCase(false, .42f, false, true)]
    [TestCase(true, .1f, false, true)]
    [TestCase(false, .1f, false, true)]
    [TestCase(true, .42f, true, false)]
    [TestCase(false, .42f, true, false)]
    [TestCase(true, .42f, true, true)]
    [TestCase(false, .42f, true, true)]
    public void CommittedTurnSweepUsesRealPrefabForecastPinsAndSolidRenderer(bool headBody, float radius, bool late, bool mirror)
    {
        var head = Instance("Assets/Prefabs/TrainHead.prefab"); var train = head.GetComponent<TrainController3D>();
        head.transform.localScale = Vector3.Scale(head.transform.localScale, train.compactHeadScaleMultiplier);
        var follower = Instance("Assets/Prefabs/WagonPrefab.prefab").transform;
        follower.localScale = Vector3.Scale(follower.localScale, train.compactBodyScaleMultiplier);
        Transform leader = headBody ? head.transform : Instance("Assets/Prefabs/WagonPrefab.prefab").transform;
        if (!headBody) leader.localScale = Vector3.Scale(leader.localScale, train.compactBodyScaleMultiplier);
        var route = new List<Vector3> { Vector3.zero, Vector3.right * 3, new Vector3(3, 0, mirror ? -3 : 3) };
        var path = late ? TrackGeometry.BuildPath(route, radius, 3, new Dictionary<int, float>()) : TrackGeometry.BuildPath(route, radius);
        TrackGeometry.PathSegment arc = path.Find(p => late ? p.isBezier : p.isArc);
        Assert.That(arc.arcSEnd, Is.GreaterThan(arc.arcSStart));
        Mesh previousMesh = null;
        for (int frame = 0; frame <= 40; frame++)
        {
        float s = Mathf.Lerp(arc.arcSStart, arc.arcSEnd, frame / 40f);
        TrackGeometry.EvaluateAtArcLength(path, s, out Vector3 lp, out Vector3 lt); Quaternion lq = Quaternion.LookRotation(lt);
        leader.SetPositionAndRotation(lp, lq);
        Set(train, "_currentPathSegments", path); Set(train, "_headVisualPosition", lp); Set(train, "_headVisualRotation", lq);
        Set(train, "_visualInitialized", true); Set(train, "_lastCommittedHeadD", TrackGeometry.ArcLengthToPolylineDistance(path, s));
        object footprint = Call(train, "GetFootprint", leader, headBody);
        Vector3 center = lp + lq * (Vector3)footprint.GetType().GetField("center").GetValue(footprint);
        object[] forecast = { s, center, lq, leader, follower, headBody, false };
        float target = (float)Call(train, "AnticipatedTarget", forecast); Assert.That((bool)forecast[6], Is.True);
        TrackGeometry.EvaluateAtArcLength(path, target, out Vector3 fp, out Vector3 ft);
        follower.SetPositionAndRotation(fp, Quaternion.LookRotation(ft));
        var members = (List<Transform>)Get(train, "_bodySegments");
        var distances = (Dictionary<Transform, float>)Get(train, "_wagonCurrentDistances");
        if (!headBody) { if (frame == 0) members.Add(leader); distances[leader] = TrackGeometry.ArcLengthToPolylineDistance(path, s); }
        if (frame == 0) members.Add(follower); distances[follower] = TrackGeometry.ArcLengthToPolylineDistance(path, target);
        if (!headBody) Call(train, "RecordPresentationTarget", 0, leader, s);
        int index = headBody ? 0 : 1; Call(train, "RecordPresentationTarget", index, follower, target); Call(train, "CaptureCommittedPresentationRoute");
        var presentation = head.GetComponent<TrainPresentation3D>(); presentation.RenderCommitted(train, 0);
        var link = ((IList)Get(presentation, "links"))[index];
        var line = (LineRenderer)link.GetType().GetField("renderer").GetValue(link);
        var solid = (TrainCouplerVisual3D)link.GetType().GetField("solid").GetValue(link);
        Assert.That(solid.Visible, Is.True, "Actual forecast-target coupling with real prefab pins must remain visible on the committed arc.");
        Assert.That(line.enabled, Is.False, "Do not also draw the camera-facing ribbon.");
        follower.GetComponent<TrainCouplingPins3D>().Evaluate(fp, follower.rotation, out Vector3 from, out _);
        leader.GetComponent<TrainCouplingPins3D>().Evaluate(lp, leader.rotation, out _, out Vector3 to);
        Assert.That(Vector3.Distance(line.GetPosition(0), from), Is.LessThan(.00001f));
        Assert.That(Vector3.Distance(line.GetPosition(line.positionCount - 1), to), Is.LessThan(.00001f));
        var mesh = solid.GetComponent<MeshFilter>().sharedMesh;
        if (previousMesh != null) Assert.That(mesh, Is.SameAs(previousMesh), "No per-frame mesh allocation.");
        previousMesh = mesh;
        Vector3[] vertices = mesh.vertices;
        Assert.That(Vector3.Distance(vertices[vertices.Length - 2], from), Is.LessThan(.00001f));
        Assert.That(Vector3.Distance(vertices[vertices.Length - 1], to), Is.LessThan(.00001f));
        var committed = (List<TrackGeometry.PathSegment>)Get(train, "_committedVisualPath");
        var points = (Vector3[])link.GetType().GetField("points").GetValue(link);
        object[] leaderLookup = { index - 1, null }, followerLookup = { index, null };
        Assert.That((bool)Call(train, "TryGetVisualMember", leaderLookup), Is.True);
        Assert.That((bool)Call(train, "TryGetVisualMember", followerLookup), Is.True);
        object[] couplingLookup = { index, leaderLookup[1], followerLookup[1], null };
        Assert.That((bool)Call(train, "TryGetVisualCoupling", couplingLookup), Is.True);
        Assert.That(TrainPresentationGeometry.SampleCertifiedLink(committed,
            new TrainPresentationGeometry.Attachment(fp, from, target, follower.gameObject.layer, false, true),
            new TrainPresentationGeometry.Attachment(lp, to, s, leader.gameObject.layer, false, true),
            (TrainPresentationGeometry.Coupling)couplingLookup[3], train.gridSize,
            new Vector3[points.Length], out var geometry), Is.True);
        Assert.That(geometry.envelopeRadius, Is.LessThanOrEqualTo(.25f * train.gridSize));
        for (int ring = 0; ring < points.Length; ring++) for (int side = 0; side < TrainCouplerMeshGeometry.Sides; side++)
            Assert.That(Vector3.Distance(vertices[ring * TrainCouplerMeshGeometry.Sides + side], points[ring]),
                Is.LessThanOrEqualTo(TrainPresentationGeometry.RenderRadius(ring, points.Length, train.gridSize) + .00001f));
        if (frame == 10) Object.DestroyImmediate(solid.GetComponent<MeshRenderer>());
        if (frame == 20) Object.DestroyImmediate(solid.GetComponent<MeshFilter>());
        TestContext.WriteLine($"frame={frame}, headBody={headBody}, radius={radius}, late={late}, mirror={mirror}, physical gap={s-target:R}, rendered pins={from}/{to}");
        }
        var presenter = head.GetComponent<TrainPresentation3D>();
        var oldRoot = (GameObject)Get(presenter, "visualRoot");
        var savedMembers = new List<Transform>((List<Transform>)Get(train, "_bodySegments"));
        ((List<Transform>)Get(train, "_bodySegments")).Clear(); Object.DestroyImmediate(oldRoot);
        Assert.That(previousMesh == null, Is.True, "Destroying root releases owned Native mesh.");
        for (int i = 0; i < 20; i++) { Assert.DoesNotThrow(() => presenter.RenderCommitted(train, 0)); Assert.That(Get(presenter, "visualRoot"), Is.Null); }
        ((List<Transform>)Get(train, "_bodySegments")).AddRange(savedMembers); presenter.RenderCommitted(train, 0);
        Assert.That(((GameObject)Get(presenter, "visualRoot")).GetComponentsInChildren<TrainCouplerVisual3D>(true).Length, Is.EqualTo(savedMembers.Count));
    }
}
