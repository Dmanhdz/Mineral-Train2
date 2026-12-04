using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class HomeAndEconomyPlayModeTests
{
    private GameplayUITheme theme;
    private GameObject testRoot;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        PlayerDataService.ResetAll();
        GameSettingsService.SetLanguageIndex(LocalizationService.EnglishIndex);
        HomeUI.SuppressAutoDailyPopupInTests = true;
        GameplayTutorialUI.SuppressTutorialInTests = true;
        PlayerDataService.UseLevelDataBoostsForTests = false;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        VictoryPopupUI.Hide();
        GameOverPopupUI.Hide();
        ShopPopupUI.Hide();
        RefillHeartsPopupUI.Hide();
        BuyBoostPopupUI.Hide();
        DailyRewardPopupUI.Hide();
        WinStreakPopupUI.Hide();
        HowToPlayPopupUI.Hide();
        TermsPopupUI.Hide();
        SettingsPopupUI.Hide();

        if (testRoot != null) Object.Destroy(testRoot);
        if (theme != null) Object.Destroy(theme);

        HomeUI.SuppressAutoDailyPopupInTests = false;
        GameplayTutorialUI.SuppressTutorialInTests = false;
        PlayerDataService.UseLevelDataBoostsForTests = false;
        GameSettingsService.SetLanguageIndex(LocalizationService.EnglishIndex);
        PlayerDataService.ResetAll();
        yield return null;
    }

    [UnityTest]
    public IEnumerator HomeScene_LoadsCleanly_And_BuildsFiveZonesWithoutLegacyText()
    {
        SceneManager.LoadScene("Home");
        yield return null;
        yield return null;

        HomeUI home = Object.FindFirstObjectByType<HomeUI>();
        Assert.IsNotNull(home, "HomeUI missing in Home scene");

        Transform safe = home.transform.Find("SafeArea");
        Assert.IsNotNull(safe);
        Assert.IsNotNull(safe.Find("TopBar/CurrencyBar"));
        Assert.IsNotNull(safe.Find("TopBar/HeartBar"));
        Assert.IsNotNull(safe.Find("TopBar/SettingsButton"));
        Assert.IsNotNull(safe.Find("DailyButton"));
        Assert.IsNotNull(safe.Find("StreakButton"));
        Assert.IsNotNull(safe.Find("HelpButton"));
        Assert.IsNull(safe.Find("LocomotiveHero"), "Home should display the static 2D background without a 3D LocomotiveHero overlay.");
        Assert.IsNotNull(safe.Find("PlayButton"));
        Assert.IsNotNull(safe.Find("BottomNavBar"));

        Image bgImg = home.transform.Find("Background")?.GetComponent<Image>();
        Assert.IsNotNull(bgImg);
        Assert.IsNotNull(bgImg.sprite);
        Assert.AreEqual("home_bg_ivory", bgImg.sprite.name);

        Image playImg = safe.Find("PlayButton")?.GetComponent<Image>();
        Assert.IsNotNull(playImg);
        Assert.IsNotNull(playImg.sprite);
        Assert.AreEqual("play_frame_wide_v2", playImg.sprite.name);
        Assert.AreEqual(Image.Type.Simple, playImg.type);
        Assert.IsTrue(playImg.preserveAspect, "PlayButton must preserve aspect ratio of play_frame_wide_v2.");

        RectTransform playTextRt = safe.Find("PlayButton/Text") as RectTransform;
        Assert.IsNotNull(playTextRt);
        Assert.GreaterOrEqual(playTextRt.offsetMin.x, 80f, "Play text should stay padded inside left green crystal rim.");
        Assert.LessOrEqual(playTextRt.offsetMax.x, -80f, "Play text should stay padded inside right green crystal rim.");

        Image settingsImg = safe.Find("TopBar/SettingsButton")?.GetComponent<Image>();
        Assert.IsNotNull(settingsImg);
        Assert.IsNotNull(settingsImg.sprite);
        Assert.AreEqual("settings_gear", settingsImg.sprite.name);
        Assert.IsTrue(settingsImg.preserveAspect);

        Text[] legacy = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Assert.AreEqual(0, legacy.Length, "Home scene should contain zero legacy UI.Text elements.");

        TextMeshProUGUI[] tmps = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (TextMeshProUGUI tmp in tmps)
        {
            Assert.IsNotNull(tmp.font, tmp.name + " has null TMP font in Home scene.");
        }
    }

    [UnityTest]
    public IEnumerator HomeZones_StayInsideSafeViewport_Across9x16_9x19_5_And_9x21()
    {
        SceneManager.LoadScene("Home");
        yield return null;
        yield return null;

        HomeUI home = Object.FindFirstObjectByType<HomeUI>();
        Assert.IsNotNull(home);
        RectTransform homeRt = home.GetComponent<RectTransform>();
        RectTransform safe = home.transform.Find("SafeArea") as RectTransform;
        Assert.IsNotNull(safe);

        Vector2[] resolutions =
        {
            new Vector2(1080f, 1920f), // 9:16
            new Vector2(1080f, 2340f), // 9:19.5
            new Vector2(1080f, 2520f), // 9:21
        };

        foreach (Vector2 res in resolutions)
        {
            homeRt.sizeDelta = res;
            Canvas.ForceUpdateCanvases();
            yield return null;

            RectTransform topBar = safe.Find("TopBar") as RectTransform;
            RectTransform bottomNav = safe.Find("BottomNavBar") as RectTransform;
            RectTransform playBtn = safe.Find("PlayButton") as RectTransform;

            Assert.IsNotNull(topBar);
            Assert.IsNotNull(bottomNav);
            Assert.IsNotNull(playBtn);

            Vector3[] safeCorners = new Vector3[4];
            Vector3[] topCorners = new Vector3[4];
            Vector3[] botCorners = new Vector3[4];
            Vector3[] playCorners = new Vector3[4];
            safe.GetWorldCorners(safeCorners);
            topBar.GetWorldCorners(topCorners);
            bottomNav.GetWorldCorners(botCorners);
            playBtn.GetWorldCorners(playCorners);

            // TopBar must stay above PlayButton, PlayButton must stay strictly above BottomNavBar, and BottomNavBar must stay inside SafeArea
            Assert.Greater(topCorners[0].y, playCorners[1].y, $"TopBar overlapped PlayButton at {res.x}x{res.y}");
            Assert.GreaterOrEqual(playCorners[0].y, botCorners[1].y - 2f, $"PlayButton overlapped BottomNav at {res.x}x{res.y}");
            Assert.GreaterOrEqual(botCorners[0].y, safeCorners[0].y - 1f, $"BottomNavBar clipped below SafeArea at {res.x}x{res.y}");
        }
    }

    [UnityTest]
    public IEnumerator HomeDailyAutoPopup_ShowsOncePerUtcDay()
    {
        HomeUI.SuppressAutoDailyPopupInTests = false;
        SceneManager.LoadScene("Home");
        yield return null;
        yield return null;

        Assert.IsTrue(DailyRewardPopupUI.IsVisible, "First visit today should auto-open DailyRewardPopupUI.");
        DailyRewardPopupUI.Hide();
        yield return null;

        // Second load same day must NOT auto-open again
        SceneManager.LoadScene("Home");
        yield return null;
        yield return null;

        Assert.IsFalse(DailyRewardPopupUI.IsVisible, "Second visit same UTC day must NOT auto-open DailyRewardPopupUI.");
    }

    [UnityTest]
    public IEnumerator GameplayInventory_UnlocksGiftOnFirstUnlockedLevel_And_OpensBuyBoostWhenEmpty()
    {
        PlayerPrefs.SetInt("HighestUnlockedLevel", 1);
        PlayerPrefs.SetInt("SelectedLevel", 1);
        yield return SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Single);
        yield return null;
        yield return null;

        GameUI ui = GameUI.Instance;
        Assert.IsNotNull(ui);

        ShovelBoostController shovel = Object.FindFirstObjectByType<ShovelBoostController>();
        BoomerangBoostController boomerang = Object.FindFirstObjectByType<BoomerangBoostController>();
        Assert.IsNotNull(shovel);
        Assert.IsNotNull(boomerang);
        Assert.IsTrue(shovel.IsLocked, "Level 1 should start with Shovel locked.");

        Assert.IsTrue(LevelLoader.Instance.TryLoadLevel(2));
        yield return null;
        shovel = Object.FindFirstObjectByType<ShovelBoostController>();
        boomerang = Object.FindFirstObjectByType<BoomerangBoostController>();
        Assert.IsNotNull(shovel);
        Assert.IsNotNull(boomerang);

        Assert.IsFalse(shovel.HasUnlimitedUses);
        Assert.IsFalse(shovel.IsLocked);
        Assert.AreEqual(3, shovel.RemainingUses, "Level 2 should gift +3 free Shovel uses on first unlock.");
        Assert.IsTrue(boomerang.IsLocked, "Boomerang should still be locked at Level 2.");

        // Spend all 3 shovels via PlayerDataService -> count becomes 0 -> pressing ActivateOrCancel opens BuyBoostPopupUI
        Assert.IsTrue(PlayerDataService.TryUseBoost(PlayerDataService.BoostKind.Shovel));
        Assert.IsTrue(PlayerDataService.TryUseBoost(PlayerDataService.BoostKind.Shovel));
        Assert.IsTrue(PlayerDataService.TryUseBoost(PlayerDataService.BoostKind.Shovel));
        Assert.AreEqual(0, shovel.RemainingUses);

        shovel.ActivateOrCancel();
        yield return null;
        Assert.IsTrue(BuyBoostPopupUI.IsVisible, "Activating an empty boost must open BuyBoostPopupUI.");
    }

    [UnityTest]
    public IEnumerator SettingsQuitConfirm_AppearsOnlyWhenMovesWereMade_And_DeductsHeartOnConfirm()
    {
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        PlayerDataService.RegisterWin();
        Assert.AreEqual(1, PlayerDataService.WinStreak);
        int startHearts = PlayerDataService.Hearts;

        PlayerDataService.MarkLevelStarted();
        PlayerDataService.MarkFirstMove();
        Assert.IsTrue(PlayerDataService.LevelInProgressWithMoves);

        SettingsPopupUI settings = SettingsPopupUI.Show(GameUI.Instance.theme);
        Assert.IsNotNull(settings);
        settings.BackToLevels();
        yield return null;

        Transform confirmOverlay = settings.transform.Find("QuitConfirmOverlay");
        Assert.IsNotNull(confirmOverlay, "QuitConfirmOverlay must open when player already moved.");
        Assert.IsTrue(confirmOverlay.gameObject.activeSelf);

        Button confirmBtn = confirmOverlay.Find("Card/ConfirmLeaveButton").GetComponent<Button>();
        confirmBtn.onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.4f);

        Assert.AreEqual(startHearts - 1, PlayerDataService.Hearts);
        Assert.AreEqual(0, PlayerDataService.WinStreak);
    }
}
