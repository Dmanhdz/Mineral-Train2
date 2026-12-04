using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using GiantGrey.TileWorldCreator;

/// <summary>
/// TileWorldCreator V4 Advanced Sandbox Builder.
/// Creates a test scene with terrain, water, rail previews,
/// and debug overlays for visual evaluation before production integration.
/// All output lives under Assets/TileWorldPrototype/.
/// </summary>
public static class TileWorldPrototypeBuilder
{
    // ── Paths ──────────────────────────────────────────────
    private const string ScenePath      = "Assets/TileWorldPrototype/Scenes/TileWorldSandbox.unity";
    private const string ConfigPath     = "Assets/TileWorldPrototype/Config/Level1TileWorldConfiguration.asset";
    private const string PresetPath     = "Assets/TileWorldCreator/Tiles URP/BaseBlockTiles/BaseBlockPresetGreen.asset";
    private const string RuntimeRefsPath = "Assets/Scripts/LevelRuntimeReferences.asset";
    private const string GridMatPath    = "Assets/TileWorldPrototype/Materials/GridOverlay.mat";
    
        private const string DockMaterialPath = "Assets/TileWorldPrototype/Materials/DockPreview.mat";
    private const string BoatMaterialPath = "Assets/TileWorldPrototype/Materials/BoatPreview.mat";
    private const string CargoMaterialPath = "Assets/TileWorldPrototype/Materials/CargoPreview.mat";
    private const string RoadBorderMaterialPath = "Assets/TileWorldPrototype/Materials/RoadBorder.mat";
    private const string RoadSurfaceMaterialPath = "Assets/TileWorldPrototype/Materials/RoadSurface.mat";
    private const string GroundBlueprintName = "Land";
    private const string GroundBuildLayerName = "Ground Terrain";
    private const string LegacyGroundBuildLayerName = "Sand Terrain";
    private const string RailBedBuildLayerName = "Rail Bed Terrain";

    private static readonly Rect MobileGameplayViewport = new Rect(0.05f, 0.14f, 0.90f, 0.75f);

    // ── Test Matrix ────────────────────────────────────────
    // '2' = Water | '1' = raised ground | '0' = recessed rail bed
    // Coastal biome study: one gameplay island, a top harbor, and a connected
    // recessed rail-bed network. This is sandbox-only data.
    private static readonly string[] TestMap = new string[]
    {
        "2222222222222",  // 0  north ocean
        "2222222222222",  // 1  harbor water
        "2222222222222",  // 2  Boat preview position
        "2222200022222",  // 3  Dock loop
        "2222201022222",  // 4
        "2222100012222",  // 5
        "2211110111122",  // 6  rail neck to maze
        "2110000000112",  // 7  upper maze route
        "2110110110112",  // 8
        "2110110110112",  // 9
        "2110000000112",  // 10
        "2111110110112",  // 11
        "2100000110112",  // 12
        "2101110110112",  // 13
        "2100000000112",  // 14
        "2101110110112",  // 15
        "2100000000112",  // 16 lower maze route
        "2111111111112",  // 17 south field
        "2211111111122",  // 18 rounded south coast
        "2222222222222",  // 19
        "2222222222222",  // 20
    };

    // ── Menu Items ─────────────────────────────────────────

    [MenuItem("Tools/Mineral Train/Legacy/Prototype/1. Khởi Tạo Bàn Làm Việc (TWC)")]
    public static void RebuildAdvancedSandbox()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // ── Pre-cleanup: Clear old Rails layer & MobileLayout ──
        string[] oldObjects = {
            "MobileLayoutPrototype", 
            "SnackyPathLayers", 
            "RoadBorderLayer", 
            "RoadSurfaceLayer", 
            "Rail Bed Terrain", 
            "TWC_Generated_Rails",
            "RoadSurfaceLayerMesh",
            "RoadBorderLayerMesh",
            "WaterBase"
        };
        foreach(var objName in oldObjects) {
            var oldObj = GameObject.Find(objName);
            if (oldObj != null) GameObject.DestroyImmediate(oldObj);
        }

        var preConfig = AssetDatabase.LoadAssetAtPath<Configuration>(ConfigPath);
        if (preConfig != null)
        {
            foreach (var folder in preConfig.blueprintLayerFolders)
            {
                foreach (var layer in folder.blueprintLayers)
                {
                    if (layer.layerName == "Rails")
                    {
                        layer.ClearLayer();
                        EditorUtility.SetDirty(layer);
                    }
                }
            }
            // Reset grid size back to 13x21 in case it was expanded to 37x45
            preConfig.width = 13;
            preConfig.height = 21;
            EditorUtility.SetDirty(preConfig);
            AssetDatabase.SaveAssets();
        }

        // Validate assets
        var preset = AssetDatabase.LoadAssetAtPath<TilePreset>(PresetPath);
        if (preset == null) { Debug.LogError("[TWP] Coastal terrain preset missing at " + PresetPath); return; }

        // Parse matrix first — count cells
        int landOnlyCells = 0, railLandCells = 0, waterCells = 0;
        for (int z = 0; z < 21; z++)
            for (int x = 0; x < 13; x++)
            {
                char c = TestMap[z][x];
                if (c == '2') waterCells++;
                else if (c == '1') landOnlyCells++;
                else if (c == '0') railLandCells++;
            }
        int totalLand = landOnlyCells + railLandCells;
        Debug.Log($"[TWP] Matrix: LandOnly={landOnlyCells}, RailLand={railLandCells}, Water={waterCells}, TotalLand={totalLand}");

        // Open / create scene
        UnityEngine.SceneManagement.Scene scene;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        else
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // Clean slate — destroy everything
        foreach (var go in scene.GetRootGameObjects())
            GameObject.DestroyImmediate(go);

