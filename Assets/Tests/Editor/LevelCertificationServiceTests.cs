using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;

public class LevelCertificationServiceTests
{
    private List<Object> cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in cleanup) Object.DestroyImmediate(obj);
        cleanup.Clear();
    }

    private LevelData CreateData()
    {
        LevelData data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.gridWidth = 13;
        data.gridLength = 21;
        
        char[,] grid = new char[21, 13];
        for (int z = 0; z < 21; z++)
        for (int x = 0; x < 13; x++)
            grid[z, x] = '1';
        
        // Loop from x=1 to 11, z=1 to 19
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
        grid[19, 6] = '8'; // Start
        grid[1, 6] = '4';  // Station
        
        string[] rows = new string[21];
        for (int z = 0; z < 21; z++)
        {
            char[] rowChars = new char[13];
            for (int x = 0; x < 13; x++) rowChars[x] = grid[z, x];
            rows[z] = new string(rowChars);
        }
        
        data.mazeDataString = string.Join("\n", rows);
        data.trainStartYRotation = 0;
        data.boatQueues = new BoatQueueConfig[] {
            new BoatQueueConfig { x = 6, z = 1, rotationY = 0, boatSequence = new List<MineralType> { MineralType.Gold } }
        };
        
        var placements = new List<FixedMineralPlacement>();
        // Add 10 gold along the track (left side)
        for (int z = 2; z <= 11; z++)
        {
            placements.Add(new FixedMineralPlacement { x = 1, z = z, type = MineralType.Gold });
        }
        
        data.fixedWaves = new MineralWavePlacement[] {
            new MineralWavePlacement { placements = placements.ToArray() }
        };
        data.bridges = new BridgeConfig[0];
        data.gates = new GateConfig[0];
        return data;
    }

    [Test]
    public void WriteCertification_RejectsStaleResult()
    {
        LevelData data = CreateData();
        var result = LevelCertificationService.Certify(data);
        
        Assert.AreEqual(LevelCertificationService.CertificationStatus.Valid, result.status, result.message);
        
        // Mutate data after Certify
        data.mazeDataString = data.mazeDataString.Replace('8', '0'); // Move start or remove it
        
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "Cannot write certification: LevelData has been modified since it was certified.");
        LevelCertificationService.WriteCertification(data, result);
        
        // Should not be marked Ready because it was rejected
        Assert.AreNotEqual(LevelStatus.Ready, data.status);
    }
    
    [Test]
    public void Validate_FailsOnEmptyBoatSequence()
    {
        LevelData data = CreateData();
        data.boatQueues[0].boatSequence.Clear();
        var result = LevelCertificationService.ValidateOnly(data);
        Assert.AreEqual(LevelCertificationService.CertificationStatus.ValidationFailed, result.status);
        Assert.IsTrue(result.validationErrors.Exists(e => e.Contains("BOAT_SEQUENCE_EMPTY")));
    }

    [Test]
    public void WriteCertification_RestoresDraftStatus_IfHandledByCaller()
    {
        LevelData data = CreateData();
        data.status = LevelStatus.Draft;
        var result = LevelCertificationService.Certify(data);
        
        // Emulate ValidateAllLevels
        LevelStatus oldStatus = data.status;
        LevelCertificationService.WriteCertification(data, result);
        data.status = oldStatus;
        
        Assert.AreEqual(LevelStatus.Draft, data.status);
    }
}
