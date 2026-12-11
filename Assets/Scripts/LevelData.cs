using UnityEngine;
using System.Collections.Generic;

public enum LevelStatus
{
    Draft,
    Ready
}

public enum LevelMode
{
    Normal,
    Hard,
    SuperHard
}

[System.Serializable]
public class MineralSpawnConfig
{
    public MineralType type;
    public int count;
}

[System.Serializable]
public class FixedMineralPlacement
{
    public int x;
    public int z;
    public MineralType type;
}

[System.Serializable]
public class MineralWavePlacement
{
    public FixedMineralPlacement[] placements;
}

[System.Serializable]
public class BoatQueueConfig
{
    public int x;
    public int z;
    public int rotationY;
    public List<MineralType> boatSequence;
    
    public int dockStyle;
    public Vector3 boatSpawnOffset = new Vector3(0, 0, 3f);
    public Vector2Int waterHoleSize = new Vector2Int(1, 1);
    public float boatFloatHeight = -0.5f;
}

[System.Serializable]
public class BridgeConfig { public int x, z; public int rotationY; }

[System.Serializable]
public class GateConfig
{
    public int x, z;
    public int rotationY;
    public bool isReversible = false;
    public int groupId = 0;
    [Min(1)] public int flipsAfterPasses = 2;
}

[System.Serializable]
public class TeleportConfig
{
    public int entryX, entryZ;
    public int exitX, exitZ;
    public int pairColorIndex = 0;
    public bool bidirectional = true;
    [Tooltip("-1 auto-resolves exit direction; otherwise 0, 90, 180, or 270.")]
    public int entryExitRotationY = -1;
    [Tooltip("-1 auto-resolves exit direction; otherwise 0, 90, 180, or 270.")]
    public int exitExitRotationY = -1;
}

[System.Serializable]
public class ShovelExitConfig
{
    public int x;
    public int z;

    [Tooltip("Exit must be an ordinary rail/junction. Stations are Shovel entry points only. -1 chooses a safe direction; otherwise use a multiple of 90 degrees.")]
    public int exitRotationY = -1;
}

[CreateAssetMenu(fileName = "Level_XX", menuName = "Mineral Train/Level Data")]
public class LevelData : ScriptableObject
{
    [Header("=== THÔNG TIN LEVEL ===")]
    public int schemaVersion = 1;
    public int generatorVersion = 0;
    public int generatorSeed = 0;
    public bool isLegacyRandomMode = false;
    public LevelStatus status = LevelStatus.Draft;
    public int levelNumber;
    public string levelName;
    public LevelMode mode;

    [Header("=== KÍCH THƯỚC ĐẢO ===")]
    public int gridWidth = 13;
    public int gridLength = 21;

    [Header("=== MA TRẬN MÊ CUNG ===")]
    [TextArea(5, 10)]
    public string mazeDataString;

    [Header("=== KHOÁNG SẢN (RANDOM MODE) ===")]
    public MineralSpawnConfig[] minerals;
    public int mineralsPerWave = 5;

    [Header("=== KHOÁNG SẢN CỐ ĐỊNH THEO WAVE (PUZZLE MODE) ===")]
    [Tooltip("Mỗi phần tử là 1 đợt xuất hiện. Vẽ khoáng sản từng đợt bằng Mineral Placement Editor.")]
    public MineralWavePlacement[] fixedWaves;

    [Header("=== CORE SOLUTION (AUTHORING) ===")]
    [Tooltip("Chuỗi hướng giải Core mode được ghi lại bằng Solution Authoring Tool.")]
    public List<PureGridDirection> authoredCoreSolution = new List<PureGridDirection>();

    [Header("=== TRẠM GIAO HÀNG ===")]
    public BoatQueueConfig[] boatQueues;

    [Header("=== TÀU HỎA ===")]
    public int trainStartYRotation = 0;

    [Header("=== CƠ CHẾ ĐẶC BIỆT ===")]
    public BridgeConfig[] bridges;
    public GateConfig[] gates;
    public TeleportConfig[] teleports;
    

    [Header("=== BOOST: SHOVEL ===")]
    [HideInInspector, Min(0)] public int shovelUses = 1;
    public ShovelExitConfig[] shovelExits;

    [Header("=== BOOST: BOOMERANG ===")]
    [HideInInspector, Min(0)] public int boomerangUses = 1;

    [Header("=== BOOST: UNDO ===")]
    [HideInInspector, Min(0)] public int undoUses = 3;

    [Header("=== BOOST: MAGNET ===")]
    [Min(1)] public int magnetDurationMoves = 3;
    [Min(0.1f)] public float magnetRadiusTiles = 2f;

    [Header("=== CERTIFICATION ===")]
    [Tooltip("Gameplay fingerprint at time of last successful certification.")]
    public string certifiedGameplayFingerprint;
    [Tooltip("Rules/simulator version used for certification.")]
    public int certifiedRulesVersion;
    [Tooltip("Solution verified during certification.")]
    public List<PureGridDirection> certifiedCoreSolution = new List<PureGridDirection>();

    // === Content Mode Helper ===
    /// <summary>True if this level uses deterministic fixed puzzle data (campaign mode).</summary>
    public bool UsesFixedPuzzleData => !isLegacyRandomMode;

    /// <summary>Check if the current certification is valid against current data.</summary>
    public bool HasValidCertification
    {
        get
        {
            if (string.IsNullOrEmpty(certifiedGameplayFingerprint)) return false;
            if (certifiedRulesVersion != LevelGameplayFingerprint.CurrentRulesVersion) return false;
            if (certifiedCoreSolution == null || certifiedCoreSolution.Count == 0) return false;
            string currentFP = LevelGameplayFingerprint.Compute(this);
            return currentFP == certifiedGameplayFingerprint;
        }
    }

    /// <summary>
    /// Returns true only if this level is fully certified and campaign-ready.
    /// </summary>
    public bool IsCertifiedReady =>
        status == LevelStatus.Ready &&
        UsesFixedPuzzleData &&
        HasValidCertification;
}
