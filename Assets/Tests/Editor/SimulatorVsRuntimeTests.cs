using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// EditMode tests verifying PureGameplaySimulator correctness against known scenarios.
/// These tests do NOT require runtime MonoBehaviours.
/// Runtime parity tests belong in PlayMode assembly.
/// </summary>
public class SimulatorVsRuntimeTests
{
    /// <summary>
    /// Helper: create a minimal valid LevelData for a straight corridor with one station.
    /// Train at (1,1), track at (2,1)..(9,1), station at (10,1).
    /// 10 Gold minerals placed at (2,1)..(9,1) plus (1,1) and (10,1) area.
    /// </summary>
    private static LevelData CreateCorridorLevel()
    {
        var data = ScriptableObject.CreateInstance<LevelData>();
        data.schemaVersion = 1;
        data.levelNumber = 99;
        data.gridWidth = 13;
        data.gridLength = 5;
        data.isLegacyRandomMode = false;
        data.trainStartYRotation = 90; // Facing East

        // Row layout: 13 wide, 5 tall
        // Row 0: all walls
        // Row 1: wall, trainstart, track x10, station, wall
        // Row 2: all walls except (2,2)..(10,2) connected track loop back
        // Row 3: wall, track x11, wall  (return path)
        // Row 4: all walls
        string[] rows = new string[] {
            "1111111111111",
            "1800000000041",
            "1011111111101",
            "1000000000001",
            "1111111111111"
        };
        data.mazeDataString = string.Join("\n", rows);

        data.boatQueues = new BoatQueueConfig[] {
            new BoatQueueConfig {
                x = 11, z = 1, rotationY = 90,
                boatSequence = new List<MineralType> { MineralType.Gold }
            }
        };

        // Place exactly 10 Gold minerals (= 1 boat capacity) across waves
        data.fixedWaves = new MineralWavePlacement[] {
            new MineralWavePlacement {
                placements = new FixedMineralPlacement[] {
                    new FixedMineralPlacement { x = 2, z = 1, type = MineralType.Gold },
                    new FixedMineralPlacement { x = 3, z = 1, type = MineralType.Gold },
                    new FixedMineralPlacement { x = 4, z = 1, type = MineralType.Gold },
                    new FixedMineralPlacement { x = 5, z = 1, type = MineralType.Gold },
                    new FixedMineralPlacement { x = 6, z = 1, type = MineralType.Gold },
                }
            },
            new MineralWavePlacement {
                placements = new FixedMineralPlacement[] {
                    new FixedMineralPlacement { x = 7, z = 1, type = MineralType.Gold },
                    new FixedMineralPlacement { x = 8, z = 1, type = MineralType.Gold },
                    new FixedMineralPlacement { x = 9, z = 1, type = MineralType.Gold },
                    new FixedMineralPlacement { x = 10, z = 1, type = MineralType.Gold },
                    new FixedMineralPlacement { x = 1, z = 3, type = MineralType.Gold },
                }
            }
        };

        data.bridges = new BridgeConfig[0];
        data.gates = new GateConfig[0];

        return data;
    }

    [TearDown]
    public void TearDown()
    {
        // Clean up any ScriptableObjects created during tests
    }

