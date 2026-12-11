using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public static class LevelGridUtility
{
    public delegate GameObject InstantiateDelegate(GameObject prefab);
    public const float BoatDockApproachDistance = 1.20f;
    public const float MinimumBoatDockDistance = 1.00f;

    public static Vector3 GetApproachedBoatDockOffset(Vector3 sourceOffset)
    {
        Vector2 planar = new Vector2(sourceOffset.x, sourceOffset.z);
        if (planar.sqrMagnitude <= 0.0001f) return sourceOffset;

        float reducedLength = Mathf.Max(0f, planar.magnitude - BoatDockApproachDistance);
        float newLength = planar.magnitude >= MinimumBoatDockDistance
            ? Mathf.Max(MinimumBoatDockDistance, reducedLength)
            : 0f;
        Vector2 approached = planar.normalized * newLength;
        sourceOffset.x = approached.x;
        sourceOffset.z = approached.y;
        return sourceOffset;
    }

    public static Vector2Int GetWaterHoleGridPosition(int stationX, int stationZ, float rotationY, Vector3 boatSpawnOffset, float tileSize)
    {
        float rotRad = rotationY * Mathf.Deg2Rad;
        float deltaWorldX = boatSpawnOffset.x * Mathf.Cos(rotRad) + boatSpawnOffset.z * Mathf.Sin(rotRad);
        float deltaWorldZ = -boatSpawnOffset.x * Mathf.Sin(rotRad) + boatSpawnOffset.z * Mathf.Cos(rotRad);
        
        int gridDeltaX = Mathf.RoundToInt(deltaWorldX / tileSize);
        int gridDeltaZ = -Mathf.RoundToInt(deltaWorldZ / tileSize); // Inverse Z for array row
        
        return new Vector2Int(stationX + gridDeltaX, stationZ + gridDeltaZ);
    }

    private struct BuiltDockEntry
    {
        public int x;
        public int z;
        public GameObject stationRoot;
        public UnloadStation3D station;
        public BoatQueue3D queue;
        public Vector3 railPos;
        public Vector3 parkWorldPos;
        public bool hasWaterHole;
    }

    private static bool TryWorldToGrid(Vector3 worldPos, int gridWidth, int gridLength, float tileSize, out int gx, out int gz)
    {
        float offsetX = (gridWidth - 1) * tileSize * 0.5f;
        float offsetZ = (gridLength - 1) * tileSize * 0.5f;
        gx = Mathf.RoundToInt((worldPos.x + offsetX) / tileSize);
        gz = Mathf.RoundToInt((offsetZ - worldPos.z) / tileSize);
        return gx >= 0 && gx < gridWidth && gz >= 0 && gz < gridLength;
    }

    private static bool ShouldUseCompactDockPad(
        BuiltDockEntry entry,
        List<BuiltDockEntry> allDocks,
        string[] rows,
        int gridWidth,
        int gridLength,
        float tileSize,
        Vector3 worldAwayDir)
    {
        float parkDist = Vector2.Distance(
            new Vector2(entry.railPos.x, entry.railPos.z),
            new Vector2(entry.parkWorldPos.x, entry.parkWorldPos.z));
        if (parkDist < 1.55f)
            return true;

        Vector3 awayXZ = worldAwayDir;
        awayXZ.y = 0f;
        if (awayXZ.sqrMagnitude < 0.0001f)
            return true;
        awayXZ.Normalize();
        Vector3 rightXZ = new Vector3(awayXZ.z, 0f, -awayXZ.x);

        float padCenterDist = Mathf.Clamp((0.50f + (parkDist - 0.70f)) * 0.5f, 0.68f, 0.86f);
        Vector3 padCenter = entry.railPos + awayXZ * padCenterDist;

        const float halfW = 0.38f;
        const float halfD = 0.18f;
        Vector3[] footprintSamples =
        {
            padCenter,
            padCenter + rightXZ * halfW + awayXZ * halfD,
            padCenter - rightXZ * halfW + awayXZ * halfD,
            padCenter + rightXZ * halfW - awayXZ * halfD,
            padCenter - rightXZ * halfW - awayXZ * halfD
        };

        for (int i = 0; i < footprintSamples.Length; i++)
        {
            if (TryWorldToGrid(footprintSamples[i], gridWidth, gridLength, tileSize, out int gx, out int gz))
            {
                if ((gx != entry.x || gz != entry.z) && LevelGridCellRules.IsTrack(rows[gz][gx]))
                    return true;
            }
        }

        Vector2 padCenterXZ = new Vector2(padCenter.x, padCenter.z);
        for (int i = 0; i < allDocks.Count; i++)
        {
            BuiltDockEntry other = allDocks[i];
            if (other.stationRoot == entry.stationRoot) continue;
            if (Vector2.Distance(padCenterXZ, new Vector2(other.parkWorldPos.x, other.parkWorldPos.z)) < 0.95f)
                return true;
            if (Vector2.Distance(padCenterXZ, new Vector2(other.railPos.x, other.railPos.z)) < 0.75f)
                return true;
        }

        return false;
    }

    public static Vector3 GetWorldPosition(float x, float z, float y = 0f, int gridWidth = 13, int gridLength = 21, float tileSize = 1f)
    {
        // Grid (0,0) is the top-left cell. Keep the playfield centered at the origin
        // while mapping increasing row indices toward negative world Z.
        float offsetX = (gridWidth - 1) * tileSize * 0.5f;
        float offsetZ = (gridLength - 1) * tileSize * 0.5f;
        float px = x * tileSize - offsetX;
        float pz = offsetZ - z * tileSize;
        return new Vector3(px, y, pz);
    }

    public static GameObject BuildLevel(
        LevelData data, 
        LevelRuntimeReferences refs, 
        float heightOffset, 
        float stationY, 
        float dockY,
        TerrainMode terrainMode,
        GiantGrey.TileWorldCreator.Configuration tileWorldConfig,
        GiantGrey.TileWorldCreator.TilePreset sandPreset,
        Material waterMaterial,
        Material sandMaterial,
        LayeredTerrainSettings layeredSettings = null,
        RoundedLayeredTerrainSettings roundedSettings = null,
        InstantiateDelegate instantiateFunc = null)
    {
        if (data == null || refs == null) return null;
        if (instantiateFunc == null) instantiateFunc = Object.Instantiate;

                if (refs.woodTilePrefab == null || 
            refs.railPrefab == null || 
            refs.trainPrefab == null || 
            refs.stationGroupPrefab == null || 
            refs.boatPrefab == null || 
            refs.wagonPrefab == null ||
            refs.mineralPrefab == null ||
            refs.bridgePrefab == null ||
            refs.mineGatePrefab == null)
        {
            Debug.LogError("Missing required prefab references in LevelRuntimeReferences.");
            return null;
        }

        GameObject buildingRoot = new GameObject("GeneratedLevel_Building");
        buildingRoot.SetActive(false);
        
        try
        {
            string[] rows_raw = data.mazeDataString.Split(new char[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
            List<string> rowsList = new List<string>();
            foreach(var r in rows_raw) { string trimmed = r.Trim(); if (!string.IsNullOrEmpty(trimmed)) rowsList.Add(trimmed); }
            string[] rows = rowsList.ToArray();
            int gridWidth = data.gridWidth;
            int gridLength = data.gridLength;
            float tileSize = 1.0f;

            RuntimeLevelGrid runtimeGrid = buildingRoot.AddComponent<RuntimeLevelGrid>();
            runtimeGrid.Initialize(data, tileSize);

            GameObject envParent = new GameObject("Environment");
            envParent.transform.parent = buildingRoot.transform;
            
            GameObject railsParent = new GameObject("Rails");
            railsParent.transform.parent = buildingRoot.transform;
            TrainController3D trainController = null;
            bool roundedTerrainActive = false;

            if (terrainMode == TerrainMode.Legacy)
            {
                if (refs.waterPrefab != null)
                {
                    GameObject water = instantiateFunc(refs.waterPrefab);
                    water.name = "WaterBase";
                    float targetSizeX = gridWidth * 1.0f + 100f;
                    float targetSizeZ = gridLength * 1.0f + 150f;
                    water.transform.localScale = new Vector3(targetSizeX / 50f, 1f, targetSizeZ / 50f);
                    water.transform.parent = envParent.transform;
                    water.transform.localPosition = new Vector3(0, -1.0f, 0);
                    if (refs.waterMaterial != null) water.GetComponent<MeshRenderer>().sharedMaterial = refs.waterMaterial;
                }
            }
                                    else                 if (terrainMode == TerrainMode.RoundedLayered)
        {
            bool fallback = false;
            if (roundedSettings == null) {
                Debug.LogError("RoundedLayeredTerrainSettings is null. Fallback to Layered.");
                fallback = true;
            } else {
                try {
                    GameObject built = RoundedLayeredTerrainBuilder.BuildTerrain(data, envParent.transform, roundedSettings);
                    if (built == null) {
                        Debug.LogError("RoundedLayered build returned null. Fallback to Layered.");
                        fallback = true;
                    }
                    else
                    {
                        roundedTerrainActive = true;
                    }
                } catch (System.Exception e) {
                    Debug.LogError("RoundedLayered build failed with exception. Fallback to Layered. Error: " + e.Message);
                    fallback = true;
                }
            }

            if (fallback) {
                GameObject layeredTerrain = LayeredMazeTerrainBuilder.Build(rows, layeredSettings, tileSize);
                if (layeredTerrain != null)
                {
                    layeredTerrain.transform.parent = envParent.transform;
                    layeredTerrain.transform.localPosition = Vector3.zero;
                }
            }
        }
        else if (terrainMode == TerrainMode.TileWorld)
            {
                // Generate TileWorld Sand
                var mgrObj = new GameObject("TileWorldCreatorManager");
                mgrObj.transform.parent = envParent.transform;
                mgrObj.transform.localPosition = Vector3.zero;
                var manager = mgrObj.AddComponent<GiantGrey.TileWorldCreator.TileWorldCreatorManager>();
                manager.configuration = tileWorldConfig;

                var landLayer = manager.AddNewBlueprintLayer("Land");
                var terrainLayer = manager.AddNewBuildLayer<GiantGrey.TileWorldCreator.TilesBuildLayer>("Sand Terrain");
                terrainLayer.asset = tileWorldConfig;
                terrainLayer.configuration = tileWorldConfig;
                terrainLayer.SetBlueprintLayer(landLayer);
                terrainLayer.SetNewTilePreset(sandPreset);
                terrainLayer.useDualGrid = true;
                terrainLayer.scaleTileToCellSize = true;
                terrainLayer.colliderType = GiantGrey.TileWorldCreator.Configuration.ColliderType.none;
                terrainLayer.mergeTiles = true;

                var positions = new HashSet<Vector2>();
                for (int z = 0; z < gridLength; z++)
                {
                    for (int x = 0; x < gridWidth; x++)
                    {
                                                                        // User requested full solid land
                        positions.Add(new Vector2(x, (gridLength - 1) - z));
                    }
                }
                manager.AddCellsToLayer("Land", positions);
                manager.ExecuteBuildLayers(GiantGrey.TileWorldCreator.ExecutionMode.FromScratch);

                // Auto-tune Y
                var terrainRenderers = manager.GetComponentsInChildren<MeshRenderer>();
                if (terrainRenderers.Length > 0)
                {
                    float terrainTopY = terrainRenderers[0].bounds.max.y;
                    foreach (var r in terrainRenderers)
                        if (r.bounds.max.y > terrainTopY) terrainTopY = r.bounds.max.y;
                    
                    if (Mathf.Abs(terrainTopY) > 0.05f)
                    {
                        terrainLayer.layerYOffset -= terrainTopY;
                        manager.ExecuteBuildLayers(GiantGrey.TileWorldCreator.ExecutionMode.FromScratch);
                    }
                }

                // Apply custom sand material if provided
                if (sandMaterial != null)
                {
                    foreach (var r in terrainRenderers)
                    {
                        var mats = new Material[r.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = sandMaterial;
                        r.sharedMaterials = mats;
                    }
                }

                // Plane Water
                if (waterMaterial != null)
                {
                    GameObject water = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    water.name = "WaterBase";
                    water.transform.parent = envParent.transform;
                    
                    var col = water.GetComponent<Collider>();
                    if (col != null)
                    {
                        if (Application.isPlaying) { col.enabled = false; Object.Destroy(col); }
                        else { if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
                    }
                    
                    water.GetComponent<Renderer>().sharedMaterial = waterMaterial;
                    water.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                    water.transform.localScale = new Vector3(30f, 1f, 30f);
                    
                    // Hide water in Edit Mode to stop shader jittering
                    if (!Application.isPlaying)
                    {
                        water.SetActive(false);
                    }
                }
            }
            else if (terrainMode == TerrainMode.Layered && layeredSettings != null)
            {
                GameObject layeredTerrain = LayeredMazeTerrainBuilder.Build(rows, layeredSettings, tileSize);
                if (layeredTerrain != null)
                {
                    layeredTerrain.transform.parent = envParent.transform;
                    layeredTerrain.transform.localPosition = Vector3.zero;
                }
                        }


            GameObject gridParent = null;
            if (terrainMode == TerrainMode.Legacy)
            {
                gridParent = new GameObject("GridPlatforms");
                gridParent.transform.parent = envParent.transform;
            }

            var builtDocks = new List<BuiltDockEntry>();
            for (int z = 0; z < gridLength; z++)
            {
                string rowStr = rows[z];
                for (int x = 0; x < gridWidth; x++)
                {
                    char cell = rowStr[x];
                    
                    
                    Vector3 woodPos = GetWorldPosition(x, z, 0f, gridWidth, gridLength, tileSize);

                    if (cell != '2')
                    {
                        if (terrainMode == TerrainMode.Legacy && gridParent != null)
                        {
                            GameObject tile = instantiateFunc(refs.woodTilePrefab);
                            tile.name = $"WoodTile_{x}_{z}";
                            tile.transform.parent = gridParent.transform;
                            tile.transform.position = woodPos;
                            tile.transform.localScale = new Vector3(tileSize, 0.4f, tileSize);

                            Material tileMat = tile.GetComponent<MeshRenderer>().sharedMaterial;
                            GameObject tileBedrock = GameObject.CreatePrimitive(PrimitiveType.Plane);
                            tileBedrock.name = "TileBedrock";
                            tileBedrock.transform.parent = tile.transform;
                            tileBedrock.transform.localPosition = new Vector3(0, heightOffset - 0.2f, 0);
                            tileBedrock.transform.localScale = new Vector3(0.11f, 1f, 0.11f);
                            tileBedrock.GetComponent<MeshRenderer>().sharedMaterial = tileMat;
                            
                            var col = tileBedrock.GetComponent<Collider>();
                            if (col != null) {
                                if (Application.isPlaying) { col.enabled = false; Object.Destroy(col); }
                                else { if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
                            }
                        }
                    }

                    Vector3 railPos = GetWorldPosition(x, z, heightOffset, gridWidth, gridLength, tileSize);

                        if (cell == '0' || cell == '8')
                        {
                            GameObject rail = instantiateFunc(refs.railPrefab);
                            rail.transform.parent = railsParent.transform;
                            rail.transform.position = railPos; 

                            // Count neighbors to determine if we should show the dot
                            int pathNeighbors = 0;
                            
                            System.Func<int, int, bool> isPathLocal = (nx, nz) => {
                                if (nx < 0 || nx >= gridWidth || nz < 0 || nz >= gridLength) return false;
                                                                return LevelGridCellRules.IsTrack(rows[nz][nx]);
                            };

                            if (isPathLocal(x + 1, z)) pathNeighbors++;
                            if (isPathLocal(x - 1, z)) pathNeighbors++;
                            if (isPathLocal(x, z + 1)) pathNeighbors++;
                            if (isPathLocal(x, z - 1)) pathNeighbors++;

                            if (pathNeighbors < 3)
                            {
                                MeshRenderer mr = rail.GetComponent<MeshRenderer>();
                                if (mr != null) mr.enabled = false;
                                
                                var mrs = rail.GetComponentsInChildren<MeshRenderer>();
                                foreach (var m in mrs) m.enabled = false;
                            }
                            else
                            {
                                // Kích thước chuẩn cho nút giao (chấm vuông) để không bị viền cỏ đè lên
                                rail.transform.localScale = new Vector3(0.4f, rail.transform.localScale.y, 0.4f);
                            }

                            if (cell == '8')
                            {
                                GameObject train = instantiateFunc(refs.trainPrefab);
                                train.name = "TrainHead";
                                train.transform.parent = buildingRoot.transform; 
                                // Keep the train body slightly sunk into the path trench.
                                train.transform.position = railPos + new Vector3(0, 0.13f, 0);
                                train.transform.rotation = Quaternion.Euler(0, data.trainStartYRotation, 0);
                                trainController = train.GetComponent<TrainController3D>();
                                if (trainController != null)
                                {
                                    trainController.bodySegmentPrefab = refs.wagonPrefab;
                                    trainController.pathTrainY = railPos.y + 0.13f;
                                    trainController.bridgeTrainY = railPos.y + 0.84f;
                                    trainController.ConfigureGrid(runtimeGrid);
                                }
                            }
                        }
                        else if (cell == '3')
                        {
                            GameObject bridge = instantiateFunc(refs.bridgePrefab);
                            bridge.transform.parent = railsParent.transform;
                            bridge.transform.position = railPos;
                            
                            if (bridge.GetComponent<RailTag>() == null) bridge.AddComponent<RailTag>();

                            if (data.bridges != null)
                            {
                                var bConf = data.bridges.FirstOrDefault(b => b.x == x && b.z == z);
                                if (bConf != null) bridge.transform.rotation = Quaternion.Euler(0, bConf.rotationY, 0);
                            }

                            BridgeVisual3D bridgeVisual = bridge.GetComponent<BridgeVisual3D>();
                            if (bridgeVisual == null) bridgeVisual = bridge.AddComponent<BridgeVisual3D>();
                            bridgeVisual.EnsureStructure();
                        }
                        else if (cell == '4')
                        {
                            GameObject station = instantiateFunc(refs.stationGroupPrefab);
                            station.name = $"StationGroup_{x}_{z}";
                            station.transform.parent = buildingRoot.transform;
                            station.transform.position = railPos; 
                            
                            Transform unloadStationObj = station.transform.Find("UnloadStation");
                            if (unloadStationObj != null) unloadStationObj.localPosition = new Vector3(0, stationY, 0);

                            Transform bridgeObj = station.transform.Find("Bridge");
                            if (bridgeObj != null) bridgeObj.localPosition = new Vector3(0, dockY, 0);

                            bool hasWaterHole = false;
                            UnloadStation3D st = station.GetComponentInChildren<UnloadStation3D>();
                            BoatQueue3D queue = st != null ? st.boatQueue : station.GetComponentInChildren<BoatQueue3D>();
                            Vector3 parkWorldPos = railPos + Vector3.forward * 1.433f;

                            if (data.boatQueues != null)
                            {
                                var sConf = data.boatQueues.FirstOrDefault(b => b.x == x && b.z == z);
                                if (sConf != null)
                                {
                                    station.transform.rotation = Quaternion.Euler(0, sConf.rotationY, 0);
                                    if (st != null && st.boatQueue != null)
                                    {
                                        st.boatQueue.boatPrefab = refs.boatPrefab;
                                        st.boatQueue.boatSequence = new List<MineralType>(sConf.boatSequence);
                                        st.boatQueue.boatSpawnOffset = sConf.boatSpawnOffset;
                                        st.boatQueue.boatFloatHeight = sConf.boatFloatHeight;

                                        if (terrainMode == TerrainMode.RoundedLayered && roundedSettings != null)
                                            st.boatQueue.KeepBoatAboveSurface(roundedSettings.raisedTopY);
                                        else if (terrainMode == TerrainMode.Layered && layeredSettings != null)
                                            st.boatQueue.KeepBoatAboveSurface(layeredSettings.raisedTopY);

                                        Transform parkPos = st.boatQueue.parkPosition;
                                        if (parkPos != null)
                                        {
                                            parkPos.localPosition = GetApproachedBoatDockOffset(
                                                sConf.boatSpawnOffset);
                                            parkWorldPos = parkPos.position;
                                        }
                                        else
                                        {
                                            parkWorldPos = st.boatQueue.transform.position +
                                                st.boatQueue.transform.rotation * GetApproachedBoatDockOffset(sConf.boatSpawnOffset);
                                        }

                                        if ((terrainMode == TerrainMode.Layered || terrainMode == TerrainMode.RoundedLayered) && waterMaterial != null)
                                        {
                                            Vector2Int waterGridPos = GetWaterHoleGridPosition(x, z, sConf.rotationY, sConf.boatSpawnOffset, tileSize);
                                            int gridX = waterGridPos.x;
                                            int gridZ = waterGridPos.y;

                                            if (gridX >= 0 && gridX < gridWidth && gridZ >= 0 && gridZ < gridLength)
                                            {
                                                if (rows[gridZ][gridX] == '2')
                                                {
                                                    hasWaterHole = true;
                                                    GameObject waterHole = GameObject.CreatePrimitive(PrimitiveType.Plane);
                                                    waterHole.name = $"WaterHole_{gridX}_{gridZ}";
                                                    waterHole.transform.parent = envParent.transform;
                                                    waterHole.transform.position = GetWorldPosition(gridX, gridZ, dockY, gridWidth, gridLength, tileSize);
                                                    waterHole.transform.localScale = new Vector3(tileSize / 10f, 1f, tileSize / 10f);
                                                    waterHole.GetComponent<MeshRenderer>().sharedMaterial = waterMaterial;

                                                    var col = waterHole.GetComponent<Collider>();
                                                    if (col != null)
                                                    {
                                                        if (Application.isPlaying) { col.enabled = false; Object.Destroy(col); }
                                                        else { if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }

                            if (queue != null && queue.parkPosition != null)
                                parkWorldPos = queue.parkPosition.position;

                            builtDocks.Add(new BuiltDockEntry
                            {
                                x = x,
                                z = z,
                                stationRoot = station,
                                station = st,
                                queue = queue,
                                railPos = railPos,
                                parkWorldPos = parkWorldPos,
                                hasWaterHole = hasWaterHole
                            });

                            UnloadStation3D registeredStation = st;
                            runtimeGrid.RegisterStation(new Vector2Int(x, z), registeredStation);
                        }
                        else if (cell == '5')
                        {
                            if (data.gates != null)
                            {
                                var gConf = data.gates.FirstOrDefault(g => g.x == x && g.z == z);
                                if (gConf != null)
                                {
                                    GameObject gateObj = instantiateFunc(refs.mineGatePrefab);
                                    gateObj.name = $"MineGate_{x}_{z}";
                                    gateObj.transform.parent = railsParent.transform;
                                    gateObj.transform.position = railPos;
                                    gateObj.transform.rotation = Quaternion.Euler(0, gConf.rotationY, 0);
                                    
                                    MineGateVisual3D gateVisual = gateObj.GetComponent<MineGateVisual3D>();
                                    if (gateVisual == null) gateVisual = gateObj.AddComponent<MineGateVisual3D>();
                                    gateVisual.SetReversibleState(
                                        gConf.isReversible,
                                        0,
                                        gConf.isReversible ? Mathf.Max(1, gConf.flipsAfterPasses) : 0,
                                        false,
                                        false);
                                    gateVisual.EnsureStructure();

                                    MineGate mg = gateObj.GetComponent<MineGate>();
                                    if (mg != null)
                                    {
                                        runtimeGrid.RegisterGatePresentation(new Vector2Int(x, z), mg);
                                    }
                                }
                            }
                        }
                }
            }

            if (data.teleports != null)
            {
                for (int i = 0; i < data.teleports.Length; i++)
                {
                    TeleportConfig tp = data.teleports[i];
                    if (tp == null) continue;

                    Vector2Int entryCell = new Vector2Int(tp.entryX, tp.entryZ);
                    SpawnTunnelPortalVisual(
                        railsParent.transform,
                        runtimeGrid,
                        $"TunnelPortal_{i}_A",
                        entryCell,
                        GetWorldPosition(tp.entryX, tp.entryZ, heightOffset, gridWidth, gridLength, tileSize),
                        tp.pairColorIndex,
                        runtimeGrid.GetTunnelOpeningRotationY(entryCell));

                    Vector2Int exitCell = new Vector2Int(tp.exitX, tp.exitZ);
                    SpawnTunnelPortalVisual(
                        railsParent.transform,
                        runtimeGrid,
                        $"TunnelPortal_{i}_B",
                        exitCell,
                        GetWorldPosition(tp.exitX, tp.exitZ, heightOffset, gridWidth, gridLength, tileSize),
                        tp.pairColorIndex,
                        runtimeGrid.GetTunnelOpeningRotationY(exitCell));
                }
            }

            float pathSurfaceY = heightOffset;
            float raisedSurfaceY = heightOffset;
            if (roundedTerrainActive && roundedSettings != null)
            {
                pathSurfaceY = roundedSettings.pathTopY;
                raisedSurfaceY = roundedSettings.raisedTopY;
            }
            else if ((terrainMode == TerrainMode.Layered || terrainMode == TerrainMode.RoundedLayered) && layeredSettings != null)
            {
                pathSurfaceY = layeredSettings.pathTopY;
                raisedSurfaceY = layeredSettings.raisedTopY;
            }

            for (int i = 0; i < builtDocks.Count; i++)
            {
                BuiltDockEntry entry = builtDocks[i];
                if (entry.stationRoot == null) continue;

                Vector3 worldAwayDir = entry.parkWorldPos - entry.railPos;
                worldAwayDir.y = 0f;
                if (worldAwayDir.sqrMagnitude < 0.0001f)
                    worldAwayDir = entry.stationRoot.transform.forward;

                bool compactPad = ShouldUseCompactDockPad(entry, builtDocks, rows, gridWidth, gridLength, tileSize, worldAwayDir);
                bool hasRaisedGroundUnderPark = !entry.hasWaterHole;
                if (hasRaisedGroundUnderPark &&
                    TryWorldToGrid(entry.parkWorldPos, gridWidth, gridLength, tileSize, out int px, out int pz))
                {
                    char underCell = rows[pz][px];
                    if (underCell == '2' || LevelGridCellRules.IsTrack(underCell))
                        hasRaisedGroundUnderPark = false;
                }

                DeliveryDockVisual dockVisual = entry.stationRoot.GetComponent<DeliveryDockVisual>();
                if (dockVisual == null)
                    dockVisual = entry.stationRoot.AddComponent<DeliveryDockVisual>();

                dockVisual.Bind(
                    entry.station,
                    entry.queue,
                    pathSurfaceY,
                    raisedSurfaceY,
                    entry.railPos.y + dockY,
                    entry.hasWaterHole,
                    compactPad,
                    worldAwayDir,
                    hasRaisedGroundUnderPark);
            }

            GameObject spawnerObj = new GameObject("MineralSpawner");
            spawnerObj.transform.parent = buildingRoot.transform;
            MineralSpawner3D spawner = spawnerObj.AddComponent<MineralSpawner3D>();
            spawner.mineralPrefab = refs.mineralPrefab;
            spawner.mineralsPerWave = data.mineralsPerWave;
            
            if (data.minerals != null)
            {
                spawner.totalGoldRequired = 0;
                spawner.totalDiamondRequired = 0;
                spawner.totalEmeraldRequired = 0;
                spawner.totalRubyRequired = 0;
                spawner.totalSapphireRequired = 0;
                spawner.totalMysteryRequired = 0;
                foreach (var m in data.minerals)
                {
                    if (m.type == MineralType.Gold) spawner.totalGoldRequired = m.count;
                    else if (m.type == MineralType.Diamond) spawner.totalDiamondRequired = m.count;
                    else if (m.type == MineralType.Emerald) spawner.totalEmeraldRequired = m.count;
                    else if (m.type == MineralType.Ruby) spawner.totalRubyRequired = m.count;
                    else if (m.type == MineralType.Sapphire) spawner.totalSapphireRequired = m.count;
                    else if (m.type == MineralType.Mystery) spawner.totalMysteryRequired = m.count;
                }
            }


            // === FIXED PLACEMENT MODE ===
            if (data.UsesFixedPuzzleData)
            {
                spawner.SetFixedWaves(data.fixedWaves, gridWidth, gridLength, heightOffset);
            }

            if (Application.isPlaying && trainController != null)
            {
                float shovelPathSurfaceY = 0f;
                if (terrainMode == TerrainMode.RoundedLayered && roundedSettings != null)
                    shovelPathSurfaceY = roundedSettings.pathTopY;
                else if (terrainMode == TerrainMode.Layered && layeredSettings != null)
                    shovelPathSurfaceY = layeredSettings.pathTopY;

                GameObject shovelObject = new GameObject("ShovelBoost");
                shovelObject.transform.SetParent(buildingRoot.transform, false);
                ShovelBoostController shovel = shovelObject.AddComponent<ShovelBoostController>();
                shovel.Configure(data, trainController, rows, shovelPathSurfaceY);

                GameObject boomerangObject = new GameObject("BoomerangBoost");
                boomerangObject.transform.SetParent(buildingRoot.transform, false);
                BoomerangBoostController boomerang = boomerangObject.AddComponent<BoomerangBoostController>();
                boomerang.Configure(trainController, data.boomerangUses);

                GameObject undoObject = new GameObject("UndoBoost");
                undoObject.transform.SetParent(buildingRoot.transform, false);
                UndoBoostController undo = undoObject.AddComponent<UndoBoostController>();
                undo.Configure(trainController, data.undoUses);

                GameObject magnetObject = new GameObject("MagnetBoost");
                magnetObject.transform.SetParent(buildingRoot.transform, false);
                MagnetBoostController magnet = magnetObject.AddComponent<MagnetBoostController>();
                magnet.Configure(trainController, data.magnetDurationMoves, data.magnetRadiusTiles);
            }

            if (buildingRoot.GetComponent<GeneratedLevelMarker>() == null)
                buildingRoot.AddComponent<GeneratedLevelMarker>();
            return buildingRoot;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Build Exception: {e.Message}\n{e.StackTrace}");
            if (Application.isPlaying) Object.Destroy(buildingRoot);
            else Object.DestroyImmediate(buildingRoot);
            return null;
        }
    }

    private static void SpawnTunnelPortalVisual(
        Transform parent,
        RuntimeLevelGrid runtimeGrid,
        string objectName,
        Vector2Int cell,
        Vector3 worldPos,
        int pairColorIndex,
        int forcedExitRotationY)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        TunnelPortalObstacleVisual3D visual = go.AddComponent<TunnelPortalObstacleVisual3D>();
        visual.Configure(pairColorIndex, forcedExitRotationY);
        runtimeGrid.RegisterTunnelVisual(cell, visual);
    }
}


