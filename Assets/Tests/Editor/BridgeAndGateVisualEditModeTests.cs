using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public class BridgeAndGateVisualEditModeTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly List<Object> _cleanup = new List<Object>();
    private bool _wasSimulating;
    private float _prevDt;
    private int _prevFrame;

    [SetUp]
    public void SetUp()
    {
        _wasSimulating = SimulationClock.isSimulating;
        _prevDt = SimulationClock.simulatedDeltaTime;
        _prevFrame = SimulationClock.simulatedFrameCount;
        SimulationClock.isSimulating = true;
        SimulationClock.simulatedDeltaTime = 0.016f;
    }

    [TearDown]
    public void TearDown()
    {
        SimulationClock.isSimulating = _wasSimulating;
        SimulationClock.simulatedDeltaTime = _prevDt;
        SimulationClock.simulatedFrameCount = _prevFrame;
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
    }

    private static object Get(object owner, string name) => owner.GetType().GetField(name, InstanceFields).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, InstanceFields).SetValue(owner, value);
    private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Private).Invoke(owner, args);

    [Test]
    public void TrackStructureMeshLibrary_BuildsValidMeshesWithNormalsAndBounds()
    {
        Mesh[] meshes =
        {
            TrackStructureMeshLibrary.GetArchPortalMesh(0.92f, 0.35f, 0.14f, 0.62f, 0.27f, 10),
            TrackStructureMeshLibrary.GetBeveledChevronMesh(0.38f, 0.20f, 0.018f, 0.095f),
            TrackStructureMeshLibrary.GetTaperedRampDeckMesh(0.72f, 0.36f, 0.376f, 0.004f, 0.042f),
            TrackStructureMeshLibrary.GetOctagonalLanternMesh(0.052f, 0.105f)
        };

        for (int i = 0; i < meshes.Length; i++)
        {
            Mesh mesh = meshes[i];
            Assert.IsNotNull(mesh);
            Assert.Greater(mesh.vertexCount, 0, $"Mesh {i} should have vertices.");
            Assert.Greater(mesh.triangles.Length, 0, $"Mesh {i} should have triangles.");
            Assert.AreEqual(mesh.vertexCount, mesh.normals.Length, $"Mesh {i} normals must match vertices.");
            Assert.Greater(mesh.bounds.size.sqrMagnitude, 0.0001f, $"Mesh {i} bounds must be non-zero.");
        }
    }

    [Test]
    public void BridgeVisual3D_HidesPlaceholdersAndBuildsColliderFreeRailFreeVisuals()
    {
        GameObject bridge = new GameObject("MockBridge");
        _cleanup.Add(bridge);
        bridge.AddComponent<RailTag>();
        bridge.AddComponent<BridgeTag>();

        GameObject legacyCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        legacyCube.name = "Cube";
        legacyCube.transform.SetParent(bridge.transform, false);

        BridgeVisual3D visual = bridge.AddComponent<BridgeVisual3D>();
        visual.EnsureStructure();

        Assert.IsNotNull(bridge.GetComponent<RailTag>());
        Assert.IsNotNull(bridge.GetComponent<BridgeTag>());
        Assert.IsNotNull(visual.VisualRoot);
        Assert.IsFalse(legacyCube.GetComponent<MeshRenderer>().enabled, "Legacy cube renderer should be disabled.");

        MeshRenderer[] visualRenderers = visual.VisualRoot.GetComponentsInChildren<MeshRenderer>(true);
        Assert.GreaterOrEqual(visualRenderers.Length, 6, "Bridge should render stone arches, wooden plank deck, symmetrical ramps, and guardrails.");

        Transform plank0 = visual.VisualRoot.Find("OverpassDeck/DeckPlank_0");
        Assert.IsNotNull(plank0, "OverpassDeck/DeckPlank_0 should exist.");
        float plankTopY = plank0.GetComponent<MeshRenderer>().bounds.max.y;
        Assert.GreaterOrEqual(plankTopY, 0.74f,
            "Overpass deck top must sit at >= 0.74m so underpass locomotive & cargo clear cleanly.");

        GameObject trainHeadPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/TrainHead.prefab");
        Assert.IsNotNull(trainHeadPrefab, "Assets/Prefabs/TrainHead.prefab should exist for underpass clearance verification.");
        GameObject headInstance = Object.Instantiate(trainHeadPrefab, new Vector3(0f, 0.13f, 0f), Quaternion.identity);
        try
        {
            TrainController3D headCtrl = headInstance.GetComponent<TrainController3D>();
            Vector3 headScaleMult = headCtrl != null ? headCtrl.compactHeadScaleMultiplier : new Vector3(0.9f, 0.9f, 0.9f);
            headInstance.transform.localScale = Vector3.Scale(headInstance.transform.localScale, headScaleMult);
            float headMaxY = float.MinValue;
            foreach (MeshRenderer mr in headInstance.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (mr.enabled)
                    headMaxY = Mathf.Max(headMaxY, mr.bounds.max.y);
            }

            Assert.Greater(headMaxY, 0.13f, "TrainHead.prefab should have valid renderer bounds.");
            Assert.GreaterOrEqual(plankTopY, headMaxY + 0.03f,
                $"Overpass deck top ({plankTopY:F3}m) must clear TrainHead max Y ({headMaxY:F3}m) by >= 0.03m at pathTrainY=0.13m.");
        }
        finally
        {
            Object.DestroyImmediate(headInstance);
        }

        foreach (Transform t in visual.VisualRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            Assert.IsFalse(n.Contains("Rail") || n.Contains("Sleeper"), $"Bridge must be rail-free, found '{n}'.");
        }

        Collider[] allColliders = bridge.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < allColliders.Length; i++)
            Assert.IsFalse(allColliders[i].enabled, "Bridge visual/placeholder colliders must not block train movement.");
    }

    [Test]
    public void MineGateVisual3D_PreservesHierarchyInvariantsAndMinimalDesign()
    {
        GameObject gateObj = new GameObject("MockMineGate");
        _cleanup.Add(gateObj);
        gateObj.AddComponent<RailTag>();
        BoxCollider trigger = gateObj.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(0.5f, 0.1f, 0.5f);
        MineGate gate = gateObj.AddComponent<MineGate>();

        GameObject legacyBarrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
        legacyBarrier.name = "Barrier";
        legacyBarrier.transform.SetParent(gateObj.transform, false);

        GameObject legacyArrow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        legacyArrow.name = "Arrow";
        legacyArrow.transform.SetParent(gateObj.transform, false);

        GameObject legacyArrowBody = new GameObject("ArrowBody");
        legacyArrowBody.transform.SetParent(gateObj.transform, false);

        MineGateVisual3D visual = gateObj.AddComponent<MineGateVisual3D>();
        visual.EnsureStructure();

        Transform barrier = gateObj.transform.Find("Barrier");
        Transform arrow = gateObj.transform.Find("Arrow");
        Assert.IsNotNull(barrier, "Barrier child must exist.");
        Assert.IsNotNull(arrow, "Arrow child must exist.");
        Assert.IsNull(gateObj.transform.Find("ArrowBody"), "Legacy ArrowBody child must be removed.");

        Assert.AreEqual(0, barrier.GetComponentsInChildren<Collider>(true).Length, "Barrier must have zero colliders.");
        Assert.AreEqual(0, arrow.GetComponentsInChildren<Collider>(true).Length, "Arrow must have zero colliders.");
        Assert.IsTrue(gateObj.GetComponent<BoxCollider>().isTrigger, "Root trigger collider must remain intact.");
        Assert.AreEqual(2, visual.AnimatedChevronCount);

        foreach (Transform t in gateObj.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "RailTile") continue;
            Assert.IsFalse(
                t.name.Contains("Rail") || t.name.Contains("Sleeper") || t.name.Contains("Lintel"),
                $"MineGate must be minimal and rail-free, found '{t.name}'.");
        }

        Quaternion initialRot = gateObj.transform.rotation;
        gate.NotifyTrainEntered();
        Assert.AreEqual(initialRot, gateObj.transform.rotation);
        Assert.IsTrue(gate.IsAllowedDirection(Vector3.forward));
        Assert.IsFalse(gate.IsAllowedDirection(Vector3.back));
    }

    [Test]
    public void MineGateVisual3D_ReversibleMode_BuildsOrangeArchAnd3DTopArrow()
    {
        GameObject gateObj = new GameObject("MockReversibleGate");
        _cleanup.Add(gateObj);
        gateObj.AddComponent<RailTag>();
        BoxCollider trigger = gateObj.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        gateObj.AddComponent<MineGate>();

        MineGateVisual3D visual = gateObj.AddComponent<MineGateVisual3D>();
        visual.SetReversibleState(true, 0, 1, false, false);
        visual.EnsureStructure();

        Transform arch = gateObj.transform.Find("Barrier/GateArchVisual/OrangeArchPortal");
        Transform disc = gateObj.transform.Find("Arrow/GateArrowVisual/TopYellowDisc");
        Transform arrow3d = gateObj.transform.Find("Arrow/GateArrowVisual/TopArrow3D");
        Assert.IsNotNull(arch, "Reversible gate should build OrangeArchPortal.");
        Assert.IsNotNull(disc, "Reversible gate should build TopYellowDisc.");
        Assert.IsNotNull(arrow3d, "Reversible gate should build TopArrow3D.");
        Assert.AreEqual(0, gateObj.transform.Find("Barrier").GetComponentsInChildren<Collider>(true).Length);
        Assert.AreEqual(0, gateObj.transform.Find("Arrow").GetComponentsInChildren<Collider>(true).Length);
    }

    [Test]
    public void TunnelPortalObstacleVisual3D_BuildsColliderFreeCurvedPipeAndLip()
    {
        GameObject tunnelObj = new GameObject("MockCurvedTunnel");
        _cleanup.Add(tunnelObj);
        TunnelPortalObstacleVisual3D visual = tunnelObj.AddComponent<TunnelPortalObstacleVisual3D>();
        visual.Configure(1, 90);

        Transform pivot = tunnelObj.transform.Find("TunnelPivot");
        Assert.IsNotNull(pivot);
        Assert.IsNotNull(pivot.Find("PipeBody"), "Curved tunnel should have PipeBody.");
        Assert.IsNotNull(pivot.Find("MouthCollar"), "Curved tunnel should have MouthCollar.");
        Assert.IsNotNull(pivot.Find("DarkBore"), "Curved tunnel should have DarkBore.");
        Assert.AreEqual(0, tunnelObj.GetComponentsInChildren<Collider>(true).Length, "Tunnel visual must have zero colliders.");
    }

    [Test]
    public void StoppedJunctionTurn_With8WagonsAndPickups_StaysCoupledAndRecoversFullSpeed()
    {
        var data = ScriptableObject.CreateInstance<LevelData>();
        _cleanup.Add(data);
        data.gridWidth = 13;
        data.gridLength = 21;
        string[] rows = new string[21];
        for (int z = 0; z < 21; z++)
        {
            if (z == 2 || z == 12 || z == 18) rows[z] = "1000000000001";
            else rows[z] = "1011111111101";
        }
        data.mazeDataString = string.Join("\n", rows);

        var gridObj = new GameObject("StoppedJunctionGrid");
        _cleanup.Add(gridObj);
        RuntimeLevelGrid grid = gridObj.AddComponent<RuntimeLevelGrid>();
        grid.Initialize(data, 1f);

        GameObject headPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/TrainHead.prefab");
        GameObject wagonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WagonPrefab.prefab");
        Assert.That(headPrefab, Is.Not.Null);
        Assert.That(wagonPrefab, Is.Not.Null);

        GameObject headObj = Object.Instantiate(headPrefab);
        _cleanup.Add(headObj);
        TrainController3D train = headObj.GetComponent<TrainController3D>();
        TrainPresentation3D presentation = headObj.GetComponent<TrainPresentation3D>();
        train.bodySegmentPrefab = wagonPrefab;
        train.speed = 8f;
        train.useCompactProfile = true;
        Set(train, "_baselineHeadScale", headObj.transform.localScale);
        Set(train, "_baselineBodyScale", wagonPrefab.transform.localScale);
        headObj.transform.localScale = Vector3.Scale(headObj.transform.localScale, train.compactHeadScaleMultiplier);
        train.ConfigureGrid(grid);

        float y = train.pathTrainY;
        // Stopped at T-junction (11,12) after travelling North along x=11 from (11,18)
        Vector3 junction = grid.CellToWorld(new Vector2Int(11, 12), y);
        Vector3 prevCorner = grid.CellToWorld(new Vector2Int(11, 18), y);
        Vector3 prevStart = grid.CellToWorld(new Vector2Int(1, 18), y);

        headObj.transform.SetPositionAndRotation(junction, Quaternion.LookRotation(Vector3.forward));
        Set(train, "currentDirection", Vector3.forward);
        Set(train, "targetPosition", junction);
        Set(train, "_gridTrail", new List<Vector3> { junction, prevCorner, prevStart });
        Set(train, "_visualInitialized", true);
        Set(train, "_headVisualPosition", junction);
        Set(train, "_headVisualRotation", headObj.transform.rotation);
        Set(train, "_hasCommittedIncomingRoute", true);
        Set(train, "_routeOriginD", 0f);
        Set(train, "_pointsDropped", 0);
        Set(train, "_pathKeyValid", false);
        float initialHeadD = Vector3.Distance(prevStart, prevCorner) + Vector3.Distance(prevCorner, junction);
        Set(train, "_headPathD", initialHeadD);
        Set(train, "_lastCommittedHeadD", initialHeadD);
        Set(train, "_consistSpeed", 0f);
        Set(train, "isMoving", false);
        train.currentOutcome = TrainSimulationOutcome.WaitingForDirection;
        Call(train, "UpdatePathSegments");

        for (int i = 0; i < 8; i++)
        {
            Transform w = train.AddBodySegment(Color.yellow, MineralType.Gold);
            Assert.That(w, Is.Not.Null, $"Initial wagon {i} failed: {train._lastSpawnFailureReason}");
            _cleanup.Add(w.gameObject);
        }

        // Player chooses Left (West) from stopped T-junction, producing an E=0 Bezier turn
        CommandReceipt receipt = train.SubmitTestCommand(Vector3.left);
        Assert.That(receipt.status, Is.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint));

        float dt = 0.016f;
        int pickupsRemaining = 4;
        float pickupTimer = 0.25f;
        float maxRecoveredSpeed = 0f;
        var prevRotations = new Quaternion[16];

        for (int frame = 0; frame < 180; frame++)
        {
            pickupTimer -= dt;
            if (pickupsRemaining > 0 && pickupTimer <= 0f)
            {
                Transform added = train.AddBodySegment(Color.red, MineralType.Ruby);
                if (added != null)
                {
                    _cleanup.Add(added.gameObject);
                    pickupsRemaining--;
                    pickupTimer = 0.16f;
                }
            }

            var members = (List<Transform>)Get(train, "_bodySegments");
            for (int i = 0; i < members.Count; i++) prevRotations[i] = members[i].rotation;

            SimulationClock.simulatedFrameCount++;
            SimulationClock.simulatedDeltaTime = dt;
            train.TickMovementPhases(dt);
            presentation.RenderCommitted(train, dt);

            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked), $"Frame {frame} GeometryBlocked");
            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.SelfCollision), $"Frame {frame} SelfCollision");
            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.SetupFailed), $"Frame {frame} SetupFailed");

            for (int i = 0; i < members.Count; i++)
            {
                float yaw = Mathf.Abs(Mathf.DeltaAngle(prevRotations[i].eulerAngles.y, members[i].rotation.eulerAngles.y));
                Assert.That(yaw, Is.LessThanOrEqualTo(1150f * dt + 0.001f), $"Frame {frame} wagon {i} exceeded angular budget.");
            }

            var links = (IList)Get(presentation, "links");
            for (int li = 0; li < members.Count; li++)
            {
                var solid = (TrainCouplerVisual3D)links[li].GetType().GetField("solid").GetValue(links[li]);
                Assert.That(solid != null && solid.Visible, Is.True, $"Frame {frame}: coupler {li} disappeared (wagon split!).");
            }

            if (frame > 40)
            {
                float v = (float)Get(train, "_consistSpeed");
                if (v > maxRecoveredSpeed) maxRecoveredSpeed = v;
            }
        }

        Assert.That(pickupsRemaining, Is.EqualTo(0));
        Assert.That(maxRecoveredSpeed, Is.GreaterThan(train.speed * 0.80f),
            $"Head speed should recover quickly above 80% after the E=0 corner (actual max={maxRecoveredSpeed:F2}).");
    }

    [Test]
    public void StoppedJunctionTurn_With25WagonsAndPickups_PromotesToArcAndNeverSplits()
    {
        var data = ScriptableObject.CreateInstance<LevelData>();
        _cleanup.Add(data);
        data.gridWidth = 13;
        data.gridLength = 21;
        string[] rows = new string[21];
        for (int z = 0; z < 21; z++)
        {
            if (z == 2 || z == 6 || z == 19) rows[z] = "1000000000001";
            else rows[z] = "1011111111101";
        }
        data.mazeDataString = string.Join("\n", rows);

        var gridObj = new GameObject("StoppedJunction25Grid");
        _cleanup.Add(gridObj);
        RuntimeLevelGrid grid = gridObj.AddComponent<RuntimeLevelGrid>();
        grid.Initialize(data, 1f);

        GameObject headPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/TrainHead.prefab");
        GameObject wagonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WagonPrefab.prefab");
        Assert.That(headPrefab, Is.Not.Null);
        Assert.That(wagonPrefab, Is.Not.Null);

        GameObject headObj = Object.Instantiate(headPrefab);
        _cleanup.Add(headObj);
        TrainController3D train = headObj.GetComponent<TrainController3D>();
        TrainPresentation3D presentation = headObj.GetComponent<TrainPresentation3D>();
        train.bodySegmentPrefab = wagonPrefab;
        train.speed = 8f;
        train.useCompactProfile = true;
        Set(train, "_baselineHeadScale", headObj.transform.localScale);
        Set(train, "_baselineBodyScale", wagonPrefab.transform.localScale);
        headObj.transform.localScale = Vector3.Scale(headObj.transform.localScale, train.compactHeadScaleMultiplier);
        train.ConfigureGrid(grid);

        float y = train.pathTrainY;
        Vector3 junction = grid.CellToWorld(new Vector2Int(1, 6), y);
        Vector3 prevCorner1 = grid.CellToWorld(new Vector2Int(1, 19), y);
        Vector3 prevCorner0 = grid.CellToWorld(new Vector2Int(11, 19), y);
        Vector3 prevStart = grid.CellToWorld(new Vector2Int(11, 6), y);

        headObj.transform.SetPositionAndRotation(junction, Quaternion.LookRotation(Vector3.forward));
        Set(train, "currentDirection", Vector3.forward);
        Set(train, "targetPosition", junction);
        Set(train, "_gridTrail", new List<Vector3> { junction, prevCorner1, prevCorner0, prevStart });
        Set(train, "_visualInitialized", true);
        Set(train, "_headVisualPosition", junction);
        Set(train, "_headVisualRotation", headObj.transform.rotation);
        Set(train, "_hasCommittedIncomingRoute", true);
        Set(train, "_routeOriginD", 0f);
        Set(train, "_pointsDropped", 0);
        Set(train, "_pathKeyValid", false);
        float initialHeadD = Vector3.Distance(prevStart, prevCorner0) + Vector3.Distance(prevCorner0, prevCorner1) + Vector3.Distance(prevCorner1, junction);
        Set(train, "_headPathD", initialHeadD);
        Set(train, "_lastCommittedHeadD", initialHeadD);
        Set(train, "_consistSpeed", 0f);
        Set(train, "isMoving", false);
        train.currentOutcome = TrainSimulationOutcome.WaitingForDirection;
        Call(train, "UpdatePathSegments");

        for (int i = 0; i < 25; i++)
        {
            Transform w = train.AddBodySegment(Color.yellow, MineralType.Gold);
            Assert.That(w, Is.Not.Null, $"Initial wagon {i} failed: {train._lastSpawnFailureReason}");
            _cleanup.Add(w.gameObject);
        }

        CommandReceipt receipt = train.SubmitTestCommand(Vector3.right);
        Assert.That(receipt.status, Is.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint));

        float dt = 0.016f;
        int pickupsRemaining = 5;
        float pickupTimer = 0.25f;
        float maxRecoveredSpeed = 0f;
        bool sawInitialBezier = false;
        bool sawPromotedArc = false;
        var prevRotations = new Quaternion[32];

        for (int frame = 0; frame < 240; frame++)
        {
            pickupTimer -= dt;
            if (pickupsRemaining > 0 && pickupTimer <= 0f)
            {
                Transform added = train.AddBodySegment(Color.cyan, MineralType.Diamond);
                if (added != null)
                {
                    _cleanup.Add(added.gameObject);
                    pickupsRemaining--;
                    pickupTimer = 0.14f;
                }
            }

            var members = (List<Transform>)Get(train, "_bodySegments");
            for (int i = 0; i < members.Count; i++) prevRotations[i] = members[i].rotation;

            SimulationClock.simulatedFrameCount++;
            SimulationClock.simulatedDeltaTime = dt;
            train.TickMovementPhases(dt);
            presentation.RenderCommitted(train, dt);

            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked), $"Frame {frame} GeometryBlocked");
            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.SelfCollision), $"Frame {frame} SelfCollision");
            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.SetupFailed), $"Frame {frame} SetupFailed");

            for (int i = 0; i < members.Count; i++)
            {
                float yaw = Mathf.Abs(Mathf.DeltaAngle(prevRotations[i].eulerAngles.y, members[i].rotation.eulerAngles.y));
                Assert.That(yaw, Is.LessThanOrEqualTo(1150f * dt + 0.001f), $"Frame {frame} wagon {i} exceeded angular budget.");
            }

            var links = (IList)Get(presentation, "links");
            for (int li = 0; li < members.Count; li++)
            {
                var solid = (TrainCouplerVisual3D)links[li].GetType().GetField("solid").GetValue(links[li]);
                Assert.That(solid != null && solid.Visible, Is.True, $"Frame {frame}: coupler {li} disappeared (25-wagon split!).");
            }

            var trims = (Dictionary<int, float>)Get(train, "_cornerTrims");
            bool anyBezier = false;
            foreach (var kv in trims)
            {
                if (kv.Key >= 0 && kv.Value < -0.5f)
                    anyBezier = true;
            }
            if (anyBezier) sawInitialBezier = true;
            else if (sawInitialBezier) sawPromotedArc = true;

            if (frame > 35 && frame < 150)
            {
                float v = (float)Get(train, "_consistSpeed");
                if (v > maxRecoveredSpeed) maxRecoveredSpeed = v;
            }
        }

        Assert.That(pickupsRemaining, Is.EqualTo(0));
        Assert.That(sawInitialBezier, Is.True, "Stopped T-junction turn should initially create an E=0 Late Bezier.");
        Assert.That(sawPromotedArc, Is.True, "Cleared E=0 Bezier should promote to a smooth circular arc.");
        Assert.That(maxRecoveredSpeed, Is.GreaterThan(train.speed * 0.82f),
            $"25-wagon consist should recover >82% cruise speed around the promoted arc (actual max={maxRecoveredSpeed:F2}).");
    }

    [Test]
    public void RealPrefabs_BridgeAndMineGate_HaveValidNonNullMeshesAndMaterialsAfterEnsureStructure()
    {
        GameObject bridgePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BridgeTile.prefab");
        GameObject gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/MineGatePrefab.prefab");
        Assert.IsNotNull(bridgePrefab, "Assets/Prefabs/BridgeTile.prefab should exist.");
        Assert.IsNotNull(gatePrefab, "Assets/Prefabs/MineGatePrefab.prefab should exist.");

        GameObject bridge = Object.Instantiate(bridgePrefab);
        _cleanup.Add(bridge);
        BridgeVisual3D bridgeVisual = bridge.GetComponent<BridgeVisual3D>();
        Assert.IsNotNull(bridgeVisual, "BridgeTile.prefab should have BridgeVisual3D.");
        bridgeVisual.EnsureStructure();

        Assert.IsNotNull(bridgeVisual.VisualRoot, "BridgeVisualRoot should exist.");
        MeshFilter[] bridgeFilters = bridgeVisual.VisualRoot.GetComponentsInChildren<MeshFilter>(true);
        MeshRenderer[] bridgeRenderers = bridgeVisual.VisualRoot.GetComponentsInChildren<MeshRenderer>(true);
        Assert.GreaterOrEqual(bridgeFilters.Length, 6);
        Assert.GreaterOrEqual(bridgeRenderers.Length, 6);
        for (int i = 0; i < bridgeFilters.Length; i++)
            Assert.IsNotNull(bridgeFilters[i].sharedMesh, $"Bridge MeshFilter '{bridgeFilters[i].name}' has null mesh.");
        for (int i = 0; i < bridgeRenderers.Length; i++)
            Assert.IsNotNull(bridgeRenderers[i].sharedMaterial, $"Bridge MeshRenderer '{bridgeRenderers[i].name}' has null material.");

        Transform plank0 = bridgeVisual.VisualRoot.Find("OverpassDeck/DeckPlank_0");
        Assert.IsNotNull(plank0);
        Assert.GreaterOrEqual(plank0.GetComponent<MeshRenderer>().bounds.max.y, 0.74f);

        GameObject gate = Object.Instantiate(gatePrefab);
        _cleanup.Add(gate);
        MineGateVisual3D gateVisual = gate.GetComponent<MineGateVisual3D>();
        Assert.IsNotNull(gateVisual, "MineGatePrefab.prefab should have MineGateVisual3D.");
        gateVisual.EnsureStructure();

        Assert.IsNotNull(gateVisual.BarrierRoot);
        Assert.IsNotNull(gateVisual.ArrowRoot);
        MeshFilter[] gateFilters = gate.GetComponentsInChildren<MeshFilter>(true);
        MeshRenderer[] gateRenderers = gate.GetComponentsInChildren<MeshRenderer>(true);
        Assert.GreaterOrEqual(gateFilters.Length, 4);
        for (int i = 0; i < gateFilters.Length; i++)
        {
            if (gateFilters[i].transform.name == "RailTile") continue;
            Assert.IsNotNull(gateFilters[i].sharedMesh, $"Gate MeshFilter '{gateFilters[i].name}' has null mesh.");
        }
        for (int i = 0; i < gateRenderers.Length; i++)
        {
            if (!gateRenderers[i].enabled) continue;
            Assert.IsNotNull(gateRenderers[i].sharedMaterial, $"Gate MeshRenderer '{gateRenderers[i].name}' has null material.");
        }
    }

    [Test]
    public void BoomerangDelivery_KeepsRemainingWagonsVisibleAndAllowsMovingAfterward()
    {
        var data = ScriptableObject.CreateInstance<LevelData>();
        _cleanup.Add(data);
        data.gridWidth = 9;
        data.gridLength = 9;
        string[] rows = new string[9];
        for (int z = 0; z < 9; z++)
            rows[z] = z == 4 ? "100000001" : "111111111";
        data.mazeDataString = string.Join("\n", rows);

        var gridObj = new GameObject("BoomerangTestGrid");
        _cleanup.Add(gridObj);
        RuntimeLevelGrid grid = gridObj.AddComponent<RuntimeLevelGrid>();
        grid.Initialize(data, 1f);

        GameObject headPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/TrainHead.prefab");
        GameObject wagonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WagonPrefab.prefab");
        GameObject headObj = Object.Instantiate(headPrefab);
        _cleanup.Add(headObj);
        TrainController3D train = headObj.GetComponent<TrainController3D>();
        train.bodySegmentPrefab = wagonPrefab;
        train.speed = 8f;
        train.useCompactProfile = true;
        Set(train, "_baselineHeadScale", headObj.transform.localScale);
        Set(train, "_baselineBodyScale", wagonPrefab.transform.localScale);
        headObj.transform.localScale = Vector3.Scale(headObj.transform.localScale, train.compactHeadScaleMultiplier);
        train.ConfigureGrid(grid);

        float y = train.pathTrainY;
        Vector3 headPos = grid.CellToWorld(new Vector2Int(5, 4), y);
        Vector3 startPos = grid.CellToWorld(new Vector2Int(1, 4), y);
        headObj.transform.SetPositionAndRotation(headPos, Quaternion.LookRotation(Vector3.right));
        Set(train, "currentDirection", Vector3.right);
        Set(train, "targetPosition", headPos);
        Set(train, "_gridTrail", new List<Vector3> { headPos, startPos });
        Set(train, "_visualInitialized", true);
        Set(train, "_headVisualPosition", headPos);
        Set(train, "_headVisualRotation", headObj.transform.rotation);
        Set(train, "_hasCommittedIncomingRoute", true);
        Set(train, "_routeOriginD", 0f);
        Set(train, "_pointsDropped", 0);
        Set(train, "_pathKeyValid", false);
        float d0 = Vector3.Distance(startPos, headPos);
        Set(train, "_headPathD", d0);
        Set(train, "_lastCommittedHeadD", d0);
        Set(train, "_consistSpeed", 0f);
        Set(train, "isMoving", false);
        train.currentOutcome = TrainSimulationOutcome.WaitingForDirection;
        Call(train, "UpdatePathSegments");

        for (int i = 0; i < 2; i++) _cleanup.Add(train.AddBodySegment(Color.yellow, MineralType.Gold).gameObject);
        for (int i = 0; i < 2; i++) _cleanup.Add(train.AddBodySegment(Color.cyan, MineralType.Diamond).gameObject);

        bool ready = false;
        Assert.IsTrue(train.RequestBoomerangStop(() => ready = true));
        Assert.IsTrue(ready);
        Assert.IsTrue(train.BeginBoomerangDelivery());

        var bodySegments = (List<Transform>)Get(train, "_bodySegments");
        Assert.AreEqual(4, bodySegments.Count, "All 4 wagons must remain visible when Boomerang delivery begins.");
        foreach (Transform w in bodySegments)
            Assert.IsTrue(w.gameObject.activeSelf);

        for (int i = 0; i < 2; i++)
        {
            Assert.IsTrue(train.TryGetBoomerangCargoTarget(MineralType.Gold, out int idx, out MineralDeliveryItem item));
            Assert.AreEqual(MineralType.Gold, item.type);
            train.RemoveBoomerangWagonAt(idx);
        }

        Assert.AreEqual(2, bodySegments.Count, "Remaining 2 Diamond wagons must remain visible during/after Gold delivery.");
        var dists = (Dictionary<Transform, float>)Get(train, "_wagonCurrentDistances");
        foreach (Transform w in bodySegments)
        {
            Assert.IsTrue(w.gameObject.activeSelf);
            Assert.IsTrue(dists.ContainsKey(w), "Remaining wagon must stay registered in _wagonCurrentDistances.");
        }

        train.FinalizeBoomerangDelivery(true);
        CommandReceipt receipt = train.SubmitTestCommand(Vector3.right);
        Assert.AreEqual(CommandReceiptStatus.Consumed_AtWaypoint, receipt.status);
        Assert.IsTrue(train.IsMoving, "Train must resume moving after Boomerang delivery finishes.");

        Vector3 beforeMove = headObj.transform.position;
        for (int f = 0; f < 10; f++)
        {
            SimulationClock.simulatedFrameCount++;
            SimulationClock.simulatedDeltaTime = 0.016f;
            train.TickMovementPhases(0.016f);
        }
        Assert.Greater(headObj.transform.position.x, beforeMove.x + 0.1f, "Train must advance without freezing after Boomerang.");
    }
}
