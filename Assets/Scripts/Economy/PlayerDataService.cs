using System;
using System.Globalization;
using UnityEngine;

public static class PlayerDataService
{
    public enum BoostKind
    {
        Shovel = 0,
        Boomerang = 1,
        Undo = 2,
        Magnet = 3
    }

    public readonly struct DailyRewardGrant
    {
        public readonly bool claimed;
        public readonly int dayIndex;
        public readonly int coins;
        public readonly bool hasBoost;
        public readonly BoostKind boostKind;
        public readonly int boostAmount;
        public readonly int infiniteHeartMinutes;

        public DailyRewardGrant(
            bool claimed,
            int dayIndex,
            int coins,
            bool hasBoost,
            BoostKind boostKind,
            int boostAmount,
            int infiniteHeartMinutes)
        {
            this.claimed = claimed;
            this.dayIndex = dayIndex;
            this.coins = coins;
            this.hasBoost = hasBoost;
            this.boostKind = boostKind;
            this.boostAmount = boostAmount;
            this.infiniteHeartMinutes = infiniteHeartMinutes;
        }
    }

    private const string InitializedKey = "PlayerData_Initialized";
    private const string CoinsKey = "PlayerData_Coins";
    private const string HeartsKey = "PlayerData_Hearts";
    private const string NextHeartUtcTicksKey = "PlayerData_NextHeartUtcTicks";
    private const string InfiniteHeartUntilUtcTicksKey = "PlayerData_InfiniteHeartUntilUtcTicks";
    private const string BoostCountPrefix = "PlayerData_Boost_";
    private const string BoostGiftPrefix = "PlayerData_BoostGift_";
    private const string WinStreakKey = "PlayerData_WinStreak";
    private const string DailyDayIndexKey = "PlayerData_DailyDayIndex";
    private const string LastDailyClaimDateKey = "PlayerData_LastDailyClaimDate";
    private const string PlayerIdKey = "PlayerData_PlayerId";
    public const string DemoModeKey = "PlayerData_DemoMode";

