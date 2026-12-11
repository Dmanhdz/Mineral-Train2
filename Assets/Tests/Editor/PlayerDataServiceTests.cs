using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class PlayerDataServiceTests
{
    private DateTime _fakeUtcNow;
    private DateTime _fakeLocalNow;

    [SetUp]
    public void SetUp()
    {
        _fakeUtcNow = new DateTime(2026, 11, 13, 8, 0, 0, DateTimeKind.Utc);
        _fakeLocalNow = new DateTime(2026, 11, 13, 8, 0, 0, DateTimeKind.Local);
        PlayerDataService.UtcNowProvider = () => _fakeUtcNow;
        PlayerDataService.LocalNowProvider = () => _fakeLocalNow;
        PlayerDataService.ResetAll();
    }

    [TearDown]
    public void TearDown()
    {
        PlayerDataService.ResetAll();
        PlayerDataService.ResetClockProviders();
    }

    [Test]
    public void InitialState_HasStartingCoinsAndMaxHearts()
    {
        Assert.AreEqual(EconomyConfig.StartingCoins, PlayerDataService.Coins);
        Assert.AreEqual(EconomyConfig.MaxHearts, PlayerDataService.Hearts);
        Assert.IsTrue(PlayerDataService.IsFull);
        Assert.IsFalse(PlayerDataService.IsInfinite);
        Assert.AreEqual(0, PlayerDataService.WinStreak);
    }

    [Test]
    public void Coins_AddAndTrySpend_EnforcesBalance()
    {
        int start = PlayerDataService.Coins;
        PlayerDataService.AddCoins(250);
        Assert.AreEqual(start + 250, PlayerDataService.Coins);

        Assert.IsTrue(PlayerDataService.TrySpendCoins(300));
        Assert.AreEqual(start - 50, PlayerDataService.Coins);

        Assert.IsFalse(PlayerDataService.TrySpendCoins(start + 1000));
        Assert.AreEqual(start - 50, PlayerDataService.Coins);
    }

    [Test]
    public void Hearts_ConsumeAndOfflineRegen_RestoresOverTime()
    {
        Assert.IsTrue(PlayerDataService.TryConsumeHeart());
        Assert.IsTrue(PlayerDataService.TryConsumeHeart());
        Assert.AreEqual(EconomyConfig.MaxHearts - 2, PlayerDataService.Hearts);
        Assert.IsFalse(PlayerDataService.IsFull);

        // 29 minutes -> not yet regenerated
        _fakeUtcNow = _fakeUtcNow.AddMinutes(EconomyConfig.HeartRegenMinutes - 1);
        Assert.AreEqual(EconomyConfig.MaxHearts - 2, PlayerDataService.Hearts);

        // +1 minute (total 30 min) -> +1 heart
        _fakeUtcNow = _fakeUtcNow.AddMinutes(1);
        Assert.AreEqual(EconomyConfig.MaxHearts - 1, PlayerDataService.Hearts);

        // +60 minutes -> capped at MaxHearts
        _fakeUtcNow = _fakeUtcNow.AddMinutes(60);
        Assert.AreEqual(EconomyConfig.MaxHearts, PlayerDataService.Hearts);
        Assert.IsTrue(PlayerDataService.IsFull);
        Assert.AreEqual(TimeSpan.Zero, PlayerDataService.TimeToNextHeart);
    }

    [Test]
    public void InfiniteHeart_StacksAndPreventsHeartLoss()
    {
        PlayerDataService.AddInfiniteHeartMinutes(20);
        PlayerDataService.AddInfiniteHeartMinutes(10);
        Assert.IsTrue(PlayerDataService.IsInfinite);
        Assert.AreEqual(30, Mathf.RoundToInt((float)PlayerDataService.InfiniteRemaining.TotalMinutes));

        Assert.IsTrue(PlayerDataService.TryConsumeHeart());
        Assert.AreEqual(EconomyConfig.MaxHearts, PlayerDataService.Hearts);

        _fakeUtcNow = _fakeUtcNow.AddMinutes(31);
        Assert.IsFalse(PlayerDataService.IsInfinite);
        Assert.IsTrue(PlayerDataService.TryConsumeHeart());
        Assert.AreEqual(EconomyConfig.MaxHearts - 1, PlayerDataService.Hearts);
    }

    [Test]
    public void BoostInventory_UnlockGiftAndSpend()
    {
        Assert.AreEqual(0, PlayerDataService.GetBoostCount(PlayerDataService.BoostKind.Shovel));
        Assert.IsTrue(PlayerDataService.GrantUnlockGiftIfNeeded(PlayerDataService.BoostKind.Shovel));
        Assert.AreEqual(EconomyConfig.BoostUnlockGiftAmount, PlayerDataService.GetBoostCount(PlayerDataService.BoostKind.Shovel));

        // Second call does not duplicate gift
        Assert.IsFalse(PlayerDataService.GrantUnlockGiftIfNeeded(PlayerDataService.BoostKind.Shovel));
        Assert.AreEqual(EconomyConfig.BoostUnlockGiftAmount, PlayerDataService.GetBoostCount(PlayerDataService.BoostKind.Shovel));

        Assert.IsTrue(PlayerDataService.TryUseBoost(PlayerDataService.BoostKind.Shovel));
        Assert.AreEqual(EconomyConfig.BoostUnlockGiftAmount - 1, PlayerDataService.GetBoostCount(PlayerDataService.BoostKind.Shovel));
    }

    [Test]
    public void WinStreak_AccumulatesAndResets()
    {
        for (int i = 0; i < EconomyConfig.StreakMax; i++)
            PlayerDataService.RegisterWin();

        Assert.AreEqual(EconomyConfig.StreakMax, PlayerDataService.WinStreak);
        Assert.IsTrue(PlayerDataService.StreakActive);

        // Caps at StreakMax
        PlayerDataService.RegisterWin();
        Assert.AreEqual(EconomyConfig.StreakMax, PlayerDataService.WinStreak);

        PlayerDataService.ResetStreak();
        Assert.AreEqual(0, PlayerDataService.WinStreak);
        Assert.IsFalse(PlayerDataService.StreakActive);
    }

    [Test]
    public void DailyReward_ClaimsPerDayAndResetsAfterMissedDay()
    {
        Assert.IsTrue(PlayerDataService.CanClaimDaily);
        Assert.AreEqual(0, PlayerDataService.DailyDayIndex);

        var day1 = PlayerDataService.ClaimDaily();
        Assert.IsTrue(day1.claimed);
        Assert.AreEqual(0, day1.dayIndex);
        Assert.AreEqual(50, day1.coins);
        Assert.IsFalse(PlayerDataService.CanClaimDaily);

        // Next consecutive day -> day index 1
        _fakeLocalNow = _fakeLocalNow.AddDays(1);
        Assert.IsTrue(PlayerDataService.CanClaimDaily);
        Assert.AreEqual(1, PlayerDataService.DailyDayIndex);
        var day2 = PlayerDataService.ClaimDaily();
        Assert.IsTrue(day2.claimed);
        Assert.AreEqual(75, day2.coins);

        // Skip a full day (>1 day gap) -> resets back to day 0
        _fakeLocalNow = _fakeLocalNow.AddDays(2);
        Assert.IsTrue(PlayerDataService.CanClaimDaily);
        Assert.AreEqual(0, PlayerDataService.DailyDayIndex);
    }

    [Test]
    public void TryLoadLevel_UpdatesCurrentLevelIdBeforeBuild_SoLevel1DoesNotGrantBoostUnlockGifts()
    {
        bool prevUseLevelDataBoosts = PlayerDataService.UseLevelDataBoostsForTests;
        PlayerDataService.UseLevelDataBoostsForTests = false;
        PlayerPrefs.SetInt("HighestUnlockedLevel", 1);
        PlayerPrefs.Save();

        GameObject host = new GameObject("TestLevelLoaderHost");
        GameObject builtLevel = null;

        try
        {
            LevelGenerator generator = host.AddComponent<LevelGenerator>();
            generator.references = AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>("Assets/Scripts/LevelRuntimeReferences.asset");

            LevelLoader loader = host.AddComponent<LevelLoader>();
            loader.catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
            loader.generator = generator;
            loader.currentLevelId = 15;

            MethodInfo awakeMethod = typeof(LevelLoader).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(awakeMethod);
            awakeMethod.Invoke(loader, null);

            Assert.IsTrue(loader.TryLoadLevel(1));
            Assert.AreEqual(1, loader.currentLevelId);
            Assert.AreEqual(1, BoostInventoryHelper.GetEffectiveProgressLevel());

            foreach (PlayerDataService.BoostKind kind in Enum.GetValues(typeof(PlayerDataService.BoostKind)))
            {
                Assert.IsTrue(BoostInventoryHelper.IsLocked(kind, false), $"Level 1 should keep {kind} locked");
                Assert.IsFalse(BoostInventoryHelper.TryGrantFirstUnlockGift(kind, false), $"Level 1 should not grant unlock gift for {kind}");
                Assert.IsFalse(PlayerDataService.HasGrantedUnlockGift(kind), $"Level 1 should not persist unlock gift for {kind}");
            }

            TrainController3D train = UnityEngine.Object.FindFirstObjectByType<TrainController3D>();
            if (train != null)
            {
                builtLevel = train.transform.root.gameObject;
            }
        }
        finally
        {
            PlayerDataService.UseLevelDataBoostsForTests = prevUseLevelDataBoosts;
            if (builtLevel != null && builtLevel != host)
            {
                UnityEngine.Object.DestroyImmediate(builtLevel);
            }
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void ObstacleIntro_TriggersOnceForBridgeAndGate_AndResetsWithPlayerData()
    {
        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
        Assert.NotNull(catalog);

        LevelData level1 = catalog.GetLevel(1);
        LevelData level5 = catalog.GetLevel(5);
        LevelData level6 = catalog.GetLevel(6);
        LevelData level10 = catalog.GetLevel(10);
        LevelData level14 = catalog.GetLevel(14);
        LevelData level15 = catalog.GetLevel(15);

        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(level1, out _));

        Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(level5, out GameplayTutorialUI.ObstacleKind kind5));
        Assert.AreEqual(GameplayTutorialUI.ObstacleKind.Bridge, kind5);

        PlayerPrefs.SetInt(GameplayTutorialUI.BridgeIntroDoneKey, 1);
        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(level5, out _));
        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(level6, out _));

        Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(level10, out GameplayTutorialUI.ObstacleKind kind10));
        Assert.AreEqual(GameplayTutorialUI.ObstacleKind.Tunnel, kind10);

        PlayerPrefs.SetInt(GameplayTutorialUI.TunnelIntroDoneKey, 1);
        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(level10, out _));

        Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(level14, out GameplayTutorialUI.ObstacleKind kind14));
        Assert.AreEqual(GameplayTutorialUI.ObstacleKind.ReversibleGate, kind14);

        PlayerPrefs.SetInt(GameplayTutorialUI.ReversibleGateIntroDoneKey, 1);
        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(level14, out _));
        Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(level15, out GameplayTutorialUI.ObstacleKind kind15));
        Assert.AreEqual(GameplayTutorialUI.ObstacleKind.OneWayGate, kind15);

        PlayerPrefs.SetInt(GameplayTutorialUI.GateIntroDoneKey, 1);
        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(level15, out _));
        PlayerPrefs.DeleteKey(GameplayTutorialUI.GateIntroDoneKey);

        LevelData standardGateLevel = ScriptableObject.CreateInstance<LevelData>();
        try
        {
            standardGateLevel.gates = new[] { new GateConfig { x = 1, z = 1, rotationY = 0, isReversible = false } };
            Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(standardGateLevel, out GameplayTutorialUI.ObstacleKind kindGate));
            Assert.AreEqual(GameplayTutorialUI.ObstacleKind.OneWayGate, kindGate);

            PlayerPrefs.SetInt(GameplayTutorialUI.GateIntroDoneKey, 1);
            Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(standardGateLevel, out _));

            PlayerDataService.ResetAll();
            Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(level5, out kind5));
            Assert.AreEqual(GameplayTutorialUI.ObstacleKind.Bridge, kind5);
            Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(level10, out kind10));
            Assert.AreEqual(GameplayTutorialUI.ObstacleKind.Tunnel, kind10);
            Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(level14, out kind14));
            Assert.AreEqual(GameplayTutorialUI.ObstacleKind.ReversibleGate, kind14);
            Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(standardGateLevel, out kindGate));
            Assert.AreEqual(GameplayTutorialUI.ObstacleKind.OneWayGate, kindGate);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(standardGateLevel);
        }

        int prevLang = LocalizationService.CurrentLanguage;
        try
        {
            string[] keys =
            {
                "tutorial.new_obstacle_header",
                "tutorial.got_it",
                "tutorial.bridge_title",
                "tutorial.bridge_body",
                "tutorial.gate_title",
                "tutorial.gate_body",
                "tutorial.tunnel_title",
                "tutorial.tunnel_body",
                "tutorial.reversible_gate_title",
                "tutorial.reversible_gate_body",
                "levelstart.hint_bridge",
                "levelstart.hint_gate",
                "levelstart.hint_tunnel",
                "levelstart.hint_reversible_gate"
            };

            for (int lang = 0; lang < LocalizationService.LanguageCount; lang++)
            {
                LocalizationService.SetLanguage(lang);
                foreach (string key in keys)
                {
                    string val = LocalizationService.Get(key);
                    Assert.IsFalse(string.IsNullOrEmpty(val));
                    Assert.AreNotEqual(key, val);
                }
            }
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang);
        }
    }

    [Test]
    public void DevRefill_UnlocksAllLevels_AndResetObstaclePopupsClearsIntroKeys()
    {
        PlayerDataService.ResetAll();
        Assert.AreEqual(1, PlayerPrefs.GetInt("HighestUnlockedLevel", 1));

        PlayerDataService.DevRefill();
        Assert.GreaterOrEqual(PlayerPrefs.GetInt("HighestUnlockedLevel", 1), 15);

        PlayerPrefs.SetInt(GameplayTutorialUI.BridgeIntroDoneKey, 1);
        PlayerPrefs.SetInt(GameplayTutorialUI.GateIntroDoneKey, 1);
        PlayerPrefs.SetInt(GameplayTutorialUI.TunnelIntroDoneKey, 1);
        PlayerPrefs.SetInt(GameplayTutorialUI.ReversibleGateIntroDoneKey, 1);
        PlayerDataService.ResetObstacleIntroPopups();

        Assert.AreEqual(0, PlayerPrefs.GetInt(GameplayTutorialUI.BridgeIntroDoneKey, 0));
        Assert.AreEqual(0, PlayerPrefs.GetInt(GameplayTutorialUI.GateIntroDoneKey, 0));
        Assert.AreEqual(0, PlayerPrefs.GetInt(GameplayTutorialUI.TunnelIntroDoneKey, 0));
        Assert.AreEqual(0, PlayerPrefs.GetInt(GameplayTutorialUI.ReversibleGateIntroDoneKey, 0));
    }

    [Test]
    public void DemoMode_AlwaysShowsObstaclePopups_OnSignatureLevels_AndResetsOnResetAll()
    {
        PlayerDataService.ResetAll();
        Assert.IsFalse(PlayerDataService.IsDemoMode);

        PlayerPrefs.SetInt(GameplayTutorialUI.BridgeIntroDoneKey, 1);
        PlayerPrefs.SetInt(GameplayTutorialUI.GateIntroDoneKey, 1);
        PlayerPrefs.SetInt(GameplayTutorialUI.TunnelIntroDoneKey, 1);
        PlayerPrefs.SetInt(GameplayTutorialUI.ReversibleGateIntroDoneKey, 1);

        LevelData l5 = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_05.asset");
        LevelData l10 = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_10.asset");
        LevelData l11 = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_11.asset");
        LevelData l14 = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_14.asset");
        LevelData l15 = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_15.asset");

        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(l5, out _));
        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(l10, out _));
        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(l11, out _));
        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(l14, out _));
        Assert.IsFalse(GameplayTutorialUI.ShouldShowObstacleIntro(l15, out _));

        PlayerDataService.DevRefill();
        Assert.IsTrue(PlayerDataService.IsDemoMode);

        // Even if the *Done keys are already marked 1, Demo Mode still shows the signature popup
        PlayerPrefs.SetInt(GameplayTutorialUI.BridgeIntroDoneKey, 1);
        PlayerPrefs.SetInt(GameplayTutorialUI.GateIntroDoneKey, 1);
        PlayerPrefs.SetInt(GameplayTutorialUI.TunnelIntroDoneKey, 1);
        PlayerPrefs.SetInt(GameplayTutorialUI.ReversibleGateIntroDoneKey, 1);

        Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(l5, out GameplayTutorialUI.ObstacleKind k5));
        Assert.AreEqual(GameplayTutorialUI.ObstacleKind.Bridge, k5);

        Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(l10, out GameplayTutorialUI.ObstacleKind k10));
        Assert.AreEqual(GameplayTutorialUI.ObstacleKind.Tunnel, k10);

        Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(l11, out GameplayTutorialUI.ObstacleKind k11));
        Assert.AreEqual(GameplayTutorialUI.ObstacleKind.Tunnel, k11);

        Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(l14, out GameplayTutorialUI.ObstacleKind k14));
        Assert.AreEqual(GameplayTutorialUI.ObstacleKind.ReversibleGate, k14);

        Assert.IsTrue(GameplayTutorialUI.ShouldShowObstacleIntro(l15, out GameplayTutorialUI.ObstacleKind k15));
        Assert.AreEqual(GameplayTutorialUI.ObstacleKind.OneWayGate, k15);

        PlayerDataService.ResetAll();
        Assert.IsFalse(PlayerDataService.IsDemoMode);
    }
}
