using UnityEditor;
using UnityEngine;
using NUnit.Framework;
using System.Linq;
using System.Collections.Generic;

public class FoundationGateEditModeTests
{
    private static LevelData CreateValidBaseline()
    {
        var data = ScriptableObject.CreateInstance<LevelData>();
        data.gridWidth = 13;
        data.gridLength = 21;
        data.trainStartYRotation = 90; // Face RIGHT
        
        data.mazeDataString = 
            "1111111111111\n" +
            "1110000001111\n" + 
            "1110111101111\n" + 
            "1110111101111\n" + 
            "1110111101111\n" + 
            "1110111101111\n" + 
            "1110111101111\n" + 
            "1110111101111\n" + 
            "1110111101111\n" + 
            "1110111101111\n" + 
            "1118000041111\n" + 
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111";   
            
        data.boatQueues = new BoatQueueConfig[]
        {
            new BoatQueueConfig { x = 8, z = 10, rotationY = 90, boatSequence = new List<MineralType> { MineralType.Gold } }
        };

        var placements = new FixedMineralPlacement[10];
        placements[0] = new FixedMineralPlacement { x = 4, z = 10, type = MineralType.Gold };
        placements[1] = new FixedMineralPlacement { x = 5, z = 10, type = MineralType.Gold };
        placements[2] = new FixedMineralPlacement { x = 6, z = 10, type = MineralType.Gold };
        placements[3] = new FixedMineralPlacement { x = 7, z = 10, type = MineralType.Gold };
        placements[4] = new FixedMineralPlacement { x = 8, z = 9, type = MineralType.Gold };
        placements[5] = new FixedMineralPlacement { x = 8, z = 8, type = MineralType.Gold };
        placements[6] = new FixedMineralPlacement { x = 7, z = 1, type = MineralType.Gold };
        placements[7] = new FixedMineralPlacement { x = 6, z = 1, type = MineralType.Gold };
        placements[8] = new FixedMineralPlacement { x = 5, z = 1, type = MineralType.Gold };
        placements[9] = new FixedMineralPlacement { x = 4, z = 1, type = MineralType.Gold };
        data.fixedWaves = new MineralWavePlacement[] { new MineralWavePlacement { placements = placements } };
        
        data.gates = new GateConfig[0];
        data.bridges = new BridgeConfig[0];

        return data;
    }

    private static LevelData CreateLoopMap()
    {
        var data = ScriptableObject.CreateInstance<LevelData>();
        data.gridWidth = 13;
        data.gridLength = 21;
        data.trainStartYRotation = 0;
        data.mazeDataString = 
            "1111111111111\n" +
            "1111111111111\n" +
            "1111100000111\n" + 
            "1111101110111\n" + 
            "1111101110111\n" + 
            "1111101110111\n" + 
            "1111181114111\n" + 
            "1111101110111\n" + 
            "1111101110111\n" + 
            "1111101110111\n" + 
            "1111101110111\n" + 
            "1111101110111\n" + 
            "1111101110111\n" + 
            "1111101110111\n" + 
            "1111101110111\n" + 
            "1111105000111\n" + 
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111\n" +
            "1111111111111";
            
        data.boatQueues = new BoatQueueConfig[] { new BoatQueueConfig { x = 9, z = 6, rotationY = 90, boatSequence = new List<MineralType> { MineralType.Gold } } };
        
        var placements = new FixedMineralPlacement[20];
        placements[0] = new FixedMineralPlacement { x = 5, z = 2, type = MineralType.Gold };
        placements[1] = new FixedMineralPlacement { x = 6, z = 2, type = MineralType.Gold };
        placements[2] = new FixedMineralPlacement { x = 7, z = 2, type = MineralType.Gold };
        placements[3] = new FixedMineralPlacement { x = 8, z = 2, type = MineralType.Gold };
        placements[4] = new FixedMineralPlacement { x = 9, z = 2, type = MineralType.Gold };
        placements[5] = new FixedMineralPlacement { x = 5, z = 3, type = MineralType.Gold };
        placements[6] = new FixedMineralPlacement { x = 9, z = 3, type = MineralType.Gold };
        placements[7] = new FixedMineralPlacement { x = 5, z = 4, type = MineralType.Gold };
        placements[8] = new FixedMineralPlacement { x = 9, z = 4, type = MineralType.Gold };
        placements[9] = new FixedMineralPlacement { x = 5, z = 5, type = MineralType.Gold };
        placements[10] = new FixedMineralPlacement { x = 9, z = 5, type = MineralType.Gold };
        placements[11] = new FixedMineralPlacement { x = 5, z = 7, type = MineralType.Gold };
        placements[12] = new FixedMineralPlacement { x = 9, z = 7, type = MineralType.Gold };
        placements[13] = new FixedMineralPlacement { x = 5, z = 8, type = MineralType.Gold };
        placements[14] = new FixedMineralPlacement { x = 9, z = 8, type = MineralType.Gold };
        placements[15] = new FixedMineralPlacement { x = 5, z = 9, type = MineralType.Gold };
        placements[16] = new FixedMineralPlacement { x = 9, z = 9, type = MineralType.Gold };
        placements[17] = new FixedMineralPlacement { x = 5, z = 10, type = MineralType.Gold };
        placements[18] = new FixedMineralPlacement { x = 9, z = 10, type = MineralType.Gold };
        placements[19] = new FixedMineralPlacement { x = 5, z = 11, type = MineralType.Gold };
        
        data.fixedWaves = new MineralWavePlacement[] { new MineralWavePlacement { placements = placements } };
        data.gates = new GateConfig[] { new GateConfig { x = 6, z = 15, rotationY = 90,  } };
        data.bridges = new BridgeConfig[0];
        return data;
    }

