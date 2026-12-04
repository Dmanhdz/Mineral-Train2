using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TopHUDLayoutEditModeTests
{
    private GameObject testObj;
    private GameUI gameUI;
    private GameplayUITheme theme;

    [SetUp]
    public void SetUp()
    {
        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        theme.levelBadgeBg = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,1,1), Vector2.zero);
        theme.progressBg = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,1,1), Vector2.zero);
        theme.progressFill = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,1,1), Vector2.zero);
        theme.menuButton = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,1,1), Vector2.zero);

        var canvasObj = new GameObject("Canvas");
        canvasObj.AddComponent<Canvas>();
        
        testObj = new GameObject("GameUI", typeof(RectTransform));
        testObj.transform.SetParent(canvasObj.transform);

        var safeArea = new GameObject("MobileSafeArea", typeof(RectTransform));
        safeArea.transform.SetParent(testObj.transform);

        var topBar = new GameObject("TopBar", typeof(RectTransform));
        topBar.transform.SetParent(safeArea.transform);

        var levelBadge = new GameObject("LevelBadge", typeof(RectTransform), typeof(Image));
        levelBadge.transform.SetParent(topBar.transform);
        
        var progressBarBG = new GameObject("ProgressBarBG", typeof(RectTransform), typeof(Image));
        progressBarBG.transform.SetParent(topBar.transform);

        gameUI = testObj.AddComponent<GameUI>();
        gameUI.theme = theme;

        var fillImg = new GameObject("Fill", typeof(Image)).GetComponent<Image>();
        gameUI.progressBarFill = fillImg;

        var progText = new GameObject("ProgressText", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        gameUI.progressText = progText;

        var lvlText = new GameObject("LevelText", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        gameUI.levelText = lvlText;
    }

    [TearDown]
    public void TearDown()
    {
        if (testObj != null && testObj.transform.parent != null)
        {
            Object.DestroyImmediate(testObj.transform.parent.gameObject);
        }
        else if (testObj != null)
        {
            Object.DestroyImmediate(testObj);
        }
        Object.DestroyImmediate(theme.levelBadgeBg);
        Object.DestroyImmediate(theme.progressBg);
        Object.DestroyImmediate(theme.progressFill);
        Object.DestroyImmediate(theme.menuButton);
        Object.DestroyImmediate(theme);
    }

    [Test]
    public void TopHUD_HierarchyAndComponentsAreCorrect()
    {
        var method = typeof(GameUI).GetMethod("ApplyCompactTopBarLayout", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method.Invoke(gameUI, null);

        var settingsMethod = typeof(GameUI).GetMethod("EnsureSettingsButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        settingsMethod.Invoke(gameUI, null);

        var topBar = gameUI.UiRoot.Find("TopBar");
        
        var badge = topBar.Find("LevelBadge");
        var badgeImg = badge.GetComponent<Image>();
        Assert.AreEqual(theme.levelBadgeBg, badgeImg.sprite);
        Assert.IsFalse(badgeImg.raycastTarget);
        Assert.AreEqual(Image.Type.Simple, badgeImg.type);

        var settings = topBar.Find("SettingsBadge");
        Assert.IsNotNull(settings, "SettingsBadge missing");
        var settingsImg = settings.GetComponent<Image>();
        Assert.AreEqual(theme.menuButton, settingsImg.sprite);
        Assert.IsTrue(settingsImg.raycastTarget);
        Assert.AreEqual(Image.Type.Simple, settingsImg.type);
        Assert.IsNull(settings.Find("GearIcon"), "GearIcon should be removed");
        Assert.IsNull(topBar.Find("MenuButton"), "Old MenuButton should be removed");

        var progressBg = topBar.Find("ProgressBarBG");
        var pBgImg = progressBg.GetComponent<Image>();
        Assert.AreEqual(theme.progressBg, pBgImg.sprite);
        Assert.IsFalse(pBgImg.raycastTarget);
        Assert.IsNull(progressBg.Find("ProgressTrack"), "ProgressTrack should be removed");

        var fill = gameUI.progressBarFill;
        Assert.AreEqual(theme.progressFill, fill.sprite);
        Assert.AreEqual(Image.Type.Filled, fill.type);
        Assert.AreEqual(Image.FillMethod.Horizontal, fill.fillMethod);
        Assert.AreEqual((int)Image.OriginHorizontal.Left, fill.fillOrigin);
        Assert.IsFalse(fill.raycastTarget);
        Assert.AreEqual(progressBg, fill.transform.parent);

        var progText = gameUI.progressText;
        Assert.AreEqual(progressBg, progText.transform.parent);
        Assert.Greater(progText.transform.GetSiblingIndex(), fill.transform.GetSiblingIndex());

        // Test UpdateProgress logic
        gameUI.UpdateProgress(0, 100);
        Assert.AreEqual(0f, fill.fillAmount);
        Assert.AreEqual("0%", progText.text);

        gameUI.UpdateProgress(50, 100);
        Assert.AreEqual(0.5f, fill.fillAmount);
        Assert.AreEqual("50%", progText.text);

        gameUI.UpdateProgress(100, 100);
        Assert.AreEqual(1f, fill.fillAmount);
        Assert.AreEqual("100%", progText.text);

        // Test SetLevel logic
        gameUI.SetLevel(9);
        Assert.AreEqual("Level\n9", gameUI.levelText.text);
    }
}