        // ── Hierarchy ──
        // Main Camera
        // Directional Light
        // TileWorldPrototypeRoot
        //   TileWorldCreatorManager
        //   Environment
        //     WaterBase
        //   RailOverlay
        //   DebugOverlay
        //     GridOverlay

        // Camera
        var camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        var cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        // Bright sky blue background
        cam.backgroundColor = new Color(0.4f, 0.75f, 1.0f);
        // Tilted 75 degrees for 3D effect, orthoSize 12 to zoom in perfectly
        cam.transform.rotation = Quaternion.Euler(75, 0, 0);
        cam.transform.position = new Vector3(0f, 25f, -3f);
        cam.orthographicSize = 12f;

        // Enable Depth Texture for water shader shorelines (foam)
        cam.depthTextureMode = DepthTextureMode.Depth;

        // Light
        var lightObj = new GameObject("Directional Light");
        var light = lightObj.AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(50, -30, 0);
        light.shadows = LightShadows.Soft;
        // Pure white light with high intensity for "white sand" look
        light.color = Color.white;
        light.intensity = 1.8f;

        // Root
        var root = new GameObject("TileWorldPrototypeRoot");
        var envRoot = new GameObject("Environment");
        envRoot.transform.SetParent(root.transform);
        var railRoot = new GameObject("RailOverlay");
        railRoot.transform.SetParent(root.transform);
        var debugRoot = new GameObject("DebugOverlay");
        debugRoot.transform.SetParent(root.transform);

        // ── TileWorld Manager ──
        var mgrObj = new GameObject("TileWorldCreatorManager");
        mgrObj.transform.position = new Vector3(-6f, 0f, -10f);
        var manager = mgrObj.AddComponent<TileWorldCreatorManager>();

        var config = CreateOrLoadConfiguration();
        manager.configuration = config;

        // Migrate away from the empty dual-grid rail-bed experiment.
        if (manager.GetBuildLayer(RailBedBuildLayerName) != null)
            manager.RemoveBuildLayer(RailBedBuildLayerName);
        if (manager.GetBlueprintLayer("Rail Bed") != null)
            manager.RemoveBlueprintLayer("Rail Bed");

        var landLayer = manager.GetBlueprintLayer(GroundBlueprintName);
        if (landLayer == null) landLayer = manager.AddNewBlueprintLayer(GroundBlueprintName);

        // Pre-select the layer for drawing
        config.paintLayer = landLayer;
        config.selectedPaintLayerGuid = landLayer.guid;

        var terrainLayer = manager.GetBuildLayer(GroundBuildLayerName) as TilesBuildLayer;
        if (terrainLayer == null)
            terrainLayer = manager.GetBuildLayer(LegacyGroundBuildLayerName) as TilesBuildLayer;
        if (terrainLayer == null)
            terrainLayer = manager.AddNewBuildLayer<TilesBuildLayer>(GroundBuildLayerName);
        terrainLayer.layerName = GroundBuildLayerName;

        terrainLayer.asset = config;
        terrainLayer.configuration = config;
        terrainLayer.SetBlueprintLayer(landLayer);
        terrainLayer.SetNewTilePreset(preset);
        terrainLayer.useDualGrid = true;
        terrainLayer.scaleTileToCellSize = true;
        terrainLayer.colliderType = Configuration.ColliderType.none;
        terrainLayer.mergeTiles = true;

        EditorUtility.SetDirty(config);
        EditorUtility.SetDirty(landLayer);
        EditorUtility.SetDirty(terrainLayer);
        AssetDatabase.SaveAssets();

        manager.ResetConfiguration();
        manager.ExecuteBuildLayers(ExecutionMode.FromScratch);

