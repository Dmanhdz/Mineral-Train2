using UnityEngine;

public enum TerrainMode { Legacy = 0, TileWorld = 1, Layered = 2, RoundedLayered = 3 }

public class LevelGenerator : MonoBehaviour
{
    public LevelRuntimeReferences references;
    
    [Header("Terrain Settings")]
    public TerrainMode terrainMode = TerrainMode.Layered;
    public LayeredTerrainSettings layeredTerrainSettings;
    public RoundedLayeredTerrainSettings roundedTerrainSettings; // <--- New settings
    public GiantGrey.TileWorldCreator.Configuration tileWorldConfig;
    public GiantGrey.TileWorldCreator.TilePreset sandPreset;
    public Material waterMaterial;
    public Material sandMaterial;

    [Header("Offsets")]
    [Range(0f, 0.6f)] public float railHeightOffset = 0.03f;
    [Range(-0.5f, 0.5f)] public float unloadStationOffset = 0.03f;
    [Range(-0.5f, 0.5f)] public float dockHeightOffset = 0f;

    [Header("Gameplay Camera Framing")]
    public bool autoFrameGameplayCamera = true;
    [Range(60f, 89f)] public float gameplayCameraPitch = 78f;
    [Min(0.5f)] public float gameplayCameraMargin = 2f;
    
    private GameObject currentLevelRoot;

    public GameObject Build(LevelData data)
    {
        var errors = LevelDataValidation.ValidateReady(data);
        if (errors.Count > 0)
        {
            Debug.LogError("ValidateReady failed: " + string.Join(", ", errors));
            return null;
        }

        float actualRailHeight = railHeightOffset;
        float actualUnloadY = unloadStationOffset;
        float actualDockY = dockHeightOffset;

        if (terrainMode == TerrainMode.Layered && layeredTerrainSettings != null)
        {
            actualRailHeight = layeredTerrainSettings.pathTopY + railHeightOffset;
            actualUnloadY = layeredTerrainSettings.pathTopY + unloadStationOffset;
            actualDockY = layeredTerrainSettings.pathTopY + dockHeightOffset;
        }
        else if (terrainMode == TerrainMode.RoundedLayered && roundedTerrainSettings != null)
        {
            actualRailHeight = roundedTerrainSettings.pathTopY + railHeightOffset;
            actualUnloadY = roundedTerrainSettings.pathTopY + unloadStationOffset;
            actualDockY = roundedTerrainSettings.pathTopY + dockHeightOffset;
        }

        Material actualWaterMat = waterMaterial != null ? waterMaterial : (references != null ? references.waterMaterial : null);
        Material actualSandMat = sandMaterial;

        GameObject builtRoot = LevelGridUtility.BuildLevel(
            data, references, 
            actualRailHeight, actualUnloadY, actualDockY, 
            terrainMode, tileWorldConfig, sandPreset, actualWaterMat, actualSandMat,
            layeredTerrainSettings, roundedTerrainSettings, (p) => Instantiate(p));
        
        if (builtRoot == null)
        {
            Debug.LogError("BuildLevel returned null. Keeping old level.");
            return null;
        }

        GameObject oldRoot = currentLevelRoot;

        if (oldRoot != null)
        {
            oldRoot.SetActive(false);
        }

        builtRoot.name = "GeneratedLevel";
        currentLevelRoot = builtRoot;
        builtRoot.SetActive(true);

        if (oldRoot != null)
        {
            Destroy(oldRoot);
        }

        if (autoFrameGameplayCamera)
        {
            FrameGameplayCamera(data);
        }

        return builtRoot;
    }

    public void FrameGameplayCamera(LevelData data)
    {
        Camera cam = Camera.main;
        if (cam == null || data == null) return;

        int width = Mathf.Max(1, data.gridWidth);
        int length = Mathf.Max(1, data.gridLength);
        float tileSize = 1f;
        float margin = 0.2f;
        float groundY = 0f;

        // Restore the original close framing. Receiver objects are kept near
        // their Station instead of forcing the camera to zoom out around them.
        float minX = -0.5f - margin;
        float maxX = width - 0.5f + margin;
        float topPadding = 2.5f;
        float bottomPadding = 0.8f;
        float minZ = -0.5f - margin - topPadding;
        float maxZ = length - 0.5f + margin + bottomPadding;
        Vector3[] logicalCorners =
        {
            LevelGridUtility.GetWorldPosition(minX, minZ, groundY, width, length, tileSize),
            LevelGridUtility.GetWorldPosition(maxX, minZ, groundY, width, length, tileSize),
            LevelGridUtility.GetWorldPosition(maxX, maxZ, groundY, width, length, tileSize),
            LevelGridUtility.GetWorldPosition(minX, maxZ, groundY, width, length, tileSize)
        };

        Bounds frameBounds = new Bounds(logicalCorners[0], Vector3.zero);
        for (int i = 1; i < logicalCorners.Length; i++) frameBounds.Encapsulate(logicalCorners[i]);

        if (currentLevelRoot != null)
        {
            Transform rails = currentLevelRoot.transform.Find("Rails");
            if (rails != null)
            {
                foreach (Renderer renderer in rails.GetComponentsInChildren<Renderer>())
                {
                    Bounds rendererBounds = renderer.bounds;
                    frameBounds.Encapsulate(new Vector3(rendererBounds.min.x, groundY, rendererBounds.min.z));
                    frameBounds.Encapsulate(new Vector3(rendererBounds.max.x, groundY, rendererBounds.max.z));
                }
            }
        }

        Vector3 center = new Vector3(frameBounds.center.x, groundY, frameBounds.center.z);
        Vector3[] corners =
        {
            new Vector3(frameBounds.min.x, groundY, frameBounds.min.z),
            new Vector3(frameBounds.max.x, groundY, frameBounds.min.z),
            new Vector3(frameBounds.max.x, groundY, frameBounds.max.z),
            new Vector3(frameBounds.min.x, groundY, frameBounds.max.z)
        };

        cam.orthographic = true;
        gameplayCameraPitch = 65f;
        cam.transform.rotation = Quaternion.Euler(gameplayCameraPitch, 0f, 0f);
        cam.transform.position = center - cam.transform.forward * 40f;

        float aspect = cam.aspect;
        if (aspect <= 0.01f)
        {
            aspect = (Screen.height > 0) ? (float)Screen.width / Screen.height : 9f / 16f;
            cam.aspect = aspect;
        }

        float maxHorizontal = 0f;
        float maxVertical = 0f;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 local = cam.transform.InverseTransformPoint(corners[i]);
            maxHorizontal = Mathf.Max(maxHorizontal, Mathf.Abs(local.x));
            maxVertical = Mathf.Max(maxVertical, Mathf.Abs(local.y));
        }

        float requiredSize = Mathf.Max(maxVertical, maxHorizontal / aspect);
        cam.orthographicSize = Mathf.Max(1f, requiredSize * 1.02f);
        Debug.Log(
            $"Gameplay camera restored to close framing: center={center}, " +
            $"pitch={gameplayCameraPitch}, ortho={cam.orthographicSize:0.###}");
    }
}
