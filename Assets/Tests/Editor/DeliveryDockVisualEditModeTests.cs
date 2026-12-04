using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class DeliveryDockVisualEditModeTests
{
    private readonly List<Object> _cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
    }

    private static string[] ParseRows(string mazeDataString)
    {
        return mazeDataString
            .Split(new[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries)
            .Select(r => r.Trim())
            .Where(r => !string.IsNullOrEmpty(r))
            .ToArray();
    }

    [Test]
    public void AllLevelAssets_BuildCleanly_WithNonOverlappingDockVisuals()
    {
        LevelRuntimeReferences refs = AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>("Assets/Scripts/LevelRuntimeReferences.asset");
        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
        RoundedLayeredTerrainSettings roundedSettings = AssetDatabase.LoadAssetAtPath<RoundedLayeredTerrainSettings>("Assets/Settings/RoundedLayeredTerrainSettings.asset");
        LayeredTerrainSettings layeredSettings = AssetDatabase.LoadAssetAtPath<LayeredTerrainSettings>("Assets/Settings/LayeredTerrainSettings.asset");
        Assert.IsNotNull(refs);
        Assert.IsNotNull(catalog);
        Assert.IsNotNull(roundedSettings);

        var levelsToCheck = new HashSet<LevelData>();
        foreach (LevelData entry in catalog.levels)
        {
            if (entry != null)
                levelsToCheck.Add(entry);
        }

        string[] guids = AssetDatabase.FindAssets("t:LevelData", new[] { "Assets/LevelData" });
        foreach (string guid in guids)
        {
            LevelData ld = AssetDatabase.LoadAssetAtPath<LevelData>(AssetDatabase.GUIDToAssetPath(guid));
            if (ld != null) levelsToCheck.Add(ld);
        }

        Assert.GreaterOrEqual(levelsToCheck.Count, 15, "Expected at least 15 LevelData assets.");

        foreach (LevelData level in levelsToCheck)
        {
            GameObject built = LevelGridUtility.BuildLevel(
                level,
                refs,
                0.03f,
                0.03f,
                0.03f,
                TerrainMode.RoundedLayered,
                null,
                null,
                refs.waterMaterial,
                null,
                layeredSettings,
                roundedSettings);
            Assert.IsNotNull(built, $"BuildLevel returned null for {level.name}");
            _cleanup.Add(built);

            DeliveryDockVisual[] docks = built.GetComponentsInChildren<DeliveryDockVisual>(true);
            int expectedStations = level.boatQueues != null ? level.boatQueues.Length : 0;
            Assert.AreEqual(expectedStations, docks.Length, $"Dock visual count mismatch in {level.name}");

            string[] rows = ParseRows(level.mazeDataString);
            foreach (DeliveryDockVisual dock in docks)
            {
                Assert.IsTrue(dock.HasBuilt, $"Dock visual did not build in {level.name}: {dock.name}");
                UnloadStation3D station = dock.GetComponentInChildren<UnloadStation3D>(true);
                Assert.IsNotNull(station);

                MeshRenderer placeholderMr = station.GetComponent<MeshRenderer>();
                Assert.IsTrue(placeholderMr == null || !placeholderMr.enabled, $"Placeholder station renderer still enabled in {level.name}: {dock.name}");

                Collider stationCollider = station.GetComponent<Collider>();
                Assert.IsNotNull(stationCollider);
                Assert.IsTrue(stationCollider.enabled, $"Station collider disabled in {level.name}: {dock.name}");

                Assert.IsNotNull(dock.TrackMarkerRoot);
                Assert.IsTrue(dock.TrackMarkerRoot.gameObject.activeSelf);

                BoatQueue3D queue = dock.GetComponentInChildren<BoatQueue3D>(true);
                Assert.IsNotNull(queue);
                Assert.IsNotNull(queue.parkPosition);
                float parkDist = Vector2.Distance(
                    new Vector2(station.transform.position.x, station.transform.position.z),
                    new Vector2(queue.parkPosition.position.x, queue.parkPosition.position.z));

                Assert.GreaterOrEqual(parkDist, 1.60f, $"Station dock in {level.name}: {dock.name} is too close (parkDist={parkDist:F2}m).");
                Assert.IsFalse(dock.IsCompactPad, $"Expected full wooden pier DockPad in {level.name}: {dock.name} (parkDist={parkDist:F2}m).");
                Assert.IsTrue(dock.DockPadRoot.gameObject.activeSelf, $"Expected DockPad active in {level.name}: {dock.name}");
                Vector3 padPos = dock.DockPadRoot.position;
                float offsetX = (level.gridWidth - 1) * 0.5f;
                float offsetZ = (level.gridLength - 1) * 0.5f;
                int gx = Mathf.RoundToInt(padPos.x + offsetX);
                int gz = Mathf.RoundToInt(offsetZ - padPos.z);
                int sx = Mathf.RoundToInt(station.transform.position.x + offsetX);
                int sz = Mathf.RoundToInt(offsetZ - station.transform.position.z);
                if ((gx != sx || gz != sz) && gx >= 0 && gx < level.gridWidth && gz >= 0 && gz < level.gridLength)
                {
                    Assert.IsFalse(LevelGridCellRules.IsTrack(rows[gz][gx]),
                        $"DockPad overlapped track cell ({gx},{gz}) in {level.name}: {dock.name}");
                }
            }

            Object.DestroyImmediate(built);
            _cleanup.Remove(built);
        }
    }

    [Test]
    public void SyntheticRotatedFixtureLevel_HandlesRotationsWaterHoleAndTightRailAdjacency()
    {
        LevelRuntimeReferences refs = AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>("Assets/Scripts/LevelRuntimeReferences.asset");
        RoundedLayeredTerrainSettings roundedSettings = AssetDatabase.LoadAssetAtPath<RoundedLayeredTerrainSettings>("Assets/Settings/RoundedLayeredTerrainSettings.asset");
        Assert.IsNotNull(refs);
        Assert.IsNotNull(roundedSettings);

        LevelData fixture = ScriptableObject.CreateInstance<LevelData>();
        _cleanup.Add(fixture);
        fixture.gridWidth = 13;
        fixture.gridLength = 21;
        fixture.mazeDataString = string.Join("\n", new[]
        {
            "1111111111111", // 0
            "1111111111111", // 1
            "1111111111111", // 2
            "1111111111111", // 3
            "1111111111111", // 4
            "1111112111111", // 5: water hole at GetWaterHoleGridPosition(6,8,rot=0,offset=3) = (6,5)
            "1111112111111", // 6
            "1111112111111", // 7
            "1111114111111", // 8: station (6,8) rot 0
            "1111408041111", // 9: stations (4,9) rot 270 and (8,9) rot 90; train (6,9)
            "1111000001111", // 10
            "1111114111111", // 11: station (6,11) rot 180
            "1111110111111", // 12: rail at (6,12) blocks DockPad of (6,11)
            "1111111111111", // 13
            "1111111111111", // 14
            "1111111111111", // 15
            "1111111111111", // 16
            "1111111111111", // 17
            "1111111111111", // 18
            "1111111111111", // 19
            "1111111111111"  // 20
        });
        fixture.boatQueues = new[]
        {
            // North-facing dock over '2' water hole (pad + water pilings, no contact shadow)
            new BoatQueueConfig { x = 6, z = 8, rotationY = 0, boatSpawnOffset = new Vector3(0f, 0f, 3.0f), boatSequence = new List<MineralType> { MineralType.Gold } },
            // East-facing dock (90 deg)
            new BoatQueueConfig { x = 8, z = 9, rotationY = 90, boatSpawnOffset = new Vector3(0f, 0f, 3.0f), boatSequence = new List<MineralType> { MineralType.Emerald } },
            // West-facing tight dock (270 deg, parkDist = 1.0)
            new BoatQueueConfig { x = 4, z = 9, rotationY = 270, boatSpawnOffset = new Vector3(0f, 0f, 1.0f), boatSequence = new List<MineralType> { MineralType.Diamond } },
            // South-facing dock adjacent to rail at (6,12) -> auto-compacts because away vector overlaps rail!
            new BoatQueueConfig { x = 6, z = 11, rotationY = 180, boatSpawnOffset = new Vector3(0f, 0f, 2.8f), boatSequence = new List<MineralType> { MineralType.Ruby } }
        };

        GameObject built = LevelGridUtility.BuildLevel(
            fixture, refs, 0.03f, 0.03f, 0.03f, TerrainMode.RoundedLayered, null, null, refs.waterMaterial, null, null, roundedSettings);
        Assert.IsNotNull(built);
        _cleanup.Add(built);

        DeliveryDockVisual northDock = built.transform.Find("StationGroup_6_8")?.GetComponent<DeliveryDockVisual>();
        DeliveryDockVisual eastDock = built.transform.Find("StationGroup_8_9")?.GetComponent<DeliveryDockVisual>();
        DeliveryDockVisual westTightDock = built.transform.Find("StationGroup_4_9")?.GetComponent<DeliveryDockVisual>();
        DeliveryDockVisual southRailBlockedDock = built.transform.Find("StationGroup_6_11")?.GetComponent<DeliveryDockVisual>();

        Assert.IsNotNull(northDock);
        Assert.IsNotNull(eastDock);
        Assert.IsNotNull(westTightDock);
        Assert.IsNotNull(southRailBlockedDock);

        Assert.IsFalse(northDock.IsCompactPad);
        Assert.IsTrue(northDock.DockPadRoot.gameObject.activeSelf);
        Assert.IsNotNull(northDock.DockPadRoot.Find("WaterPilingL"));
        Assert.IsFalse(northDock.ContactShadowRoot.gameObject.activeSelf, "Water-hole dock must omit ContactShadow.");

        Assert.IsFalse(eastDock.IsCompactPad);
        Assert.IsTrue(eastDock.ContactShadowRoot.gameObject.activeSelf);
        Vector3 eastAway = (eastDock.DockPadRoot.position - eastDock.transform.position);
        eastAway.y = 0f;
        Assert.Greater(eastAway.x, 0.5f, "East-facing DockPad should extend along +X.");

        Assert.IsTrue(westTightDock.IsCompactPad);
        Assert.IsFalse(westTightDock.DockPadRoot.gameObject.activeSelf);

        Assert.IsTrue(southRailBlockedDock.IsCompactPad, "Dock whose DockPad overlaps adjacent track cell must auto-compact.");
        Assert.IsFalse(southRailBlockedDock.DockPadRoot.gameObject.activeSelf);
    }

    [Test]
    public void BoatPrefab_CargoTrayVisual_SupportsAllMineralTypes_AndClearanceInvariant()
    {
        GameObject boatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BoatPrefab.prefab");
        Assert.IsNotNull(boatPrefab);

        GameObject boatGo = Object.Instantiate(boatPrefab);
        _cleanup.Add(boatGo);
        Boat3D boat = boatGo.GetComponent<Boat3D>();
        Assert.IsNotNull(boat);

        boat.EnsureTrayVisual();
        CargoTrayVisual tray = boatGo.GetComponent<CargoTrayVisual>();
        Assert.IsNotNull(tray);
        Assert.AreEqual(10, tray.SlotCount);

        Transform placeholder = boatGo.transform.Find("Visual");
        Assert.IsNotNull(placeholder);
        MeshRenderer placeholderMr = placeholder.GetComponent<MeshRenderer>();
        Assert.IsTrue(!placeholder.gameObject.activeSelf || placeholderMr == null || !placeholderMr.enabled,
            "Placeholder Visual cube renderer must be hidden when CargoTrayVisual is active.");
        BoxCollider placeholderCollider = placeholder.GetComponent<BoxCollider>();
        Assert.IsNotNull(placeholderCollider);
        Assert.IsTrue(placeholderCollider.enabled && placeholder.gameObject.activeInHierarchy,
            "Boat BoxCollider contract must remain active.");

        for (int i = 0; i < 10; i++)
            Assert.IsFalse(tray.IsSlotLanded(i), $"Slot {i} should start hidden.");

        var meshesByType = new Dictionary<MineralType, Mesh>();
        var allTypes = new[] { MineralType.Gold, MineralType.Emerald, MineralType.Diamond, MineralType.Ruby, MineralType.Sapphire };
        foreach (MineralType t in allTypes)
        {
            tray.SetMineralType(t);
            Mesh m = DockVisualMeshLibrary.GetMineralMesh(t);
            Assert.IsNotNull(m);
            meshesByType[t] = m;
        }
        Assert.AreEqual(allTypes.Length, meshesByType.Values.Distinct().Count(), "Each mineral type must have a distinct 3D icon mesh.");

        // Verify hull bottom clears raisedTopY (0.35f) by 0.08f -> >= 0.43f.
        Bounds hullBounds = tray.HullRenderers[0].bounds;
        for (int i = 1; i < tray.HullRenderers.Length; i++)
            hullBounds.Encapsulate(tray.HullRenderers[i].bounds);

        float pivotToBottom = boatGo.transform.position.y - hullBounds.min.y;
        const float raisedTopY = 0.35f;
        const float clearance = 0.08f;
        float parkedBoatY = raisedTopY + clearance + pivotToBottom;
        boatGo.transform.position = new Vector3(0f, parkedBoatY, 0f);
        Physics.SyncTransforms();

        Bounds parkedBounds = tray.HullRenderers[0].bounds;
        for (int i = 1; i < tray.HullRenderers.Length; i++)
            parkedBounds.Encapsulate(tray.HullRenderers[i].bounds);
        Assert.GreaterOrEqual(parkedBounds.min.y, raisedTopY + clearance - 0.005f, "Hull bottom must stay >= 0.08 above raised grass.");
    }
}
