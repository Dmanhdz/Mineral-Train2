using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class PureGameplaySolverEditModeTests
{
    private readonly List<Object> cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = cleanup.Count - 1; i >= 0; i--)
        {
            if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
        }
        cleanup.Clear();
    }

    [Test]
    public void SolverReportsInvalidDataForRandomMinerals()
    {
        LevelData data = CreateData("11111\n11011\n11011\n11811\n11111");
        PureSolverResult result = PureGameplaySolver.Validate(data);

        Assert.That(result.status, Is.EqualTo(PureSolverStatus.InvalidData));
        StringAssert.Contains("SIMULATOR_REQUIRES_FIXED_WAVES", string.Join("\n", result.validationErrors));
    }

    [Test]
    public void SolverFindsSolutionWhenAllBoatsNeedNoCargo()
    {
        LevelData data = CreateData("11111\n11411\n11011\n11801\n11111");
        data.boatQueues = new[]
        {
            new BoatQueueConfig { x = 2, z = 1, boatSequence = new List<MineralType>() }
        };
        data.fixedWaves = EmptyWave();

        PureSolverResult result = PureGameplaySolver.Validate(data);

        Assert.That(result.status, Is.EqualTo(PureSolverStatus.Solvable));
        Assert.That(result.solution, Is.Not.Empty);
        Assert.That(result.visitedStates, Is.GreaterThan(0));
    }

    [Test]
    public void SolverReportsUnsolvableWhenStationCannotReceiveRequiredType()
    {
        LevelData data = CreateData("11111\n11411\n11011\n11801\n11111");
        data.boatQueues = new[]
        {
            new BoatQueueConfig
            {
                x = 2,
                z = 1,
                boatSequence = new List<MineralType> { MineralType.Diamond }
            }
        };
        data.fixedWaves = new[]
        {
            new MineralWavePlacement
            {
                placements = new[]
                {
                    new FixedMineralPlacement { x = 2, z = 2, type = MineralType.Gold }
                }
            }
        };

        PureSolverResult result = PureGameplaySolver.Validate(data);

        Assert.That(result.status, Is.EqualTo(PureSolverStatus.Unsolvable));
        Assert.That(result.deadEndBranches, Is.GreaterThanOrEqualTo(0));
    }

    [Test]
    public void SolverReportsSearchLimitInsteadOfRunningForever()
    {
        LevelData data = CreateData("11111\n10001\n10001\n10801\n11111");
        data.fixedWaves = EmptyWave();

        PureSolverResult result = PureGameplaySolver.Validate(data, 1);

        Assert.That(result.status, Is.EqualTo(PureSolverStatus.SearchLimit));
        Assert.That(result.expandedNodes, Is.EqualTo(1));
    }

    [Test]
    public void FalseLeadMetricsFindWinningBranchAndDecisionCounts()
    {
        LevelData data = CreateData("11111\n11401\n10001\n10801\n11111");
        data.boatQueues = new[]
        {
            new BoatQueueConfig { x = 2, z = 1, boatSequence = new List<MineralType>() }
        };
        data.fixedWaves = EmptyWave();

        PureFalseLeadMetrics metrics = PureGameplaySolver.MeasureFalseLeads(data, 1000, 32);

        Assert.That(metrics.status, Is.EqualTo(PureSolverStatus.Solvable));
        Assert.That(metrics.solutionCount, Is.GreaterThan(0));
        Assert.That(metrics.minimumDecisionCount, Is.GreaterThan(0));
        Assert.That(metrics.decisionBranches, Is.GreaterThan(0));
        Assert.That(metrics.branchingStates, Is.GreaterThan(0));
    }

    [Test]
    public void FalseLeadMetricsReportUnsolvableLevel()
    {
        LevelData data = CreateData("11111\n11411\n11011\n11801\n11111");
        data.boatQueues = new[]
        {
            new BoatQueueConfig
            {
                x = 2,
                z = 1,
                boatSequence = new List<MineralType> { MineralType.Diamond }
            }
        };
        data.fixedWaves = new[]
        {
            new MineralWavePlacement
            {
                placements = new[]
                {
                    new FixedMineralPlacement { x = 2, z = 2, type = MineralType.Gold }
                }
            }
        };

        PureFalseLeadMetrics metrics = PureGameplaySolver.MeasureFalseLeads(data);

        Assert.That(metrics.status, Is.EqualTo(PureSolverStatus.Unsolvable));
        Assert.That(metrics.solutionCount, Is.EqualTo(0));
    }

    [Test]
    public void FalseLeadMetricsExposeStateLimit()
    {
        LevelData data = CreateData("11111\n10001\n10001\n10801\n11111");
        data.fixedWaves = EmptyWave();

        PureFalseLeadMetrics metrics = PureGameplaySolver.MeasureFalseLeads(data, 1, 32);

        Assert.That(metrics.status, Is.EqualTo(PureSolverStatus.SearchLimit));
        Assert.That(metrics.searchLimitReached, Is.True);
        Assert.That(metrics.expandedNodes, Is.EqualTo(1));
    }

    [Test]
    public void Level15AssetPassesGateValidationAndPureSolver()
    {
        LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(
            "Assets/LevelData/Level_15.asset");

        Assert.That(data, Is.Not.Null);
        Assert.That(
            LevelDataValidation.ValidateReady(data),
            Is.Empty,
            "Level 15 gate directions/topology must not create a soft-lock.");

        PureSolverResult result = PureGameplaySolver.Validate(data, 100000);
        Assert.That(result.status, Is.EqualTo(PureSolverStatus.Solvable));
    }

    private LevelData CreateData(string maze)
    {
        LevelData data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.gridWidth = 5;
        data.gridLength = 5;
        data.mazeDataString = maze;
        data.trainStartYRotation = 0;
        data.boatQueues = new BoatQueueConfig[0];
        data.bridges = new BridgeConfig[0];
        data.gates = new GateConfig[0];
        data.teleports = new TeleportConfig[0];
        
        return data;
    }

    private static MineralWavePlacement[] EmptyWave()
    {
        return new[] { new MineralWavePlacement { placements = new FixedMineralPlacement[0] } };
    }
}
