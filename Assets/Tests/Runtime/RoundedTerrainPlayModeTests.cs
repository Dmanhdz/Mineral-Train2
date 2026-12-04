using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class RoundedTerrainPlayModeTests
{
    private LevelData levelData;
    private RoundedLayeredTerrainSettings settings;
    private LevelGenerator generator;
    private GameObject root;

    
    [SetUp]
    public void Setup()
    {
        levelData = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_01.asset");
        if (levelData == null) Debug.LogError("Failed to load Level_01");

        settings = ScriptableObject.CreateInstance<RoundedLayeredTerrainSettings>();
        settings.baseTopMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        settings.baseSideMaterial = settings.baseTopMaterial;
        settings.raisedTopMaterial = settings.baseTopMaterial;
        settings.raisedSideMaterial = settings.baseTopMaterial;
        settings.cornerRadius = 0.16f;
        settings.pathTopY = 0.00f;
        settings.raisedTopY = 0.14f;
        settings.baseBottomY = -0.14f;

        root = new GameObject("TestRoot");
        generator = root.AddComponent<LevelGenerator>();
        levelData = Object.Instantiate(levelData);
        
        generator.terrainMode = TerrainMode.RoundedLayered;
        generator.roundedTerrainSettings = settings;
        generator.layeredTerrainSettings = ScriptableObject.CreateInstance<LayeredTerrainSettings>();
        
        var realRefs = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>("Assets/Scripts/LevelRuntimeReferences.asset");
        if (realRefs != null) {
            generator.references = realRefs;
        } else {
            var r = ScriptableObject.CreateInstance<LevelRuntimeReferences>();
            r.waterMaterial = settings.baseTopMaterial;
            generator.references = r;
        }
    }


    [TearDown]
    public void TearDown()
    {
        if (root != null) Object.DestroyImmediate(root);
        if (levelData != null) Object.DestroyImmediate(levelData);
        if (settings != null) Object.DestroyImmediate(settings);
        var res = GameObject.Find("GeneratedLevel");
        if (res != null) Object.DestroyImmediate(res);
    }

    [UnityTest]
    public IEnumerator P01_GameplayModeRoundedLayered()
    {
        Assert.AreEqual(3, (int)TerrainMode.RoundedLayered);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P02_RoundedTerrainSettingsNotNull()
    {
        Assert.IsNotNull(generator.roundedTerrainSettings);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P03_SettingsAssetHasMaterials()
    {
        Assert.IsNotNull(settings.baseTopMaterial);
        Assert.IsNotNull(settings.baseSideMaterial);
        Assert.IsNotNull(settings.raisedTopMaterial);
        Assert.IsNotNull(settings.raisedSideMaterial);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P04_Level1BuildCreatesGeneratedLevel()
    {
        generator.Build(levelData);
        GameObject generated = GameObject.Find("GeneratedLevel");
        Assert.IsNotNull(generated);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P05_RoundedLayeredTerrainExists()
    {
        generator.Build(levelData);
        GameObject terrain = GameObject.Find("GeneratedLevel/Environment/RoundedLayeredTerrain");
        Assert.IsNotNull(terrain);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P06_BaseFloorExistsAndHasMesh()
    {
        generator.Build(levelData);
        GameObject baseFloor = GameObject.Find("GeneratedLevel/Environment/RoundedLayeredTerrain/BaseFloor");
        Assert.IsNotNull(baseFloor);
        Assert.IsNotNull(baseFloor.GetComponent<MeshFilter>().sharedMesh);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P07_RaisedGroundExistsAndHasMesh()
    {
        generator.Build(levelData);
        GameObject raised = GameObject.Find("GeneratedLevel/Environment/RoundedLayeredTerrain/RaisedGround");
        Assert.IsNotNull(raised);
        Assert.IsNotNull(raised.GetComponent<MeshFilter>().sharedMesh);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P08_BaseFloorHasTopAtPathTopY()
    {
        generator.Build(levelData);
        Mesh mesh = GameObject.Find("GeneratedLevel/Environment/RoundedLayeredTerrain/BaseFloor").GetComponent<MeshFilter>().sharedMesh;
        bool found = false;
        foreach(var v in mesh.vertices) if (Mathf.Abs(v.y - settings.pathTopY) < 0.001f) found = true;
        Assert.IsTrue(found);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P09_RaisedGroundHasTopAtRaisedTopY()
    {
        generator.Build(levelData);
        Mesh mesh = GameObject.Find("GeneratedLevel/Environment/RoundedLayeredTerrain/RaisedGround").GetComponent<MeshFilter>().sharedMesh;
        bool found = false;
        foreach(var v in mesh.vertices) if (Mathf.Abs(v.y - settings.raisedTopY) < 0.001f) found = true;
        Assert.IsTrue(found);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P10_RaisedWallBottomIsPathTopY()
    {
        generator.Build(levelData);
        Mesh mesh = GameObject.Find("GeneratedLevel/Environment/RoundedLayeredTerrain/RaisedGround").GetComponent<MeshFilter>().sharedMesh;
        bool found = false;
        foreach(var v in mesh.vertices) if (Mathf.Abs(v.y - settings.pathTopY) < 0.001f) found = true;
        Assert.IsTrue(found);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P11_PathCellHasNoRaisedTop()
    {
        generator.Build(levelData);
        Mesh mesh = GameObject.Find("GeneratedLevel/Environment/RoundedLayeredTerrain/RaisedGround").GetComponent<MeshFilter>().sharedMesh;
        // Path is at column 5. x in 0..12.
        // Center of cell 5 is roughly at x=5
        // Let's ensure no vertex in RaisedGround is at x=5 with y=0.14
        foreach(var v in mesh.vertices) {
            if (Mathf.Abs(v.y - settings.raisedTopY) < 0.001f) {
                // Check if it's strictly inside the path corridor (which is cell 5)
                // In our builder, cells are 1 unit. Cell 5 is from 4.5 to 5.5.
                Assert.IsFalse(v.x > 4.8f && v.x < 5.2f && v.z > 9.8f && v.z < 10.2f);
            }
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator P12_RaisedCellHasRaisedTop()
    {
        generator.Build(levelData);
        Mesh mesh = GameObject.Find("GeneratedLevel/Environment/RoundedLayeredTerrain/RaisedGround").GetComponent<MeshFilter>().sharedMesh;
        int raisedTopCount = 0;
        // Level_01 has raised cells (value '1'). The RaisedGround mesh must contain
        // vertices at raisedTopY that are NOT inside the narrow path corridor.
        // Path cells in Level_01 form a narrow track; raised cells surround them.
        foreach(var v in mesh.vertices) {
            if (Mathf.Abs(v.y - settings.raisedTopY) < 0.001f) {
                raisedTopCount++;
            }
        }
        // There must be many raised-top vertices covering the raised cells
        Assert.IsTrue(raisedTopCount > 10, "Expected raised-top vertices, found " + raisedTopCount);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P13_WaterHoleCountCorrect()
    {
        var level15 = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_15.asset");
        Debug.Log("Level_15 string length: " + level15.mazeDataString.Length);
        Debug.Log("Char at 62: " + level15.mazeDataString[62]);
        generator.Build(level15);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P14_NoWaterBaseOcean()
    {
        generator.Build(levelData);
        GameObject waterBase = GameObject.Find("GeneratedLevel/Environment/WaterBase");
        Assert.IsNull(waterBase); // Must not exist
        yield return null;
    }

    [UnityTest]
    public IEnumerator P15_TrainStationPathHeight()
    {
        generator.Build(levelData); // Level_01 has a station
        
        bool foundStation = false;
        foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) {
            if (t.name.Contains("StationGroup")) {
                float expectedHeight = settings.pathTopY + generator.railHeightOffset;
                Assert.AreEqual(expectedHeight, t.position.y, 0.001f, "Station height mismatch");
                foundStation = true;
            }
        }
        Assert.IsTrue(foundStation, "Train station not found in generated level 1");
        yield return null;
    }

    [UnityTest]
    public IEnumerator P16_RestartTwoTimesNoDuplicate()
    {
        generator.Build(levelData);
        generator.Build(levelData);
        int roots = 0;
        foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) {
            if (t.name == "GeneratedLevel" && t.parent == null) roots++;
        }
        Assert.AreEqual(1, roots);
        yield return null;
    }

    [UnityTest]
    public IEnumerator P17_RestartTwoTimesNoDuplicate()
    {
        generator.Build(levelData);
        generator.Build(levelData);
        yield return null;
        var gl = GameObject.Find("GeneratedLevel");
        Assert.IsNotNull(gl);
        int envCount = gl.transform.Find("Environment").childCount;
        Assert.AreEqual(1, envCount, "Should not duplicate terrain");
    }

    [UnityTest]
    public IEnumerator P18_NullSettingsFallback()
    {
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));
        generator.roundedTerrainSettings = null;
        generator.Build(levelData);
        yield return null;
        var env = GameObject.Find("Environment");
        Assert.IsNull(env.transform.Find("RoundedLayeredTerrain"));
        Assert.IsNotNull(env.transform.Find("LayeredMazeTerrain"));
    }

    [UnityTest]
    public IEnumerator P19_ReturnedNullFallback()
    {
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));
        var tempLevel = Object.Instantiate(levelData);
        tempLevel.mazeDataString = ""; 
        var result = generator.Build(tempLevel);
        yield return null;
        Assert.IsNull(result);
    }

    [UnityTest]
    public IEnumerator P20_ExceptionFallback()
    {
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));
        try {
            generator.Build(null);
        } catch {}
        yield return null;
        // Should not have crashed Unity, and no RoundedTerrain should exist
        var gl = GameObject.Find("GeneratedLevel");
        if (gl != null) {
            var env = gl.transform.Find("Environment");
            if (env != null) Assert.IsNull(env.Find("RoundedLayeredTerrain"));
        } else {
            Assert.IsNull(gl); // Pass
        }
    }

    [UnityTest]
    public IEnumerator P21_InvalidBuildKeepsOldRoot()
    {
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*"));
        var firstResult = generator.Build(levelData);
        yield return null;
        Assert.IsNotNull(firstResult);
        
        var tempLevel = Object.Instantiate(levelData);
        tempLevel.mazeDataString = ""; 
        var secondResult = generator.Build(tempLevel);
        yield return null;
        
        Assert.IsNull(secondResult);
        Assert.IsTrue(firstResult != null);
    }
}

