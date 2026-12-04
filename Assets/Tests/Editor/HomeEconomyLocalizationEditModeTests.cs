using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class HomeEconomyLocalizationEditModeTests
{
    private GameObject testRoot;
    private GameplayUITheme theme;
    private GameUI gameUI;

    [SetUp]
    public void SetUp()
    {
        PlayerDataService.ResetAll();
        GameSettingsService.SetLanguageIndex(LocalizationService.EnglishIndex);
        SimulatedPurchaseService.Current = new SimulatedPurchaseService();

        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        theme.uiFont = TMP_Settings.defaultFontAsset;
        theme.displayFont = TMP_Settings.defaultFontAsset;
        theme.panelYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.panelPurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.headerYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.headerPurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.insideYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.insidePurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.victoryHeader = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.gameOverIcon = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.iconHeartInfinite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.iconCoin = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonGreen = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonBlue = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonGrey = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.settingsPrimaryTextColor = new Color(0.23f, 0.14f, 0.31f, 1f);

        testRoot = new GameObject("EconomyTestRoot");
        Canvas canvas = testRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        gameUI = testRoot.AddComponent<GameUI>();
        gameUI.theme = theme;
        typeof(GameUI).GetProperty("Instance")?.SetValue(null, gameUI);
    }

    [TearDown]
    public void TearDown()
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

        if (testRoot != null) Object.DestroyImmediate(testRoot);
        if (theme != null) Object.DestroyImmediate(theme);
        typeof(GameUI).GetProperty("Instance")?.SetValue(null, null);

        GameSettingsService.SetLanguageIndex(LocalizationService.EnglishIndex);
        PlayerDataService.ResetAll();
    }

    [Test]
    public void LocalizationService_SwitchesBetweenEnglishAndVietnamese()
    {
        LocalizationService.SetLanguage(LocalizationService.EnglishIndex);
        Assert.AreEqual("SETTINGS", LocalizationService.Get("settings.title"));
        Assert.AreEqual("THE TRAIN HIT ITS OWN WAGONS", LocalizationService.Get("gameover.reason_self"));

        LocalizationService.CycleLanguage(1);
        Assert.AreEqual(LocalizationService.VietnameseIndex, LocalizationService.CurrentLanguage);
        Assert.AreEqual("CÀI ĐẶT", LocalizationService.Get("settings.title"));
        Assert.AreEqual("TIẾNG VIỆT", LocalizationService.Get("lang.name"));

        LocalizationService.CycleLanguage(1);
        Assert.AreEqual(LocalizationService.EnglishIndex, LocalizationService.CurrentLanguage);
    }

    [Test]
    public void ShopCatalog_ContainsNoAds_And_StarterPackIsOneTimeOnly()
    {
        ShopCatalog catalog = ShopCatalog.GetOrDefault();
        Assert.IsNotNull(catalog);
        Assert.IsFalse(catalog.products.Any(p => p.productId.ToLower().Contains("ad")), "Shop must NOT contain any Ads products.");

        ShopProductDefinition starter = catalog.products.FirstOrDefault(p => p.productId == "starter_pack");
        Assert.IsNotNull(starter);
        Assert.IsTrue(starter.oneTimeOnly);
        Assert.IsTrue(SimulatedPurchaseService.IsProductAvailable(starter));

        int startCoins = PlayerDataService.Coins;
        bool purchased = false;
        SimulatedPurchaseService.Current.Purchase(starter, (ok, _) => purchased = ok);
        Assert.IsTrue(purchased);
        Assert.AreEqual(startCoins + starter.coins, PlayerDataService.Coins);
        Assert.IsTrue(PlayerDataService.IsInfinite);
        Assert.IsFalse(SimulatedPurchaseService.IsProductAvailable(starter), "Starter pack must become unavailable after 1st purchase.");

        bool secondPurchase = false;
        SimulatedPurchaseService.Current.Purchase(starter, (ok, _) => secondPurchase = ok);
        Assert.IsFalse(secondPurchase);
    }

    [Test]
    public void VictoryPopup_DisplaysCoinRewardAndStreakRow_WhilePreservingLegacyContentHierarchy()
    {
        PlayerDataService.RegisterWin();
        VictoryPopupUI.Show();

        VictoryPopupUI popup = Object.FindFirstObjectByType<VictoryPopupUI>();
        Assert.IsNotNull(popup);
        Assert.IsNotNull(popup.transform.Find("CelebrationRoot/Panel/CoinRewardRow"));
        Assert.IsNotNull(popup.transform.Find("CelebrationRoot/Panel/StreakRow/Step_1"));
        Assert.IsNull(popup.transform.Find("CelebrationRoot/Panel/Content/CoinText"));
        Assert.IsNull(popup.transform.Find("CelebrationRoot/Panel/Content/Reward"));
    }

    [Test]
    public void GameOverPopup_SwitchesCleanlyBetweenNormalPlayOn250_And_InfiniteHeartMode()
    {
        // Normal mode
        GameOverPopupUI.Show("TEST");
        GameOverPopupUI popup = Object.FindFirstObjectByType<GameOverPopupUI>();
        Assert.IsNotNull(popup);

        Transform revive = popup.transform.Find("PopupRoot/Panel/ReviveButton");
        Transform infBanner = popup.transform.Find("PopupRoot/Panel/InfiniteBanner");
        Transform retryText = popup.transform.Find("PopupRoot/Panel/RetryButton/Text");
        Transform heart = popup.transform.Find("PopupRoot/Panel/BrokenHeart");

        Assert.IsTrue(revive.gameObject.activeSelf);
        Assert.IsFalse(infBanner.gameObject.activeSelf);
        Assert.AreEqual("RETRY", retryText.GetComponent<TextMeshProUGUI>().text);
        Assert.AreEqual(theme.gameOverIcon, heart.GetComponent<Image>().sprite);

        // Infinite heart mode
        GameOverPopupUI.Hide();
        PlayerDataService.AddInfiniteHeartMinutes(25);
        GameOverPopupUI.Show("TEST");

        Assert.IsFalse(revive.gameObject.activeSelf);
        Assert.IsTrue(infBanner.gameObject.activeSelf);
        Assert.AreEqual("TRY AGAIN", retryText.GetComponent<TextMeshProUGUI>().text);
        Assert.AreEqual(theme.iconHeartInfinite, heart.GetComponent<Image>().sprite);
    }

    [Test]
    public void EconomyPopups_CanOpenAndRenderInEditor()
    {
        ShopPopupUI shop = ShopPopupUI.Show(theme);
        Assert.IsNotNull(shop);
        ShopPopupUI.Hide();

        RefillHeartsPopupUI refill = RefillHeartsPopupUI.Show(theme);
        Assert.IsNotNull(refill);
        RefillHeartsPopupUI.Hide();

        BuyBoostPopupUI buy = BuyBoostPopupUI.Show(PlayerDataService.BoostKind.Shovel, theme);
        Assert.IsNotNull(buy);
        BuyBoostPopupUI.Hide();

        DailyRewardPopupUI daily = DailyRewardPopupUI.Show(theme);
        Assert.IsNotNull(daily);
        DailyRewardPopupUI.Hide();

        WinStreakPopupUI streak = WinStreakPopupUI.Show(theme);
        Assert.IsNotNull(streak);
        WinStreakPopupUI.Hide();

        HowToPlayPopupUI howto = HowToPlayPopupUI.Show(theme);
        Assert.IsNotNull(howto);
        HowToPlayPopupUI.Hide();

        TermsPopupUI terms = TermsPopupUI.Show(theme);
        Assert.IsNotNull(terms);
        TermsPopupUI.Hide();
    }

    [Test]
    public void ShopPopup_ListLayoutAndPriceButtons_PreventClippingAndWrapping()
    {
        ShopPopupUI shop = ShopPopupUI.Show(theme);
        Assert.IsNotNull(shop);

        try
        {
            VerticalLayoutGroup vlg = shop.GetComponentInChildren<VerticalLayoutGroup>(true);
            Assert.IsNotNull(vlg);
            Assert.IsTrue(vlg.childControlHeight, "Shop VerticalLayoutGroup must control child heights.");

            ScrollRect sr = shop.GetComponentInChildren<ScrollRect>(true);
            Assert.IsNotNull(sr);
            Assert.AreEqual(1f, sr.verticalNormalizedPosition, 0.01f);

            LayoutElement freshLe = vlg.transform.Find("FreshPickCard")?.GetComponent<LayoutElement>();
            Assert.IsNotNull(freshLe);
            Assert.GreaterOrEqual(freshLe.preferredHeight, 200f);

            LayoutElement coinLe = vlg.transform.Find("CoinRow_0")?.GetComponent<LayoutElement>();
            Assert.IsNotNull(coinLe);
            Assert.GreaterOrEqual(coinLe.preferredHeight, 180f);

            Button[] priceButtons = shop.GetComponentsInChildren<Button>(true)
                .Where(b => b.name == "PriceButton")
                .ToArray();
            Assert.IsNotEmpty(priceButtons);
            foreach (Button btn in priceButtons)
            {
                TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                Assert.IsNotNull(lbl);
                Assert.AreEqual(TextWrappingModes.NoWrap, lbl.textWrappingMode, "Price label must stay on a single line.");
                Assert.IsTrue(lbl.enableAutoSizing, "Price label must auto-size within button bounds.");
            }
        }
        finally
        {
            ShopPopupUI.Hide();
        }
    }
}

