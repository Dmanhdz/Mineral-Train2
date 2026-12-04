using UnityEngine;

public static class EconomyConfig
{
    public const int StartingCoins = 500;
    public const int BoostPackPrice = 200;
    public const int BoostPackAmount = 3;
    public const int RevivePrice = 250;
    public const int RefillHeartsPrice = 300;

    public const int MaxHearts = 5;
    public const int HeartRegenMinutes = 30;
    public const int HeartRegenSeconds = HeartRegenMinutes * 60;

    public const int BoostUnlockGiftAmount = 3;
    public const int StreakMax = 5;

    public const int DevRefillCoinAmount = 1000;
    public const int DevRefillBoostAmount = 5;

    public readonly struct DailyRewardEntry
    {
        public readonly int coins;
        public readonly bool hasBoost;
        public readonly PlayerDataService.BoostKind boostKind;
        public readonly int boostAmount;
        public readonly int infiniteHeartMinutes;

        public DailyRewardEntry(
            int coins,
            bool hasBoost = false,
            PlayerDataService.BoostKind boostKind = PlayerDataService.BoostKind.Shovel,
            int boostAmount = 0,
            int infiniteHeartMinutes = 0)
        {
            this.coins = coins;
            this.hasBoost = hasBoost;
            this.boostKind = boostKind;
            this.boostAmount = boostAmount;
            this.infiniteHeartMinutes = infiniteHeartMinutes;
        }
    }

    public static readonly DailyRewardEntry[] DailyRewards =
    {
        new DailyRewardEntry(50),
        new DailyRewardEntry(75),
        new DailyRewardEntry(100),
        new DailyRewardEntry(0, hasBoost: true, boostKind: PlayerDataService.BoostKind.Shovel, boostAmount: 1),
        new DailyRewardEntry(150),
        new DailyRewardEntry(200),
        new DailyRewardEntry(300, infiniteHeartMinutes: 30)
    };

    public static int WinBaseCoin(int levelNumber)
    {
        int clampedLevel = Mathf.Max(1, levelNumber);
        return Mathf.Min(100, 50 + 5 * clampedLevel);
    }

    public static int GetBoostUnlockLevel(PlayerDataService.BoostKind kind)
    {
        switch (kind)
        {
            case PlayerDataService.BoostKind.Shovel: return 2;
            case PlayerDataService.BoostKind.Boomerang: return 3;
            case PlayerDataService.BoostKind.Undo: return 4;
            case PlayerDataService.BoostKind.Magnet: return 5;
            default: return 1;
        }
    }
}

