using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using System.Text.RegularExpressions;

/// <summary>
/// PlayMode tests for Foundation Gate runtime generation and game flow.
/// These tests run in PlayMode and can yield frames.
/// </summary>
public class FoundationGatePlayModeTests
{
        private bool hadHighest;
    private int oldHighest;
    private bool hadSelected;
    private int oldSelected;

    [UnitySetUp]
    public System.Collections.IEnumerator SetUp()
    {
        hadHighest = PlayerPrefs.HasKey("HighestUnlockedLevel");
        oldHighest = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);

        hadSelected = PlayerPrefs.HasKey("SelectedLevel");
        oldSelected = PlayerPrefs.GetInt("SelectedLevel", 1);

        PlayerPrefs.SetInt("HighestUnlockedLevel", 1);
        PlayerPrefs.SetInt("SelectedLevel", 1);
        PlayerPrefs.Save();
        
        yield return null;
    }

    [UnityTearDown]
    public System.Collections.IEnumerator TearDownPrefs()
    {
        if (hadHighest)
            PlayerPrefs.SetInt("HighestUnlockedLevel", oldHighest);
        else
            PlayerPrefs.DeleteKey("HighestUnlockedLevel");

        if (hadSelected)
            PlayerPrefs.SetInt("SelectedLevel", oldSelected);
        else
            PlayerPrefs.DeleteKey("SelectedLevel");

        PlayerPrefs.Save();
        yield return null;
    }

    [UnityTearDown]
    public System.Collections.IEnumerator TearDown()
    {
        var markers = Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None);
        foreach (var m in markers) if (m != null) Object.DestroyImmediate(m.gameObject);
        
        var gens = Object.FindObjectsByType<LevelGenerator>(FindObjectsSortMode.None);
        foreach (var g in gens) if (g != null) Object.DestroyImmediate(g.gameObject);
        
        var loaders = Object.FindObjectsByType<LevelLoader>(FindObjectsSortMode.None);
        foreach (var l in loaders) if (l != null) Object.DestroyImmediate(l.gameObject);

        var gm = Object.FindObjectsByType<GameManager>(FindObjectsSortMode.None);
        foreach (var g in gm) if (g != null) Object.DestroyImmediate(g.gameObject);

        if (_prefabHolder != null) Object.DestroyImmediate(_prefabHolder);
        _prefabHolder = null;
        
        // Return to an empty scene if not already to prevent side effects
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Gameplay")
        {
            var op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(0);
            if (op != null) yield return op;
        }
        else
        {
            yield return null;
        }
    }
    

    // =========================================================================
    // Helper: Create a valid Level 1 clone in memory
    // =========================================================================
    private static LevelData CreateLevel1Clone()
    {
        var data = ScriptableObject.CreateInstance<LevelData>();
        data.fixedWaves = new MineralWavePlacement[] { new MineralWavePlacement { placements = new FixedMineralPlacement[] { new FixedMineralPlacement { x = 1, z = 2, type = MineralType.Gold }, new FixedMineralPlacement { x = 1, z = 3, type = MineralType.Gold }, new FixedMineralPlacement { x = 1, z = 4, type = MineralType.Gold }, new FixedMineralPlacement { x = 1, z = 5, type = MineralType.Gold }, new FixedMineralPlacement { x = 1, z = 6, type = MineralType.Gold }, new FixedMineralPlacement { x = 1, z = 7, type = MineralType.Gold }, new FixedMineralPlacement { x = 1, z = 8, type = MineralType.Gold }, new FixedMineralPlacement { x = 1, z = 9, type = MineralType.Gold }, new FixedMineralPlacement { x = 1, z = 10, type = MineralType.Gold }, new FixedMineralPlacement { x = 1, z = 11, type = MineralType.Gold } } } };
        
        data.schemaVersion = 1;
        data.status = LevelStatus.Ready;
        data.levelNumber = 1;
        data.levelName = "TestLevel1";
        data.mode = LevelMode.Normal;
        data.gridWidth = 13;
        data.gridLength = 21;

        string[] rows = new string[21];
        rows[0]  = "1111112111111";
        rows[1]  = "1000004000001";
        rows[2]  = "1011110111101";
        rows[3]  = "1011110111101";
        rows[4]  = "1011110111101";
        rows[5]  = "1011110111101";
        rows[6]  = "1011110111101";
        rows[7]  = "1011110111101";
        rows[8]  = "1011110111101";
        rows[9]  = "1011110111101";
        rows[10] = "1008000000001";
        rows[11] = "1011110111101";
        rows[12] = "1011110111101";
        rows[13] = "1011110111101";
        rows[14] = "1011110111101";
        rows[15] = "1011110111101";
        rows[16] = "1011110111101";
        rows[17] = "1011110111101";
        rows[18] = "1011110111101";
        rows[19] = "1000000000001";
        rows[20] = "1111111111111";
        data.mazeDataString = string.Join("\n", rows);
        data.trainStartYRotation = 0;

        data.minerals = new MineralSpawnConfig[]
        {
            new MineralSpawnConfig { type = MineralType.Gold, count = 10 }
        };
        data.mineralsPerWave = 5;

        data.boatQueues = new BoatQueueConfig[]
        {
            new BoatQueueConfig
            {
                x = 6, z = 1, rotationY = 0,
                boatSequence = new System.Collections.Generic.List<MineralType> { MineralType.Gold },
                dockStyle = 0,
                boatSpawnOffset = new Vector3(0, 0, 2.633f),
                waterHoleSize = new Vector2Int(1, 1),
                boatFloatHeight = -0.424f
            }
        };

                data.bridges = new BridgeConfig[0];
        data.gates = new GateConfig[0];
        data.certifiedCoreSolution = new System.Collections.Generic.List<PureGridDirection>
        {
            PureGridDirection.North
        };
        data.certifiedRulesVersion = LevelGameplayFingerprint.CurrentRulesVersion;
        data.certifiedGameplayFingerprint = LevelGameplayFingerprint.Compute(data);
        return data;
    }

    private static LevelData CreateDraftLevel()
    {
        var data = CreateLevel1Clone();
        data.status = LevelStatus.Draft;
        return data;
    }

    private static GameObject _prefabHolder;
    private static GameObject GetPrefabHolder() { if (_prefabHolder == null) { _prefabHolder = new GameObject("PrefabHolder"); _prefabHolder.SetActive(false); } return _prefabHolder; }
    private static GameObject CreateBasicCubePrefab(string name) { var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.parent = GetPrefabHolder().transform; return go; }
    private static GameObject CreateStationPrefab() { var go = new GameObject("StationGroup"); go.transform.parent = GetPrefabHolder().transform; var unload = GameObject.CreatePrimitive(PrimitiveType.Cube); unload.name = "UnloadStation"; unload.transform.parent = go.transform; unload.AddComponent<RailTag>(); var st = unload.AddComponent<UnloadStation3D>(); var bq = unload.AddComponent<BoatQueue3D>(); st.boatQueue = bq; var parkGo = new GameObject("ParkPosition"); parkGo.transform.parent = unload.transform; bq.parkPosition = parkGo.transform; var bridge = new GameObject("Bridge"); bridge.transform.parent = go.transform; return go; }
    private static GameObject CreateBoatPrefab() { var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "BoatPrefab"; go.transform.parent = GetPrefabHolder().transform; go.AddComponent<Boat3D>(); var visual = new GameObject("Visual"); visual.transform.parent = go.transform; return go; }
    private static GameObject CreateMineralPrefab() { var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "MineralPrefab"; go.transform.parent = GetPrefabHolder().transform; go.AddComponent<Mineral3D>(); return go; }
    private static GameObject CreateBridgePrefab() { var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "BridgePrefab"; go.transform.parent = GetPrefabHolder().transform;  return go; }
    private static GameObject CreateTrainPrefab() { var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "TrainPrefab"; go.transform.parent = GetPrefabHolder().transform; go.AddComponent<TrainController3D>(); return go; }

    private static LevelGenerator CreateGenerator()
    {
        var go = new GameObject("TestGenerator");
        var gen = go.AddComponent<LevelGenerator>();

        var refs = ScriptableObject.CreateInstance<LevelRuntimeReferences>();
        refs.woodTilePrefab = CreateBasicCubePrefab("TestWoodTile");
        refs.railPrefab = CreateBasicCubePrefab("TestRail");
        refs.trainPrefab = CreateTrainPrefab();
        refs.stationGroupPrefab = CreateStationPrefab();
        refs.boatPrefab = CreateBoatPrefab();
        refs.wagonPrefab = CreateBasicCubePrefab("TestWagon");
        refs.mineralPrefab = CreateMineralPrefab();
        refs.waterPrefab = CreateBasicCubePrefab("TestWater");
        refs.bridgePrefab = CreateBridgePrefab();
        refs.mineGatePrefab = CreateBasicCubePrefab("TestGate");

        var bq = refs.stationGroupPrefab.GetComponentInChildren<BoatQueue3D>(true);
        if (bq != null) bq.boatPrefab = refs.boatPrefab;

        gen.references = refs;
        gen.railHeightOffset = 0.21f;
        gen.unloadStationOffset = 0.03f;
        gen.dockHeightOffset = 0f;
        return gen;
    }
    
    // =========================================================================
    // TEST 1: No GeneratedLevel before build
    // =========================================================================
    [UnityTest]
    public IEnumerator BeforeBuild_NoGeneratedLevel()
    {
        
        yield return null;
        var markers = Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None);
        int activeCount = 0;
        foreach (var m in markers)
        {
            if (m != null && m.gameObject.activeInHierarchy) activeCount++;
        }
        Assert.AreEqual(0, activeCount);
    }

    // =========================================================================
    // TEST 2: Build returns non-null root
    // =========================================================================
    [UnityTest]
    public IEnumerator Build_ReturnsNonNullRoot()
    {
        var gen = CreateGenerator();
        var data = CreateLevel1Clone();

        yield return null; // Wait a frame for setup

        GameObject root = gen.Build(data);
        Assert.IsNotNull(root, "Build should return non-null root for valid data");
        Assert.AreEqual("GeneratedLevel", root.name);
        Assert.IsTrue(root.activeInHierarchy, "Root should be active after build");

        // Verify marker
        Assert.IsNotNull(root.GetComponent<GeneratedLevelMarker>(), "Root must have GeneratedLevelMarker");

        // Cleanup
        Object.Destroy(root);
        Object.Destroy(gen.gameObject);
        Object.Destroy(data);
        yield return null;
    }

    // =========================================================================
    // TEST 3: Build creates required objects
    // =========================================================================
    [UnityTest]
    public IEnumerator Build_CreatesRequiredObjects()
    {
        var gen = CreateGenerator();
        var data = CreateLevel1Clone();

        yield return null;

        GameObject root = gen.Build(data);
        Assert.IsNotNull(root);

        yield return null; // Wait for Start()

        var markers = root.GetComponentsInChildren<GeneratedLevelMarker>(true);
        Assert.AreEqual(1, markers.Length, "Exactly 1 GeneratedLevel");

        var trains = root.GetComponentsInChildren<TrainController3D>(true);
        Assert.AreEqual(1, trains.Length, "Exactly 1 TrainController3D");

        var spawners = root.GetComponentsInChildren<MineralSpawner3D>(true);
        Assert.AreEqual(1, spawners.Length, "Exactly 1 MineralSpawner3D");

        var stations = root.GetComponentsInChildren<UnloadStation3D>(true);
        Assert.AreEqual(1, stations.Length, "Exactly 1 UnloadStation3D");
        
        var queues = root.GetComponentsInChildren<BoatQueue3D>(true);
        Assert.AreEqual(1, queues.Length, "Exactly 1 BoatQueue3D");

        yield return null; // Give BoatQueue time to spawn boat

        var boats = root.GetComponentsInChildren<Boat3D>(true);
        Assert.AreEqual(1, boats.Length, "Exactly 1 Boat3D");

        Object.Destroy(root);
        Object.Destroy(gen.gameObject);
        Object.Destroy(data);
        yield return null;
    }

    // =========================================================================
    // TEST 4: Double build Ă¢â‚¬â€ only one active GeneratedLevel
    // =========================================================================
    [UnityTest]
    public IEnumerator DoubleBuild_OnlyOneActiveGeneratedLevel()
    {
        var gen = CreateGenerator();
        var data = CreateLevel1Clone();

        yield return null;

        // First build
        GameObject root1 = gen.Build(data);
        Assert.IsNotNull(root1);

        yield return null;

        // Second build
        GameObject root2 = gen.Build(data);
        Assert.IsNotNull(root2);

        // Immediately: only one should be active
        var markers = Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None);
        int activeCount = 0;
        foreach (var m in markers)
        {
            if (m != null && m.gameObject.activeInHierarchy) activeCount++;
        }
        Assert.AreEqual(1, activeCount, "Only one GeneratedLevel should be active immediately after second build");

        yield return null; // Wait for Destroy to process

        // After one frame: root1 should be destroyed
        Assert.IsTrue(root1 == null || !root1.activeInHierarchy, "Old root should be destroyed or inactive");
        Assert.IsTrue(root2 != null && root2.activeInHierarchy, "New root should be active");

        // Cleanup
        Object.Destroy(root2);
        Object.Destroy(gen.gameObject);
        Object.Destroy(data);
        yield return null;
    }

    // =========================================================================
    // TEST 5: Restart twice no duplicate
    // =========================================================================
    [UnityTest]
    public IEnumerator RestartTwice_NoDuplicate()
    {
        var gen = CreateGenerator();
        var data = CreateLevel1Clone();

        yield return null;

        gen.Build(data);
        yield return null;
        gen.Build(data);
        yield return null;
        gen.Build(data);
        yield return null;

        var markers = Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None);
        int activeCount = 0;
        foreach (var m in markers)
        {
            if (m != null && m.gameObject.activeInHierarchy) activeCount++;
        }
        Assert.AreEqual(1, activeCount, "Exactly 1 active root immediately after build");

        yield return null; // wait 1 frame for destroys

        markers = Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None);
        int total = 0;
        foreach (var m in markers)
        {
            if (m != null) total++;
        }
        Assert.AreEqual(1, total, "Exactly 1 total root after 1 frame");

        
        Object.Destroy(gen.gameObject);
        Object.Destroy(data);
        yield return null;
    }

    // =========================================================================
    // TEST 6: Invalid build returns null, old root stays
    // =========================================================================
    [UnityTest]
    public IEnumerator InvalidBuild_ReturnsNull_OldRootStays()
    {
        var gen = CreateGenerator();
        var goodData = CreateLevel1Clone();
        var badData = ScriptableObject.CreateInstance<LevelData>();
        badData.fixedWaves = new MineralWavePlacement[] { new MineralWavePlacement { placements = new FixedMineralPlacement[] { new FixedMineralPlacement { x = 6, z = 1, type = MineralType.Gold } } } };
        
        badData.status = LevelStatus.Ready;
        badData.mazeDataString = "111\n111"; // Invalid row count

        yield return null;

        GameObject goodRoot = gen.Build(goodData);
        Assert.IsNotNull(goodRoot, "Good build should succeed");

        yield return null;

        LogAssert.Expect(LogType.Error, new Regex("ValidateReady failed:.*SCHEMA_ROW_COUNT"));
        GameObject badRoot = gen.Build(badData);
        Assert.IsNull(badRoot, "Bad build should return null");

        Assert.IsTrue(goodRoot != null && goodRoot.activeInHierarchy, "Old good root should still be active after failed build");

        Object.Destroy(goodRoot);
        Object.Destroy(gen.gameObject);
        Object.Destroy(goodData);
        Object.Destroy(badData);
        yield return null;
    }

    // =========================================================================
    // TEST 7: Draft level rejected at runtime
    // =========================================================================
    [UnityTest]
    public IEnumerator DraftLevel_RejectedAtRuntime()
    {
        var catalog = ScriptableObject.CreateInstance<LevelCatalog>();
        var readyLevel = CreateLevel1Clone();
        readyLevel.levelNumber = 1;
        var draftLevel = CreateDraftLevel();
        draftLevel.levelNumber = 2;
        catalog.levels = new System.Collections.Generic.List<LevelData> { readyLevel, draftLevel };

        var loaderGo = new GameObject("TestLoader");
        var loader = loaderGo.AddComponent<LevelLoader>();
        loader.catalog = catalog;
        
        var gen = CreateGenerator();
        loader.generator = gen;

        yield return null;

        loader.currentLevelId = 99;
        loader.LoadLevel(1); // Load ready level
        yield return null;

        int oldId = loader.currentLevelId;
        var markers = Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None);
        GameObject oldRoot = null;
        foreach (var m in markers) { if (m.gameObject.activeInHierarchy) oldRoot = m.gameObject; }

        LogAssert.Expect(LogType.Warning, new Regex("Cannot load Draft level"));
        loader.LoadLevel(2); // Try load draft level

        Assert.AreEqual(oldId, loader.currentLevelId, "currentLevelId doesn't change");
        Assert.IsTrue(oldRoot != null && oldRoot.activeInHierarchy, "old root stays active");

        Object.Destroy(loaderGo);
        Object.Destroy(gen.gameObject);
        Object.Destroy(catalog);
        Object.Destroy(readyLevel);
        Object.Destroy(draftLevel);
        if (oldRoot != null) Object.Destroy(oldRoot);
        yield return null;
    }

    // =========================================================================
    // TEST 8: Boat rotation matches ParkPosition
    // =========================================================================
    [UnityTest]
    public IEnumerator BoatRotation_MatchesParkPosition()
    {
        var gen = CreateGenerator();
        var data = CreateLevel1Clone();

        yield return null;

        GameObject root = gen.Build(data);
        Assert.IsNotNull(root);

        yield return null; // Wait for Start()
        yield return new WaitForSeconds(3.5f); // Wait for boat to finish sinking animation

        var bq = root.GetComponentInChildren<BoatQueue3D>(true);
        Assert.IsNotNull(bq, "BoatQueue3D must exist");
        Assert.IsNotNull(bq.parkPosition, "ParkPosition must exist");
        
        var boat = root.GetComponentInChildren<Boat3D>(true);
        Assert.IsNotNull(boat, "Boat3D must exist");

        Vector3 expectedOffset = LevelGridUtility.GetApproachedBoatDockOffset(
            data.boatQueues[0].boatSpawnOffset);
        Assert.AreEqual(
            expectedOffset,
            bq.parkPosition.localPosition,
            "ParkPosition.localPosition should match approached offset");

                Assert.AreEqual(bq.parkPosition.position.x, boat.transform.position.x, 0.01f, "Boat X must match ParkPosition X");
        Assert.AreEqual(bq.parkPosition.position.z, boat.transform.position.z, 0.01f, "Boat Z must match ParkPosition Z");
        Assert.AreEqual(bq.boatFloatHeight, boat.transform.position.y, 0.02f, "Boat Y must match boatFloatHeight");

        float angle = Quaternion.Angle(bq.parkPosition.rotation, boat.transform.rotation);
        Assert.Less(angle, 0.1f, "Boat rotation matches ParkPosition (difference < 0.1)");

        Object.Destroy(root);
        Object.Destroy(gen.gameObject);
        Object.Destroy(data);
        yield return null;
    }

    // =========================================================================
    // TEST 9: Integration_Level01_CreatesValidHierarchy
    // =========================================================================
    [UnityTest]
    public IEnumerator Integration_Level01_CreatesValidHierarchy()
    {
        SceneManager.LoadScene("Gameplay");
        yield return null; // Wait for scene load
        yield return null; // Wait for LevelLoader Awake/Start
        
        // Wait for build
        while (LevelLoader.Instance == null || LevelLoader.Instance.currentLevelId != 1)
            yield return null;
            
        yield return null; // extra frames for start
        yield return null;

        var markers = Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None);
        Assert.AreEqual(1, markers.Length, "Exactly 1 GeneratedLevel");
        
        var trains = Object.FindObjectsByType<TrainController3D>(FindObjectsSortMode.None);
        Assert.AreEqual(1, trains.Length, "Exactly 1 TrainHead");

        var spawners = Object.FindObjectsByType<MineralSpawner3D>(FindObjectsSortMode.None);
        Assert.AreEqual(1, spawners.Length, "Exactly 1 MineralSpawner");

        var stations = Object.FindObjectsByType<UnloadStation3D>(FindObjectsSortMode.None);
        Assert.AreEqual(1, stations.Length, "Exactly 1 Station");
        
        var boats = Object.FindObjectsByType<Boat3D>(FindObjectsSortMode.None);
        Assert.AreEqual(1, boats.Length, "Exactly 1 Boat");

        var loader = LevelLoader.Instance;
        var data = loader.catalog.GetLevel(1);
        var bq = Object.FindFirstObjectByType<BoatQueue3D>();
        
        Vector3 expectedOffset = LevelGridUtility.GetApproachedBoatDockOffset(
            data.boatQueues[0].boatSpawnOffset);
        Assert.AreEqual(
            expectedOffset,
            bq.parkPosition.localPosition,
            "ParkPosition matches approached Level_01 config");

        var boatRenderer = boats[0].GetComponentInChildren<Renderer>();
        Assert.IsNotNull(boatRenderer, "Boat must have Renderer");
    }

    // =========================================================================
    // TEST 10: Level1_DeliverTenGold_CompletesWithoutLoadingDraft
    // =========================================================================
    [UnityTest]
        public IEnumerator Level1_DeliverTenGold_CompletesWithoutLoadingDraft()
    {
        SceneManager.LoadScene("Gameplay");
        yield return null; // Wait for load
        yield return null; // Wait for LevelLoader Awake/Start
        
        while (LevelLoader.Instance == null || LevelLoader.Instance.currentLevelId != 1)
            yield return null;
            
        yield return null; // wait start
        yield return null;

        var boats = Object.FindObjectsByType<Boat3D>(FindObjectsSortMode.None);
        Assert.Greater(boats.Length, 0, "Should have at least 1 boat");
        var boat = boats[0];
        
        Assert.AreEqual(10, boat.maxCapacity, "Max capacity should be 10 for Level 1");

        for (int i = 0; i < 9; i++)
        {
            boat.ReceiveMineral(Color.yellow, MineralType.Gold);
        }
        
        Assert.IsFalse(GameManager.Instance.isLevelComplete, "GameManager isLevelComplete == false after 9 minerals");

        boat.ReceiveMineral(Color.yellow, MineralType.Gold);
        
        // Wait for GameManager update (it might need a frame to process boatFull)
        yield return null;
        yield return null;

        Assert.IsTrue(GameManager.Instance.isLevelComplete, "GameManager isLevelComplete == true after 10 minerals");

        // Yield 2.5 seconds (wait for NextLevel)
        yield return new WaitForSeconds(2.5f);

        Assert.AreEqual(1, LevelLoader.Instance.currentLevelId, "currentLevelId is still 1 (Level 2 is Draft)");
    }

    [UnityTest]
    public IEnumerator LoadLevel_StaleReadyLevel_IsRejected()
    {
        var loaderGo = new GameObject("Loader");
        var loader = loaderGo.AddComponent<LevelLoader>();
        var catalog = ScriptableObject.CreateInstance<LevelCatalog>();
        var generatorGo = new GameObject("Generator");
        var generator = generatorGo.AddComponent<LevelGenerator>();
        loader.catalog = catalog;
        loader.generator = generator;
        
        var readyLevel = CreateLevel1Clone();
        readyLevel.status = LevelStatus.Ready;
        // Missing certification
        readyLevel.certifiedGameplayFingerprint = "";
        catalog.levels = new System.Collections.Generic.List<LevelData> { readyLevel };
        
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Cannot load Ready level 1 because its certification is missing or stale"));
        loader.currentLevelId = 99;
                loader.LoadLevel(1);
        loader.enabled = false;
        
        Assert.AreEqual(99, loader.currentLevelId, "Level should not be loaded");
        yield return null;
    }

    [UnityTest]
    public IEnumerator LoadLevel_Success_UpdatesGameUILevelText()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Gameplay");
        yield return null; // wait load
        yield return null; // wait awake
        
        while (LevelLoader.Instance == null || LevelLoader.Instance.currentLevelId != 1)
            yield return null;
            
        var loader = LevelLoader.Instance;
        var ui = GameUI.Instance;
        
        loader.currentLevelId = 15;
        ui.levelText.text = "Level\n15";
        
        // Level 1 is ready, so we can load 1 successfully
        loader.LoadLevel(1);
        yield return null;
        
        Assert.AreEqual(1, loader.currentLevelId, "currentLevelId updated");
        Assert.AreEqual("Level\n1", ui.levelText.text, "Level text updated");
    }



    [UnityTest]
    public IEnumerator LoadLevel_Invalid_KeepsGameUILevelText()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Gameplay");
        yield return null; // wait load
        yield return null; // wait awake
        
        while (LevelLoader.Instance == null || LevelLoader.Instance.currentLevelId != 1)
            yield return null;
            
        var loader = LevelLoader.Instance;
        var ui = GameUI.Instance;
        
        loader.currentLevelId = 15;
        ui.levelText.text = "Level\n15";
        
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "Level 99 not found in catalog.");
        
        loader.LoadLevel(99);
        yield return null;
        
        Assert.AreEqual(15, loader.currentLevelId, "currentLevelId preserved");
        Assert.AreEqual("Level\n15", ui.levelText.text, "Level text preserved");
    
    }

    [UnityTest]
    public System.Collections.IEnumerator CompletingLevelSavesProgress()
    {
        PlayerPrefs.SetInt("HighestUnlockedLevel", 1);
        PlayerPrefs.SetInt("SelectedLevel", 3);
        PlayerPrefs.Save();
        
        UnityEngine.SceneManagement.SceneManager.LoadScene("Gameplay");
        yield return new WaitForSeconds(0.5f);
        
        Assert.IsNotNull(GameManager.Instance, "GameManager should exist in Gameplay scene.");
        
        var queues = Object.FindObjectsByType<BoatQueue3D>(FindObjectsSortMode.None);
        
        // Wait for boats to spawn
        yield return new WaitForSeconds(0.5f);

        // Fill all boats iteratively
        float timeout = Time.realtimeSinceStartup + 15f;
        while (true)
        {
            if (Time.realtimeSinceStartup > timeout)
            {
                Assert.Fail("Test timed out waiting for boat queues to finish.");
            }

            bool allFinished = true;
            foreach (var q in queues)
            {
                if (!q.IsFinished())
                {
                    allFinished = false;
                    Boat3D boat = q.GetCurrentBoat();
                    if (boat != null && !boat.isSailingAway)
                    {
                        for (int i = 0; i < boat.maxCapacity; i++)
                        {
                            boat.ReceiveMineral(Color.white, boat.acceptedMineralType);
                        }
                    }
                }
            }

            if (allFinished) break;
            yield return null;
        }

        // Wait for GameManager to process the win state
        yield return new WaitForSeconds(1.0f);
        
        Assert.IsTrue(GameManager.Instance.isLevelComplete, "GameManager.isLevelComplete should be true");

        int highest = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);
        int selected = PlayerPrefs.GetInt("SelectedLevel", 1);
        Assert.That(highest, Is.GreaterThanOrEqualTo(4), "HighestUnlockedLevel should be updated to 4 after completing level 3.");
        Assert.That(selected, Is.EqualTo(3), "SelectedLevel should not change.");
    }


}