    public static bool IsDemoMode
    {
        get => PlayerPrefs.GetInt(DemoModeKey, 0) != 0;
        set
        {
            PlayerPrefs.SetInt(DemoModeKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static Func<DateTime> UtcNowProvider = () => DateTime.UtcNow;
    public static Func<DateTime> LocalNowProvider = () => DateTime.Now;

    public static bool UseLevelDataBoostsForTests { get; set; }

    public static event Action<int> OnCoinsChanged;
    public static event Action OnHeartsChanged;
    public static event Action<BoostKind, int> OnBoostCountChanged;
    public static event Action<int> OnWinStreakChanged;
    public static event Action OnDailyRewardChanged;

    private static bool _levelStarted;
    private static bool _hasMadeFirstMove;

    public static bool LevelInProgressWithMoves => _levelStarted && _hasMadeFirstMove;

    public static void ResetClockProviders()
    {
        UtcNowProvider = () => DateTime.UtcNow;
        LocalNowProvider = () => DateTime.Now;
    }

    public static void EnsureInitialized()
    {
        if (PlayerPrefs.GetInt(InitializedKey, 0) != 0)
            return;

        PlayerPrefs.SetInt(InitializedKey, 1);
        PlayerPrefs.SetInt(CoinsKey, EconomyConfig.StartingCoins);
        PlayerPrefs.SetInt(HeartsKey, EconomyConfig.MaxHearts);
        PlayerPrefs.SetString(NextHeartUtcTicksKey, "0");
        PlayerPrefs.SetString(InfiniteHeartUntilUtcTicksKey, "0");
        PlayerPrefs.SetInt(WinStreakKey, 0);
        PlayerPrefs.SetInt(DailyDayIndexKey, 0);
        PlayerPrefs.SetString(LastDailyClaimDateKey, string.Empty);

        foreach (BoostKind kind in Enum.GetValues(typeof(BoostKind)))
        {
            PlayerPrefs.SetInt(BoostCountPrefix + kind, 0);
            PlayerPrefs.SetInt(BoostGiftPrefix + kind, 0);
        }

        PlayerPrefs.Save();
    }

    public static string PlayerId
    {
        get
        {
            EnsureInitialized();
            string existing = PlayerPrefs.GetString(PlayerIdKey, string.Empty);
            if (!string.IsNullOrEmpty(existing))
                return existing;

            string created = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(PlayerIdKey, created);
            PlayerPrefs.Save();
            return created;
        }
    }

    public static int Coins
    {
        get
        {
            EnsureInitialized();
            return Mathf.Max(0, PlayerPrefs.GetInt(CoinsKey, EconomyConfig.StartingCoins));
        }
    }

    public static void AddCoins(int amount)
    {
        if (amount <= 0) return;
        EnsureInitialized();
        int next = Coins + amount;
        PlayerPrefs.SetInt(CoinsKey, next);
        PlayerPrefs.Save();
        OnCoinsChanged?.Invoke(next);
    }

    public static bool TrySpendCoins(int amount)
    {
        if (amount < 0) return false;
        EnsureInitialized();
        if (amount == 0) return true;

        int current = Coins;
        if (current < amount) return false;

        int next = current - amount;
        PlayerPrefs.SetInt(CoinsKey, next);
        PlayerPrefs.Save();
        OnCoinsChanged?.Invoke(next);
        return true;
    }

    public static int Hearts
    {
        get
        {
            EnsureInitialized();
            RegenTick();
            return Mathf.Clamp(PlayerPrefs.GetInt(HeartsKey, EconomyConfig.MaxHearts), 0, EconomyConfig.MaxHearts);
        }
    }

    public static bool IsFull => Hearts >= EconomyConfig.MaxHearts;

    public static bool IsInfinite
    {
        get
        {
            EnsureInitialized();
            long untilTicks = ReadTicks(InfiniteHeartUntilUtcTicksKey);
            return untilTicks > UtcNow().Ticks;
        }
    }

    public static TimeSpan InfiniteRemaining
    {
        get
        {
            EnsureInitialized();
            long untilTicks = ReadTicks(InfiniteHeartUntilUtcTicksKey);
            long diff = untilTicks - UtcNow().Ticks;
            return diff > 0 ? TimeSpan.FromTicks(diff) : TimeSpan.Zero;
        }
    }

    public static TimeSpan TimeToNextHeart
    {
        get
        {
            EnsureInitialized();
            RegenTick();
            int current = PlayerPrefs.GetInt(HeartsKey, EconomyConfig.MaxHearts);
            if (current >= EconomyConfig.MaxHearts)
                return TimeSpan.Zero;

            long nextTicks = ReadTicks(NextHeartUtcTicksKey);
            if (nextTicks <= 0)
                return TimeSpan.FromSeconds(EconomyConfig.HeartRegenSeconds);

            long diff = nextTicks - UtcNow().Ticks;
            return diff > 0 ? TimeSpan.FromTicks(diff) : TimeSpan.Zero;
        }
    }

    public static void RegenTick()
    {
        EnsureInitialized();

        int current = Mathf.Clamp(PlayerPrefs.GetInt(HeartsKey, EconomyConfig.MaxHearts), 0, EconomyConfig.MaxHearts);
        if (current >= EconomyConfig.MaxHearts)
        {
            if (ReadTicks(NextHeartUtcTicksKey) != 0)
            {
                WriteTicks(NextHeartUtcTicksKey, 0);
                PlayerPrefs.Save();
            }
            return;
        }

        long nowTicks = UtcNow().Ticks;
        long regenTicks = TimeSpan.FromSeconds(EconomyConfig.HeartRegenSeconds).Ticks;
        long nextTicks = ReadTicks(NextHeartUtcTicksKey);
        bool changed = false;

        if (nextTicks <= 0)
        {
            nextTicks = nowTicks + regenTicks;
            WriteTicks(NextHeartUtcTicksKey, nextTicks);
            changed = true;
        }

        while (current < EconomyConfig.MaxHearts && nowTicks >= nextTicks)
        {
            current++;
            nextTicks += regenTicks;
            changed = true;
        }

        if (current >= EconomyConfig.MaxHearts)
        {
            current = EconomyConfig.MaxHearts;
            nextTicks = 0;
        }

        if (changed)
        {
            PlayerPrefs.SetInt(HeartsKey, current);
            WriteTicks(NextHeartUtcTicksKey, nextTicks);
            PlayerPrefs.Save();
            OnHeartsChanged?.Invoke();
        }
    }

    public static bool TryConsumeHeart()
    {
        EnsureInitialized();
        if (IsInfinite)
            return true;

        RegenTick();
        int current = Mathf.Clamp(PlayerPrefs.GetInt(HeartsKey, EconomyConfig.MaxHearts), 0, EconomyConfig.MaxHearts);
        if (current <= 0)
            return false;

        bool wasFull = current >= EconomyConfig.MaxHearts;
        current--;
        PlayerPrefs.SetInt(HeartsKey, current);

        if (wasFull || ReadTicks(NextHeartUtcTicksKey) <= 0)
        {
            long regenTicks = TimeSpan.FromSeconds(EconomyConfig.HeartRegenSeconds).Ticks;
            WriteTicks(NextHeartUtcTicksKey, UtcNow().Ticks + regenTicks);
        }

        PlayerPrefs.Save();
        OnHeartsChanged?.Invoke();
        return true;
    }

    public static void RefillHearts()
    {
        EnsureInitialized();
        PlayerPrefs.SetInt(HeartsKey, EconomyConfig.MaxHearts);
        WriteTicks(NextHeartUtcTicksKey, 0);
        PlayerPrefs.Save();
        OnHeartsChanged?.Invoke();
    }

    public static void AddHeart(int count)
    {
        if (count <= 0) return;
        EnsureInitialized();
        RegenTick();

        int current = Mathf.Clamp(PlayerPrefs.GetInt(HeartsKey, EconomyConfig.MaxHearts), 0, EconomyConfig.MaxHearts);
        int next = Mathf.Min(EconomyConfig.MaxHearts, current + count);
        PlayerPrefs.SetInt(HeartsKey, next);
        if (next >= EconomyConfig.MaxHearts)
            WriteTicks(NextHeartUtcTicksKey, 0);

        PlayerPrefs.Save();
        OnHeartsChanged?.Invoke();
    }

    public static void AddInfiniteHeartMinutes(int minutes)
    {
        if (minutes <= 0) return;
        EnsureInitialized();

        long nowTicks = UtcNow().Ticks;
        long existingUntil = ReadTicks(InfiniteHeartUntilUtcTicksKey);
        long baseTicks = existingUntil > nowTicks ? existingUntil : nowTicks;
        long updatedUntil = baseTicks + TimeSpan.FromMinutes(minutes).Ticks;

        WriteTicks(InfiniteHeartUntilUtcTicksKey, updatedUntil);
        PlayerPrefs.Save();
        OnHeartsChanged?.Invoke();
    }

    public static int GetBoostCount(BoostKind kind)
    {
        EnsureInitialized();
        return Mathf.Max(0, PlayerPrefs.GetInt(BoostCountPrefix + kind, 0));
    }

    public static void AddBoost(BoostKind kind, int amount)
    {
        if (amount <= 0) return;
        EnsureInitialized();
        int next = GetBoostCount(kind) + amount;
        PlayerPrefs.SetInt(BoostCountPrefix + kind, next);
        PlayerPrefs.Save();
        OnBoostCountChanged?.Invoke(kind, next);
    }

    public static bool TryUseBoost(BoostKind kind)
    {
        EnsureInitialized();
        int current = GetBoostCount(kind);
        if (current <= 0) return false;

        int next = current - 1;
        PlayerPrefs.SetInt(BoostCountPrefix + kind, next);
        PlayerPrefs.Save();
        OnBoostCountChanged?.Invoke(kind, next);
        return true;
    }

    public static int GetBoostUnlockLevel(BoostKind kind)
    {
        return EconomyConfig.GetBoostUnlockLevel(kind);
    }

    public static bool IsBoostUnlocked(BoostKind kind, int highestLevel)
    {
        return highestLevel >= GetBoostUnlockLevel(kind);
    }

    public static bool HasGrantedUnlockGift(BoostKind kind)
    {
        EnsureInitialized();
        return PlayerPrefs.GetInt(BoostGiftPrefix + kind, 0) != 0;
    }

    public static bool GrantUnlockGiftIfNeeded(BoostKind kind)
    {
        EnsureInitialized();
        if (HasGrantedUnlockGift(kind))
            return false;

        PlayerPrefs.SetInt(BoostGiftPrefix + kind, 1);
        int next = GetBoostCount(kind) + EconomyConfig.BoostUnlockGiftAmount;
        PlayerPrefs.SetInt(BoostCountPrefix + kind, next);
        PlayerPrefs.Save();
        OnBoostCountChanged?.Invoke(kind, next);
        return true;
    }

    public static int WinStreak
    {
        get
        {
            EnsureInitialized();
            return Mathf.Clamp(PlayerPrefs.GetInt(WinStreakKey, 0), 0, EconomyConfig.StreakMax);
        }
    }

    public static bool StreakActive => WinStreak >= EconomyConfig.StreakMax;

    public static void RegisterWin()
    {
        EnsureInitialized();
        int next = Mathf.Min(EconomyConfig.StreakMax, WinStreak + 1);
        PlayerPrefs.SetInt(WinStreakKey, next);
        PlayerPrefs.Save();
        OnWinStreakChanged?.Invoke(next);
    }

    public static void ResetStreak()
    {
        EnsureInitialized();
        if (WinStreak == 0) return;
        PlayerPrefs.SetInt(WinStreakKey, 0);
        PlayerPrefs.Save();
        OnWinStreakChanged?.Invoke(0);
    }

    public static int DailyDayIndex
    {
        get
        {
            EnsureInitialized();
            return GetEffectiveDailyDayIndex();
        }
    }

    public static string LastDailyClaimDate
    {
        get
        {
            EnsureInitialized();
            return PlayerPrefs.GetString(LastDailyClaimDateKey, string.Empty);
        }
    }

    public static bool CanClaimDaily
    {
        get
        {
            EnsureInitialized();
            DateTime today = LocalToday();
            if (!TryParseDate(PlayerPrefs.GetString(LastDailyClaimDateKey, string.Empty), out DateTime lastDate))
                return true;
            return lastDate.Date < today;
        }
    }

    public static DailyRewardGrant ClaimDaily()
    {
        EnsureInitialized();
        if (!CanClaimDaily)
            return new DailyRewardGrant(false, DailyDayIndex, 0, false, BoostKind.Shovel, 0, 0);

        int dayIndex = GetEffectiveDailyDayIndex();
        EconomyConfig.DailyRewardEntry reward = EconomyConfig.DailyRewards[dayIndex];

        if (reward.coins > 0)
            AddCoins(reward.coins);
        if (reward.hasBoost && reward.boostAmount > 0)
            AddBoost(reward.boostKind, reward.boostAmount);
        if (reward.infiniteHeartMinutes > 0)
            AddInfiniteHeartMinutes(reward.infiniteHeartMinutes);

        DateTime today = LocalToday();
        PlayerPrefs.SetString(LastDailyClaimDateKey, today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        PlayerPrefs.SetInt(DailyDayIndexKey, (dayIndex + 1) % EconomyConfig.DailyRewards.Length);
        PlayerPrefs.Save();
        OnDailyRewardChanged?.Invoke();

        return new DailyRewardGrant(
            true,
            dayIndex,
            reward.coins,
            reward.hasBoost,
            reward.boostKind,
            reward.boostAmount,
            reward.infiniteHeartMinutes);
    }

    public static void MarkLevelStarted()
    {
        _levelStarted = true;
        _hasMadeFirstMove = false;
    }

    public static void MarkFirstMove()
    {
        if (_levelStarted)
            _hasMadeFirstMove = true;
    }

    public static void ClearLevelInProgress()
    {
        _levelStarted = false;
        _hasMadeFirstMove = false;
    }

    public static void DevRefill()
    {
        EnsureInitialized();
        RefillHearts();
        AddCoins(EconomyConfig.DevRefillCoinAmount);
        foreach (BoostKind kind in Enum.GetValues(typeof(BoostKind)))
            AddBoost(kind, EconomyConfig.DevRefillBoostAmount);
        UnlockAllLevels(15);
        IsDemoMode = true;
        ResetObstacleIntroPopups();
    }

    public static void UnlockAllLevels(int maxLevel = 15)
    {
        EnsureInitialized();
        int target = Mathf.Max(1, maxLevel);
        int current = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);
        if (target > current)
        {
            PlayerPrefs.SetInt("HighestUnlockedLevel", target);
            PlayerPrefs.Save();
        }
    }

    public static void ResetObstacleIntroPopups()
    {
        PlayerPrefs.DeleteKey(GameplayTutorialUI.BridgeIntroDoneKey);
        PlayerPrefs.DeleteKey(GameplayTutorialUI.GateIntroDoneKey);
        PlayerPrefs.DeleteKey(GameplayTutorialUI.TunnelIntroDoneKey);
        PlayerPrefs.DeleteKey(GameplayTutorialUI.ReversibleGateIntroDoneKey);
        PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(InitializedKey);
        PlayerPrefs.DeleteKey(CoinsKey);
        PlayerPrefs.DeleteKey(HeartsKey);
        PlayerPrefs.DeleteKey(NextHeartUtcTicksKey);
        PlayerPrefs.DeleteKey(InfiniteHeartUntilUtcTicksKey);
        PlayerPrefs.DeleteKey(WinStreakKey);
        PlayerPrefs.DeleteKey(DailyDayIndexKey);
        PlayerPrefs.DeleteKey(LastDailyClaimDateKey);
        foreach (BoostKind kind in Enum.GetValues(typeof(BoostKind)))
        {
            PlayerPrefs.DeleteKey(BoostCountPrefix + kind);
            PlayerPrefs.DeleteKey(BoostGiftPrefix + kind);
        }
        PlayerPrefs.DeleteKey("HighestUnlockedLevel");
        PlayerPrefs.DeleteKey("ShopStarterPurchased");
        PlayerPrefs.DeleteKey("ShopFreshPickExpiryUtcTicks");
        PlayerPrefs.DeleteKey("DailyAutoShownDate");
        PlayerPrefs.DeleteKey(GameplayTutorialUI.Level1SwipeDoneKey);
        PlayerPrefs.DeleteKey(GameplayTutorialUI.BridgeIntroDoneKey);
        PlayerPrefs.DeleteKey(GameplayTutorialUI.GateIntroDoneKey);
        PlayerPrefs.DeleteKey(GameplayTutorialUI.TunnelIntroDoneKey);
        PlayerPrefs.DeleteKey(GameplayTutorialUI.ReversibleGateIntroDoneKey);
        PlayerPrefs.DeleteKey(DemoModeKey);
        ClearLevelInProgress();
        EnsureInitialized();

        OnCoinsChanged?.Invoke(Coins);
        OnHeartsChanged?.Invoke();
        foreach (BoostKind kind in Enum.GetValues(typeof(BoostKind)))
            OnBoostCountChanged?.Invoke(kind, GetBoostCount(kind));
        OnWinStreakChanged?.Invoke(WinStreak);
        OnDailyRewardChanged?.Invoke();
    }

    private static int GetEffectiveDailyDayIndex()
    {
        int stored = Mathf.Clamp(PlayerPrefs.GetInt(DailyDayIndexKey, 0), 0, EconomyConfig.DailyRewards.Length - 1);
        string rawDate = PlayerPrefs.GetString(LastDailyClaimDateKey, string.Empty);
        if (!TryParseDate(rawDate, out DateTime lastDate))
            return stored;

        int dayGap = (LocalToday() - lastDate.Date).Days;
        if (dayGap > 1)
            return 0;

        return stored;
    }

    private static DateTime UtcNow()
    {
        return UtcNowProvider != null ? UtcNowProvider() : DateTime.UtcNow;
    }

    private static DateTime LocalToday()
    {
        return (LocalNowProvider != null ? LocalNowProvider() : DateTime.Now).Date;
    }

    private static long ReadTicks(string key)
    {
        string raw = PlayerPrefs.GetString(key, "0");
        return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks) ? ticks : 0L;
    }

    private static void WriteTicks(string key, long ticks)
    {
        PlayerPrefs.SetString(key, ticks.ToString(CultureInfo.InvariantCulture));
    }

    private static bool TryParseDate(string raw, out DateTime date)
    {
        return DateTime.TryParseExact(
            raw,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date);
    }
}

