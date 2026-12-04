using System.Collections.Generic;
using UnityEngine;

public enum MineralType
{
    Gold,
    Diamond,
    Emerald,
    Ruby,
    Sapphire,   // Thêm loại thứ 5 (màu tím/xanh dương)
    Mystery     // Thêm loại đặc biệt (ngẫu nhiên)
}

public class MineralSpawner3D : MonoBehaviour
{
    public static MineralSpawner3D Instance { get; private set; }

    [Header("=== CÀI ĐẶT SỐ LƯỢNG ===")]
    public int totalGoldRequired = 20;
    public int totalDiamondRequired = 20;
    public int totalEmeraldRequired = 20;
    public int totalRubyRequired = 20;
    public int totalSapphireRequired = 0;
    public int totalMysteryRequired = 0;
    public int mineralsPerWave = 5;

    [Header("=== PREFAB ===")]
    public GameObject mineralPrefab; // Dùng 1 prefab Cube chung, chỉ đổi màu

    private List<Vector3> _allRailPositions = new List<Vector3>();
    private List<MineralType> _spawnPool = new List<MineralType>();
    private int _activeInScene = 0;

    // === FIXED PLACEMENT MODE ===
    private MineralWavePlacement[] _fixedWaves;
    public int CurrentFixedWaveIndex => _currentFixedWaveIndex; private int _currentFixedWaveIndex = 0;
    private bool _isFixedMode = false;
    private int _gridWidth;
    private int _gridLength;
    private float _railHeightOffset;

    public void SetFixedWaves(MineralWavePlacement[] waves, int gridWidth, int gridLength, float railHeightOffset)
    {
        _fixedWaves = waves;
        _isFixedMode = true; // Governed by UsesFixedPuzzleData in LevelGridUtility
        _currentFixedWaveIndex = 0;
        _gridWidth = gridWidth;
        _gridLength = gridLength;
        _railHeightOffset = railHeightOffset;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        Initialize();
    }

    public void Initialize()
    {
        if (_isFixedMode)
        {
            SpawnFixedWave(_currentFixedWaveIndex);
            return;
        }

        // === RANDOM MODE (logic cũ) ===
        // 1. Quét toàn bộ RailTag trên bản đồ
        _allRailPositions.Clear();
        RailTag[] rails = FindObjectsByType<RailTag>(FindObjectsSortMode.None);
        foreach (var rail in rails)
        {
            // Bỏ qua nếu ô đó đồng thời là trạm giao hàng
            if (rail.GetComponent<UnloadStation3D>() != null) continue;
            
            // Bỏ qua nếu ô đó là Cầu Vượt (vì cầu có 2 tầng không gian, sinh ở giữa rất vô lý)
            if (rail.GetComponent<BridgeTag>() != null) continue;

            // Vị trí spawn trên đường ray (để khoáng sản không bị lún vào cát)
            _allRailPositions.Add(rail.transform.position + new Vector3(0, 0.165f, 0));
        }

        if (_allRailPositions.Count == 0)
        {
            Debug.LogWarning("MineralSpawner3D: Không tìm thấy đường ray nào!");
            return;
        }

        // 2. Chuẩn bị "bộ bài" khoáng sản
        PrepareSpawnPool();

        // 3. Sinh đợt đầu tiên
        SpawnWave();
    }

    private void SpawnFixedWave(int waveIndex)
    {
        if (_fixedWaves == null || waveIndex >= _fixedWaves.Length || mineralPrefab == null) return;
        if (_fixedWaves[waveIndex].placements == null) return;

        int spawned = 0;
        foreach (var placement in _fixedWaves[waveIndex].placements)
        {
            Vector3 worldPos = LevelGridUtility.GetWorldPosition(
                placement.x, placement.z,
                _railHeightOffset + 0.165f,
                _gridWidth, _gridLength, 1f);

            GameObject newMineral = Instantiate(mineralPrefab, worldPos, Quaternion.identity);
            newMineral.transform.SetParent(transform);

            Mineral3D mineralScript = newMineral.GetComponent<Mineral3D>();
            if (mineralScript != null)
            {
                mineralScript.mineralType = placement.type;
                mineralScript.mineralColor = GetMineralColor(placement.type);
            }

            _activeInScene++;
            spawned++;
        }

        Debug.Log($"MineralSpawner3D [FIXED MODE]: Đã spawn {spawned} khoáng sản cho Wave {waveIndex + 1}.");
    }

