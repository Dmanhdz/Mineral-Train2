using System;
using UnityEngine;

public static class BoostInventoryHelper
{
    public static bool UsesInventory(bool unlimitedUses)
    {
        return !unlimitedUses && !PlayerDataService.UseLevelDataBoostsForTests && LevelLoader.Instance != null;
    }

    public static bool ShouldStartUnlimited()
    {
        return PlayerDataService.UseLevelDataBoostsForTests || LevelLoader.Instance == null;
    }

    public static int GetEffectiveProgressLevel()
    {
        int current = LevelLoader.Instance != null ? LevelLoader.Instance.currentLevelId : 1;
        int highest = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);
        return Mathf.Max(current, highest);
    }

    public static bool IsLocked(PlayerDataService.BoostKind kind, bool unlimitedUses)
    {
        if (!UsesInventory(unlimitedUses)) return false;
        return !PlayerDataService.IsBoostUnlocked(kind, GetEffectiveProgressLevel());
    }

    public static int GetRemainingUses(PlayerDataService.BoostKind kind, bool unlimitedUses, int localRemaining)
    {
        if (!UsesInventory(unlimitedUses)) return localRemaining;
        return PlayerDataService.GetBoostCount(kind);
    }

    public static bool ConsumeUse(PlayerDataService.BoostKind kind, bool unlimitedUses, ref int localRemaining)
    {
        if (unlimitedUses) return true;
        if (UsesInventory(false))
            return PlayerDataService.TryUseBoost(kind);

        if (localRemaining <= 0) return false;
        localRemaining--;
        return true;
    }

    public static bool TryGrantFirstUnlockGift(PlayerDataService.BoostKind kind, bool unlimitedUses)
    {
        if (!UsesInventory(unlimitedUses) || IsLocked(kind, unlimitedUses)) return false;
        return PlayerDataService.GrantUnlockGiftIfNeeded(kind);
    }

    public static bool TryOpenBuyPopupIfEmpty(PlayerDataService.BoostKind kind, bool unlimitedUses, int localRemaining, Action onPurchased)
    {
        if (!UsesInventory(unlimitedUses)) return false;
        if (IsLocked(kind, unlimitedUses)) return true;
        if (GetRemainingUses(kind, unlimitedUses, localRemaining) > 0) return false;

        GameplayUITheme theme = GameUI.Instance != null ? GameUI.Instance.theme : null;
        BuyBoostPopupUI.Show(kind, theme, onPurchased);
        return true;
    }
}