    [Test]
    public void TryCreate_ValidData_ReturnsTrue()
    {
        var data = CreateCorridorLevel();
        bool ok = PureGameplaySimulator.TryCreate(data, out var sim, out var errors);

        Assert.IsTrue(ok, $"TryCreate failed: {string.Join(", ", errors ?? new List<string>())}");
        Assert.IsNotNull(sim);
        Assert.IsFalse(sim.IsComplete);
        Assert.IsFalse(sim.IsGameOver);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void TryAdvance_ValidDirection_ReturnsAccepted()
    {
        var data = CreateCorridorLevel();
        PureGameplaySimulator.TryCreate(data, out var sim, out _);

        PureMoveResult result = sim.TryAdvance(PureGridDirection.East);

        Assert.IsTrue(result.accepted, $"TryAdvance East not accepted: {result.message}");
        Assert.AreNotEqual(PureSimulationStopReason.InvalidRequest, result.stopReason);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void TryAdvance_OppositeDirection_IsRejected()
    {
        var data = CreateCorridorLevel();
        PureGameplaySimulator.TryCreate(data, out var sim, out _);

        // Train starts facing East. West is opposite = should be rejected
        PureMoveResult result = sim.TryAdvance(PureGridDirection.West);

        Assert.IsFalse(result.accepted, "Opposite direction should be rejected");

        Object.DestroyImmediate(data);
    }

    [Test]
    public void Solver_FindsSolution_ForCorridorLevel()
    {
        var data = CreateCorridorLevel();
        PureSolverResult result = PureGameplaySolver.Validate(data);

        Assert.AreEqual(PureSolverStatus.Solvable, result.status, result.message);
        Assert.IsTrue(result.solution.Count > 0, "Solution should have at least one direction");

        Object.DestroyImmediate(data);
    }

    [Test]
    public void Solver_Solution_ReplaysToCompletion()
    {
        var data = CreateCorridorLevel();

        // Solve
        PureSolverResult solveResult = PureGameplaySolver.Validate(data);
        Assert.AreEqual(PureSolverStatus.Solvable, solveResult.status, solveResult.message);

        // Replay on fresh simulator
        PureGameplaySimulator.TryCreate(data, out var sim, out _);
        foreach (PureGridDirection dir in solveResult.solution)
        {
            PureMoveResult moveResult = sim.TryAdvance(dir);
            Assert.IsTrue(moveResult.accepted, $"Replay failed at direction {dir}: {moveResult.message}");

            if (sim.IsComplete) break;
            if (sim.IsGameOver) Assert.Fail($"Game over during replay at direction {dir}");
        }

        Assert.IsTrue(sim.IsComplete, "Replay did not reach completion");

        Object.DestroyImmediate(data);
    }

    [Test]
    public void MineralCollection_IncreasesCargoCount()
    {
        var data = CreateCorridorLevel();
        PureGameplaySimulator.TryCreate(data, out var sim, out _);

        int cargoBefore = sim.CargoCount;
        PureMoveResult result = sim.TryAdvance(PureGridDirection.East);

        Assert.IsTrue(result.accepted);
        // After moving East from (1,1), train should collect minerals on the corridor
        Assert.IsTrue(result.collectedMinerals.Count > 0 || sim.CargoCount > cargoBefore,
            "Moving through mineral should increase cargo");

        Object.DestroyImmediate(data);
    }

    [Test]
    public void State_AccessorsMatchStateObject()
    {
        var data = CreateCorridorLevel();
        PureGameplaySimulator.TryCreate(data, out var sim, out _);

        // Verify convenience properties match State object
        Assert.AreEqual(sim.State.headCell, sim.HeadCell);
        Assert.AreEqual(sim.State.direction, sim.Direction);
        Assert.AreEqual(sim.State.isComplete, sim.IsComplete);
        Assert.AreEqual(sim.State.isGameOver, sim.IsGameOver);
        Assert.AreEqual(sim.State.cargo.Count, sim.CargoCount);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void Clone_ProducesIndependentSimulator()
    {
        var data = CreateCorridorLevel();
        PureGameplaySimulator.TryCreate(data, out var original, out _);

        var clone = original.Clone();
        clone.TryAdvance(PureGridDirection.East);

        // Original should be unaffected
        Assert.AreNotEqual(original.HeadCell, clone.HeadCell,
            "Clone should be independent — advancing clone must not affect original");

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetAvailableDirections_ExcludesOpposite()
    {
        var data = CreateCorridorLevel();
        PureGameplaySimulator.TryCreate(data, out var sim, out _);

        var available = sim.GetAvailableDirections();

        // Train starts facing East, so West (opposite) should NOT be available
        Assert.IsFalse(available.Contains(PureGridDirection.West),
            "Opposite direction should not be in available directions");

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GameConstants_BoatCapacity_Is10()
    {
        Assert.AreEqual(10, GameConstants.BoatCapacity);
    }
}
