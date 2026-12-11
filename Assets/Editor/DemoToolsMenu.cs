using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class DemoToolsMenu
{
    private const string CatalogPath = "Assets/Scripts/LevelCatalog.asset";

    [MenuItem("Tools/Mineral Train/Demo & QA/1. Unlock All Levels (1-15)")]
    public static void UnlockAllLevels()
    {
        int maxLevel = ResolveMaxReadyLevel();
        PlayerDataService.UnlockAllLevels(maxLevel);
        PlayerDataService.IsDemoMode = true;
        PlayerDataService.ResetObstacleIntroPopups();

        if (Application.isPlaying)
        {
            LevelSelectMapUI mapUi = Object.FindFirstObjectByType<LevelSelectMapUI>();
            if (mapUi != null)
                mapUi.RefreshUnlockedLevels();
        }

        Debug.Log($"[DemoTools] Unlocked all levels up to Level {maxLevel} and enabled Demo Mode (obstacle popups always show).");
    }

    [MenuItem("Tools/Mineral Train/Demo & QA/2. Reset Obstacle Popups (NEW ITEM!)")]
    public static void ResetObstaclePopups()
    {
        PlayerDataService.ResetObstacleIntroPopups();
        Debug.Log("[DemoTools] Reset all NEW ITEM obstacle intro popups (Bridge, OneWayGate, Tunnel, ReversibleGate).");
    }

    [MenuItem("Tools/Mineral Train/Demo & QA/3. Reset All Progress (Level 1)")]
    public static void ResetAllProgress()
    {
        PlayerDataService.ResetAll();

        if (Application.isPlaying)
        {
            LevelSelectMapUI mapUi = Object.FindFirstObjectByType<LevelSelectMapUI>();
            if (mapUi != null)
                mapUi.RefreshUnlockedLevels();
        }

        Debug.Log("[DemoTools] Reset all player progress back to Level 1.");
    }

    private const string DemoModeMenuPath = "Tools/Mineral Train/Demo & QA/4. Demo Mode: Always Show Obstacle Popups";

    [MenuItem(DemoModeMenuPath)]
    public static void ToggleDemoMode()
    {
        PlayerDataService.IsDemoMode = !PlayerDataService.IsDemoMode;
        Debug.Log($"[DemoTools] Demo Mode {(PlayerDataService.IsDemoMode ? "ENABLED" : "DISABLED")}.");
    }

    [MenuItem(DemoModeMenuPath, true)]
    public static bool ToggleDemoModeValidate()
    {
        Menu.SetChecked(DemoModeMenuPath, PlayerDataService.IsDemoMode);
        return true;
    }

    private static int ResolveMaxReadyLevel()
    {
        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);
        if (catalog == null)
            return 15;

        List<LevelData> ready = LevelSelectMapUI.GetReadyLevels(catalog);
        return ready != null && ready.Count > 0 ? ready[ready.Count - 1].levelNumber : 15;
    }
}

