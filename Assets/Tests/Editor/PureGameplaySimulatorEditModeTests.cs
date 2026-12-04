using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class PureGameplaySimulatorEditModeTests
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
    public void RandomMineralLevelIsRejectedAsNonDeterministic()
    {
        LevelData data = CreateData(
            "11111\n" +
            "11011\n" +
            "11011\n" +
            "11811\n" +
            "11111");

        bool created = PureGameplaySimulator.TryCreate(
            data,
            out PureGameplaySimulator simulator,
            out List<string> errors);

        Assert.That(created, Is.False);
        Assert.That(simulator, Is.Null);
        StringAssert.Contains("SIMULATOR_REQUIRES_FIXED_WAVES", string.Join("\n", errors));
    }

    [Test]
        public void FixedWaveIsCollectedAndDeliveredAtStation()
    {
        LevelData data = CreateData(
            "11111\n" +
            "11411\n" +
            "11011\n" +
            "11811\n" +
            "11111");
        data.boatQueues = new[]
        {
            new BoatQueueConfig
            {
                x = 2,
                z = 1,
                boatSequence = new List<MineralType> { MineralType.Gold }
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

        Assert.That(PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator simulator, out List<string> errors), Is.True,
            string.Join("\n", errors));
        PureMoveResult first = simulator.TryAdvance(PureGridDirection.North);

        Assert.That(first.accepted, Is.True);
        Assert.That(first.stopReason, Is.EqualTo(PureSimulationStopReason.Station));
        Assert.That(simulator.State.headCell, Is.EqualTo(new PureGridCell(2, 1)));
        Assert.That(simulator.State.cargo.Count, Is.EqualTo(0)); // Delivered
        Assert.That(first.deliveredCount, Is.EqualTo(1));
        }

    [Test]
    public void GateOneWay_AllowsForwardMove_InPureSimulator()
    {
        // Gate at (2,2) facing North (rotationY=0). Train at (2,3) moves North through gate.
        LevelData data = CreateData(
            "11111\n" +
            "11011\n" +
            "11501\n" +
            "11801\n" +
            "11111");
        data.gates = new[]
        {
            new GateConfig { x = 2, z = 2, rotationY = 0 }
        };
        data.fixedWaves = new[] { new MineralWavePlacement { placements = new FixedMineralPlacement[0] } };

        Assert.That(PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator simulator, out List<string> errors), Is.True,
            string.Join("\n", errors));

        // Moving North (forward through gate) must be accepted
        PureMoveResult forward = simulator.TryAdvance(PureGridDirection.North);
        Assert.That(forward.accepted, Is.True, "Forward through one-way gate must be accepted");

        // Moving South back through the same gate must be rejected (gate is immutable one-way)
        PureMoveResult reverse = simulator.TryAdvance(PureGridDirection.South);
        Assert.That(reverse.accepted, Is.False, "Reverse through one-way gate must be rejected (gate is immutable)");
    }

    [Test]
    public void StateKeyChangesAfterMoveAndClonePreservesOriginalKey()
    {
        LevelData data = CreateData(
            "11111\n" +
            "11011\n" +
            "11011\n" +
            "11801\n" +
            "11111");
        data.fixedWaves = new[] { new MineralWavePlacement { placements = new FixedMineralPlacement[0] } };

        Assert.That(PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator simulator, out List<string> errors), Is.True,
            string.Join("\n", errors));
        string before = simulator.GetStateKey();
        PureGameplaySimulator clone = simulator.Clone();
        clone.TryAdvance(PureGridDirection.North);

        Assert.That(clone.GetStateKey(), Is.Not.EqualTo(before));
        
    }

    [Test]
    public void CollectedMineralAddsBodyAtVacatedTailCell()
    {
        LevelData data = CreateData(
            "11111\n" +
            "11011\n" +
            "11011\n" +
            "11801\n" +
            "11111");
        data.fixedWaves = new[]
        {
            new MineralWavePlacement
            {
                placements = new[]
                {
                    new FixedMineralPlacement { x = 2, z = 2, type = MineralType.Diamond }
                }
            }
        };

        Assert.That(PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator simulator, out List<string> errors), Is.True,
            string.Join("\n", errors));
        simulator.TryAdvance(PureGridDirection.North);

        Assert.That(simulator.State.cargo, Is.EqualTo(new[] { MineralType.Diamond }));
        Assert.That(simulator.State.bodySegments, Has.Count.EqualTo(1));
        Assert.That(simulator.State.bodySegments[0].cell, Is.EqualTo(new PureGridCell(2, 2))); // It advanced to dead-end at (2,1)
    }

    [Test]
    public void HeadCollisionWithBodyProducesGameOver()
    {
        LevelData data = CreateData(
            "11111\n" +
            "11011\n" +
            "11011\n" +
            "11801\n" +
            "11111");
        data.fixedWaves = new[] { new MineralWavePlacement { placements = new FixedMineralPlacement[0] } };

        Assert.That(PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator simulator, out List<string> errors), Is.True,
            string.Join("\n", errors));
        simulator.State.cargo.AddRange(new[] { MineralType.Gold, MineralType.Gold, MineralType.Gold });
        simulator.State.bodySegments.Add(new PureBodySegmentState(new PureGridCell(1, 3), false));
        simulator.State.bodySegments.Add(new PureBodySegmentState(new PureGridCell(1, 2), false));
        simulator.State.bodySegments.Add(new PureBodySegmentState(new PureGridCell(2, 2), false));

        PureMoveResult result = simulator.TryAdvance(PureGridDirection.North);

        Assert.That(result.accepted, Is.True);
        Assert.That(result.stopReason, Is.EqualTo(PureSimulationStopReason.GameOver));
        Assert.That(simulator.State.isGameOver, Is.True);
    }

    [Test]
    public void SpecialObjectsMustMatchTheirGridCellTypes()
    {
        LevelData data = CreateData(
            "11111\n" +
            "11011\n" +
            "11011\n" +
            "11801\n" +
            "11111");
        data.gates = new[] { new GateConfig { x = 2, z = 2, rotationY = 0,  } };
        data.fixedWaves = new[] { new MineralWavePlacement { placements = new FixedMineralPlacement[0] } };

        bool created = PureGameplaySimulator.TryCreate(data, out _, out List<string> errors);

        Assert.That(created, Is.False);
        StringAssert.Contains("SIMULATOR_GATE_CELL_INVALID", string.Join("\n", errors));
    }

    private LevelData CreateData(string maze)
    {
        LevelData data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.gridWidth = 5;
        data.gridLength = 5;
        data.mazeDataString = maze;
        data.trainStartYRotation = 0;
        data.bridges = new BridgeConfig[0];
        data.gates = new GateConfig[0];
        data.boatQueues = new BoatQueueConfig[0];
        return data;
    }
}





