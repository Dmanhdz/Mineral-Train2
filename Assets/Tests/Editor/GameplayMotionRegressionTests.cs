using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// Isolated component fixtures. These are not scene/gameplay certification.
public class GameplayMotionRegressionTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private readonly List<Object> cleanup = new List<Object>();
    private bool wasSimulating;
    private float previousDt;
    private int previousFrame;

    [SetUp]
    public void SetUp()
    {
        wasSimulating = SimulationClock.isSimulating;
        previousDt = SimulationClock.simulatedDeltaTime;
        previousFrame = SimulationClock.simulatedFrameCount;
        SimulationClock.isSimulating = true;
        SimulationClock.simulatedDeltaTime = .016f;
    }

    [TearDown]
    public void TearDown()
    {
        SimulationClock.isSimulating = wasSimulating;
        SimulationClock.simulatedDeltaTime = previousDt;
        SimulationClock.simulatedFrameCount = previousFrame;
        for (int i = cleanup.Count - 1; i >= 0; i--)
            if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
        cleanup.Clear();
    }

    private GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        cleanup.Add(go);
        return go;
    }

    private static object Get(object owner, string name) => owner.GetType().GetField(name, InstanceFields).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, InstanceFields).SetValue(owner, value);
    private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Private).Invoke(owner, args);

    private static void PhysicalPose(TrainController3D train, List<TrackGeometry.PathSegment> path,
        float s, out Vector3 position, out Quaternion rotation)
    {
        MethodInfo method = typeof(TrainController3D).GetMethod("EvaluatePhysicalPoseAtS", Private, null,
            new[] { typeof(List<TrackGeometry.PathSegment>), typeof(float), typeof(Vector3).MakeByRefType(), typeof(Quaternion).MakeByRefType() }, null);
        object[] args = { path, s, null, null };
        method.Invoke(train, args);
        position = (Vector3)args[2];
        rotation = (Quaternion)args[3];
    }

    private static void PlaceAtStoredD(TrainController3D train, Transform wagon, float d)
    {
        var path = (List<TrackGeometry.PathSegment>)Get(train, "_currentPathSegments");
        float s = (float)Call(train, "RouteDToS", d);
        PhysicalPose(train, path, s, out Vector3 p, out Quaternion q);
        wagon.SetPositionAndRotation(p, q);
    }

    private static object Bounds(Vector2 extents, Vector3 center)
    {
        Type type = typeof(TrainController3D).GetNestedType("Footprint", BindingFlags.NonPublic);
        object bounds = Activator.CreateInstance(type);
        type.GetField("extents").SetValue(bounds, extents);
        type.GetField("center").SetValue(bounds, center);
        return bounds;
    }

    private TrainController3D CreateTrain(out Transform prospective)
    {
        var data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.gridWidth = data.gridLength = 9;
        data.mazeDataString = string.Join("\n", new string[] {
            "000000000", "000000000", "000000000", "000000000", "000000000",
            "000000000", "000000000", "000000000", "000000000" });
        var grid = NewObject("Isolated regression grid").AddComponent<RuntimeLevelGrid>();
        grid.Initialize(data, 1f);
        var train = NewObject("Head").AddComponent<TrainController3D>();
        train.ConfigureGrid(grid);
        train.speed = 8;
        train.useCompactProfile = false;
        train.transform.rotation = Quaternion.LookRotation(Vector3.right);
        Set(train, "_gridTrail", new List<Vector3> { Vector3.zero, Vector3.left * 3 });
        Set(train, "currentDirection", Vector3.right);
        Set(train, "targetPosition", Vector3.zero);
        Set(train, "_visualInitialized", true);
        Set(train, "_headVisualPosition", Vector3.zero);
        Set(train, "_headVisualRotation", train.transform.rotation);
        Set(train, "_headPathD", 3f);
        Set(train, "_lastCommittedHeadD", 3f);
        prospective = NewObject("Prospective wagon").transform;
        IDictionary footprints = (IDictionary)Get(train, "_footprints");
        footprints[train.transform] = Bounds(new Vector2(.36f, .3924f), Vector3.zero);
        footprints[prospective] = Bounds(new Vector2(.330623686f, .309775621f), Vector3.zero);
        return train;
    }

    private TrainController3D CreateInitialJunction(bool tunnelBody, out Transform body)
    {
        var train = CreateTrain(out body);
        var data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.gridWidth = data.gridLength = 9;
        var rows = new string[9];
        for (int z = 0; z < 9; z++) rows[z] = z == 4 ? "000000000" : z < 4 ? "111101111" : "111111111";
        data.mazeDataString = string.Join("\n", rows);
        train.RuntimeGrid.Initialize(data, 1f);
        float y = train.pathTrainY;
        train.transform.SetPositionAndRotation(new Vector3(0,y,0), Quaternion.identity);
        Set(train,"_gridTrail",new List<Vector3>{train.transform.position});
        Set(train,"_routeOriginD",0f); Set(train,"_historyLengthD",0f);
        Set(train,"_headPathD",0f); Set(train,"_lastCommittedHeadD",0f);
        Set(train,"_headVisualPosition",train.transform.position); Set(train,"_headVisualRotation",Quaternion.identity);
        Set(train,"currentDirection",tunnelBody?Vector3.zero:Vector3.forward);
        Set(train,"targetPosition",train.transform.position); Set(train,"isMoving",false);
        Set(train,"_pathKeyValid",false); Set(train,"_consistSpeed",0f);
        train.currentOutcome=TrainSimulationOutcome.WaitingForDirection;
        if(tunnelBody) {
            body.SetPositionAndRotation(train.transform.position+Vector3.down*.18f,Quaternion.identity);
            body.localScale=Vector3.zero;
            ((List<Transform>)Get(train,"_bodySegments")).Add(body);
            ((Dictionary<Transform,float>)Get(train,"_wagonCurrentDistances"))[body]=-.85f;
            Type type=typeof(TrainController3D).GetNestedType("TunnelWagonState",BindingFlags.NonPublic);
            object state=Activator.CreateInstance(type);
            type.GetField("originalScale").SetValue(state,Vector3.one);
            type.GetField("colliders").SetValue(state,Array.Empty<Collider>());
            ((IDictionary)Get(train,"_tunnelWagons"))[body]=state;
            Set(train,"tunnelExitPosition",train.transform.position);
        }
        return train;
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void CommittedTurnBuffersNextBranchUsingOutgoingHeading(int quarterTurn)
    {
        var train = CreateTrain(out _);
        Vector3[] headings = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        Vector3 incoming = headings[quarterTurn];
        Vector3 outgoing = headings[(quarterTurn + 3) % 4];
        Vector3 nextChoice = -incoming;
        Vector3 firstJunction = Vector3.up * train.pathTrainY;
        train.transform.SetPositionAndRotation(firstJunction - incoming * .2f, Quaternion.LookRotation(incoming));
        Set(train, "_headVisualPosition", train.transform.position);
        Set(train, "_headVisualRotation", train.transform.rotation);
        Set(train, "_gridTrail", new List<Vector3> { firstJunction - incoming, firstJunction - incoming * 4f });
        Set(train, "_headPathD", 3.8f); Set(train, "_lastCommittedHeadD", 3.8f);
        Set(train, "currentDirection", incoming); Set(train, "targetPosition", firstJunction);
        Set(train, "isMoving", true); Set(train, "_hasCommittedIncomingRoute", true);
        Set(train, "_isBranchCommitted", true); Set(train, "_committedTargetPosition", firstJunction);
        Set(train, "_committedNextDirection", outgoing);
        Set(train, "bufferedDirection", outgoing); Set(train, "hasBufferedInput", true);

        Assert.That(train.SubmitTestCommand(nextChoice).status, Is.EqualTo(CommandReceiptStatus.Buffered));
        Assert.That(train.SubmitTestCommand(-outgoing).status, Is.EqualTo(CommandReceiptStatus.Rejected_Opposite));
        Assert.That((Vector3)Get(train, "bufferedDirection"), Is.EqualTo(nextChoice), "Rejected reverse must preserve the queued next choice.");
        Assert.That((Vector3)Get(train, "_committedNextDirection"), Is.EqualTo(outgoing));

        // Exercise the real arrival state machine at both consecutive junctions.
        train.transform.position = firstJunction;
        ((List<Vector3>)Get(train, "_gridTrail")).Insert(0, firstJunction);
        Set(train, "_headPathD", 4f);
        Call(train, "OnArriveAtGridPoint");
        Assert.That(train.CurrentDirection, Is.EqualTo(outgoing));
        Assert.That((bool)Get(train, "hasBufferedInput"), Is.True);
        Vector3 secondJunction = (Vector3)Get(train, "targetPosition");
        train.transform.position = secondJunction;
        ((List<Vector3>)Get(train, "_gridTrail")).Insert(0, secondJunction);
        Set(train, "_headPathD", 5f);
        Call(train, "OnArriveAtGridPoint");
        Assert.That(train.CurrentDirection, Is.EqualTo(nextChoice));
        Assert.That((bool)Get(train, "hasBufferedInput"), Is.False);
        Assert.That(train.IsMoving, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ArrivalWithoutChoicePublishesWaitingAndResumes(bool staleCommitment)
    {
        var train = CreateTrain(out _);
        Set(train, "isMoving", true);
        Set(train, "hasBufferedInput", false);
        train.currentOutcome = TrainSimulationOutcome.Running;
        Set(train, "_isBranchCommitted", staleCommitment);
        Set(train, "_committedTargetPosition", Vector3.forward * 9f);
        Set(train, "_committedNextDirection", Vector3.forward);
        Vector3 before = train.transform.position;
        Call(train, "OnArriveAtGridPoint");
        Assert.That(train.IsMoving, Is.False);
        Assert.That(train.currentOutcome, Is.EqualTo(TrainSimulationOutcome.WaitingForDirection));
        Assert.That(train.transform.position, Is.EqualTo(before));
        Assert.That(train.SubmitTestCommand(Vector3.forward).status, Is.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint));
        Assert.That(train.IsMoving, Is.True);
        Assert.That(train.currentOutcome, Is.EqualTo(TrainSimulationOutcome.Running));
    }

    [TestCase(-1)]
    [TestCase(1)]
    public void ArrivalPruningKeepsIncomingLegOfOccupiedFillet(int turn)
    {
        var train = CreateTrain(out Transform tail);
        float y = train.pathTrainY;
        Vector3 head = new Vector3(15f * turn, y, 0);
        train.transform.SetPositionAndRotation(head, Quaternion.LookRotation(Vector3.right * turn));
        Set(train, "_headVisualPosition", head);
        Set(train, "_headVisualRotation", train.transform.rotation);
        Set(train, "_gridTrail", new List<Vector3> {
            head, new Vector3(0,y,0), new Vector3(0,y,-3), new Vector3(0,y,-26) });
        Set(train, "targetPosition", head);
        Set(train, "currentDirection", Vector3.right * turn);
        Set(train, "_headPathD", 41f); Set(train, "_lastCommittedHeadD", 41f);
        Set(train, "_cornerTrims", new Dictionary<int,float> { {2,.42f} });
        Set(train, "_pathKeyValid", false);
        ((List<Transform>)Get(train, "_bodySegments")).Add(tail);
        const float tailD = 26.027853f;
        ((Dictionary<Transform,float>)Get(train, "_wagonCurrentDistances"))[tail] = tailD;
        Call(train, "UpdatePathSegments");
        PlaceAtStoredD(train, tail, tailD);
        Vector3 previousPosition = tail.position;
        Quaternion previousRotation = tail.rotation;

        Call(train, "OnArriveAtGridPoint");
        Call(train, "UpdatePathSegments");
        Assert.That((float)Get(train, "_routeOriginD"), Is.EqualTo(23f).Within(.00001f));
        Assert.That(train._pointsDropped, Is.EqualTo(1), "Pruning still removes the unoccupied older prefix.");
        var path = (List<TrackGeometry.PathSegment>)Get(train, "_currentPathSegments");
        PhysicalPose(train, path, (float)Call(train, "RouteDToS", tailD), out Vector3 rebuiltPosition, out Quaternion rebuiltRotation);
        Assert.That(Vector3.Distance(rebuiltPosition, previousPosition), Is.LessThan(.00001f));
        Assert.That(Quaternion.Angle(previousRotation, rebuiltRotation), Is.LessThan(.005f),
            "A fixed member D must retain its physical pose across actual arrival/pruning.");
        Assert.That(((Dictionary<Transform,float>)Get(train, "_wagonCurrentDistances"))[tail], Is.EqualTo(tailD));
    }

    [TestCase(-1,false)]
    [TestCase(1,false)]
    [TestCase(-1,true)]
    [TestCase(1,true)]
    public void InitialJunctionTurnUsesCertifiedRouteAndProgressesWithHiddenConsist(int turn, bool hidden)
    {
        var train=CreateInitialJunction(hidden,out Transform body);
        Quaternion before=(Quaternion)Get(train,"_headVisualRotation");
        CommandReceipt receipt=train.SubmitTestCommand(Vector3.right*turn);
        Assert.That(receipt.status,Is.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint),receipt.reason);
        Assert.That(Quaternion.Angle(before,(Quaternion)Get(train,"_headVisualRotation")),Is.Zero.Within(.0001f),"Input cannot snap the committed chassis.");
        float previousD=0f;
        for(int frame=0;frame<360 && Mathf.Abs(train.transform.position.x)<.999f;frame++) {
            float dt=1f/60f;
            SimulationClock.simulatedFrameCount++;
            SimulationClock.simulatedDeltaTime=dt;
            Quaternion old=(Quaternion)Get(train,"_headVisualRotation");
            train.TickMovementPhases(dt);
            Quaternion current=(Quaternion)Get(train,"_headVisualRotation");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(old.eulerAngles.y,current.eulerAngles.y)),Is.LessThanOrEqualTo(1140f*dt+.001f));
            float d=(float)Get(train,"_headPathD");
            Assert.That(d,Is.GreaterThanOrEqualTo(previousD-.00001f)); previousD=d;
            Assert.That(train.currentOutcome,Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked));
        }
        Assert.That(train.transform.position.x*turn,Is.GreaterThan(.99f));
        Assert.That((float)Get(train,"_headPathD"),Is.GreaterThan(.99f));
        var path=(List<TrackGeometry.PathSegment>)Get(train,"_committedVisualPath");
        Assert.That(path.Exists(segment=>segment.isBezier),Is.True,"Committed route retains the initial occurrence for following members.");
    }

    [Test]
    public void OccupiedInitialTurnRejectsWithoutPublishingPoseOrRecord()
    {
        var train=CreateInitialJunction(false,out Transform body);
        body.position=new Vector3(.75f,train.pathTrainY,0);
        ((List<Transform>)Get(train,"_bodySegments")).Add(body);
        ((Dictionary<Transform,float>)Get(train,"_wagonCurrentDistances"))[body]=-.75f;
        Quaternion rotation=(Quaternion)Get(train,"_headVisualRotation");
        object record=Get(train,"activeMoveRecord");
        var receipt=train.SubmitTestCommand(Vector3.left);
        Assert.That(receipt.status,Is.EqualTo(CommandReceiptStatus.Buffered));
        Assert.That((Quaternion)Get(train,"_headVisualRotation"),Is.EqualTo(rotation));
        Assert.That(Get(train,"activeMoveRecord"),Is.SameAs(record));
        Assert.That((float)Get(train,"_headPathD"),Is.Zero);
        Vector2 pad=Vector2.one*train.couplingClearance;
        Assert.That((bool)Call(train,"CheckOBBIntersection",train.transform.position,rotation,new Vector2(.36f,.3924f)+pad,
            body.position,body.rotation,new Vector2(.330623686f,.309775621f)+pad),Is.False);
    }

    [TestCase(.48f,.1f,CommandReceiptStatus.Consumed_AtWaypoint)]
    [TestCase(.58f,.33f,CommandReceiptStatus.Buffered)]
    public void InputOccupancyUsesFootprintsInsteadOfCellRadius(float lateral, float extent, CommandReceiptStatus expected)
    {
        var train=CreateInitialJunction(false,out Transform body);
        body.position=new Vector3(1,train.pathTrainY,lateral);
        ((List<Transform>)Get(train,"_bodySegments")).Add(body);
        ((Dictionary<Transform,float>)Get(train,"_wagonCurrentDistances"))[body]=-.75f;
        IDictionary footprints=(IDictionary)Get(train,"_footprints");
        footprints[body]=Bounds(new Vector2(extent,extent),Vector3.zero);
        if(extent<.2f) footprints[train.transform]=Bounds(new Vector2(.1f,.1f),Vector3.zero);
        Assert.That(train.SubmitTestCommand(Vector3.right).status,Is.EqualTo(expected));
    }

    [Test]
    public void InitialChoiceCanChangeBeforeDisplacementEvenWithAnOpenRecord()
    {
        var train=CreateInitialJunction(false,out _);
        Assert.That(train.SubmitTestCommand(Vector3.left).status,Is.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint));
        Assert.That(Get(train,"activeMoveRecord"),Is.Not.Null);
        Assert.That(train.SubmitTestCommand(Vector3.right).status,Is.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint));
        Assert.That(train.CurrentDirection,Is.EqualTo(Vector3.right));
        Assert.That((float)Get(train,"_headPathD"),Is.Zero);
    }

    [Test]
    public void DifferentHeightIsNotAPlanarInputBlocker()
    {
        var train=CreateInitialJunction(false,out Transform body);
        body.position=new Vector3(1,train.pathTrainY+.39f,0);
        ((List<Transform>)Get(train,"_bodySegments")).Add(body);
        ((Dictionary<Transform,float>)Get(train,"_wagonCurrentDistances"))[body]=-.75f;
        Assert.That(train.SubmitTestCommand(Vector3.right).status,Is.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void InitialCurvePlaybackAndUndoRestoreTheOriginalRoute(bool pruneLivePrefix)
    {
        var train=CreateInitialJunction(false,out _);
        train.SubmitTestCommand(Vector3.left);
        float endX=pruneLivePrefix?-2.1f:-.9f;
        for(int i=0;i<600&&train.transform.position.x>endX;i++) {
            SimulationClock.simulatedFrameCount++;
            SimulationClock.simulatedDeltaTime=1f/60f;
            train.TickMovementPhases(1f/60f);
        }
        object record=Get(train,"activeMoveRecord");
        Assert.That(record,Is.Not.Null);
        Type type=record.GetType();
        Assert.That((bool)type.GetField("hasInitialTurnCurve").GetValue(record),Is.False,"The move began before an initial curve was chosen.");
        Assert.That((bool)type.GetField("playbackHasInitialTurnCurve").GetValue(record),Is.True);
        var playback=(TrackGeometry.PathSegment)type.GetField("playbackInitialTurnCurve").GetValue(record);
        Assert.That(playback.bezierLUT,Is.Not.Null);
        if(pruneLivePrefix) {
            Assert.That(train.transform.position.x,Is.LessThan(-2f));
            float beforeD=(float)Get(train,"_headPathD");
            Set(train,"_routeOriginD",1f); Set(train,"_pointsDropped",1);
            Set(train,"_gridTrail",new List<Vector3>{new Vector3(-2,train.pathTrainY,0),new Vector3(-1,train.pathTrainY,0)});
            Set(train,"_pathKeyValid",false);
            Call(train,"UpdatePathSegments");
            Assert.That((bool)Get(train,"_hasInitialTurnCurve"),Is.False,"The live route no longer owns the initial occurrence.");
            Assert.That((float)Get(train,"_headPathD"),Is.EqualTo(beforeD).Within(.00001f));
            object[] slideArgs={1f/60f,false,false};
            Assert.That((bool)Call(train,"SlideWagons",slideArgs),Is.True);
            Assert.That((bool)type.GetField("playbackHasInitialTurnCurve").GetValue(record),Is.True,"Pruning must not discard the Undo record's committed playback geometry.");
            Assert.That(((TrackGeometry.PathSegment)type.GetField("playbackInitialTurnCurve").GetValue(record)).bezierLUT,Is.SameAs(playback.bezierLUT));
        }
        Call(train,"FinalizeActiveMove");
        var routine=(IEnumerator)Call(train,"UndoLastMoveRoutine",record,(Action)(()=>{}));
        int frames=0;
        while(routine.MoveNext()&&frames++<300) SimulationClock.simulatedFrameCount++;
        Assert.That(frames,Is.LessThan(300));
        Assert.That(train.transform.position,Is.EqualTo(new Vector3(0,train.pathTrainY,0)));
        Assert.That((float)Get(train,"_headPathD"),Is.Zero.Within(.00001f));
        Assert.That((bool)Get(train,"_hasInitialTurnCurve"),Is.False);
        Assert.That((bool)Get(train,"_hasCommittedIncomingRoute"),Is.False);
        Assert.That(train.SubmitTestCommand(Vector3.right).status,Is.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint));
    }

    [Test]
    public void InitialReverseIsNotEnabledByVisualFacingOrAnOpenRecord()
    {
        var train=CreateInitialJunction(false,out _);
        Assert.That(train.SubmitTestCommand(Vector3.back).status,Is.EqualTo(CommandReceiptStatus.Buffered));
        Assert.That((float)Get(train,"_headPathD"),Is.Zero);
    }

    [Test]
    public void PickupSlotReservesLateTurnClearanceAndTrainCanContinue()
    {
        var train = CreateTrain(out Transform wagon);
        object[] spawnArgs = { wagon, null };
        float d = (float)Call(train, "GetSpawnDistanceForNewWagon", spawnArgs);
        Assert.That(float.IsNaN(d), Is.False, (string)spawnArgs[1]);
        // Certify the returned stored address, not an arbitrary large gap that
        // would also pass an over-reserving baseline.
        Assert.That((bool)Call(train, "IsForecastSlotSafeD", d,
            new Vector2(.36f, .3924f), Bounds(new Vector2(.330623686f, .309775621f), Vector3.zero)), Is.True);
        Set(train, "_gridTrail", new List<Vector3> { Vector3.zero, Vector3.back * 3f });
        Set(train, "_pathKeyValid", false);
        Set(train, "_headPathD", 3f);
        train.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(Vector3.forward));
        Set(train, "_headVisualPosition", Vector3.zero);
        Set(train, "_headVisualRotation", train.transform.rotation);
        Call(train, "UpdatePathSegments");
        ((List<Transform>)Get(train, "_bodySegments")).Add(wagon);
        ((Dictionary<Transform, float>)Get(train, "_wagonCurrentDistances"))[wagon] = d;
        object[] evaluate = { d, null, null };
        Call(train, "EvaluateRouteD", evaluate);
        wagon.position = (Vector3)evaluate[1];
        wagon.rotation = Quaternion.LookRotation((Vector3)evaluate[2]);
        train.transform.rotation = Quaternion.LookRotation(Vector3.forward);
        Set(train, "_headVisualRotation", train.transform.rotation);
        Set(train, "currentDirection", Vector3.forward);
        Set(train, "targetPosition", Vector3.forward);
        Set(train, "isMoving", true);
        train.currentOutcome = TrainSimulationOutcome.Running;
        for (int i = 0; i < 120 && train.transform.position.z < .99f; i++)
        {
            SimulationClock.simulatedFrameCount++;
            train.TickMovementPhases(.016f);
        }
        Assert.That(train.transform.position.z, Is.GreaterThan(.99f));
        Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked));
        Assert.That(((Dictionary<Transform, float>)Get(train, "_wagonCurrentDistances"))[wagon], Is.GreaterThanOrEqualTo(d));
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    [TestCase(0)]
    public void PickupSlotAtRouteHeightStillSurvivesActualLateTurn(int hz)
    {
        var train = CreateTrain(out Transform wagon);
        float y = train.pathTrainY;
        train.transform.SetPositionAndRotation(new Vector3(0,y,0), Quaternion.LookRotation(Vector3.right));
        Set(train, "_gridTrail", new List<Vector3> { new Vector3(0,y,0), new Vector3(-3,y,0) });
        Set(train, "_headVisualPosition", train.transform.position);
        Set(train, "_headVisualRotation", train.transform.rotation);
        Set(train, "targetPosition", train.transform.position);
        Set(train, "_pathKeyValid", false);
        Call(train, "UpdatePathSegments");
        object[] spawnArgs = { wagon, null };
        float initialD = (float)Call(train, "GetSpawnDistanceForNewWagon", spawnArgs);
        Assert.That(float.IsNaN(initialD), Is.False, (string)spawnArgs[1]);
        ((List<Transform>)Get(train, "_bodySegments")).Add(wagon);
        var cursors = (Dictionary<Transform,float>)Get(train, "_wagonCurrentDistances");
        cursors[wagon] = initialD;
        PlaceAtStoredD(train, wagon, initialD);
        Set(train, "targetPosition", new Vector3(1,y,0));
        Set(train, "_hasCommittedIncomingRoute", true);
        Set(train, "isMoving", true);
        Set(train, "_consistSpeed", train.speed);
        train.currentOutcome = TrainSimulationOutcome.Running;
        float[] variable = { 1f/120f, 1f/60f, 1f/30f, .011f, .024f, .005f };
        bool sent = false, queuedContinuation = false, sawLateCurve = false, tailClear = false;
        float previousD = initialD;
        for (int frame=0; frame<1800 && !tailClear; frame++)
        {
            if (!sent && train.transform.position.x >= .98f)
            {
                var receipt = train.SubmitTestCommand(Vector3.forward);
                Assert.That(receipt.status, Is.EqualTo(CommandReceiptStatus.Buffered)
                    .Or.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint));
                sent = true;
            }
            if (sent && !queuedContinuation && train.CurrentDirection == Vector3.forward && train.transform.position.z > 0f)
            {
                train.SubmitTestCommand(Vector3.forward);
                queuedContinuation = true;
            }
            float dt = hz == 0 ? variable[frame % variable.Length] : 1f/hz;
            SimulationClock.simulatedFrameCount++;
            SimulationClock.simulatedDeltaTime = dt;
            train.TickMovementPhases(dt);
            foreach (float trim in ((Dictionary<int,float>)Get(train, "_cornerTrims")).Values)
                sawLateCurve |= trim < -.5f;
            Assert.That(cursors[wagon], Is.GreaterThanOrEqualTo(previousD-.00001f));
            previousD = cursors[wagon];
            Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked));
            Assert.That(wagon.position.y, Is.EqualTo(y).Within(.0001f));
            tailClear = wagon.position.z > .5f;
        }
        Assert.That(sent, Is.True, "The late input must actually be submitted.");
        Assert.That(queuedContinuation, Is.True);
        Assert.That(sawLateCurve, Is.True, "Do not turn this pickup regression into a straight continuation.");
        Assert.That(tailClear, Is.True, "The picked-up wagon must clear the selected corner, not just the head.");
        Assert.That(train.transform.position.z, Is.GreaterThan(.5f));
        Assert.That(cursors[wagon], Is.GreaterThan(initialD));
    }

    [TestCase(false, true)]
    [TestCase(true, true)]
    [TestCase(false, false)]
    [TestCase(true, false)]
    public void WagonMomentumFloorSurvivesSubstepsOnlyWhileHeadAdvances(bool sameTick, bool headAdvances)
    {
        var train = CreateTrain(out Transform wagon);
        Call(train, "UpdatePathSegments");
        object[] spawn = { wagon, null };
        float startD = (float)Call(train, "GetSpawnDistanceForNewWagon", spawn);
        Assert.That(float.IsNaN(startD), Is.False, (string)spawn[1]);
        ((List<Transform>)Get(train, "_bodySegments")).Add(wagon);
        var cursors = (Dictionary<Transform, float>)Get(train, "_wagonCurrentDistances");
        cursors[wagon] = startD;
        PlaceAtStoredD(train, wagon, startD);

        const float dt = .016f;
        const float previousVelocity = 8f * .65f;
        Set(train, "_consistSpeed", 8f);
        Set(train, "_motionTickId", 2);
        Set(train, "_lastCommittedHeadD", 3f - (headAdvances ? .001f : 0f));
        var velocities = (Dictionary<Transform, float>)Get(train, "_wagonLastVelocity");
        velocities[wagon] = previousVelocity;
        ((Dictionary<Transform, float>)Get(train, "_wagonLastDt"))[wagon] = dt;
        ((Dictionary<Transform, int>)Get(train, "_wagonLastVelocityFrame"))[wagon] = sameTick ? 2 : 1;

        object[] slide = { dt, false, false };
        Assert.That((bool)Call(train, "SlideWagons", slide), Is.True);
        float ds = (float)Call(train, "RouteDToS", cursors[wagon]) - (float)Call(train, "RouteDToS", startD);
        Assert.That(ds / dt, Is.LessThan(previousVelocity), "The prepared slot must constrain actual movement.");
        float stepVelocity = headAdvances ? previousVelocity : ds / dt;
        float expected = sameTick ? (previousVelocity + stepVelocity) * .5f : stepVelocity;
        Assert.That(velocities[wagon], Is.EqualTo(expected).Within(.0001f));
    }

    [TestCase(.008333333f)]
    [TestCase(.016f)]
    [TestCase(.033333333f)]
    public void FollowerPacingFloorCannotOverrideTargetBrakingCeiling(float dt)
    {
        var train = CreateTrain(out _);
        Set(train, "_currentPathSegments", new List<TrackGeometry.PathSegment>());
        Set(train, "_evalFollowerPrevV", 10f);
        Set(train, "_evalFollowerPrevDt", dt);
        Set(train, "_evalFollowerTargetSpeed", 2f);
        Set(train, "_consistSpeed", 8f);
        float aDt = train.speed * 6f * dt;
        float targetCap = 2f + Mathf.Sqrt(2f*train.speed*6f*.5f+aDt*aDt)-aDt;
        float budget = (float)Call(train, "FollowerAdvanceBudget", dt, 0f, .5f, 12f*dt);
        Assert.That(budget, Is.LessThanOrEqualTo(targetCap*dt+.000001f),
            "The pacing floor is a preference, not permission to exceed a braking ceiling.");
    }

    [Test]
    public void FollowerPacingFloorCannotAdvancePastPreparedSlot()
    {
        var train = CreateTrain(out _);
        Set(train, "_currentPathSegments", new List<TrackGeometry.PathSegment>());
        Set(train, "_evalFollowerPrevV", 3f);
        Set(train, "_evalFollowerPrevDt", .016f);
        Set(train, "_evalFollowerTargetSpeed", 2f);
        Set(train, "_consistSpeed", 2.5f);
        float budget = (float)Call(train, "FollowerAdvanceBudget", .016f, 0f, .001f, .04f);
        Assert.That(budget, Is.InRange(0f, .001001f), "The later safe-pose search must not be used as an abrupt target-speed clamp.");
    }

    [TestCase(0.048f)]
    [TestCase(0.049f)]
    [TestCase(0.049999f)]
    [TestCase(0.05f)]
    [TestCase(0.050001f)]
    [TestCase(0.051f)]
    [TestCase(0.052f)]
    public void FollowerAdvanceBudget_BoundaryAtThreshold_NeverExceedsBrakingCeiling(float distance)
    {
        var train = CreateTrain(out _);
        float dt = 1f / 120f;
        Set(train, "_currentPathSegments", new List<TrackGeometry.PathSegment>());
        Set(train, "_evalFollowerPrevV", 8f);
        Set(train, "_evalFollowerPrevDt", dt);
        Set(train, "_evalFollowerTargetSpeed", 2f);
        Set(train, "_consistSpeed", 8f);
        float aDt = 48f * dt;
        float ceiling = (2f + Mathf.Sqrt(96f * distance + aDt * aDt) - aDt) * dt;
        float budget = (float)Call(train, "FollowerAdvanceBudget", dt, 0f, distance, 8f * dt);
        Assert.That(float.IsNaN(budget), Is.False);
        Assert.That(budget, Is.GreaterThanOrEqualTo(0f));
        Assert.That(budget, Is.LessThanOrEqualTo(distance + 0.000001f));
        Assert.That(budget, Is.LessThanOrEqualTo(ceiling + 0.000001f),
            "Budget must never exceed kinematic braking ceiling regardless of distance boundary.");
    }

    [Test]
    public void FollowerAdvanceBudget_BoundaryMonotonicity_NeverDropsAcrossThreshold()
    {
        var train = CreateTrain(out _);
        float dt = 1f / 120f;
        Set(train, "_currentPathSegments", new List<TrackGeometry.PathSegment>());
        Set(train, "_evalFollowerPrevV", 8f);
        Set(train, "_evalFollowerPrevDt", dt);
        Set(train, "_evalFollowerTargetSpeed", 2f);
        Set(train, "_consistSpeed", 8f);
        float prevBudget = -1f;
        for (float d = 0.045f; d <= 0.055f; d += 0.0005f)
        {
            float budget = (float)Call(train, "FollowerAdvanceBudget", dt, 0f, d, 8f * dt);
            if (prevBudget >= 0f)
            {
                Assert.That(budget, Is.GreaterThanOrEqualTo(prevBudget - 0.00001f),
                    $"Budget must be monotonically non-decreasing around threshold; dropped from {prevBudget} to {budget} at d={d}");
            }
            prevBudget = budget;
        }
    }

    [Test]
    public void FollowerAdvanceBudget_DeterministicSeededSweep_SatisfiesAllCeilings()
    {
        var train = CreateTrain(out _);
        Set(train, "_currentPathSegments", new List<TrackGeometry.PathSegment>());
        var rng = new System.Random(20261016);
        for (int i = 0; i < 200; i++)
        {
            float dt = 0.0001f + (float)rng.NextDouble() * 0.0499f;
            float d = (float)rng.NextDouble() * 3.0f;
            float trainSpd = 3f + (float)rng.NextDouble() * 7f;
            train.speed = trainSpd;
            Set(train, "_consistSpeed", (float)rng.NextDouble() * 10f);
            bool validHistory = rng.NextDouble() > 0.15;
            float prevV = validHistory ? (float)rng.NextDouble() * 12f : -1f;
            float prevDt = validHistory ? (0.001f + (float)rng.NextDouble() * 0.033f) : -1f;
            Set(train, "_evalFollowerPrevV", prevV);
            Set(train, "_evalFollowerPrevDt", prevDt);
            bool validTgt = rng.NextDouble() > 0.2;
            float tgtSpd = validTgt ? (float)rng.NextDouble() * 10f : -1f;
            Set(train, "_evalFollowerTargetSpeed", tgtSpd);
            float leadAdv = (float)rng.NextDouble() * (trainSpd + 2.5f) * dt;

            float actual = (float)Call(train, "FollowerAdvanceBudget", dt, 0f, d, leadAdv);

            float aMax = trainSpd * 6f;
            float effTgt = tgtSpd >= 0f ? tgtSpd : (dt > 0f ? leadAdv / dt : trainSpd);
            float aDt = aMax * dt;
            float vCap = effTgt + Mathf.Sqrt(2f * aMax * d + aDt * aDt) - aDt;
            float brakeCeiling = vCap * dt;

            Assert.That(float.IsNaN(actual), Is.False);
            Assert.That(actual, Is.GreaterThanOrEqualTo(0f));
            Assert.That(actual, Is.LessThanOrEqualTo(d + 0.00001f));
            Assert.That(actual, Is.LessThanOrEqualTo(brakeCeiling + 0.00001f));
            if (prevV >= 0f && dt > 0.0001f)
            {
                float interval = (prevDt > 0.001f) ? 0.5f * (prevDt + dt) : dt;
                float vRamped = prevV + aMax * interval;
                Assert.That(actual, Is.LessThanOrEqualTo(vRamped * dt + 0.00001f));
            }
        }
    }

    [Test]
    public void TargetBehindCurrentNeverRefinesBehindCommittedCursor()
    {
        var train = CreateTrain(out Transform wagon);
        Call(train, "UpdatePathSegments");
        const float current = 2.24782419f;
        object[] args = { current, current - .5f, Vector3.right * .1f, train.transform.rotation,
            new Vector2(.36f, .3924f), new Vector2(.330623686f, .309775621f),
            Bounds(new Vector2(.330623686f, .309775621f), Vector3.zero), 0f };
        Assert.That((bool)Call(train, "TryFindSafeFollowerD", args), Is.True);
        Assert.That((float)args[7], Is.GreaterThanOrEqualTo(current));
    }

    [TestCase(.1f, 2.90475321f)]
    [TestCase(.42f, 2.95829988f)]
    public void LateBezierPreparedSlotProtectsIntermediateSweep(float radius, float headS)
    {
        var train = CreateTrain(out Transform wagon);
        Set(train, "gridNavigator", null);
        var path = TrackGeometry.BuildPath(new List<Vector3> {
            Vector3.zero, Vector3.right*3, new Vector3(3,0,3) }, radius, 3f, new Dictionary<int,float>());
        Set(train,"_currentPathSegments",path);
        var headExtents = new Vector2(.330579243f,.392524462f);
        var bodyExtents = new Vector2(.330624007f,.309775517f);
        IDictionary footprints = (IDictionary)Get(train,"_footprints");
        footprints[train.transform] = Bounds(headExtents,Vector3.zero);
        footprints[wagon] = Bounds(bodyExtents,Vector3.zero);
        PhysicalPose(train,path,headS,out Vector3 head,out Quaternion headRotation);
        object[] forecast = {headS,head,headRotation,train.transform,wagon,true,false};
        float target = (float)Call(train,"AnticipatedTarget",forecast);
        Assert.That((bool)forecast[6],Is.True);
        PhysicalPose(train,path,target,out Vector3 body,out Quaternion bodyRotation);
        Vector2 pad = Vector2.one * train.couplingClearance;
        for(int i=0;i<=1024;i++)
        {
            PhysicalPose(train,path,headS+.75f*i/1024f,out head,out headRotation);
            Assert.That((bool)Call(train,"CheckOBBIntersection",head,headRotation,headExtents+pad,
                body,bodyRotation,bodyExtents+pad),Is.False,"Intermediate sweep sample "+i);
        }
    }

    [TestCase(3.4f)]
    [TestCase(3.8837619f)]
    public void FoldedRoutePickupDoesNotSilentlyUseCurrentOnlyFallback(float startX)
    {
        var train = CreateTrain(out Transform wagon);
        train.cornerRadiusRatio = .1f;
        float y = train.pathTrainY;
        train.transform.position = new Vector3(startX, y, 1);
        Set(train, "_gridTrail", new List<Vector3> {
            new Vector3(3,y,1), new Vector3(3,y,0), new Vector3(0,y,0) });
        Set(train, "currentDirection", Vector3.right);
        Set(train, "targetPosition", new Vector3(4,y,1));
        Set(train, "bufferedDirection", Vector3.back);
        Set(train, "hasBufferedInput", true);
        Set(train, "_headPathD", 4f + startX - 3f);
        Set(train, "_headVisualPosition", train.transform.position);
        Set(train, "_headVisualRotation", Quaternion.LookRotation(Vector3.right));
        Set(train, "_pathKeyValid", false);
        Set(train, "_consistSpeed", 8f);
        Set(train, "_cornerTrims", new Dictionary<int,float> { {1,.1f}, {2,.1f}, {3,.1f}, {4,.1f} });
        IDictionary footprints = (IDictionary)Get(train, "_footprints");
        var headExtents = new Vector2(.330579243f,.392524462f);
        var bodyExtents = new Vector2(.330624007f,.309775517f);
        footprints[train.transform] = Bounds(headExtents,Vector3.zero);
        footprints[wagon] = Bounds(bodyExtents,Vector3.zero);
        Call(train, "UpdatePathSegments");
        Set(train, "_lastCommittedHeadD", Get(train,"_headPathD"));
        object[] spawn = { wagon, null };
        float d = (float)Call(train,"GetSpawnDistanceForNewWagon",spawn);
        Assert.That(float.IsNaN(d), Is.False, (string)spawn[1]);
        Assert.That((bool)Call(train,"IsForecastSlotSafeD",d,headExtents,Bounds(bodyExtents,Vector3.zero)), Is.True);
        ((List<Transform>)Get(train,"_bodySegments")).Add(wagon);
        ((Dictionary<Transform,float>)Get(train,"_wagonCurrentDistances"))[wagon] = d;
        PlaceAtStoredD(train, wagon, d);
        Set(train,"isMoving",true);
        train.currentOutcome = TrainSimulationOutcome.Running;
        for (int i=0; i<180 && train.transform.position.z>.7f; i++)
        {
            SimulationClock.simulatedFrameCount++;
            train.TickMovementPhases(.016f);
        }
        Assert.That(train.transform.position.z, Is.LessThanOrEqualTo(.7f));
        Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked));
        Assert.That(((Dictionary<Transform,float>)Get(train,"_wagonCurrentDistances"))[wagon], Is.GreaterThanOrEqualTo(d));
    }

    [Test]
    public void GapResponseTracksLeaderAndClosesExcessWithoutCapBurst()
    {
        var train = CreateTrain(out _);
        float advance = (float)Call(train, "FollowerAdvanceBudget", .0075f, 1f, 1.74f, .06f);
        Assert.That(advance, Is.GreaterThan(.06f).And.LessThan(.1125f));
        Assert.That((float)Call(train, "FollowerAdvanceBudget", .0075f, 1f, 1.06f, .06f), Is.EqualTo(.06f).Within(.00001f));
        Assert.That((float)Call(train, "FollowerAdvanceBudget", 0f, 1f, 2f, 0f), Is.Zero);
    }

    [Test]
    public void RejectedStationDeliveryResumesCommittedBranchAndKeepsLaterInput()
    {
        var train = CreateTrain(out Transform wagon);
        wagon.gameObject.AddComponent<Wagon3D>().mineralType = MineralType.Gold;
        ((List<Transform>)Get(train, "_bodySegments")).Add(wagon);
        var boat = NewObject("Full receiver").AddComponent<Boat3D>();
        Set(boat, "currentLoad", boat.maxCapacity);
        var queue = NewObject("Queue").AddComponent<BoatQueue3D>();
        queue.boatPrefab = boat.gameObject;
        Set(queue, "_queue", new List<Boat3D> { boat });
        var station = NewObject("Station").AddComponent<UnloadStation3D>();
        station.boatQueue = queue;
        Set(train, "currentStation", station);
        Set(train, "isUnloading", true);
        Set(train, "unloadTimer", .5f);
        Set(train, "_isBranchCommitted", true);
        Set(train, "_committedTargetPosition", Vector3.zero);
        Set(train, "_committedNextDirection", Vector3.right);
        Set(train, "bufferedDirection", Vector3.forward);
        Set(train, "hasBufferedInput", true);
        Call(train, "HandleUnloading");
        Assert.That(train.IsUnloading, Is.False);
        Assert.That(train.IsMoving, Is.True);
        Assert.That(train.CurrentDirection, Is.EqualTo(Vector3.right));
        Assert.That((bool)Get(train, "hasBufferedInput"), Is.True);
        Assert.That((Vector3)Get(train, "bufferedDirection"), Is.EqualTo(Vector3.forward));
        Assert.That(train.WagonCount, Is.EqualTo(1), "Rejected cargo must be retained.");
    }

    [Test]
    public void LateTurnInsideFilletZoneTransitionsToLateBezierAndDoesNotStall()
    {
        var train = CreateTrain(out Transform wagon);
        float y = train.pathTrainY;
        train.cornerRadiusRatio = 0.42f;
        train.transform.position = new Vector3(0f, y, 0.98024175f);
        train.transform.rotation = Quaternion.LookRotation(Vector3.forward);
        Set(train, "_gridTrail", new List<Vector3> { new Vector3(0f, y, 0f), new Vector3(0f, y, -3f) });
        Set(train, "currentDirection", Vector3.forward);
        Set(train, "targetPosition", new Vector3(0f, y, 1f));
        Set(train, "bufferedDirection", Vector3.left);
        Set(train, "hasBufferedInput", true);
        Set(train, "_headPathD", 3f + 0.98024175f);
        Set(train, "_lastCommittedHeadD", 3f + 0.98024175f);
        Set(train, "_headVisualPosition", train.transform.position);
        Set(train, "_headVisualRotation", train.transform.rotation);
        Set(train, "_pathKeyValid", false);
        Set(train, "_consistSpeed", 6.8f);

        IDictionary footprints = (IDictionary)Get(train, "_footprints");
        var headExtents = new Vector2(0.359999955f, 0.392524451f);
        var bodyExtents = new Vector2(0.330624104f, 0.309775591f);
        footprints[train.transform] = Bounds(headExtents, new Vector3(5.96046448E-08f, 0f, 0f));
        footprints[wagon] = Bounds(bodyExtents, Vector3.zero);

        Call(train, "UpdatePathSegments");
        var pendingTrims = (Dictionary<int, float>)Get(train, "_pendingCornerTrims");
        Assert.That(pendingTrims.ContainsKey(2), Is.True);
        Assert.That(pendingTrims[2], Is.LessThan(-0.5f), "Late turn inside fillet zone must transition to Late Bezier");

        object[] spawnArgs = { wagon, null };
        float wagonD = (float)Call(train, "GetSpawnDistanceForNewWagon", spawnArgs);
        Assert.That(float.IsNaN(wagonD), Is.False, (string)spawnArgs[1]);
        Assert.That((bool)Call(train, "IsForecastSlotSafeD", wagonD, headExtents, Bounds(bodyExtents, Vector3.zero)), Is.True);

        ((List<Transform>)Get(train, "_bodySegments")).Add(wagon);
        ((Dictionary<Transform, float>)Get(train, "_wagonCurrentDistances"))[wagon] = wagonD;
        PlaceAtStoredD(train, wagon, wagonD);

        Set(train, "isMoving", true);
        train.currentOutcome = TrainSimulationOutcome.Running;

        for (int i = 0; i < 120 && train.transform.position.x > -0.95f; i++)
        {
            SimulationClock.simulatedFrameCount++;
            train.TickMovementPhases(0.016f);
        }

        Assert.That(train.transform.position.x, Is.LessThanOrEqualTo(-0.95f), "Train must advance around corner and reach next waypoint");
        Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked));
        Assert.That(((Dictionary<Transform, float>)Get(train, "_wagonCurrentDistances"))[wagon], Is.GreaterThanOrEqualTo(wagonD));
    }

    [Test]
    public void HeadSpeedFloorNeverExceedsNominalSpeed()
    {
        var train = CreateTrain(out _);
        train.speed = .1f;
        Set(train, "_consistSpeed", .1f);
        Set(train, "targetPosition", Vector3.right*.1f);
        Set(train, "isMoving", true);
        train.currentOutcome = TrainSimulationOutcome.Running;
        SimulationClock.simulatedFrameCount++;
        train.TickMovementPhases(.016f);
        float advance = (float)Get(train, "_headPathD") - 3f;
        Assert.That(advance, Is.GreaterThan(0f).And.LessThanOrEqualTo(.1f*.016f+.00001f));
    }

    [TestCase(.00002f)]
    [TestCase(.000002f)]
    [TestCase(.0000002f)]
    public void NarrowTangentConeIsNotRoundedToZero(float cross)
    {
        MethodInfo angle = typeof(TrainController3D).GetMethod("ForecastControlAngle", BindingFlags.Static | BindingFlags.NonPublic);
        float bound = (float)angle.Invoke(null, new object[] { new Vector3(cross,0,1), Vector3.forward });
        Assert.That(bound, Is.GreaterThan(0f));
        Assert.That(bound, Is.EqualTo(Mathf.Atan2(cross,1f)*Mathf.Rad2Deg).Within(.000001f));
    }

    [TestCase(-1, 0f)]
    [TestCase(1, 0f)]
    [TestCase(-1, 90f)]
    [TestCase(1, 180f)]
    [TestCase(-1, 270f)]
    public void SweepNeverCertifiesAnUnsafePhysicalMidpoint(int turn, float worldYaw)
    {
        var train = CreateTrain(out _);
        Quaternion world = Quaternion.AngleAxis(worldYaw, Vector3.up);
        var path = TrackGeometry.BuildPath(new List<Vector3> {
            Vector3.zero, world * new Vector3(0,0,3), world * new Vector3(3*turn,0,3)
        }, .42f, 3f);
        Set(train, "_currentPathSegments", path);
        TrackGeometry.PathSegment curve = path.Find(p => p.isBezier);
        MethodInfo parameter = typeof(TrainController3D).GetMethod("ForecastParameterAtS", BindingFlags.Static | BindingFlags.NonPublic);
        float mid = (float)parameter.Invoke(null, new object[] { curve, 3.471f });
        Vector2 padded = new Vector2(.330624104f,.309775591f) + Vector2.one*.025f;
        Vector3 follower = world * new Vector3(0,0,2.31099987f);
        PhysicalPose(train, path, 3.471f, out Vector3 leader, out Quaternion rotation);
        Assert.That((bool)Call(train, "CheckOBBIntersection", leader, rotation, padded,
            follower, world, padded), Is.True, "This pinned witness must remain physically unsafe.");
        object[] args = { curve, mid-.000001f, mid+.000001f, Vector3.zero, padded,
            follower, world, padded, 0, 512 };
        Assert.That((bool)Call(train, "IsForecastSweepSafe", args), Is.False,
            "A conservative interval cannot contain an unsafe physical midpoint.");
    }

    [TestCase(30, -1)]
    [TestCase(30, 1)]
    [TestCase(60, -1)]
    [TestCase(60, 1)]
    [TestCase(120, -1)]
    [TestCase(120, 1)]
    [TestCase(0, -1)]
    [TestCase(0, 1)]
    public void HeadAngularBudgetIsTimeBasedAndLateTurnStillProgresses(int hz, int turn)
    {
        var train = CreateTrain(out _);
        float y = train.pathTrainY;
        train.transform.position = new Vector3(0,y,1);
        train.transform.rotation = Quaternion.LookRotation(Vector3.right * turn);
        Set(train, "_gridTrail", new List<Vector3> { new Vector3(0,y,1), new Vector3(0,y,0), new Vector3(0,y,-3) });
        Set(train, "currentDirection", Vector3.right * turn);
        Set(train, "targetPosition", new Vector3(2*turn,y,1));
        Set(train, "_cornerTrims", new Dictionary<int,float> { {2,-1.42f} });
        Set(train, "_headPathD", 4f);
        Set(train, "_lastCommittedHeadD", 4f);
        Set(train, "_headVisualPosition", train.transform.position);
        Set(train, "_headVisualRotation", Quaternion.LookRotation(Vector3.forward));
        Set(train, "_consistSpeed", 8f);
        Set(train, "_pathKeyValid", false);
        Set(train, "isMoving", true);
        train.currentOutcome = TrainSimulationOutcome.Running;
        float[] variable = {1f/120f, 1f/60f, 1f/30f, .011f, .024f, .005f};
        float previousD = 4f;
        for(int frame=0; frame<600 && Mathf.Abs(train.transform.position.x)<1.5f; frame++)
        {
            float dt = hz == 0 ? variable[frame % variable.Length] : 1f/hz;
            Quaternion previous = (Quaternion)Get(train, "_headVisualRotation");
            SimulationClock.simulatedFrameCount++;
            SimulationClock.simulatedDeltaTime = dt;
            train.TickMovementPhases(dt);
            Quaternion committed = (Quaternion)Get(train, "_headVisualRotation");
            float yaw = Mathf.Abs(Mathf.DeltaAngle(previous.eulerAngles.y, committed.eulerAngles.y));
            Assert.That(yaw, Is.LessThanOrEqualTo(1150f*dt+.001f), "frame "+frame);
            float d = (float)Get(train, "_headPathD");
            Assert.That(d, Is.GreaterThanOrEqualTo(previousD-.00001f));
            previousD = d;
        }
        Assert.That(Mathf.Abs(train.transform.position.x), Is.GreaterThanOrEqualTo(1.5f));
        Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked));
    }
}
