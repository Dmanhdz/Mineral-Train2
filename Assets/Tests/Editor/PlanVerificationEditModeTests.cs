using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public class PlanVerificationEditModeTests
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
            if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
    }

    private static object Get(object owner, string name) => owner.GetType().GetField(name, InstanceFields).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, InstanceFields).SetValue(owner, value);
    private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Private).Invoke(owner, args);

    private GameObject InstantiateTracked(string assetPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        Assert.That(prefab, Is.Not.Null, $"Missing prefab at {assetPath}");
        GameObject instance = Object.Instantiate(prefab);
        _cleanup.Add(instance);
        return instance;
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    [TestCase(8)]
    [TestCase(9)]
    [TestCase(10)]
    public void Level01Through10_ExistingCertificationRemainsValid(int levelNumber)
    {
        string path = $"Assets/LevelData/Level_{levelNumber:D2}.asset";
        LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(path);
        Assert.That(data, Is.Not.Null, $"Missing level asset: {path}");

        var result = LevelCertificationService.VerifyExistingCertification(data);
        Assert.That(result.status, Is.EqualTo(LevelCertificationService.CertificationStatus.Valid),
            $"Level_{levelNumber:D2} certification invalid: {result.message}");
    }

    [Test]
    public void LateBezier_EntryTrimReducesPeakCurvatureAndMatchesPolylineDomain()
    {
        var source = new List<Vector3>
        {
            Vector3.zero,
            new Vector3(0f, 0f, 3f),
            new Vector3(3f, 0f, 3f)
        };
        float radius = 0.42f;
        float headPolyD = 2.75f; // 0.25m before corner -> E = 0.25m, R = 0.42m
        var trims = new Dictionary<int, float>();
        List<TrackGeometry.PathSegment> path = TrackGeometry.BuildPath(source, radius, headPolyD, trims, 0, false);

        TrackGeometry.PathSegment bez = path.Find(s => s.isBezier);
        Assert.That(bez.isBezier, Is.True, "Expected a Late Bezier corner segment.");
        Assert.That(bez.polyDStart, Is.EqualTo(2.75f).Within(0.001f));
        Assert.That(bez.polyDEnd, Is.EqualTo(3.42f).Within(0.001f));
        Assert.That(trims.ContainsKey(~1), Is.True, "Expected saved entry trim stored under bitwise-not cornerId.");
        Assert.That(trims[~1], Is.EqualTo(0.25f).Within(0.001f));

        float maxYawDegPerM = 0f;
        float step = 0.01f;
        for (float s = bez.arcSStart; s <= bez.arcSEnd - step; s += step)
        {
            TrackGeometry.EvaluateAtArcLength(path, s, out _, out Vector3 t0);
            TrackGeometry.EvaluateAtArcLength(path, s + step, out _, out Vector3 t1);
            float deg = Vector3.Angle(t0, t1);
            float degPerM = deg / step;
            if (degPerM > maxYawDegPerM) maxYawDegPerM = degPerM;
        }

        Assert.That(maxYawDegPerM, Is.LessThan(305f),
            $"Late Bezier curvature should stay well below the old ~1226 deg/m spike (actual {maxYawDegPerM:F1} deg/m).");
    }

    [TestCase(10, 4, false)]
    [TestCase(12, 6, true)]
    [TestCase(14, 4, true)]
    public void ConsistCornerMotion_10To18Wagons_CornersAndPickups_StaySafeSmoothAndCoupled(
        int initialWagons, int extraPickups, bool triggerLateTurn)
    {
        // Build a large open-corridor circuit so 10-18 wagons fit completely on the track
        // and execute multiple 90-degree turns (plus an optional late turn at a junction).
        var data = ScriptableObject.CreateInstance<LevelData>();
        _cleanup.Add(data);
        data.gridWidth = 13;
        data.gridLength = 21;
        string[] rows = new string[21];
        for (int z = 0; z < 21; z++)
        {
            if (z == 0 || z == 20) rows[z] = "1111111111111";
            else if (z == 1 || z == 19) rows[z] = "1000000000001";
            else if (z == 10) rows[z] = "1000000000001"; // Central crossroad junction at (11,10) & (1,10)
            else rows[z] = "1011111111101";
        }
        data.mazeDataString = string.Join("\n", rows);

        var gridObj = new GameObject("ConsistTestGrid");
        _cleanup.Add(gridObj);
        RuntimeLevelGrid grid = gridObj.AddComponent<RuntimeLevelGrid>();
        grid.Initialize(data, 1f);

        GameObject headObj = InstantiateTracked("Assets/Prefabs/TrainHead.prefab");
        TrainController3D train = headObj.GetComponent<TrainController3D>();
        TrainPresentation3D presentation = headObj.GetComponent<TrainPresentation3D>();
        GameObject wagonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WagonPrefab.prefab");
        Assert.That(wagonPrefab, Is.Not.Null);
        train.bodySegmentPrefab = wagonPrefab;
        train.speed = 8f;
        train.useCompactProfile = true;
        Set(train, "_baselineHeadScale", headObj.transform.localScale);
        Set(train, "_baselineBodyScale", wagonPrefab.transform.localScale);

        if (train.useCompactProfile)
        {
            headObj.transform.localScale = Vector3.Scale(headObj.transform.localScale, train.compactHeadScaleMultiplier);
        }
        train.ConfigureGrid(grid);

        float y = train.pathTrainY;
        // Start along the bottom straight moving East: (1,19) .. (10,19) -> corners at (11,19), (11,10) -> (1,10) -> (1,19)
        Vector3 startCell = grid.CellToWorld(new Vector2Int(10, 19), y);
        Vector3 prevCorner1 = grid.CellToWorld(new Vector2Int(1, 19), y);
        Vector3 prevCorner0 = grid.CellToWorld(new Vector2Int(1, 1), y);
        Vector3 prevCornerTop = grid.CellToWorld(new Vector2Int(11, 1), y);

        headObj.transform.SetPositionAndRotation(startCell, Quaternion.LookRotation(Vector3.right));
        Set(train, "currentDirection", Vector3.right);
        Set(train, "targetPosition", grid.CellToWorld(new Vector2Int(11, 19), y));
        Set(train, "_gridTrail", new List<Vector3> { startCell, prevCorner1, prevCorner0, prevCornerTop });
        Set(train, "_visualInitialized", true);
        Set(train, "_headVisualPosition", startCell);
        Set(train, "_headVisualRotation", headObj.transform.rotation);
        Set(train, "_hasCommittedIncomingRoute", true);
        Set(train, "_routeOriginD", 0f);
        Set(train, "_pointsDropped", 0);
        Set(train, "_pathKeyValid", false);
        float initialHeadD = Vector3.Distance(prevCornerTop, prevCorner0) + Vector3.Distance(prevCorner0, prevCorner1) + Vector3.Distance(prevCorner1, startCell);
        Set(train, "_headPathD", initialHeadD);
        Set(train, "_lastCommittedHeadD", initialHeadD);
        Set(train, "_consistSpeed", train.speed);
        Set(train, "isMoving", true);
        train.currentOutcome = TrainSimulationOutcome.Running;

        Call(train, "UpdatePathSegments");

        for (int i = 0; i < initialWagons; i++)
        {
            Transform w = train.AddBodySegment(Color.yellow, MineralType.Gold);
            Assert.That(w, Is.Not.Null, $"Failed to spawn initial wagon {i}: {train._lastSpawnFailureReason}");
            _cleanup.Add(w.gameObject);
        }

        // Let the head loop around (11,19) -> North to (11,10) -> West to (1,10) -> South to (1,19) -> East to (11,19)
        bool queuedNorthToWest = false;
        bool queuedWestToSouth = false;
        int pickupsRemaining = extraPickups;
        float pickupCooldown = 0f;

        float maxPostCornerSpeed = 0f;
        float minPostCornerCruiseSpeed = float.MaxValue;
        bool passedFirstCorner = false;
        int speedReversals = 0;
        float lastSpeed = train.speed;
        int lastTrend = 0;

        float dt = 0.016f;
        Vector3 junctionEast = grid.CellToWorld(new Vector2Int(11, 10), y);
        Vector3 junctionWest = grid.CellToWorld(new Vector2Int(1, 10), y);
        var previousRotations = new Quaternion[18];

        for (int frame = 0; frame < 600; frame++)
        {
            if (train.CurrentDirection == Vector3.forward)
            {
                queuedWestToSouth = false;
                if (!queuedNorthToWest && train.transform.position.z < junctionEast.z)
                {
                    float distToJunction = Vector3.Distance(train.transform.position, junctionEast);
                    float threshold = triggerLateTurn ? 0.35f : 1.5f;
                    if (distToJunction <= threshold)
                    {
                        train.SubmitTestCommand(Vector3.left);
                        queuedNorthToWest = true;
                    }
                }
            }
            else if (train.CurrentDirection == Vector3.left)
            {
                queuedNorthToWest = false;
                if (!queuedWestToSouth && train.transform.position.x > junctionWest.x)
                {
                    float distToJunction = Vector3.Distance(train.transform.position, junctionWest);
                    if (distToJunction <= 1.5f)
                    {
                        train.SubmitTestCommand(Vector3.back);
                        queuedWestToSouth = true;
                    }
                }
            }
            else
            {
                queuedNorthToWest = false;
                queuedWestToSouth = false;
            }

            // Pick up extra minerals dynamically while wagons are actively rounding corners
            pickupCooldown -= dt;
            if (pickupsRemaining > 0 && pickupCooldown <= 0f && frame > 45)
            {
                Transform added = train.AddBodySegment(Color.cyan, MineralType.Diamond);
                if (added != null)
                {
                    _cleanup.Add(added.gameObject);
                    pickupsRemaining--;
                    pickupCooldown = 0.22f;
                }
            }

            var movingMembers = (List<Transform>)Get(train, "_bodySegments");
            for (int i = 0; i < movingMembers.Count; i++) previousRotations[i] = movingMembers[i].rotation;
            SimulationClock.simulatedFrameCount++;
            SimulationClock.simulatedDeltaTime = dt;
            train.TickMovementPhases(dt);
            for (int i = 0; i < movingMembers.Count; i++)
            {
                float yaw = Mathf.Abs(Mathf.DeltaAngle(previousRotations[i].eulerAngles.y, movingMembers[i].rotation.eulerAngles.y));
                Assert.That(yaw, Is.LessThanOrEqualTo(1150f * dt + .001f), $"Frame {frame}: wagon {i} exceeded its angular budget.");
            }
            presentation.RenderCommitted(train, dt);

            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked),
                $"Frame {frame}: train hit GeometryBlocked. pos={train.transform.position}, dir={train.CurrentDirection}, v={Get(train, "_consistSpeed")}, sat={Get(train, "_pendingSatRejectLog")}");
            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.SelfCollision),
                $"Frame {frame}: train hit SelfCollision");
            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.SetupFailed),
                $"Frame {frame}: train hit SetupFailed");

            var members = (List<Transform>)Get(train, "_bodySegments");
            Assert.That(members.Count, Is.LessThanOrEqualTo(18));

            // Verify zero OBB SAT intersection between adjacent train units at every single frame
            VerifyAdjacentPairsNoObbIntersection(train, members, frame);

            // Verify every coupler mesh stays continuously visible (no corner hiding/flickering)
            var links = (IList)Get(presentation, "links");
            for (int li = 0; li < members.Count; li++)
            {
                object link = links[li];
                var solid = (TrainCouplerVisual3D)link.GetType().GetField("solid").GetValue(link);
                if (solid == null || !solid.Visible)
                {
                    object[] lArg = { li - 1, null };
                    object[] fArg = { li, null };
                    bool hasL = (bool)Call(train, "TryGetVisualMember", lArg);
                    bool hasF = (bool)Call(train, "TryGetVisualMember", fArg);
                    object[] cArg = { li, lArg[1], fArg[1], null };
                    bool hasC = hasL && hasF && (bool)Call(train, "TryGetVisualCoupling", cArg);
                    string extra = "";
                    if (hasC)
                    {
                        var cp = (TrainPresentationGeometry.Coupling)cArg[3];
                        Type vmType = lArg[1].GetType();
                        Vector3 lPos = (Vector3)vmType.GetField("position").GetValue(lArg[1]);
                        Vector3 fPos = (Vector3)vmType.GetField("position").GetValue(fArg[1]);
                        Vector3 lPin = (Vector3)vmType.GetField("rearPin").GetValue(lArg[1]);
                        Vector3 fPin = (Vector3)vmType.GetField("frontPin").GetValue(fArg[1]);
                        float lS = (float)vmType.GetField("s").GetValue(lArg[1]);
                        float fS = (float)vmType.GetField("s").GetValue(fArg[1]);
                        int lLay = (int)vmType.GetField("layer").GetValue(lArg[1]);
                        int fLay = (int)vmType.GetField("layer").GetValue(fArg[1]);
                        bool lHid = (bool)vmType.GetField("hidden").GetValue(lArg[1]);
                        bool fHid = (bool)vmType.GetField("hidden").GetValue(fArg[1]);
                        bool lPv = (bool)vmType.GetField("pinsValid").GetValue(lArg[1]);
                        bool fPv = (bool)vmType.GetField("pinsValid").GetValue(fArg[1]);
                        var cPath = (List<TrackGeometry.PathSegment>)Get(train, "_committedVisualPath");
                        bool ok = TrainPresentationGeometry.SampleCertifiedLink(
                            cPath,
                            new TrainPresentationGeometry.Attachment(fPos, fPin, fS, fLay, fHid, fPv),
                            new TrainPresentationGeometry.Attachment(lPos, lPin, lS, lLay, lHid, lPv),
                            cp, train.gridSize, new Vector3[TrainPresentationGeometry.CertifiedLinkPoints], out var geo);
                        extra = $"ok={ok}, reason={geo.reason}, gap={cp.gap:F4}, canon={cp.canonicalGap:F4}, reserve={cp.reserve:F4}, excess={cp.excess:F4}, lS={lS:F4}, fS={fS:F4}, dev={geo.startDeviation:F4}/{geo.endDeviation:F4}, env={geo.envelopeRadius:F4}, lPos={lPos}, fPos={fPos}";
                    }
                    Assert.Fail($"Frame {frame}: coupler {li} disappeared. hasL={hasL}, hasF={hasF}, hasC={hasC}, mat={presentation.couplerMaterial != null}, {extra}");
                }
            }

            float v = (float)Get(train, "_consistSpeed");
            if (!passedFirstCorner && train.CurrentDirection == Vector3.forward && frame > 50)
                passedFirstCorner = true;

            if (passedFirstCorner)
            {
                if (v > maxPostCornerSpeed) maxPostCornerSpeed = v;
                if (v < minPostCornerCruiseSpeed) minPostCornerCruiseSpeed = v;
                float dv = v - lastSpeed;
                if (Mathf.Abs(dv) > 0.25f)
                {
                    int trend = dv > 0 ? 1 : -1;
                    if (lastTrend != 0 && trend != lastTrend)
                    {
                        speedReversals++;
                    }
                    lastTrend = trend;
                    lastSpeed = v;
                }
            }
            else
            {
                lastSpeed = v;
            }
        }

        TestContext.WriteLine($"wagons={initialWagons}+{extraPickups}, lateTurn={triggerLateTurn}, " +
            $"postCornerSpeed={minPostCornerCruiseSpeed:F3}..{maxPostCornerSpeed:F3} m/s, reversals={speedReversals}");
        Assert.That(pickupsRemaining, Is.EqualTo(0), "All scheduled mid-corner mineral pickups should have spawned.");
        Assert.That(maxPostCornerSpeed, Is.GreaterThan(train.speed * 0.75f),
            $"Head speed failed to recover after corners (max={maxPostCornerSpeed:F2}, speed={train.speed}).");
        Assert.That(minPostCornerCruiseSpeed, Is.GreaterThan(2.0f),
            $"Head speed stalled near old 0.93 m/s bottleneck (min={minPostCornerCruiseSpeed:F2}).");
        Assert.That(speedReversals, Is.LessThanOrEqualTo(8),
            $"Excessive sawtooth braking/acceleration oscillations detected ({speedReversals} reversals).");
    }

    private static void VerifyAdjacentPairsNoObbIntersection(TrainController3D train, List<Transform> members, int frame)
    {
        Vector3 headCenter = (Vector3)Get(train, "_headVisualPosition");
        Quaternion headRot = (Quaternion)Get(train, "_headVisualRotation");
        object headFp = Call(train, "GetFootprint", train.transform, true);
        Vector2 headExt = (Vector2)headFp.GetType().GetField("extents").GetValue(headFp);
        Vector3 headOff = (Vector3)headFp.GetType().GetField("center").GetValue(headFp);
        Vector3 prevCenter = headCenter + headRot * headOff;
        Quaternion prevRot = headRot;
        Vector2 prevExt = headExt;

        for (int i = 0; i < members.Count; i++)
        {
            Transform w = members[i];
            object fp = Call(train, "GetFootprint", w, false);
            Vector2 ext = (Vector2)fp.GetType().GetField("extents").GetValue(fp);
            Vector3 off = (Vector3)fp.GetType().GetField("center").GetValue(fp);
            Vector3 curCenter = w.position + w.rotation * off;
            Quaternion curRot = w.rotation;

            bool overlaps = (bool)Call(train, "CheckOBBIntersection", prevCenter, prevRot, prevExt, curCenter, curRot, ext);
            Assert.That(overlaps, Is.False, $"Frame {frame}: OBB SAT intersection between unit {i - 1} and wagon {i}.");

            prevCenter = curCenter;
            prevRot = curRot;
            prevExt = ext;
        }
    }
}