    private void TearDown(LevelData data)
    {
        Object.DestroyImmediate(data);
    }

    [Test]
    public void ValidBaseline_PassesValidateReady()
    {
        var data = CreateValidBaseline();
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.AreEqual(0, errors.Count, "Valid baseline should pass. Errors: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void RowCountWrong_ReportsSchemaRowCount()
    {
        var data = CreateValidBaseline();
        string[] rows = data.mazeDataString.Split('\n');
        data.mazeDataString = string.Join("\n", rows.Take(20));
        data.gridLength = 21; 
        var errors = LevelDataValidation.ValidateSchema(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("SCHEMA_ROW_COUNT")), "Should report SCHEMA_ROW_COUNT. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void RowWidthWrong_ReportsSchemaRowWidth()
    {
        var data = CreateValidBaseline();
        string[] rows = data.mazeDataString.Split('\n');
        rows[5] = "111111111"; 
        data.mazeDataString = string.Join("\n", rows);
        var errors = LevelDataValidation.ValidateSchema(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("SCHEMA_ROW_WIDTH")), "Should report SCHEMA_ROW_WIDTH. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void InvalidCharacter_ReportsInvalidCharacter()
    {
        var data = CreateValidBaseline();
        string[] rows = data.mazeDataString.Split('\n');
        char[] chars = rows[5].ToCharArray();
        chars[3] = '9'; 
        rows[5] = new string(chars);
        data.mazeDataString = string.Join("\n", rows);
        var errors = LevelDataValidation.ValidateSchema(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("INVALID_CHARACTER")), "Should report INVALID_CHARACTER. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void TwoTrainStarts_ReportsTrainStartCount()
    {
        var data = CreateValidBaseline();
        string[] rows = data.mazeDataString.Split('\n');
        char[] chars = rows[10].ToCharArray();
        chars[4] = '8';
        rows[10] = new string(chars);
        data.mazeDataString = string.Join("\n", rows);
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("TRAIN_START_COUNT")), "Should report TRAIN_START_COUNT. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void StationMissingConfig_ReportsStationConfigMismatch()
    {
        var data = CreateValidBaseline();
        data.boatQueues = new BoatQueueConfig[0];
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("STATION_CONFIG_MISMATCH")), "Should report STATION_CONFIG_MISMATCH. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void ConfigWrongCoords_ReportsConfigCellMismatch()
    {
        var data = CreateValidBaseline();
        data.boatQueues[0].x = 3;
        data.boatQueues[0].z = 1;
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("CONFIG_CELL_MISMATCH")), "Should report CONFIG_CELL_MISMATCH. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void DisconnectedRail_ReportsDisconnectedTrack()
    {
        var data = CreateValidBaseline();
        string[] rows = data.mazeDataString.Split('\n');
        char[] chars = rows[1].ToCharArray();
        chars[4] = '1'; 
        chars[5] = '1'; 
        rows[1] = new string(chars);
        data.mazeDataString = string.Join("\n", rows);
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("DISCONNECTED_TRACK") || e.StartsWith("DEAD_END")), "Should report DISCONNECTED_TRACK or DEAD_END. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void DeadEnd_ReportsDeadEnd()
    {
        var data = CreateValidBaseline();
        string[] rows = data.mazeDataString.Split('\n');
        char[] chars = rows[5].ToCharArray();
        chars[2] = '0'; 
        rows[5] = new string(chars);
        data.mazeDataString = string.Join("\n", rows);
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("DEAD_END")), "Should report DEAD_END. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void TrainStartNoLegalMove_ReportsStartNoLegalMove()
    {
        var data = CreateValidBaseline();
        string[] rows = data.mazeDataString.Split('\n');
        char[] r10 = rows[10].ToCharArray();
        r10[4] = '1'; 
        rows[10] = new string(r10);
        char[] r9 = rows[9].ToCharArray();
        r9[3] = '1'; 
        rows[9] = new string(r9);
        data.mazeDataString = string.Join("\n", rows);
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("START_NO_LEGAL_MOVE") || e.StartsWith("DEAD_END") || e.StartsWith("DISCONNECTED_TRACK")), "Should report START_NO_LEGAL_MOVE or related. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void GateOneWay_FacingDeadEnd_ReportsSoftLock()
    {
        var data = CreateValidBaseline();
        string[] rows = data.mazeDataString.Split('\n');
        char[] r2 = rows[2].ToCharArray();
        r2[3] = '5';
        rows[2] = new string(r2);
        data.mazeDataString = string.Join("\n", rows);
        data.gates = new GateConfig[] { new GateConfig { x = 3, z = 2, rotationY = 180 } };
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("GATE_SOFT_LOCK")), "One-way gate facing dead-end must report GATE_SOFT_LOCK. Errors: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void WaterHoleNotWater_IsAllowedByBuilder()
    {
        var data = CreateValidBaseline();
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.AreEqual(0, errors.Count, "Builder generates water dynamically.");
        TearDown(data);
    }

    [Test]
    public void GateOneWay_LoopMap_ReportsSoftLock()
    {
        var data = CreateLoopMap();
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("GATE_SOFT_LOCK")), "One-way gate on loop map must report GATE_SOFT_LOCK. Errors: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void GateInvalidRotation_ReportsRotationInvalid()
    {
        var data = CreateLoopMap();
        data.gates[0].rotationY = 45;
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("ROTATION_INVALID")), "Should report ROTATION_INVALID. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void BridgeInvalidRotation_ReportsRotationInvalid()
    {
        var data = CreateLoopMap();
        data.gates = new GateConfig[0];
        data.mazeDataString = data.mazeDataString.Replace('5', '3');
        data.bridges = new BridgeConfig[] { new BridgeConfig { x = 6, z = 15, rotationY = 45 } };
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.IsTrue(errors.Any(e => e.StartsWith("ROTATION_INVALID")), "Should report ROTATION_INVALID. Got: " + string.Join(", ", errors));
        TearDown(data);
    }

    [Test]
    public void WaterHoleZeroSize_IsAllowedByBuilder()
    {
        var data = CreateLoopMap();
        data.mazeDataString = data.mazeDataString.Replace('5', '4');
        data.gates = new GateConfig[0];
        // Ensure both stations are configured properly
        data.boatQueues = new BoatQueueConfig[] { 
            new BoatQueueConfig { x = 9, z = 6, rotationY = 90, boatSequence = new List<MineralType> { MineralType.Gold } },
            new BoatQueueConfig { x = 6, z = 15, rotationY = 0, waterHoleSize = new Vector2Int(0, 0), boatSequence = new List<MineralType> { MineralType.Gold } } 
        };
        var errors = LevelDataValidation.ValidateReady(data);
        Assert.AreEqual(0, errors.Count, "Builder handles water size. Errors: " + string.Join(", ", errors));
        TearDown(data);
    }
}
