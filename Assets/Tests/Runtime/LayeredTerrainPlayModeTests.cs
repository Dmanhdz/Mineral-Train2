using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;

public class LayeredTerrainPlayModeTests
{
    [UnityTest]
    public IEnumerator TestLayeredTerrainGeneration()
    {
        // 1. Load the real Gameplay scene
        yield return SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Single);
        yield return new WaitForSeconds(0.5f); // Wait for LevelLoader to do its job

        // 2. Find LevelGenerator and assert Settings
        var lg = Object.FindFirstObjectByType<LevelGenerator>();
        Assert.IsNotNull(lg, "LevelGenerator must exist in scene");
                Assert.AreEqual(TerrainMode.RoundedLayered, lg.terrainMode, "terrainMode must be RoundedLayered");
        Assert.IsNotNull(lg.roundedTerrainSettings, "roundedTerrainSettings must not be null");

        // 3. Find GeneratedLevel
        var generatedLevel = GameObject.Find("GeneratedLevel");
        Assert.IsNotNull(generatedLevel, "GeneratedLevel must be created");

                // 4. Assert RoundedLayeredTerrain structure
        var layeredRoot = generatedLevel.transform.Find("Environment/RoundedLayeredTerrain");
        Assert.IsNotNull(layeredRoot, "RoundedLayeredTerrain must exist under Environment");

        var baseFloor = layeredRoot.Find("BaseFloor");
        Assert.IsNotNull(baseFloor, "BaseFloor must exist");
        
        var raisedGround = layeredRoot.Find("RaisedGround");
        Assert.IsNotNull(raisedGround, "RaisedGround must exist");

        // 5. Check Y heights
                float expectedPathY = lg.roundedTerrainSettings.pathTopY;
        float expectedRaisedY = lg.roundedTerrainSettings.raisedTopY;
        
        // Due to the way meshes are built, the top vertices will match these. 
        // We can check if train starts at the correct height relative to path
        var train = GameObject.Find("TrainHead");
        if (train != null)
        {
            Assert.GreaterOrEqual(train.transform.position.y, expectedPathY, "Train must not sink below path");
        }

        // 6. Check duplicates
        var duplicateRoots = Object.FindObjectsByType<LevelGenerator>(FindObjectsSortMode.None);
        Assert.AreEqual(1, duplicateRoots.Length, "Only one LevelGenerator should exist");
    }

    [UnityTest]
    public IEnumerator SyntheticGrid_GeometryCheck()
    {
        yield return SceneManager.LoadSceneAsync("Gameplay");
        yield return null;

        var lg = Object.FindFirstObjectByType<LevelGenerator>();
        Assert.IsNotNull(lg);
        if (lg.waterMaterial == null) {
            lg.waterMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        }

        var syntheticData = ScriptableObject.CreateInstance<LevelData>();
        syntheticData.fixedWaves = new MineralWavePlacement[] { new MineralWavePlacement { placements = new FixedMineralPlacement[] { new FixedMineralPlacement { x = 6, z = 10, type = MineralType.Gold } } } };
        var _fixedWaves = new MineralWavePlacement[] { new MineralWavePlacement { placements = new FixedMineralPlacement[] { new FixedMineralPlacement { x = 6, z = 10, type = MineralType.Gold } } } };
                syntheticData.gridWidth = 13;
        syntheticData.gridLength = 21;
        syntheticData.isLegacyRandomMode = true;
        
        string[] rows = new string[21];
        for(int i=0; i<21; i++) rows[i] = "1111111111111"; // All raised by default
        
        // A valid 8x8 track loop to pass ValidateReady and test 4 rotations
        rows[1]  = "1111121111111"; // rot 0: z-1 (World Z+)
        rows[2]  = "1180040000011"; // (2,2)='8', (5,2)='4'
        rows[3]  = "1101111111011";
        rows[4]  = "1101111111011";
        rows[5]  = "1241111111421"; // (2,5)='4', water (1,5). (10,5)='4', water (11,5).
        rows[6]  = "1101111111011";
        rows[7]  = "1101111111011";
        rows[8]  = "1101111111011";
        rows[9]  = "1101111111011";
        rows[10] = "1100040000011"; // (5,10)='4'
        rows[11] = "1111121111111"; // rot 180: z+1 (World Z-)

        syntheticData.mazeDataString = string.Join("\n", rows);
        syntheticData.boatQueues = new BoatQueueConfig[] {
                        new BoatQueueConfig { x = 5, z = 2, rotationY = 0, boatSpawnOffset = new Vector3(0, 0, 1.25f), boatSequence = new System.Collections.Generic.List<MineralType> { MineralType.Gold } },
            new BoatQueueConfig { x = 10, z = 5, rotationY = 90, boatSpawnOffset = new Vector3(0, 0, 1.25f), boatSequence = new System.Collections.Generic.List<MineralType> { MineralType.Gold } },
            new BoatQueueConfig { x = 5, z = 10, rotationY = 180, boatSpawnOffset = new Vector3(0, 0, 1.25f), boatSequence = new System.Collections.Generic.List<MineralType> { MineralType.Gold } },
            new BoatQueueConfig { x = 2, z = 5, rotationY = -90, boatSpawnOffset = new Vector3(0, 0, 1.25f), boatSequence = new System.Collections.Generic.List<MineralType> { MineralType.Gold } }
        };

        var old = GameObject.Find("GeneratedLevel");
        if (old != null) Object.Destroy(old);
        yield return null;

        var root = lg.Build(syntheticData);
        Assert.IsNotNull(root);

                var raisedObj = root.transform.Find("Environment/RoundedLayeredTerrain/RaisedGround");
        var baseObj = root.transform.Find("Environment/RoundedLayeredTerrain/BaseFloor");
        
        var raisedMesh = raisedObj.GetComponent<MeshFilter>().mesh;
        var baseMesh = baseObj.GetComponent<MeshFilter>().mesh;

        Assert.Greater(raisedMesh.vertexCount, 0);
        Assert.Greater(baseMesh.vertexCount, 0);

        // Check if there are water holes
        var holes = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
        int holeCount = 0;
        foreach (var h in holes) { if (h.name.StartsWith("WaterHole_")) holeCount++; }
        Assert.AreEqual(4, holeCount, "Should create exactly 4 targeted WaterHoles for 4 stations");

        var waterBase = GameObject.Find("WaterBase");
        Assert.IsNull(waterBase, "Ocean waterbase should NOT exist");

        // Verify Y limits on raised mesh
        float minY = float.MaxValue;
        foreach (var v in raisedMesh.vertices) if (v.y < minY) minY = v.y;
        Assert.AreEqual(0.0f, minY, 0.01f, "RaisedGround bottom must be exactly pathTopY (0.00)");
    }
}

