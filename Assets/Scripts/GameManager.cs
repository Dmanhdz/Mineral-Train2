using UnityEngine;
using System.Linq;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public bool isGameOver = false;
    public bool isLevelComplete = false;
    private string lastGameOverReason = "";

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (FindAnyObjectByType<LightingFixer>() == null)
            gameObject.AddComponent<LightingFixer>();
    }

    public void StartLevel()
    {
        CancelInvoke(nameof(ShowVictoryPopup));
        VictoryPopupUI.Hide();
        GameOverPopupUI.Hide();
        GameplayTutorialUI.DismissObstacleIntro();
        isGameOver = false;
        isLevelComplete = false;
        PlayerDataService.MarkLevelStarted();
        AudioManager.PlayMusic(MusicId.Gameplay);
        
        int maxMinerals = 0;
        var queues = FindObjectsByType<BoatQueue3D>(FindObjectsSortMode.None);
        foreach (var q in queues)
        {
            maxMinerals += q.boatSequence.Count * GameConstants.BoatCapacity; // Assuming each boat needs 10 minerals
        }

        if (GameUI.Instance != null)
        {
            GameUI.Instance.UpdateProgress(0, maxMinerals);
        }

        if (LevelLoader.Instance != null && LevelLoader.Instance.currentLevelId == 1)
        {
            GameplayTutorialUI.TryShowLevel1SwipeHint(GameUI.Instance != null ? GameUI.Instance.theme : null);
        }

        if (LevelLoader.Instance != null && LevelLoader.Instance.CurrentLevelData != null)
        {
            GameplayTutorialUI.TryShowObstacleIntro(
                LevelLoader.Instance.CurrentLevelData,
                GameUI.Instance != null ? GameUI.Instance.theme : null);
        }

        Debug.Log("GameManager: Level Started");
    }

    void Update()
    {
        if (isGameOver || isLevelComplete) return;

        if (!PlayerDataService.LevelInProgressWithMoves)
        {
            TrainController3D train = FindFirstObjectByType<TrainController3D>();
            if (train != null && (train.IsMoving || train.HasUndoHistory))
            {
                PlayerDataService.MarkFirstMove();
                GameplayTutorialUI.NotifyFirstMove();
            }
        }

        var queues = FindObjectsByType<BoatQueue3D>(FindObjectsSortMode.None);
        if (queues.Length > 0 && queues.All(q => q.IsFinished()))
        {
            isLevelComplete = true;
            PlayerDataService.ClearLevelInProgress();
            
            if (LevelLoader.Instance != null)
            {
                int currentLevel = LevelLoader.Instance.currentLevelId;
                int currentHighest = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);
                int newHighest = Mathf.Max(currentHighest, currentLevel + 1);
                PlayerPrefs.SetInt("HighestUnlockedLevel", newHighest);
                PlayerPrefs.Save();
            }
            
            // --- DEBUG LOG START ---
            string debugMsg = $"LEVEL COMPLETE TRIGGERED! Total queues found: {queues.Length}\n";
            foreach (var q in queues)
            {
                debugMsg += $"- Queue at {q.transform.position}: Finished={q.IsFinished()}\n";
            }
            Debug.LogWarning(debugMsg);
            // --- DEBUG LOG END ---

            Debug.Log("LEVEL COMPLETE!");
            Invoke(nameof(ShowVictoryPopup), 1.5f);
        }
    }

    
    public void RequestRevive()
    {
        GameOverPopupUI.Hide();
        isGameOver = false;
        isLevelComplete = false;
        
        TrainController3D train = FindFirstObjectByType<TrainController3D>();
        if (train != null)
        {
            train.ReviveAndRefill();
        }
    }

    public void TriggerGameOver(string reason)
    {
        if (isGameOver || isLevelComplete) return;
        isGameOver = true;
        Debug.Log("GAME OVER: " + reason);
        CameraJuiceController.Shake(0.20f, 0.28f);

        lastGameOverReason = reason;
        ShowGameOverPopup();
    }

    public void RecoverFromUndo()
    {
        CancelInvoke(nameof(ShowGameOverPopup));
        isGameOver = false;
        isLevelComplete = false;
        if (GameUI.Instance != null) GameUI.Instance.HideBoostMessage();
    }

    private void ShowGameOverPopup()
    {
        GameOverPopupUI.Show(lastGameOverReason);
    }

    private void RestartLevel()
    {
        if (LevelLoader.Instance != null)
            LevelLoader.Instance.RestartLevel();
    }

    private void ShowVictoryPopup()
    {
        VictoryPopupUI.Show();
    }

    public void GoToNextLevel()
    {
        if (LevelLoader.Instance != null)
            LevelLoader.Instance.NextLevel();
    }
}