        EditorSceneManager.SaveScene(scene);
        EditorApplication.delayCall += () =>
            PostBuildPhase(manager, root, envRoot.transform, railRoot.transform, debugRoot.transform,
                           cam, light, 0, totalLand, railLandCells, waterCells);
    }

    // ── Post-Build (waits for meshes) ──────────────────────
    private static void PostBuildPhase(
        TileWorldCreatorManager manager, GameObject root,
        Transform envRoot, Transform railRoot, Transform debugRoot,
        Camera cam, Light light,
        int attempt, int totalLand, int railLandCells, int waterCells)
    {
        if (manager == null || root == null) return;

        Bounds groundBounds = new Bounds(Vector3.zero, new Vector3(30, 0, 40));
        float terrainTopY = 0f;
        var groundRenderers = GetLayerRenderers(manager, GroundBuildLayerName);
        if (groundRenderers.Length > 0)
        {
            MeasureRenderers(groundRenderers, out groundBounds, out terrainTopY);
        }

        // Height auto-tune (one shot only)
        if (attempt == 0 && Mathf.Abs(terrainTopY) > 0.05f)
        {
            var groundLayer = manager.GetBuildLayer(GroundBuildLayerName) as TilesBuildLayer;
            if (groundLayer != null)
            {
                groundLayer.layerYOffset -= terrainTopY;
                Debug.Log($"[TWP] Ground terrain adjusted by {-terrainTopY}");
                EditorUtility.SetDirty(groundLayer);
                AssetDatabase.SaveAssets();
                manager.ExecuteBuildLayers(ExecutionMode.FromScratch);
                EditorApplication.delayCall += () =>
                    PostBuildPhase(manager, root, envRoot, railRoot, debugRoot, cam, light,
                                   1, totalLand, railLandCells, waterCells);
                return;
            }
        }

        // Re-measure ground after adjustment.
        groundRenderers = GetLayerRenderers(manager, GroundBuildLayerName);
        if (groundRenderers.Length > 0)
        {
            MeasureRenderers(groundRenderers, out groundBounds, out terrainTopY);
        }
        Bounds terrainBounds = groundBounds;
        Debug.Log($"[TWP] GroundTop={terrainTopY:F3}");

        // ── WaterBase ──
        

        // Dark border + cream surface form the Snacky-style path tiers.
        // float roadSurfaceTopY = CreateSnackyPathLayers(root.transform, terrainTopY);

        // ── Rail Preview (only on '0' cells) ──
        // int railsPlaced = PlaceRailOverlay(railRoot, roadSurfaceTopY);
        // Debug.Log($"[TWP] Rail preview objects placed: {railsPlaced}");

        // ── Grid Overlay ──
        CreateGridOverlay(debugRoot);
        debugRoot.gameObject.SetActive(false); // Hide by default so user can admire the art

        // CreateHarborPreview(root.transform, terrainTopY);
        ConfigureDefaultArtCamera(cam, root);
        // CreateMobileLayoutOverlay(root.transform, cam);

        // ── Metrics ──
        LogMetrics(manager, root, totalLand, railLandCells, waterCells, 0, terrainBounds);

        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("[TWP] Advanced Sandbox Generation Complete.");
    }

    // ── WaterBase ──────────────────────────────────────────
    private static MeshRenderer[] GetLayerRenderers(TileWorldCreatorManager manager, string layerName)
    {
        var matches = new List<MeshRenderer>();
        foreach (var renderer in manager.GetComponentsInChildren<MeshRenderer>())
        {
            if (renderer.gameObject.name.StartsWith(layerName + "_"))
                matches.Add(renderer);
        }
        return matches.ToArray();
    }

    private static void MeasureRenderers(MeshRenderer[] renderers, out Bounds bounds, out float topY)
    {
        bounds = renderers[0].bounds;
        topY = renderers[0].bounds.max.y;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
            topY = Mathf.Max(topY, renderers[i].bounds.max.y);
        }
    }

        private static void PlaceGrassBase(Transform envRoot, Bounds terrainBounds, float terrainTopY)
    {
        Material grassMat = EnsureColorMaterial("Assets/TileWorldPrototype/Materials/GrassBase.mat", new Color(0.48f, 0.73f, 0.15f));
        if (grassMat == null) return;

        GameObject grass = GameObject.CreatePrimitive(PrimitiveType.Plane);
        grass.name = "GrassBase";
        grass.transform.SetParent(envRoot);
        GameObject.DestroyImmediate(grass.GetComponent<Collider>());
        grass.GetComponent<Renderer>().sharedMaterial = grassMat;
        grass.transform.position = new Vector3(terrainBounds.center.x, terrainTopY - 0.25f, terrainBounds.center.z);
        grass.transform.localScale = new Vector3(terrainBounds.size.x * 0.2f, 1f, terrainBounds.size.z * 0.2f);
    }

    private static void SetColorIfPresent(Material material, string property, Color value)
    {
        if (material.HasProperty(property)) material.SetColor(property, value);
    }

    private static void SetFloatIfPresent(Material material, string property, float value)
    {
        if (material.HasProperty(property)) material.SetFloat(property, value);
    }

    // ── Rail Overlay ───────────────────────────────────────


    private static float CreateSnackyPathLayers(Transform root, float groundTopY)
    {
        var pathRoot = new GameObject("SnackyPathLayers");
        pathRoot.transform.SetParent(root);

        var borderMaterial = EnsureColorMaterial(RoadBorderMaterialPath, new Color(0.16f, 0.24f, 0.11f));
        var surfaceMaterial = EnsureColorMaterial(RoadSurfaceMaterialPath, new Color(0.93f, 0.80f, 0.58f));

        float borderTop = groundTopY + 0.025f;
        float surfaceTop = groundTopY + 0.045f;
        CreatePathMeshObject(pathRoot.transform, "RoadBorderLayer", 0f, groundTopY - 0.045f,
                             borderTop, true, borderMaterial);
        CreatePathMeshObject(pathRoot.transform, "RoadSurfaceLayer", 0.12f, surfaceTop,
                             surfaceTop, false, surfaceMaterial);
        return surfaceTop;
    }

    private static void CreatePathMeshObject(
        Transform parent, string name, float exposedEdgeInset, float bottomY,
        float topY, bool includeBoundarySides, Material material)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        var uvs = new List<Vector2>();

        for (int z = 0; z < 21; z++)
        {
            for (int x = 0; x < 13; x++)
            {
                if (TestMap[z][x] != '0') continue;

                bool leftOpen = !IsRailCell(x - 1, z);
                bool rightOpen = !IsRailCell(x + 1, z);
                bool northOpen = !IsRailCell(x, z - 1);
                bool southOpen = !IsRailCell(x, z + 1);

                float centerX = x - 6f;
                float centerZ = 10f - z;
                float left = centerX - 0.5f + (leftOpen ? exposedEdgeInset : 0f);
                float right = centerX + 0.5f - (rightOpen ? exposedEdgeInset : 0f);
                float zMin = centerZ - 0.5f + (southOpen ? exposedEdgeInset : 0f);
                float zMax = centerZ + 0.5f - (northOpen ? exposedEdgeInset : 0f);

                AddMeshQuad(vertices, triangles, uvs,
                    new Vector3(left, topY, zMin), new Vector3(left, topY, zMax),
                    new Vector3(right, topY, zMax), new Vector3(right, topY, zMin));

                if (!includeBoundarySides) continue;
                if (leftOpen)
                    AddMeshQuad(vertices, triangles, uvs,
                        new Vector3(left, bottomY, zMin), new Vector3(left, bottomY, zMax),
                        new Vector3(left, topY, zMax), new Vector3(left, topY, zMin));
                if (rightOpen)
                    AddMeshQuad(vertices, triangles, uvs,
                        new Vector3(right, bottomY, zMax), new Vector3(right, bottomY, zMin),
                        new Vector3(right, topY, zMin), new Vector3(right, topY, zMax));
                if (southOpen)
                    AddMeshQuad(vertices, triangles, uvs,
                        new Vector3(left, bottomY, zMin), new Vector3(left, topY, zMin),
                        new Vector3(right, topY, zMin), new Vector3(right, bottomY, zMin));
                if (northOpen)
                    AddMeshQuad(vertices, triangles, uvs,
                        new Vector3(right, bottomY, zMax), new Vector3(right, topY, zMax),
                        new Vector3(left, topY, zMax), new Vector3(left, bottomY, zMax));
            }
        }

        var mesh = new Mesh { name = name + "Mesh" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.SetUVs(0, uvs);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static bool IsRailCell(int x, int z)
    {
        return x >= 0 && x < 13 && z >= 0 && z < 21 && TestMap[z][x] == '0';
    }

    private static void AddMeshQuad(
        List<Vector3> vertices, List<int> triangles, List<Vector2> uvs,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);
        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
        triangles.Add(start);
        triangles.Add(start + 2);
        triangles.Add(start + 3);
        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(0f, 1f));
        uvs.Add(new Vector2(1f, 1f));
        uvs.Add(new Vector2(1f, 0f));
    }

    private static void CreateHarborPreview_OLD(Transform root, float terrainTopY)
    {
        var harborRoot = new GameObject("HarborPreview");
        harborRoot.transform.SetParent(root);

        var dockMaterial = EnsureColorMaterial(DockMaterialPath, new Color(0.62f, 0.32f, 0.12f));
        var boatMaterial = EnsureColorMaterial(BoatMaterialPath, new Color(0.08f, 0.55f, 0.62f));
        var cargoMaterial = EnsureColorMaterial(CargoMaterialPath, new Color(1.0f, 0.68f, 0.08f));

        CreatePreviewPrimitive(PrimitiveType.Cube, "DockPreview", harborRoot.transform,
            new Vector3(0f, terrainTopY + 0.08f, 7.55f), Quaternion.identity,
            new Vector3(1.5f, 0.14f, 0.9f), dockMaterial);

        CreatePreviewPrimitive(PrimitiveType.Capsule, "BoatPreview", harborRoot.transform,
            new Vector3(0f, terrainTopY - 0.22f, 8.45f), Quaternion.Euler(90f, 0f, 0f),
            new Vector3(0.58f, 0.72f, 0.46f), boatMaterial);

        for (int i = -1; i <= 1; i++)
        {
            CreatePreviewPrimitive(PrimitiveType.Cube, $"CargoPreview_{i + 1}", harborRoot.transform,
                new Vector3(i * 0.28f, terrainTopY + 0.02f, 8.45f), Quaternion.identity,
                new Vector3(0.20f, 0.20f, 0.20f), cargoMaterial);
        }
    }

    private static GameObject CreatePreviewPrimitive(
        PrimitiveType type, string name, Transform parent, Vector3 position,
        Quaternion rotation, Vector3 scale, Material material, bool local = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent);
        if (local)
        {
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
        }
        else
        {
            go.transform.position = position;
            go.transform.rotation = rotation;
            go.transform.localScale = scale;
        }

        var collider = go.GetComponent<Collider>();
        if (collider != null) GameObject.DestroyImmediate(collider);
        var renderer = go.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        return go;
    }

    private static Material EnsureColorMaterial(string path, Color color)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(material, path);
        }

        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.25f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static void CreateMobileLayoutOverlay(Transform root, Camera cam)
    {
        var canvasGo = new GameObject("MobileLayoutPrototype", typeof(RectTransform), typeof(Canvas),
                                      typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(root);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 5f; // Place UI very close to camera so it's not occluded by water
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 100;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(900f, 1600f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var topHud = CreateUIPanel(canvasGo.transform, "TopHUD",
            new Vector2(0.18f, 0.91f), new Vector2(0.82f, 0.985f),
            new Color(0.12f, 0.19f, 0.23f, 0.92f));
        CreateUIText(topHud.transform, "LevelLabel", "LEVEL 1",
            new Vector2(0f, 0.48f), Vector2.one, 34, Color.white);

        var progress = CreateUIPanel(topHud.transform, "ProgressBackground",
            new Vector2(0.08f, 0.10f), new Vector2(0.92f, 0.43f),
            new Color(0.04f, 0.08f, 0.10f, 0.95f));
        CreateUIPanel(progress.transform, "ProgressFill",
            new Vector2(0.02f, 0.14f), new Vector2(0.38f, 0.86f),
            new Color(0.16f, 0.78f, 0.42f, 1f));
        CreateUIText(progress.transform, "ProgressLabel", "0 / 10",
            Vector2.zero, Vector2.one, 22, Color.white);

        var settings = CreateUIPanel(canvasGo.transform, "SettingsPlaceholder",
            new Vector2(0.85f, 0.915f), new Vector2(0.95f, 0.975f),
            new Color(0.08f, 0.45f, 0.62f, 0.96f));
        CreateUIText(settings.transform, "SettingsLabel", "SET",
            Vector2.zero, Vector2.one, 22, Color.white);

        var boosterBar = CreateUIRect(canvasGo.transform, "BoosterBar",
            new Vector2(0.08f, 0.015f), new Vector2(0.92f, 0.115f));
        string[] labels = { "UNDO", "2X", "SWAP", "HINT" };
        for (int i = 0; i < labels.Length; i++)
        {
            float xMin = 0.015f + i * 0.25f;
            var booster = CreateUIPanel(boosterBar, $"Booster_{i + 1}",
                new Vector2(xMin, 0.04f), new Vector2(xMin + 0.20f, 0.96f),
                new Color(0.10f, 0.48f, 0.66f, 0.96f));
            CreateUIText(booster.transform, "Label", labels[i],
                new Vector2(0f, 0.20f), Vector2.one, 19, Color.white);
            CreateUIText(booster.transform, "Count", "3",
                new Vector2(0.68f, 0.64f), new Vector2(0.98f, 0.98f), 16, Color.white);
        }
    }

    private static RectTransform CreateUIRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static Image CreateUIPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        var rect = CreateUIRect(parent, name, anchorMin, anchorMax);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text CreateUIText(Transform parent, string name, string value,
        Vector2 anchorMin, Vector2 anchorMax, int fontSize, Color color)
    {
        var rect = CreateUIRect(parent, name, anchorMin, anchorMax);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 10;
        text.resizeTextMaxSize = fontSize;
        text.raycastTarget = false;
        return text;
    }

    private static int PlaceRailOverlay(Transform railRoot, float terrainTopY)
    {
        var refs = AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>(RuntimeRefsPath);
        if (refs == null || refs.railPrefab == null) return 0;

        // RailTile prefab is a Cube scaled (0.35, 0.05, 0.35).
        // At default, its bottom is at y = -0.025 (half of 0.05).
        // Place its bottom at terrainTopY + small gap.
        float railBaseY = terrainTopY + 0.03f;

        int count = 0;
        for (int z = 0; z < 21; z++)
        {
            for (int x = 0; x < 13; x++)
            {
                if (TestMap[z][x] != '0') continue; // Only rail cells

                float worldX = x - 6f;
                float worldZ = 10f - z;

                var rail = PrefabUtility.InstantiatePrefab(refs.railPrefab) as GameObject;
                rail.name = $"RailPreview_{x}_{z}";
                rail.transform.SetParent(railRoot);
                // The cube with scale (0.35,0.05,0.35) has center at origin.
                // Half-height = 0.025. So center Y = railBaseY + 0.025
                rail.transform.position = new Vector3(worldX, railBaseY + 0.025f, worldZ);

                // Strip gameplay components and colliders
                foreach (var mono in rail.GetComponentsInChildren<MonoBehaviour>())
                    GameObject.DestroyImmediate(mono);
                foreach (var col in rail.GetComponentsInChildren<Collider>())
                    GameObject.DestroyImmediate(col);
                count++;
            }
        }
        return count;
    }

    // ── Grid Overlay (EditMode ref only) ───────────────────────────────────────
    private static void CreateGridOverlay(Transform debugRoot)
    {
        var gridRoot = new GameObject("GridOverlay");
        gridRoot.transform.SetParent(debugRoot);

        // Ensure material asset directory exists
        string matDir = "Assets/TileWorldPrototype/Materials";
        if (!AssetDatabase.IsValidFolder(matDir))
        {
            AssetDatabase.CreateFolder("Assets/TileWorldPrototype", "Materials");
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(GridMatPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.color = new Color(0, 1, 0, 0.4f);
            AssetDatabase.CreateAsset(mat, GridMatPath);
        }

        // Vertical lines (x = -6.5 to 6.5)
        for (int x = 0; x <= 13; x++)
        {
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = $"GridX_{x}";
            line.transform.SetParent(gridRoot.transform);
            line.transform.position = new Vector3(x - 6.5f, 0.02f, 0f);
            line.transform.localScale = new Vector3(0.02f, 0.01f, 21f);
            GameObject.DestroyImmediate(line.GetComponent<Collider>());
            line.GetComponent<Renderer>().sharedMaterial = mat;
        }
        // Horizontal lines
        for (int z = 0; z <= 21; z++)
        {
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = $"GridZ_{z}";
            line.transform.SetParent(gridRoot.transform);
            line.transform.position = new Vector3(0f, 0.02f, 10.5f - z);
            line.transform.localScale = new Vector3(13f, 0.01f, 0.02f);
            GameObject.DestroyImmediate(line.GetComponent<Collider>());
            line.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }

    // ── Metrics ────────────────────────────────────────────
    private static void ConfigureDefaultArtCamera(Camera cam, GameObject root)
    {
        cam.orthographic = true;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;

        if (EditorPrefs.HasKey("TWP_Cam_Size"))
        {
            cam.transform.position = new Vector3(
                EditorPrefs.GetFloat("TWP_Cam_X"), 
                EditorPrefs.GetFloat("TWP_Cam_Y"), 
                EditorPrefs.GetFloat("TWP_Cam_Z"));
            cam.transform.rotation = Quaternion.Euler(
                EditorPrefs.GetFloat("TWP_Cam_RotX"), 
                EditorPrefs.GetFloat("TWP_Cam_RotY"), 
                EditorPrefs.GetFloat("TWP_Cam_RotZ"));
            cam.orthographicSize = EditorPrefs.GetFloat("TWP_Cam_Size");
            return;
        }

        Bounds visualBounds = ComputeGameplayFocusBounds(root);
        if (visualBounds.size.x < 1f || visualBounds.size.z < 1f)
        {
            cam.orthographicSize = 13f;
            cam.transform.rotation = Quaternion.Euler(60f, 0f, 0f);
            cam.transform.position = new Vector3(0f, 30f, -15f);
            return;
        }

        cam.transform.rotation = Quaternion.Euler(75f, 0f, 0f);
        cam.transform.position = visualBounds.center - cam.transform.forward * 30f;
        FitOrthoToViewportRect(cam, visualBounds, 900f / 1600f, MobileGameplayViewport, 0.94f);
    }

    private static void LogMetrics(TileWorldCreatorManager manager, GameObject root, int totalLand, int railLandCells, int waterCells, int railsPlaced, Bounds terrainBounds)
    {
        Debug.Log("[TWP] LogMetrics");
    }

    // ── Screenshot Captures ────────────────────────────────

    [MenuItem("Tools/Mineral Train/Tools/Capture Debug Preview 9x16")]
    
    [MenuItem("Tools/Mineral Train/Tools/[Sửa Lỗi] Camera Đen Màn Hình")]
    public static void EmergencyFixCamera()
    {
        var camObj = GameObject.Find("Main Camera");
        if (camObj != null)
        {
            var cam = camObj.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 13f;
            cam.transform.position = new Vector3(0f, 30f, -15f);
            cam.transform.rotation = Quaternion.Euler(60f, 0f, 0f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.4f, 0.75f, 1.0f);
            Debug.Log("[TWP] Camera fixed!");
        }
        
        var canvasGo = GameObject.Find("MobileLayoutOverlay");
        if (canvasGo != null)
        {
            var canvas = canvasGo.GetComponent<Canvas>();
            if (canvas != null) {
                canvas.planeDistance = 5f;
            }
        }
    }

    public static void CaptureDebugPreview()
    {
        DoCapture(ScreenshotMode.Debug, "TileWorldPrototype_Screenshot_Debug.png");
    }

    [MenuItem("Tools/Mineral Train/Tools/Capture Terrain Preview 9x16")]
    public static void CaptureTerrainPreview()
    {
        DoCapture(ScreenshotMode.Terrain, "TileWorldPrototype_Screenshot_Terrain.png");
    }

    [MenuItem("Tools/Mineral Train/Tools/Capture Art Preview 9x16")]
    public static void CaptureArtPreview()
    {
        DoCapture(ScreenshotMode.Art, "TileWorldPrototype_Screenshot_Art.png");
    }

    private enum ScreenshotMode { Debug, Terrain, Art }

    private static void DoCapture(ScreenshotMode mode, string fileName)
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("[TWP] No Main Camera"); return; }

        var root = GameObject.Find("TileWorldPrototypeRoot");
        if (root == null) { Debug.LogError("[TWP] No TileWorldPrototypeRoot"); return; }

        var debugOverlay = root.transform.Find("DebugOverlay");
        var railOverlay  = root.transform.Find("RailOverlay");
        var mobileLayout = root.transform.Find("MobileLayoutPrototype");
        var lightObj = GameObject.Find("Directional Light");

        // ── Save state for restore ──
        Vector3    savedCamPos   = cam.transform.position;
        Quaternion savedCamRot   = cam.transform.rotation;
        bool       savedOrtho    = cam.orthographic;
        float      savedOrthoSz  = cam.orthographicSize;
        var        savedTarget   = cam.targetTexture;
        var        savedRTActive = RenderTexture.active;
        bool savedDebug = debugOverlay != null && debugOverlay.gameObject.activeSelf;
        bool savedRail  = railOverlay  != null && railOverlay.gameObject.activeSelf;
        bool savedLayout = mobileLayout != null && mobileLayout.gameObject.activeSelf;
        LightShadows savedShadows = LightShadows.None;
        Light sceneLight = null;
        if (lightObj != null)
        {
            sceneLight = lightObj.GetComponent<Light>();
            if (sceneLight != null) savedShadows = sceneLight.shadows;
        }

        RenderTexture rt = null;
        Texture2D tex = null;

        try
        {
            // ── Configure visibility ──
            bool showDebug = (mode == ScreenshotMode.Debug);
            bool showRail  = (mode == ScreenshotMode.Debug || mode == ScreenshotMode.Art);

            if (debugOverlay != null) debugOverlay.gameObject.SetActive(showDebug);
            if (railOverlay != null)  railOverlay.gameObject.SetActive(showRail);
            if (mobileLayout != null) mobileLayout.gameObject.SetActive(mode == ScreenshotMode.Art);
            if (sceneLight != null)   sceneLight.shadows = showDebug ? LightShadows.None : LightShadows.Soft;

            // Art framing follows gameplay, not decorative coastline or islets.
            Bounds visBounds = mode == ScreenshotMode.Art
                ? ComputeGameplayFocusBounds(root)
                : ComputeVisualBounds(root, showRail);

            // ── Camera setup ──
            cam.orthographic = true;
            float aspect = 900f / 1600f;

            if (mode == ScreenshotMode.Debug)
            {
                // Top-down
                cam.transform.rotation = Quaternion.Euler(90, 0, 0);
                cam.transform.position = new Vector3(visBounds.center.x, 20f, visBounds.center.z);
            }
            else
            {
                // A mild 2.5D tilt keeps the 13x21 maze readable while still
                // revealing terrain depth. 90 degrees would be pure top-down.
                Quaternion artRot = Quaternion.Euler(75, 0, 0);
                cam.transform.rotation = artRot;
                // Position camera looking at bounds center from behind-above
                float dist = 30f;
                cam.transform.position = visBounds.center - cam.transform.forward * dist;
            }

            // Fit gameplay below HUD and above boosters. Debug/Terrain use the full frame.
            if (mode == ScreenshotMode.Art)
                FitOrthoToViewportRect(cam, visBounds, aspect, MobileGameplayViewport, 0.94f);
            else
                FitOrthoToBounds(cam, visBounds, aspect, 0.83f);

            // Log camera state
            Vector2 vpMin, vpMax;
            MeasureViewportCoverage(cam, visBounds, out vpMin, out vpMax);
            float hPct = (vpMax.y - vpMin.y) * 100f;
            float wPct = (vpMax.x - vpMin.x) * 100f;
            float cxOff = Mathf.Abs((vpMin.x + vpMax.x) / 2f - 0.5f) * 100f;
            float cyOff = Mathf.Abs((vpMin.y + vpMax.y) / 2f - 0.5f) * 100f;

            Debug.Log($"[TWP] [{mode}] Camera: pos={cam.transform.position}, rot={cam.transform.rotation.eulerAngles}, " +
                      $"orthoSize={cam.orthographicSize:F2}");
            Debug.Log($"[TWP] [{mode}] Viewport: min=({vpMin.x:F3},{vpMin.y:F3}) max=({vpMax.x:F3},{vpMax.y:F3}) " +
                      $"H%={hPct:F1} W%={wPct:F1} centerOff=({cxOff:F1}%,{cyOff:F1}%)");

            // ── Render ──
            int w = 900, h = 1600;
            rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();

            // Grab stats (reference only, not authoritative for mobile perf)
            Debug.Log($"[TWP] [{mode}] UnityStats (EditMode ref only): " +
                      $"drawCalls={UnityEditor.UnityStats.drawCalls}, batches={UnityEditor.UnityStats.batches}, " +
                      $"tris={UnityEditor.UnityStats.triangles}, verts={UnityEditor.UnityStats.vertices}");

            RenderTexture.active = rt;
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();

            byte[] png = tex.EncodeToPNG();
            string fullPath = Path.Combine(Application.dataPath, "..", fileName);
            File.WriteAllBytes(fullPath, png);
            Debug.Log($"[TWP] Screenshot saved: {fileName} ({png.Length} bytes)");
        }
        finally
        {
            // ── Restore everything ──
            cam.targetTexture = savedTarget;
            RenderTexture.active = savedRTActive;
            cam.transform.position = savedCamPos;
            cam.transform.rotation = savedCamRot;
            cam.orthographic = savedOrtho;
            cam.orthographicSize = savedOrthoSz;
            if (debugOverlay != null) debugOverlay.gameObject.SetActive(savedDebug);
            if (railOverlay != null)  railOverlay.gameObject.SetActive(savedRail);
            if (mobileLayout != null) mobileLayout.gameObject.SetActive(savedLayout);
            if (sceneLight != null)   sceneLight.shadows = savedShadows;
            if (rt != null) { rt.Release(); GameObject.DestroyImmediate(rt); }
            if (tex != null) GameObject.DestroyImmediate(tex);
        }
    }

    /// <summary>
    /// Computes the combined bounds of terrain + optionally rail, excluding WaterBase and DebugOverlay.
    /// </summary>
    private static Bounds ComputeVisualBounds(GameObject root, bool includeRail)
    {
        var manager = root.GetComponentInChildren<TileWorldCreatorManager>();
        Bounds b = new Bounds(Vector3.zero, Vector3.zero);
        bool init = false;

        // Terrain renderers
        if (manager != null)
        {
            foreach (var r in manager.GetComponentsInChildren<Renderer>())
            {
                if (!init) { b = r.bounds; init = true; }
                else b.Encapsulate(r.bounds);
            }
        }

        // Rail renderers
        if (includeRail)
        {
            var railRoot = root.transform.Find("RailOverlay");
            if (railRoot != null && railRoot.gameObject.activeSelf)
            {
                foreach (var r in railRoot.GetComponentsInChildren<Renderer>())
                {
                    if (!init) { b = r.bounds; init = true; }
                    else b.Encapsulate(r.bounds);
                }
            }
        }

        return b;
    }

    private static Bounds ComputeGameplayFocusBounds(GameObject root)
    {
        var railRoot = root.transform.Find("RailOverlay");
        if (railRoot == null) return ComputeVisualBounds(root, true);

        var renderers = railRoot.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return ComputeVisualBounds(root, true);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        // Keep roughly 1.5 cells of coast around the playable maze. Decorative
        // islets may fall outside the frame instead of shrinking gameplay.
        bounds.Expand(new Vector3(3f, 1f, 3f));
        return bounds;
    }

    /// <summary>
    /// Fits an orthographic camera so the 8 corners of bounds fill 78-90% of the viewport.
    /// Camera must already have position and rotation set.
    /// </summary>
    private static void FitOrthoToBounds(Camera cam, Bounds bounds, float aspect, float fillTarget = 0.83f)
    {
        cam.orthographic = true;

        // Project all 8 corners onto camera-local XY plane
        Vector3 c = bounds.center;
        Vector3 e = bounds.extents;
        Vector3[] corners = new Vector3[8];
        corners[0] = c + new Vector3( e.x,  e.y,  e.z);
        corners[1] = c + new Vector3( e.x,  e.y, -e.z);
        corners[2] = c + new Vector3( e.x, -e.y,  e.z);
        corners[3] = c + new Vector3( e.x, -e.y, -e.z);
        corners[4] = c + new Vector3(-e.x,  e.y,  e.z);
        corners[5] = c + new Vector3(-e.x,  e.y, -e.z);
        corners[6] = c + new Vector3(-e.x, -e.y,  e.z);
        corners[7] = c + new Vector3(-e.x, -e.y, -e.z);

        // Transform corners into camera-local space
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (var corner in corners)
        {
            Vector3 local = cam.transform.InverseTransformPoint(corner);
            if (local.x < minX) minX = local.x;
            if (local.x > maxX) maxX = local.x;
            if (local.y < minY) minY = local.y;
            if (local.y > maxY) maxY = local.y;
        }

        float projW = maxX - minX;
        float projH = maxY - minY;

        // Ortho size from height and width, pick the larger
        float sizeFromH = (projH / 2f) / fillTarget;
        float sizeFromW = (projW / 2f) / (aspect * fillTarget);
        cam.orthographicSize = Mathf.Max(sizeFromH, sizeFromW);

        // Re-center camera on the projected center of the bounds
        float projCX = (minX + maxX) / 2f;
        float projCY = (minY + maxY) / 2f;
        cam.transform.position += cam.transform.right * projCX + cam.transform.up * projCY;
    }

    private static void FitOrthoToViewportRect(
        Camera cam, Bounds bounds, float aspect, Rect viewportRect, float fillTarget)
    {
        cam.orthographic = true;

        Vector3 c = bounds.center;
        Vector3 e = bounds.extents;
        Vector3[] corners =
        {
            c + new Vector3( e.x,  e.y,  e.z),
            c + new Vector3( e.x,  e.y, -e.z),
            c + new Vector3( e.x, -e.y,  e.z),
            c + new Vector3( e.x, -e.y, -e.z),
            c + new Vector3(-e.x,  e.y,  e.z),
            c + new Vector3(-e.x,  e.y, -e.z),
            c + new Vector3(-e.x, -e.y,  e.z),
            c + new Vector3(-e.x, -e.y, -e.z)
        };

        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (var corner in corners)
        {
            Vector3 local = cam.transform.InverseTransformPoint(corner);
            minX = Mathf.Min(minX, local.x);
            maxX = Mathf.Max(maxX, local.x);
            minY = Mathf.Min(minY, local.y);
            maxY = Mathf.Max(maxY, local.y);
        }

        float projectedWidth = maxX - minX;
        float projectedHeight = maxY - minY;
        float sizeFromHeight = (projectedHeight / 2f) / (viewportRect.height * fillTarget);
        float sizeFromWidth = (projectedWidth / 2f) / (aspect * viewportRect.width * fillTarget);
        cam.orthographicSize = Mathf.Max(sizeFromHeight, sizeFromWidth);

        float projectedCenterX = (minX + maxX) / 2f;
        float projectedCenterY = (minY + maxY) / 2f;
        cam.transform.position += cam.transform.right * projectedCenterX + cam.transform.up * projectedCenterY;

        Vector2 targetCenter = viewportRect.center;
        float targetWorldX = (targetCenter.x - 0.5f) * 2f * cam.orthographicSize * aspect;
        float targetWorldY = (targetCenter.y - 0.5f) * 2f * cam.orthographicSize;
        cam.transform.position -= cam.transform.right * targetWorldX + cam.transform.up * targetWorldY;
    }

    /// <summary>
    /// Measures what fraction of the viewport the bounds occupy.
    /// </summary>
    private static void MeasureViewportCoverage(Camera cam, Bounds bounds, out Vector2 vpMin, out Vector2 vpMax)
    {
        Vector3 c = bounds.center;
        Vector3 e = bounds.extents;
        Vector3[] corners = new Vector3[8];
        corners[0] = c + new Vector3( e.x,  e.y,  e.z);
        corners[1] = c + new Vector3( e.x,  e.y, -e.z);
        corners[2] = c + new Vector3( e.x, -e.y,  e.z);
        corners[3] = c + new Vector3( e.x, -e.y, -e.z);
        corners[4] = c + new Vector3(-e.x,  e.y,  e.z);
        corners[5] = c + new Vector3(-e.x,  e.y, -e.z);
        corners[6] = c + new Vector3(-e.x, -e.y,  e.z);
        corners[7] = c + new Vector3(-e.x, -e.y, -e.z);

        vpMin = new Vector2(float.MaxValue, float.MaxValue);
        vpMax = new Vector2(float.MinValue, float.MinValue);

        foreach (var corner in corners)
        {
            Vector3 vp = cam.WorldToViewportPoint(corner);
            if (vp.x < vpMin.x) vpMin.x = vp.x;
            if (vp.y < vpMin.y) vpMin.y = vp.y;
            if (vp.x > vpMax.x) vpMax.x = vp.x;
            if (vp.y > vpMax.y) vpMax.y = vp.y;
        }
    }

    // ── Clear Sandbox ──────────────────────────────────────

    [MenuItem("Tools/Mineral Train/Tools/Clear Sandbox Terrain")]
    public static void ClearSandbox()
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path != ScenePath)
        {
            Debug.LogError("[TWP] Clear only works when TileWorldSandbox.unity is the active scene.");
            return;
        }
        var oldRoot = GameObject.Find("TileWorldPrototypeRoot");
        if (oldRoot != null)
            GameObject.DestroyImmediate(oldRoot);

        var oldManager = GameObject.Find("TileWorldCreatorManager");
        if (oldManager != null)
            GameObject.DestroyImmediate(oldManager);

        EditorSceneManager.SaveScene(activeScene);
        Debug.Log("[TWP] Sandbox Cleared.");
    }

    // ── Configuration ──────────────────────────────────────

    private static Configuration CreateOrLoadConfiguration()
    {
        if (!AssetDatabase.IsValidFolder("Assets/TileWorldPrototype/Config"))
            AssetDatabase.CreateFolder("Assets/TileWorldPrototype", "Config");

        var config = AssetDatabase.LoadAssetAtPath<Configuration>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<Configuration>();
            AssetDatabase.CreateAsset(config, ConfigPath);
        }

        config.width             = 13;
        config.height            = 21;
        config.cellSize          = 1f;
        config.lastCellSize      = 1f;
        config.clusterCellSize   = 5;
        config.mergeTiles        = true;
        config.colliderType      = Configuration.ColliderType.none;
        config.useGlobalRandomSeed = true;
        config.globalRandomSeed  = 1;

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        return config;
    }
}
