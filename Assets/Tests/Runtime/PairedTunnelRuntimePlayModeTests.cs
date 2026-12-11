using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class PairedTunnelRuntimePlayModeTests
{
    private sealed class TestLevelContext
    {
        public LevelData data;
        public PureGameplaySimulator simulator;
        public GameObject levelRoot;
        public TrainController3D train;
        public RuntimeLevelGrid runtimeGrid;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        GameplayTutorialUI.SuppressTutorialInTests = false;
        GameplayTutorialUI.DismissObstacleIntro();
        LevelStartCardUI.Hide();
        SettingsPopupUI.Hide();
        VictoryPopupUI.Hide();
        GameOverPopupUI.Hide();
        yield return null;
    }

    private static IEnumerator LoadLevelForPlayModeTest(int levelNumber, TestLevelContext ctx, float testSpeed = 12f)
    {
        GameplayTutorialUI.SuppressTutorialInTests = true;
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        float loaderDeadline = Time.realtimeSinceStartup + 5f;
        while (LevelLoader.Instance == null && Time.realtimeSinceStartup < loaderDeadline)
            yield return null;
        Assert.That(LevelLoader.Instance, Is.Not.Null);

        ctx.data = LevelLoader.Instance.catalog.GetLevel(levelNumber);
        Assert.That(ctx.data, Is.Not.Null, $"Missing Level {levelNumber}");
        Assert.That(ctx.data.IsCertifiedReady, Is.True, $"Level {levelNumber} is not certified ready.");
        Assert.That(PureGameplaySimulator.TryCreate(ctx.data, out ctx.simulator, out List<string> errors),
            Is.True, string.Join("\n", errors));

        LevelLoader.Instance.LoadLevel(levelNumber);
        float buildDeadline = Time.realtimeSinceStartup + 5f;
        while ((LevelLoader.Instance.currentLevelId != levelNumber || GameObject.Find("GeneratedLevel") == null) &&
               Time.realtimeSinceStartup < buildDeadline)
        {
            yield return null;
        }

        ctx.levelRoot = GameObject.Find("GeneratedLevel");
        Assert.That(ctx.levelRoot, Is.Not.Null);
        ctx.train = ctx.levelRoot.GetComponentInChildren<TrainController3D>();
        ctx.runtimeGrid = ctx.levelRoot.GetComponent<RuntimeLevelGrid>();
        Assert.That(ctx.train, Is.Not.Null);
        Assert.That(ctx.runtimeGrid, Is.Not.Null);

        while (SceneLoadingScreen.IsActive)
            yield return null;
        LevelStartCardUI.Hide();
        GameplayTutorialUI.DismissObstacleIntro();
        yield return null;

        ctx.train.speed = testSpeed;
    }

    private static IEnumerator ExecuteMoveAndAssertParity(
        TestLevelContext ctx,
        PureGridDirection decision,
        string label)
    {
        PureMoveResult pureMove = ctx.simulator.TryAdvance(decision);
        Assert.That(pureMove.accepted, Is.True, $"{label} pure failed: {pureMove.message}");

        ctx.train.SubmitProgrammaticDirection(LiveSimulatorSnapshot.PureDirectionToWorld(decision));
        float startDeadline = Time.realtimeSinceStartup + 2f;
        while (!ctx.train.IsMoving && !ctx.train.IsUnloading && Time.realtimeSinceStartup < startDeadline)
            yield return null;

        float settleDeadline = Time.realtimeSinceStartup + 20f;
        bool levelCompleted = GameManager.Instance != null && GameManager.Instance.isLevelComplete;
        while ((ctx.train.IsMoving || ctx.train.IsUnloading) && !levelCompleted && Time.realtimeSinceStartup < settleDeadline)
        {
            Assert.That(ctx.train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked),
                $"{label}: Train hit GeometryBlocked.");
            yield return null;
            levelCompleted = GameManager.Instance != null && GameManager.Instance.isLevelComplete;
        }

        if (!levelCompleted)
        {
            Assert.That(ctx.train.IsMoving, Is.False, $"{label} timed out moving.");
            Assert.That(ctx.train.IsUnloading, Is.False, $"{label} timed out unloading.");
        }

        Vector2Int runtimeCell = ctx.runtimeGrid.WorldToCell(ctx.train.transform.position);
        Assert.That(runtimeCell.x, Is.EqualTo(pureMove.endCell.x), $"{label} X mismatch");
        Assert.That(runtimeCell.y, Is.EqualTo(pureMove.endCell.z), $"{label} Z mismatch");
        Assert.That(ctx.train.CargoCount, Is.EqualTo(ctx.simulator.CargoCount), $"{label} cargo mismatch");
    }

    [UnityTest]
    public IEnumerator Level10_PairedTunnelAndStationUnload_StayAlignedWithoutSoftLock()
    {
        var ctx = new TestLevelContext();
        yield return LoadLevelForPlayModeTest(10, ctx, 35f);

        int stepsToRun = Mathf.Min(12, ctx.data.certifiedCoreSolution.Count);
        for (int i = 0; i < stepsToRun; i++)
        {
            yield return ExecuteMoveAndAssertParity(ctx, ctx.data.certifiedCoreSolution[i], $"Decision {i}");
        }
    }

    [UnityTest]
    public IEnumerator Level10_CurvedEntryIntoTunnel_AllWagonsFollowWithoutDetaching()
    {
        var ctx = new TestLevelContext();
        yield return LoadLevelForPlayModeTest(10, ctx, 35f);

        PureGridDirection[] route =
        {
            PureGridDirection.North,
            PureGridDirection.West,
            PureGridDirection.South,
            PureGridDirection.North,
            PureGridDirection.East,
            PureGridDirection.South,
            PureGridDirection.West
        };

        for (int i = 0; i < route.Length; i++)
        {
            yield return ExecuteMoveAndAssertParity(ctx, route[i], $"L10 TunnelRoute[{i}]");
        }

        float emergeDeadline = Time.realtimeSinceStartup + 4f;
        while (ctx.train.HasTunnelWagons && Time.realtimeSinceStartup < emergeDeadline)
            yield return null;
        Assert.That(ctx.train.HasTunnelWagons, Is.False,
            "All 12 wagons should finish emerging once the head is 14 cells past the exit.");

        Assert.That(ctx.train.CargoCount, Is.EqualTo(12));
        Assert.That(ctx.train.BodySegments.Count, Is.EqualTo(12));

        for (int w = 0; w < ctx.train.BodySegments.Count; w++)
        {
            Transform wagon = ctx.train.BodySegments[w];
            Assert.That(wagon, Is.Not.Null);
            Assert.That(wagon.localScale.magnitude, Is.GreaterThan(0.1f),
                $"Wagon {w} remained hidden after emerging from tunnel.");
            Vector2Int wagonCell = ctx.runtimeGrid.WorldToCell(wagon.position);
            Assert.That(wagonCell.x, Is.GreaterThanOrEqualTo(5),
                $"Wagon {w} detached/froze on left island at {wagonCell}.");
        }
    }

    [UnityTest]
    public IEnumerator Level11_ChainedTwoTunnels_TailWagonsDoNotVanishAndAllEmerge()
    {
        var ctx = new TestLevelContext();
        yield return LoadLevelForPlayModeTest(11, ctx);

        PureGridDirection[] chainedMoves =
        {
            PureGridDirection.West,
            PureGridDirection.North,
            PureGridDirection.East,
            PureGridDirection.South,
            PureGridDirection.East,
            PureGridDirection.South,
            PureGridDirection.East,
            PureGridDirection.East,
            PureGridDirection.North,
            PureGridDirection.West,
            PureGridDirection.South,
            PureGridDirection.East,
            PureGridDirection.North,
            PureGridDirection.West,
            PureGridDirection.South
        };

        for (int i = 0; i < chainedMoves.Length; i++)
        {
            yield return ExecuteMoveAndAssertParity(ctx, chainedMoves[i], $"L11 Chained[{i}]");
        }

        int visibleWagons = 0;
        int visibleOnRightIsland = 0;
        for (int w = 0; w < ctx.train.BodySegments.Count; w++)
        {
            Transform wagon = ctx.train.BodySegments[w];
            if (wagon != null && wagon.localScale.magnitude > 0.05f)
            {
                visibleWagons++;
                if (ctx.runtimeGrid.WorldToCell(wagon.position).x >= 7)
                    visibleOnRightIsland++;
            }
        }
        Assert.That(visibleWagons, Is.GreaterThanOrEqualTo(18),
            $"Tail wagons vanished when chaining Purple tunnel after Yellow tunnel (visible={visibleWagons}/27).");
        Assert.That(visibleOnRightIsland, Is.GreaterThanOrEqualTo(1),
            "At least one tail wagon should still be visibly advancing on the Right island.");

        PureGridDirection[] followUpMoves =
        {
            PureGridDirection.West,
            PureGridDirection.North,
            PureGridDirection.North
        };

        for (int i = 0; i < followUpMoves.Length; i++)
        {
            yield return ExecuteMoveAndAssertParity(ctx, followUpMoves[i], $"L11 Unload[{i}]");
        }

        float emergeDeadline = Time.realtimeSinceStartup + 4f;
        while (ctx.train.HasTunnelWagons && Time.realtimeSinceStartup < emergeDeadline)
            yield return null;
        Assert.That(ctx.train.HasTunnelWagons, Is.False,
            "All 17 remaining wagons should finish emerging after unloading at Station (9,2).");

        Assert.That(ctx.train.CargoCount, Is.EqualTo(17));
        for (int w = 0; w < ctx.train.BodySegments.Count; w++)
        {
            Transform wagon = ctx.train.BodySegments[w];
            Assert.That(wagon, Is.Not.Null);
            Assert.That(wagon.localScale.magnitude, Is.GreaterThan(0.1f),
                $"Remaining wagon {w} failed to emerge cleanly.");
        }
    }

    [UnityTest]
    public IEnumerator Level15_MixedReversibleAndFixedOneWayGates_BehaveIndependently()
    {
        var ctx = new TestLevelContext();
        yield return LoadLevelForPlayModeTest(15, ctx);

        MineGateVisual3D[] gateVisuals = ctx.levelRoot.GetComponentsInChildren<MineGateVisual3D>(true);
        Assert.That(gateVisuals.Length, Is.EqualTo(2));

        bool foundReversibleVisual = false;
        bool foundFixedVisual = false;
        for (int i = 0; i < gateVisuals.Length; i++)
        {
            bool hasOrangeArch = gateVisuals[i].transform.Find("Barrier/GateArchVisual/OrangeArchPortal") != null;
            bool hasRoadChevron = gateVisuals[i].transform.Find("Arrow/GateArrowVisual/Chevron_Front") != null;
            if (hasOrangeArch) foundReversibleVisual = true;
            if (!hasOrangeArch && hasRoadChevron) foundFixedVisual = true;
        }
        Assert.That(foundReversibleVisual, Is.True, "Level 15 must render OrangeArchPortal on its reversible gate.");
        Assert.That(foundFixedVisual, Is.True, "Level 15 must render road chevrons on its fixed one-way gate.");

        List<RuntimeLevelGrid.GateRuntimeState> initialStates = ctx.runtimeGrid.CaptureGateStates();
        Assert.That(initialStates.Count, Is.EqualTo(2));

        // Verify both gates directly from Start (1,18): first cross Fixed Gate (10,12) East, then cross Reversible Gate (2,8) West.
        PureGridDirection[] bothGatesRoute =
        {
            PureGridDirection.North, // (1,18) -> (1,12)
            PureGridDirection.East,  // (1,12) -> (3,12)
            PureGridDirection.East,  // (3,12) -> (9,12)
            PureGridDirection.East,  // (9,12) -> crosses Fixed Gate (10,12) -> (11,12)
            PureGridDirection.North, // (11,12) -> (11,8)
            PureGridDirection.West,  // (11,8) -> (9,8)
            PureGridDirection.West,  // (9,8) -> (3,8)
            PureGridDirection.West   // (3,8) -> crosses Reversible Gate (2,8) -> (1,8)
        };

        bool sawReversibleFlip = false;
        for (int i = 0; i < bothGatesRoute.Length; i++)
        {
            yield return ExecuteMoveAndAssertParity(ctx, bothGatesRoute[i], $"L15 BothGates[{i}]");

            List<RuntimeLevelGrid.GateRuntimeState> states = ctx.runtimeGrid.CaptureGateStates();
            for (int g = 0; g < states.Count; g++)
            {
                if (states[g].cell == new Vector2Int(2, 8))
                {
                    Assert.That(states[g].isReversible, Is.True);
                    if (states[g].isFlipped)
                    {
                        sawReversibleFlip = true;
                        Assert.That(Vector3.Dot(states[g].allowedDirection, Vector3.right), Is.GreaterThan(0.9f),
                            "Reversible gate at (2,8) should flip 180 degrees from West to East.");
                    }
                }
                else if (states[g].cell == new Vector2Int(10, 12))
                {
                    Assert.That(states[g].isReversible, Is.False);
                    Assert.That(states[g].isFlipped, Is.False, "Fixed one-way gate at (10,12) must never flip.");
                    Assert.That(Vector3.Dot(states[g].allowedDirection, Vector3.right), Is.GreaterThan(0.9f),
                        "Fixed one-way gate at (10,12) must always face East.");
                }
            }
        }

        Assert.That(sawReversibleFlip, Is.True, "Reversible gate at (2,8) should flip after crossing it on Level 15.");
    }

    [UnityTest]
    public IEnumerator Level14_BlockedGateCorridor_RejectedAtCenterJunction_BothStoppedAndBuffered()
    {
        var ctx = new TestLevelContext();
        yield return LoadLevelForPlayModeTest(14, ctx, testSpeed: 12f);

        // Start (6,18) -> North to center-bottom junction (6,13)
        yield return ExecuteMoveAndAssertParity(ctx, PureGridDirection.North, "L14 Start->(6,13)");
        Assert.That(ctx.runtimeGrid.WorldToCell(ctx.train.transform.position), Is.EqualTo(new Vector2Int(6, 13)));

        // At (6,13), East corridor leads into blocked back of gate (9,13) -> must be rejected immediately
        CommandReceipt blockedEast = ctx.train.SubmitTestCommand(Vector3.right);
        Assert.That(blockedEast.status, Is.EqualTo(CommandReceiptStatus.Rejected_Blocked),
            $"Expected Rejected_Blocked for East at (6,13), got {blockedEast.status} ({blockedEast.reason})");
        Assert.That(ctx.train.IsMoving, Is.False);
        Assert.That(ctx.train.currentOutcome, Is.EqualTo(TrainSimulationOutcome.WaitingForDirection));
        Assert.That(ctx.runtimeGrid.WorldToCell(ctx.train.transform.position), Is.EqualTo(new Vector2Int(6, 13)));

        // Move North from (6,13) toward (6,8) and pre-buffer West (blocked at (3,8)) mid-flight
        PureMoveResult pureToTop = ctx.simulator.TryAdvance(PureGridDirection.North);
        Assert.That(pureToTop.accepted, Is.True, pureToTop.message);
        ctx.train.SubmitProgrammaticDirection(Vector3.forward);

        float moveDeadline = Time.realtimeSinceStartup + 2f;
        while (!ctx.train.IsMoving && Time.realtimeSinceStartup < moveDeadline)
            yield return null;
        Assert.That(ctx.train.IsMoving, Is.True);

        ctx.train.SubmitTestCommand(Vector3.left);

        float settleDeadline = Time.realtimeSinceStartup + 10f;
        while ((ctx.train.IsMoving || ctx.train.IsUnloading) && Time.realtimeSinceStartup < settleDeadline)
            yield return null;

        Assert.That(ctx.train.currentOutcome, Is.EqualTo(TrainSimulationOutcome.WaitingForDirection),
            "Pre-buffered blocked West turn must NOT commit into DeadEnd at (6,8).");
        Assert.That(ctx.runtimeGrid.WorldToCell(ctx.train.transform.position), Is.EqualTo(new Vector2Int(6, 8)));

        // Valid East turn from (6,8) through gate (9,8) still succeeds normally
        yield return ExecuteMoveAndAssertParity(ctx, PureGridDirection.East, "L14 (6,8)->East through (9,8)");
    }
}
