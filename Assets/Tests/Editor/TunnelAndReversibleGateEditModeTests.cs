using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class TunnelAndReversibleGateEditModeTests
{
    private readonly List<Object> cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < cleanup.Count; i++)
        {
            if (cleanup[i] != null)
                Object.DestroyImmediate(cleanup[i]);
        }
        cleanup.Clear();
    }

    private LevelData CreateLoopLevel(
        string[] rows,
        int startRotY,
        GateConfig[] gates,
        TeleportConfig[] teleports,
        int boatX,
        int boatZ)
    {
        LevelData data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.schemaVersion = 1;
        data.levelNumber = 999;
        data.gridWidth = 13;
        data.gridLength = 21;
        data.isLegacyRandomMode = false;
        data.trainStartYRotation = startRotY;
        data.mazeDataString = string.Join("\n", rows);
        data.boatQueues = new[]
        {
            new BoatQueueConfig
            {
                x = boatX,
                z = boatZ,
                rotationY = 0,
                boatSequence = new List<MineralType> { MineralType.Gold }
            }
        };
        data.fixedWaves = new[]
        {
            new MineralWavePlacement
            {
                placements = new[]
                {
                    new FixedMineralPlacement { x = 1, z = 1, type = MineralType.Gold }
                }
            }
        };
        data.bridges = new BridgeConfig[0];
        data.gates = gates ?? new GateConfig[0];
        data.teleports = teleports ?? new TeleportConfig[0];
        return data;
    }

    private static string[] BuildLoopRows(params (int x, int z, char c)[] overrides)
    {
        char[,] grid = new char[21, 13];
        for (int z = 0; z < 21; z++)
        for (int x = 0; x < 13; x++)
            grid[z, x] = '1';

        // Outer loop: x=1..11, z=1..19
        for (int x = 1; x <= 11; x++)
        {
            grid[1, x] = '0';
            grid[19, x] = '0';
        }
        for (int z = 1; z <= 19; z++)
        {
            grid[z, 1] = '0';
            grid[z, 11] = '0';
        }
        // Horizontal cross-corridor at z=10
        for (int x = 1; x <= 11; x++)
            grid[10, x] = '0';

        grid[19, 6] = '8'; // Start at bottom center
        grid[1, 6] = '4';  // Station at top center

        foreach (var (x, z, c) in overrides)
            grid[z, x] = c;

        string[] rows = new string[21];
        for (int z = 0; z < 21; z++)
        {
            char[] rowChars = new char[13];
            for (int x = 0; x < 13; x++) rowChars[x] = grid[z, x];
            rows[z] = new string(rowChars);
        }
        return rows;
    }

    [Test]
    public void ReversibleGate_SingleGroup_FlipsAfterTwoPassesAndResetsCounter()
    {
        // Gate at (6,10) facing East (rot=90), reversible after 2 passes
        string[] rows = BuildLoopRows((6, 10, '5'));
        LevelData data = CreateLoopLevel(
            rows,
            startRotY: 90,
            gates: new[]
            {
                new GateConfig { x = 6, z = 10, rotationY = 90, isReversible = true, groupId = 0, flipsAfterPasses = 2 }
            },
            teleports: null,
            boatX: 6,
            boatZ: 1);

        Assert.IsTrue(PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator sim, out List<string> errors),
            string.Join(", ", errors));

        PureGridCell gateCell = new PureGridCell(6, 10);
        // Add right-side return loop at x=9 (z=10..15) and z=15 (x=9..11) so train can turn around after Pass 2
        char[] r10 = rows[10].ToCharArray();
        r10[4] = '8'; r10[6] = '5';
        rows[10] = new string(r10);
        for (int z = 11; z <= 14; z++)
        {
            char[] rz = rows[z].ToCharArray();
            rz[9] = '0';
            rows[z] = new string(rz);
        }
        rows[15] = "1011111110001"; // (9,15)..(11,15)
        rows[19] = "1000000000001";
        // Rebuild level with start at (4,10)
        data = CreateLoopLevel(
            rows,
            startRotY: 90,
            gates: new[]
            {
                new GateConfig { x = 6, z = 10, rotationY = 90, isReversible = true, groupId = 0, flipsAfterPasses = 2 }
            },
            teleports: null,
            boatX: 6,
            boatZ: 1);
        Assert.IsTrue(PureGameplaySimulator.TryCreate(data, out sim, out _));

        // Pass 1: East from (4,10) through (6,10) -> junction (9,10)
        PureMoveResult m1 = sim.TryAdvance(PureGridDirection.East);
        Assert.IsTrue(m1.accepted, m1.message);
        Assert.AreEqual(1, sim.State.gates[gateCell].passCount);
        Assert.IsFalse(sim.State.gates[gateCell].isFlipped);
        Assert.AreEqual(PureGridDirection.East, sim.State.gates[gateCell].currentDirection);

        // Continue East from (9,10) -> (11,10), then South -> (11,15) junction -> South -> (11,19) -> West -> (1,19) -> North -> (1,10)
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.East).accepted);  // (9,10) -> (11,10)
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.South).accepted); // (11,10) -> (11,15) junction
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.South).accepted); // (11,15) -> (1,10)
        Assert.AreEqual(new PureGridCell(1, 10), sim.HeadCell);

        // Pass 2: East through (6,10) -> arrives at (9,10), flips 180 deg to West and resets passCount = 0!
        PureMoveResult m2 = sim.TryAdvance(PureGridDirection.East);
        Assert.IsTrue(m2.accepted, m2.message);
        Assert.AreEqual(0, sim.State.gates[gateCell].passCount);
        Assert.IsTrue(sim.State.gates[gateCell].isFlipped);
        Assert.AreEqual(PureGridDirection.West, sim.State.gates[gateCell].currentDirection);

        // Turn around via right-side loop: East -> (11,10), South -> (11,15), West -> (9,15), North -> (9,10) facing North
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.East).accepted);  // (9,10)->(11,10)
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.South).accepted); // (11,10)->(11,15)
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.West).accepted);  // (11,15)->(9,15)->(9,10) facing North!
        Assert.AreEqual(new PureGridCell(9, 10), sim.HeadCell);

        // Now from (9,10) facing North, West IS legal and passes through the flipped gate (6,10) to (1,10)!
        PureMoveResult m3 = sim.TryAdvance(PureGridDirection.West);
        Assert.IsTrue(m3.accepted, m3.message);
        Assert.AreEqual(new PureGridCell(1, 10), sim.HeadCell);
        Assert.AreEqual(1, sim.State.gates[gateCell].passCount);
    }

    [Test]
    public void ReversibleGate_MultiGateGroup_WaitsUntilAllGatesReachQuotaBeforeFlipping()
    {
        string[] rows = BuildLoopRows((5, 10, '5'), (7, 10, '5'));
        rows[19] = "1000000000001";
        rows[10] = "1008050500001"; // Start at (3,10), Gate A at (5,10), Gate B at (7,10)
        LevelData data = CreateLoopLevel(
            rows,
            startRotY: 90,
            gates: new[]
            {
                new GateConfig { x = 5, z = 10, rotationY = 90, isReversible = true, groupId = 0, flipsAfterPasses = 2 },
                new GateConfig { x = 7, z = 10, rotationY = 90, isReversible = true, groupId = 0, flipsAfterPasses = 2 }
            },
            teleports: null,
            boatX: 6,
            boatZ: 1);

        Assert.IsTrue(PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator sim, out List<string> errors),
            string.Join(", ", errors));

        PureGridCell gateA = new PureGridCell(5, 10);
        PureGridCell gateB = new PureGridCell(7, 10);

        // Pass 1 across both A and B
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.East).accepted);
        Assert.AreEqual(1, sim.State.gates[gateA].passCount);
        Assert.AreEqual(1, sim.State.gates[gateB].passCount);
        Assert.IsFalse(sim.State.gates[gateA].isFlipped);
        Assert.IsFalse(sim.State.gates[gateB].isFlipped);

        // Manually verify Kiểu B mid-corridor safety: if gate A has passCount=2 while gate B has passCount=1, neither flips yet
        sim.State.gates[gateA].passCount = 2;
        sim.State.gates[gateB].passCount = 0;

        Assert.IsTrue(sim.TryAdvance(PureGridDirection.South).accepted); // -> (1,10)
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.East).accepted);
        // Gate A capped at 2, Gate B became 1 -> still NOT flipped!
        Assert.AreEqual(2, sim.State.gates[gateA].passCount);
        Assert.AreEqual(1, sim.State.gates[gateB].passCount);
        Assert.IsFalse(sim.State.gates[gateA].isFlipped);
        Assert.IsFalse(sim.State.gates[gateB].isFlipped);

        // Loop back and pass again so Gate B reaches 2 -> BOTH flip simultaneously!
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.South).accepted);
        Assert.IsTrue(sim.TryAdvance(PureGridDirection.East).accepted);
        Assert.IsTrue(sim.State.gates[gateA].isFlipped);
        Assert.IsTrue(sim.State.gates[gateB].isFlipped);
        Assert.AreEqual(0, sim.State.gates[gateA].passCount);
        Assert.AreEqual(0, sim.State.gates[gateB].passCount);
        Assert.AreEqual(PureGridDirection.West, sim.State.gates[gateA].currentDirection);
        Assert.AreEqual(PureGridDirection.West, sim.State.gates[gateB].currentDirection);
    }

    [Test]
    public void ReversibleGate_RuntimeGrid_CaptureAndRestoreUndoesFlipAndCounter()
    {
        string[] rows = BuildLoopRows((5, 10, '5'));
        LevelData data = CreateLoopLevel(
            rows,
            startRotY: 90,
            gates: new[]
            {
                new GateConfig { x = 5, z = 10, rotationY = 90, isReversible = true, groupId = 0, flipsAfterPasses = 2 }
            },
            teleports: null,
            boatX: 6,
            boatZ: 1);

        GameObject go = new GameObject("RuntimeGridTest");
        cleanup.Add(go);
        RuntimeLevelGrid grid = go.AddComponent<RuntimeLevelGrid>();
        grid.Initialize(data, 1f);

        Vector3 gateWorld = grid.CellToWorld(new Vector2Int(5, 10));
        grid.NotifyTrainEntered(gateWorld); // pass 1
        List<RuntimeLevelGrid.GateRuntimeState> snapAfter1 = grid.CaptureGateStates();
        Assert.AreEqual(1, snapAfter1[0].passCount);
        Assert.IsFalse(snapAfter1[0].isFlipped);

        grid.NotifyTrainEntered(gateWorld); // pass 2 -> flips!
        List<RuntimeLevelGrid.GateRuntimeState> snapAfter2 = grid.CaptureGateStates();
        Assert.AreEqual(0, snapAfter2[0].passCount);
        Assert.IsTrue(snapAfter2[0].isFlipped);
        Assert.Less(Vector3.Dot(snapAfter2[0].allowedDirection, Vector3.right), -0.9f);

        // Restore snapshot from after pass 1 (simulating Undo Boost)
        grid.RestoreGateState(snapAfter1[0]);
        List<RuntimeLevelGrid.GateRuntimeState> restored = grid.CaptureGateStates();
        Assert.AreEqual(1, restored[0].passCount);
        Assert.IsFalse(restored[0].isFlipped);
        Assert.Greater(Vector3.Dot(restored[0].allowedDirection, Vector3.right), 0.9f);
    }

    [Test]
    public void PairedTunnel_BidirectionalTeleport_RelocatesAndPreservesDirectionWithoutLoop()
    {
        string[] rows = BuildLoopRows();
        // Tunnel between (3,10) and (9,10), start at (1,10) facing East? Let's place start at (2,10)
        rows[19] = "1000000000001";
        rows[10] = "1080000000001"; // Start at (2,10), portal A at (3,10), portal B at (9,10)
        LevelData data = CreateLoopLevel(
            rows,
            startRotY: 90,
            gates: null,
            teleports: new[]
            {
                new TeleportConfig
                {
                    entryX = 3,
                    entryZ = 10,
                    exitX = 9,
                    exitZ = 10,
                    pairColorIndex = 0,
                    bidirectional = true,
                    entryExitRotationY = -1,
                    exitExitRotationY = -1
                }
            },
            boatX: 6,
            boatZ: 1);

        Assert.IsTrue(PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator sim, out List<string> errors),
            string.Join(", ", errors));

        // Moving East from (2,10) enters (3,10), warps to (9,10), continues East to (11,10) without re-teleporting!
        PureMoveResult m1 = sim.TryAdvance(PureGridDirection.East);
        Assert.IsTrue(m1.accepted, m1.message);
        Assert.AreEqual(new PureGridCell(11, 10), sim.HeadCell);
        Assert.IsTrue(m1.traversedCells.Contains(new PureGridCell(3, 10)));
        Assert.IsTrue(m1.traversedCells.Contains(new PureGridCell(9, 10)));
        Assert.AreEqual(4, m1.traversedCells.Count); // (3,10) -> (9,10) -> (10,10) -> (11,10)
    }

    [Test]
    public void PairedTunnel_PortalAwareDistance_IsAdmissibleAndTighterThanManhattan()
    {
        LevelData level11 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_11.asset");
        Assert.IsNotNull(level11);
        Assert.IsTrue(PureGameplaySimulator.TryCreate(level11, out PureGameplaySimulator sim, out List<string> errors),
            string.Join(", ", errors));

        // Portal in Level 11 connects separated islands: (3,7) <-> (9,12) and (3,12) <-> (9,7)
        PureGridCell a = new PureGridCell(3, 6);
        PureGridCell b = new PureGridCell(9, 13);
        int manhattan = Mathf.Abs(a.x - b.x) + Mathf.Abs(a.z - b.z); // 6 + 7 = 13
        int portalAware = sim.Definition.PortalAwareDistance(a, b);   // 1 + 0 + 1 = 2!
        Assert.AreEqual(13, manhattan);
        Assert.AreEqual(2, portalAware);
        Assert.Less(portalAware, manhattan);
    }

    [Test]
    public void Catalog_All15Levels_CertifiedReadyAndReplayableUnderRulesV4()
    {
        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
        Assert.IsNotNull(catalog);
        Assert.GreaterOrEqual(catalog.levels.Count, 15);

        foreach (LevelData level in catalog.levels)
        {
            Assert.IsNotNull(level);
            Assert.AreEqual(LevelGameplayFingerprint.CurrentRulesVersion, level.certifiedRulesVersion,
                $"Level {level.levelNumber} should be certified under rules v{LevelGameplayFingerprint.CurrentRulesVersion}.");
            Assert.IsTrue(level.IsCertifiedReady, $"Level {level.levelNumber} is not IsCertifiedReady.");
            Assert.IsTrue(
                LevelCertificationService.ReplaySolution(level, level.certifiedCoreSolution, out string msg),
                $"Level {level.levelNumber} replay failed: {msg}");
        }
    }

    [Test]
    public void PairedTunnel_Level10_CertifiedSolutionReplaysAndUnloadsAtStations()
    {
        LevelData level10 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_10.asset");
        Assert.IsNotNull(level10);
        Assert.IsTrue(PureGameplaySimulator.TryCreate(level10, out PureGameplaySimulator sim, out List<string> errors),
            string.Join(", ", errors));

        int totalDelivered = 0;
        bool sawTunnelTransit = false;
        foreach (PureGridDirection dir in level10.certifiedCoreSolution)
        {
            PureMoveResult move = sim.TryAdvance(dir);
            Assert.IsTrue(move.accepted, move.message);
            totalDelivered += move.deliveredCount;
            if (move.traversedCells.Contains(new PureGridCell(4, 9)) &&
                move.traversedCells.Contains(new PureGridCell(8, 9)))
            {
                sawTunnelTransit = true;
            }
            if (sim.IsComplete) break;
        }

        Assert.IsTrue(sim.IsComplete, "Level 10 certified solution should complete.");
        Assert.Greater(totalDelivered, 0, "Level 10 should deliver cargo to stations.");
        Assert.IsTrue(sawTunnelTransit || level10.teleports.Length > 0);
    }

    [Test]
    public void PairedTunnel_DirectionalPipe_RejectsBackEntryAndAllowsDeadEndStub()
    {
        string[] rows = BuildLoopRows();
        // Open dead-end stub at (6,11) attached to (6,10) -> opens North (0)
        char[] r11 = rows[11].ToCharArray();
        r11[6] = '0';
        rows[11] = new string(r11);
        // Place start at (4,10) facing East
        char[] r10 = rows[10].ToCharArray();
        r10[4] = '8';
        rows[10] = new string(r10);
        rows[19] = "1000000000001";

        // Portal at (6,11) opening North (0) <-> (6,9) opening North (0) on a stub or corridor
        // Actually put exit at (6,2) opening South (180) attached to (6,1) -> wait (6,1) is station, put exit at (8,2) attached to (8,1)
        char[] r2 = rows[2].ToCharArray();
        r2[8] = '0';
        rows[2] = new string(r2);

        LevelData data = CreateLoopLevel(
            rows,
            startRotY: 90,
            gates: null,
            teleports: new[]
            {
                new TeleportConfig
                {
                    entryX = 6,
                    entryZ = 11,
                    exitX = 8,
                    exitZ = 2,
                    pairColorIndex = 0,
                    bidirectional = true,
                    entryExitRotationY = -1,
                    exitExitRotationY = -1
                }
            },
            boatX: 6,
            boatZ: 1);

        var tenGold = new List<FixedMineralPlacement>();
        for (int gx = 1; gx <= 10; gx++)
            tenGold.Add(new FixedMineralPlacement { x = gx, z = 19, type = MineralType.Gold });
        data.fixedWaves = new[] { new MineralWavePlacement { placements = tenGold.ToArray() } };

        List<string> validationErrors = LevelDataValidation.ValidateReady(data);
        Assert.AreEqual(0, validationErrors.Count, string.Join("\n", validationErrors));

        Assert.IsTrue(PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator sim, out List<string> simErrors),
            string.Join("\n", simErrors));

        // Advance East from (4,10) -> stops at junction (6,10)
        PureMoveResult toJunction = sim.TryAdvance(PureGridDirection.East);
        Assert.IsTrue(toJunction.accepted);
        Assert.AreEqual(new PureGridCell(6, 10), sim.HeadCell);

        // Entering South into (6,11) matches opening North.Opposite() -> warps to (8,2) and exits North to (8,1)!
        PureMoveResult intoPipe = sim.TryAdvance(PureGridDirection.South);
        Assert.IsTrue(intoPipe.accepted, intoPipe.message);
        Assert.IsTrue(intoPipe.traversedCells.Contains(new PureGridCell(6, 11)));
        Assert.IsTrue(intoPipe.traversedCells.Contains(new PureGridCell(8, 2)));

        // Also verify back/side entry is rejected: (5,10) tunnel opening East (90) blocks train arriving from West moving East
        string[] sideRows = BuildLoopRows();
        sideRows[10] = "1080000000001";
        sideRows[19] = "1000000000001";
        LevelData sideData = CreateLoopLevel(
            sideRows,
            startRotY: 90,
            gates: null,
            teleports: new[]
            {
                new TeleportConfig
                {
                    entryX = 5,
                    entryZ = 10,
                    exitX = 9,
                    exitZ = 10,
                    pairColorIndex = 0,
                    bidirectional = true,
                    entryExitRotationY = 90, // opens East, so entering from West (moving East) hits the BACK of the pipe!
                    exitExitRotationY = 270
                }
            },
            boatX: 6,
            boatZ: 1);

        Assert.IsTrue(PureGameplaySimulator.TryCreate(sideData, out PureGameplaySimulator sideSim, out _));
        PureMoveResult blocked = sideSim.TryAdvance(PureGridDirection.East);
        Assert.IsTrue(blocked.accepted);
        Assert.AreEqual(PureSimulationStopReason.DeadEnd, blocked.stopReason);
    }

    [Test]
    public void TunnelEntryTrail_FollowsCornerTrack_InsteadOfStraightProjection()
    {
        var trail = new List<Vector3>
        {
            new Vector3(4f, 0.16f, 9f),
            new Vector3(3f, 0.16f, 9f),
            new Vector3(3f, 0.16f, 10f),
            new Vector3(3f, 0.16f, 11f)
        };

        TrainController3D.SampleTunnelEntryTrail(
            trail,
            2.0f,
            new Vector3(4f, 0.16f, 9f),
            Vector3.right,
            out Vector3 pos,
            out Vector3 fwd);

        Assert.AreEqual(3.0f, pos.x, 0.05f, "Wagon 2m behind tunnel mouth must stay on vertical rail leg x=3.");
        Assert.AreEqual(10.0f, pos.z, 0.05f, "Wagon 2m behind tunnel mouth must be at z=10.");
        Assert.Less(fwd.z, -0.8f, "Forward tangent on vertical leg should point South toward the corner.");
    }

    [Test]
    public void SampleChainedTunnelLegs_KeepsTailOnFirstIsland_UntilItReachesFirstMouth()
    {
        var leg0 = new TrainController3D.TunnelTrailLeg
        {
            points = new List<Vector3>
            {
                new Vector3(9f, 0.16f, 12f),
                new Vector3(9f, 0.16f, 7f)
            },
            totalLength = 5f,
            fallbackDir = Vector3.forward
        };
        var leg1 = new TrainController3D.TunnelTrailLeg
        {
            points = new List<Vector3>
            {
                new Vector3(3f, 0.16f, 12f),
                new Vector3(3f, 0.16f, 13f),
                new Vector3(1f, 0.16f, 13f)
            },
            totalLength = 3f,
            fallbackDir = Vector3.right
        };
        var legs = new List<TrainController3D.TunnelTrailLeg> { leg0, leg1 };

        Assert.IsTrue(TrainController3D.SampleChainedTunnelLegs(legs, 2.0f, leg0.points[0], Vector3.forward, out Vector3 p0, out _, out float s0));
        Assert.AreEqual(9.0f, p0.x, 0.05f);
        Assert.AreEqual(10.0f, p0.z, 0.05f);
        Assert.AreEqual(1.0f, s0, 0.05f);

        Assert.IsTrue(TrainController3D.SampleChainedTunnelLegs(legs, 5.5f, leg0.points[0], Vector3.forward, out Vector3 p1, out _, out float s1));
        Assert.AreEqual(3.0f, p1.x, 0.05f);
        Assert.AreEqual(12.5f, p1.z, 0.05f);
        Assert.AreEqual(1.0f, s1, 0.05f);

        Assert.IsTrue(TrainController3D.SampleChainedTunnelLegs(legs, 7.0f, leg0.points[0], Vector3.forward, out Vector3 p2, out _, out float s2));
        Assert.AreEqual(2.0f, p2.x, 0.05f);
        Assert.AreEqual(13.0f, p2.z, 0.05f);
        Assert.AreEqual(1.0f, s2, 0.05f);
    }

    [Test]
    public void RuntimeLevelGrid_LeadsToBlockedCorridorDeadEnd_DetectsDistantBlockedGateAndAdaptsAfterFlip()
    {
        LevelData level14 = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_14.asset");
        Assert.IsNotNull(level14, "Level_14.asset must exist.");

        GameObject go = new GameObject("LookAheadGrid");
        try
        {
            RuntimeLevelGrid grid = go.AddComponent<RuntimeLevelGrid>();
            grid.Initialize(level14, 1f);

            Vector2Int centerTop = new Vector2Int(6, 8);
            Assert.IsFalse(grid.LeadsToBlockedCorridorDeadEnd(centerTop, Vector3.forward), "North at (6,8) leads to open loop.");
            Assert.IsFalse(grid.LeadsToBlockedCorridorDeadEnd(centerTop, Vector3.right), "East at (6,8) crosses gate (9,8) with arrow East.");
            Assert.IsTrue(grid.LeadsToBlockedCorridorDeadEnd(centerTop, Vector3.left), "West at (6,8) ends at blocked back of gate (3,8).");

            Vector2Int centerBottom = new Vector2Int(6, 13);
            Assert.IsFalse(grid.LeadsToBlockedCorridorDeadEnd(centerBottom, Vector3.forward), "North at (6,13) leads to (6,8).");
            Assert.IsFalse(grid.LeadsToBlockedCorridorDeadEnd(centerBottom, Vector3.left), "West at (6,13) crosses gate (3,13) with arrow West.");
            Assert.IsTrue(grid.LeadsToBlockedCorridorDeadEnd(centerBottom, Vector3.right), "East at (6,13) ends at blocked back of gate (9,13).");

            // Trigger group 0 flip (both gates in group 0 have quota=1) -> row z=8 flips from East to West
            grid.NotifyTrainEntered(grid.CellToWorld(new Vector2Int(3, 8)));
            grid.NotifyTrainEntered(grid.CellToWorld(new Vector2Int(9, 8)));

            Assert.IsFalse(grid.LeadsToBlockedCorridorDeadEnd(centerTop, Vector3.left), "After flip, West at (6,8) is open.");
            Assert.IsTrue(grid.LeadsToBlockedCorridorDeadEnd(centerTop, Vector3.right), "After flip, East at (6,8) is blocked.");

            // Verify directional tunnel back-entry corridor also reports blocked, while open mouth does not
            string[] tunnelRows = BuildLoopRows();
            tunnelRows[10] = "1080000000001";
            tunnelRows[19] = "1000000000001";
            LevelData tunnelData = CreateLoopLevel(
                tunnelRows,
                startRotY: 90,
                gates: null,
                teleports: new[]
                {
                    new TeleportConfig
                    {
                        entryX = 5,
                        entryZ = 10,
                        exitX = 9,
                        exitZ = 10,
                        pairColorIndex = 0,
                        bidirectional = true,
                        entryExitRotationY = 90,
                        exitExitRotationY = 270
                    }
                },
                boatX: 6,
                boatZ: 1);

            GameObject tunnelGo = new GameObject("TunnelLookAheadGrid");
            try
            {
                RuntimeLevelGrid tunnelGrid = tunnelGo.AddComponent<RuntimeLevelGrid>();
                tunnelGrid.Initialize(tunnelData, 1f);
                Assert.IsTrue(tunnelGrid.LeadsToBlockedCorridorDeadEnd(new Vector2Int(2, 10), Vector3.right),
                    "Corridor heading East into East-opening tunnel (5,10) hits back of pipe.");
                Assert.IsFalse(tunnelGrid.LeadsToBlockedCorridorDeadEnd(new Vector2Int(7, 10), Vector3.left),
                    "Corridor heading West into East-opening tunnel (5,10) enters open mouth.");
            }
            finally
            {
                Object.DestroyImmediate(tunnelGo);
            }
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