    private void PrepareSpawnPool()
    {
        _spawnPool.Clear();

        for (int i = 0; i < totalGoldRequired; i++) _spawnPool.Add(MineralType.Gold);
        for (int i = 0; i < totalDiamondRequired; i++) _spawnPool.Add(MineralType.Diamond);
        for (int i = 0; i < totalEmeraldRequired; i++) _spawnPool.Add(MineralType.Emerald);
        for (int i = 0; i < totalRubyRequired; i++) _spawnPool.Add(MineralType.Ruby);
        for (int i = 0; i < totalSapphireRequired; i++) _spawnPool.Add(MineralType.Sapphire);
        for (int i = 0; i < totalMysteryRequired; i++) _spawnPool.Add(MineralType.Mystery);

        // Fisher-Yates Shuffle
        for (int i = 0; i < _spawnPool.Count; i++)
        {
            int rand = Random.Range(i, _spawnPool.Count);
            MineralType temp = _spawnPool[i];
            _spawnPool[i] = _spawnPool[rand];
            _spawnPool[rand] = temp;
        }

        Debug.Log($"MineralSpawner3D: Đã nạp {totalGoldRequired} Vàng, {totalDiamondRequired} Kim Cương, {totalEmeraldRequired} Ngọc Lục Bảo và {totalRubyRequired} Hồng Ngọc vào Pool.");
    }

    private void SpawnWave()
    {
        int currentLimit = Mathf.Min(mineralsPerWave - _activeInScene, _spawnPool.Count);
        for (int i = 0; i < currentLimit; i++)
        {
            SpawnSingleMineral();
        }
    }

    private void SpawnSingleMineral()
    {
        if (_allRailPositions.Count == 0 || _spawnPool.Count == 0) return;

        MineralType typeToSpawn = _spawnPool[0];

        // Thử tìm chỗ trống
        for (int i = 0; i < 10; i++)
        {
            int randomIndex = Random.Range(0, _allRailPositions.Count);
            Vector3 randomPos = _allRailPositions[randomIndex];

            // Quét xem có vật nào đang chiếm ô này chưa (Bán kính 0.2)
            Collider[] hits = Physics.OverlapSphere(randomPos, 0.2f);
            bool isOccupied = false;
            foreach (var hit in hits)
            {
                if (hit.GetComponent<Mineral3D>() != null || hit.GetComponent<TrainController3D>() != null)
                {
                    isOccupied = true;
                    break;
                }
            }

            if (!isOccupied)
            {
                GameObject newMineral = Instantiate(mineralPrefab, randomPos, Quaternion.identity);
                newMineral.transform.SetParent(transform);
                
                Mineral3D mineralScript = newMineral.GetComponent<Mineral3D>();
                if (mineralScript != null)
                {
                    mineralScript.mineralType = typeToSpawn;
                    mineralScript.mineralColor = GetMineralColor(typeToSpawn);
                }
                
                _spawnPool.RemoveAt(0);
                _activeInScene++;
                return;
            }
        }
        Debug.LogWarning("MineralSpawner3D: Không tìm được ô trống để sinh!");
    }

    public static Color GetMineralColor(MineralType type)
    {
        switch (type)
        {
            case MineralType.Gold:     return Color.yellow;
            case MineralType.Diamond:  return Color.cyan;
            case MineralType.Emerald:  return Color.green;
            case MineralType.Ruby:     return Color.red;
            case MineralType.Sapphire: return new Color(0.5f, 0f, 0.5f);
            default:                   return Color.white;
        }
    }

    public void OnMineralEaten()
    {
        _activeInScene--;
        if (_activeInScene <= 0)
        {
            if (_isFixedMode)
            {
                _currentFixedWaveIndex++;
                if (_currentFixedWaveIndex < _fixedWaves.Length)
                {
                    SpawnFixedWave(_currentFixedWaveIndex);
                }
                else
                {
                    Debug.Log("MineralSpawner3D: Đã hết các wave cố định.");
                }
            }
            else
            {
                SpawnWave();
            }
        }
    }

    public GameObject RestoreMineral(MineralDeliveryItem item)
    {
        if (mineralPrefab == null) return null;

        GameObject restored = Instantiate(mineralPrefab, item.worldPosition, item.worldRotation);
        restored.name = "RestoredMineral";
        restored.transform.SetParent(transform, true);

        Mineral3D mineral = restored.GetComponent<Mineral3D>();
        if (mineral != null)
        {
            mineral.mineralType = item.type;
            mineral.mineralColor = item.color;
        }

        _activeInScene++;
        return restored;
    }
}

