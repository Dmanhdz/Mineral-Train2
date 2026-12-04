using UnityEngine;

public class LevelLoader : MonoBehaviour
{
    public static LevelLoader Instance { get; private set; }
    public LevelCatalog catalog;
    public LevelGenerator generator;
    
    public int currentLevelId = 1;
    public LevelData CurrentLevelData { get; private set; }

    [Tooltip("If true, ignores PlayerPrefs and forces loading Current Level Id (Editor Only)")]
    public bool forceLoadCurrentLevelInEditor = true;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void Start()
    {
        int levelId = PlayerPrefs.GetInt("SelectedLevel", currentLevelId);
        
#if UNITY_EDITOR
        if (forceLoadCurrentLevelInEditor)
        {
            levelId = currentLevelId;
        }
#endif

        LevelData data = levelId > 0 ? catalog.GetLevel(levelId) : null;
        
        // If selected level is missing, find first Ready level
        if (data == null)
        {
            levelId = FindFirstReadyLevel();
            if (levelId < 0)
            {
                Debug.LogError("No Ready level found in catalog.");
                return;
            }
        }
        else if (!data.IsCertifiedReady)
        {
#if UNITY_EDITOR
            if (data.status == LevelStatus.Ready && !data.IsCertifiedReady)
        {
            Debug.LogError($"Cannot load Ready level {levelId} because its certification is missing or stale.");
            return;
        }

        if (data.status == LevelStatus.Draft)
            {
                Debug.LogWarning($"[EDITOR ONLY] Loading Draft Level {levelId} for testing purposes.");
            }
            else
            {
                Debug.LogWarning($"Level {levelId} is marked Ready but lacks valid certification! Falling back to first Ready level.");
                levelId = FindFirstReadyLevel();
            }
#else
            Debug.LogWarning($"Level {levelId} is not certified! Falling back to first Ready level.");
            levelId = FindFirstReadyLevel();
#endif
        }
        
        LoadLevel(levelId);
    }

    private int FindFirstReadyLevel()
    {
        for (int i = 1; i <= 100; i++)
        {
            if (!catalog.HasLevel(i)) break;
            LevelData d = catalog.GetLevel(i);
            if (d != null && d.IsCertifiedReady) return i;
        }
        return -1;
    }

    public void LoadLevel(int levelId)
    {
        TryLoadLevel(levelId);
    }

    public bool TryLoadLevel(int levelId)
    {
        if (catalog == null || generator == null)
        {
            Debug.LogError("LevelLoader requires a catalog and generator.");
            return false;
        }
        LevelData data = catalog.GetLevel(levelId);
        if (data == null)
        {
            Debug.LogError($"Level {levelId} not found in catalog.");
            return false;
        }
        if (data.status == LevelStatus.Ready && !data.IsCertifiedReady)
        {
            Debug.LogError($"Cannot load Ready level {levelId} because its certification is missing or stale.");
            return false;
        }

                if (data.status == LevelStatus.Draft)
        {
            Debug.LogWarning($"Cannot load Draft level {levelId} in runtime.");
            return false;
        }

        int previousLevelId = currentLevelId;
        LevelData previousLevelData = CurrentLevelData;
        currentLevelId = levelId;
        CurrentLevelData = data;

        GameObject builtRoot = generator.Build(data);
        
        if (builtRoot != null)
        {
            if (GameUI.Instance != null)
            {
                GameUI.Instance.SetLevel(currentLevelId);
            }

            if (GameManager.Instance != null)
                GameManager.Instance.StartLevel();
            LevelStartCardUI.Show(data, currentLevelId);
            return true;
        }
        else
        {
            currentLevelId = previousLevelId;
            CurrentLevelData = previousLevelData;
            Debug.LogError($"Build failed for level {levelId}. Keeping current level.");
            return false;
        }
    }

    public void NextLevel()
    {
        int nextId = currentLevelId + 1;
        if (catalog.HasLevel(nextId))
        {
            LevelData data = catalog.GetLevel(nextId);
            if (data != null && data.IsCertifiedReady)
            {
                LoadLevel(nextId);
                
                // Only update PlayerPrefs after successful load
                if (currentLevelId == nextId)
                {
                    PlayerPrefs.SetInt("HighestUnlockedLevel", 
                        Mathf.Max(PlayerPrefs.GetInt("HighestUnlockedLevel", 1), nextId));
                    PlayerPrefs.SetInt("SelectedLevel", nextId);
                }
                return;
            }
            else if (data != null && data.status == LevelStatus.Draft)
            {
                Debug.Log($"Next level {nextId} is Draft. Stopping progression.");
                return;
            }
        }
        Debug.Log("No next Ready level.");
    }

    public void RestartLevel()
    {
        if (CurrentLevelData != null && CurrentLevelData.levelNumber == 99)
        {
            LoadRuntimeGeneratedLevel(CurrentLevelData);
            return;
        }
        LoadLevel(currentLevelId);
    }

    public bool LoadRuntimeGeneratedLevel(LevelData runtimeLevel)
    {
        if (runtimeLevel == null || generator == null) return false;
        GameObject builtRoot = generator.Build(runtimeLevel);
        if (builtRoot == null) return false;

        currentLevelId = runtimeLevel.levelNumber;
        CurrentLevelData = runtimeLevel;
        if (GameUI.Instance != null)
            GameUI.Instance.SetLevel(currentLevelId);
        if (GameManager.Instance != null)
            GameManager.Instance.StartLevel();
        return true;
    }
}
