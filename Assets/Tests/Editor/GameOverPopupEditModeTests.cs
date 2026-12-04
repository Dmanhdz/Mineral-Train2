using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GameOverPopupEditModeTests
{
    private GameplayUITheme theme;
    private GameObject gameUIGameObject;
    private GameUI gameUI;

    [SetUp]
    public void Setup()
    {
        GameSettingsService.SetLanguageIndex(LocalizationService.EnglishIndex);
        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        theme.panelPurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.headerPurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.insidePurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.gameOverIcon = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonGreen = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonBlue = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.settingsPrimaryTextColor = new Color(0.23f, 0.14f, 0.31f, 1f);
        
        var fontObj = new GameObject();
        fontObj.AddComponent<TextMeshProUGUI>();
        theme.uiFont = TMP_Settings.defaultFontAsset;

        gameUIGameObject = new GameObject("GameUI");
        gameUIGameObject.AddComponent<Canvas>();
        gameUI = gameUIGameObject.AddComponent<GameUI>();
        
        typeof(GameUI).GetField("theme", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).SetValue(gameUI, theme);
        typeof(GameUI).GetProperty("Instance").SetValue(null, gameUI);
    }

    [TearDown]
    public void Teardown()
    {
        if (GameOverPopupUI.IsVisible) GameOverPopupUI.Hide();
        var p = Object.FindAnyObjectByType<GameOverPopupUI>();
        if (p != null) Object.DestroyImmediate(p.gameObject);
        
        Object.DestroyImmediate(gameUIGameObject);
        typeof(GameUI).GetProperty("Instance").SetValue(null, null);
        Object.DestroyImmediate(theme);
    }

    [Test]
    public void FormatReason_FormatsCorrectly()
    {
        Assert.AreEqual("THE TRAIN HIT ITS OWN WAGONS", GameOverPopupUI.FormatReason("T\u00E0u \u0111\u00E3 \u0111\u00E2m v\u00E0o toa c\u1EE7a ch\u00EDnh n\u00F3!"));
        Assert.AreEqual("THE TRAIN HIT ITS OWN WAGONS", GameOverPopupUI.FormatReason("T\u00E0u \u0111\u00E2m v\u00E0o toa c\u1EE7a ch\u00EDnh n\u00F3!"));
        Assert.AreEqual("THE TRAIN REACHED A DEAD END", GameOverPopupUI.FormatReason("T\u00E0u lao v\u00E0o ng\u00F5 c\u1EE5t!"));
        Assert.AreEqual("TRY A DIFFERENT ROUTE", GameOverPopupUI.FormatReason(null));
        Assert.AreEqual("TRY A DIFFERENT ROUTE", GameOverPopupUI.FormatReason(""));
        Assert.AreEqual("TRY A DIFFERENT ROUTE", GameOverPopupUI.FormatReason("   "));
        Assert.AreEqual("UNKNOWN ERROR", GameOverPopupUI.FormatReason("UNKNOWN ERROR"));

        GameSettingsService.SetLanguageIndex(LocalizationService.VietnameseIndex);
        Assert.AreEqual("T\u00C0U \u0110\u00C2M V\u00C0O TOA C\u1EE6A M\u00CCNH", GameOverPopupUI.FormatReason("T\u00E0u \u0111\u00E2m v\u00E0o toa c\u1EE7a ch\u00EDnh n\u00F3!"));
        GameSettingsService.SetLanguageIndex(LocalizationService.EnglishIndex);
    }

    [Test]
    public void Hierarchy_IsCorrect()
    {
        GameOverPopupUI.Show("TEST");
        var popup = Object.FindAnyObjectByType<GameOverPopupUI>();
        Assert.IsNotNull(popup);

        Transform overlay = popup.transform.Find("Overlay");
        Assert.IsNotNull(overlay);

        Transform panel = popup.transform.Find("PopupRoot/Panel");
        Assert.IsNotNull(panel);

        Assert.IsNotNull(panel.Find("Content"));
        Assert.IsNotNull(panel.Find("Content/MainMessage"));
        Assert.IsNotNull(panel.Find("Content/ReasonText"));
        
        var mainMsgTxt = panel.Find("Content/MainMessage").GetComponent<TextMeshProUGUI>();
        Assert.AreEqual(theme.settingsPrimaryTextColor, mainMsgTxt.color);
        Assert.IsFalse(mainMsgTxt.raycastTarget);
        
        var reasonTxt = panel.Find("Content/ReasonText").GetComponent<TextMeshProUGUI>();
        Assert.AreEqual(new Color(0.32f, 0.20f, 0.40f, 1f), reasonTxt.color);
        Assert.IsFalse(reasonTxt.raycastTarget);
        
        // Should not have instantiated material (uses shared default font material)
        Assert.AreEqual(theme.uiFont.material, reasonTxt.fontSharedMaterial);
        Assert.AreEqual(theme.uiFont.material, mainMsgTxt.fontSharedMaterial);

        Assert.IsNotNull(panel.Find("Header"));
        Assert.IsNotNull(panel.Find("Header/Title"));

        Assert.IsNotNull(panel.Find("BrokenHeart"));

        Assert.IsNotNull(panel.Find("ReviveButton"));
        Assert.IsNotNull(panel.Find("RetryButton"));
        Assert.IsNotNull(panel.Find("LevelSelectButton"));
    }

    [Test]
    public void Layout_HasIntegratedHeader_NoHeartOverlap_AndButtonTextPadding()
    {
        GameOverPopupUI.Show("T\u00E0u \u0111\u00E2m v\u00E0o toa c\u1EE7a ch\u00EDnh n\u00F3!");
        var popup = Object.FindFirstObjectByType<GameOverPopupUI>();
        Assert.IsNotNull(popup);

        Transform panel = popup.transform.Find("PopupRoot/Panel");
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        RectTransform headerRect = panel.Find("Header").GetComponent<RectTransform>();
        RectTransform heartRect = panel.Find("BrokenHeart").GetComponent<RectTransform>();
        RectTransform contentRect = panel.Find("Content").GetComponent<RectTransform>();

        Assert.IsNull(headerRect.GetComponent<Image>(), "Header should be integrated into the panel without a protruding bar Image.");
        float panelTop = panelRect.sizeDelta.y * 0.5f;
        float headerTop = headerRect.anchoredPosition.y + headerRect.sizeDelta.y * 0.5f;
        float headerBottom = headerRect.anchoredPosition.y - headerRect.sizeDelta.y * 0.5f;
        float heartBottom = heartRect.anchoredPosition.y - heartRect.sizeDelta.y * 0.5f;
        float contentTop = contentRect.anchoredPosition.y + contentRect.sizeDelta.y * 0.5f;

        Assert.LessOrEqual(headerTop, panelTop, "Header should stay inside the panel.");
        Assert.Greater(heartBottom, headerTop, "BrokenHeart must sit cleanly above Header without overlapping.");
        Assert.Greater(headerBottom, contentTop, "Header must sit cleanly above Content without overlapping.");

        foreach (string buttonName in new[] { "RetryButton", "LevelSelectButton" })
        {
            RectTransform textRect = panel.Find($"{buttonName}/Text").GetComponent<RectTransform>();
            TextMeshProUGUI label = textRect.GetComponent<TextMeshProUGUI>();
            Assert.GreaterOrEqual(textRect.offsetMin.x, 20f, $"{buttonName} text needs left padding.");
            Assert.LessOrEqual(textRect.offsetMax.x, -20f, $"{buttonName} text needs right padding.");
            Assert.IsTrue(label.enableAutoSizing, $"{buttonName} text should auto-size inside padded bounds.");
            Assert.AreEqual(TextWrappingModes.NoWrap, label.textWrappingMode, $"{buttonName} text should stay single-line.");
        }
    }
}