using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEditor;

public class VictoryPopupEditModeTests
{
    private GameObject gameUIGameObject;
    private GameUI gameUI;
    private GameplayUITheme theme;

    [SetUp]
    public void Setup()
    {
        typeof(GameUI).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).SetValue(null, null);
        
        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        theme.panelYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.headerYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.victoryHeader = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.insideYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonGreen = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonGrey = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonBlue = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.uiFont = TMP_Settings.defaultFontAsset;

        gameUIGameObject = new GameObject("GameUI");
        gameUI = gameUIGameObject.AddComponent<GameUI>();
        gameUI.theme = theme;
        
        typeof(GameUI).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).SetValue(null, gameUI);

        var canvas = gameUIGameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
    }

    [TearDown]
    public void Teardown()
    {
        VictoryPopupUI.Hide();
        if (gameUIGameObject != null)
        {
            Object.DestroyImmediate(gameUIGameObject);
        }
        if (theme != null)
        {
            Object.DestroyImmediate(theme);
        }
        typeof(GameUI).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).SetValue(null, null);
    }

    [Test]
    public void VictoryHeader_IsSerializedInTheme()
    {
        string[] guids = AssetDatabase.FindAssets("t:GameplayUITheme");
        if (guids.Length > 0)
        {
            string themePath = AssetDatabase.GUIDToAssetPath(guids[0]);
            GameplayUITheme actualTheme = AssetDatabase.LoadAssetAtPath<GameplayUITheme>(themePath);
            Assert.IsNotNull(actualTheme.victoryHeader, "victoryHeader should be serialized in GameplayUITheme.asset");
        }
    }

    [Test]
    public void TextureImporter_SettingsAreCorrect()
    {
        string dstPath = "Assets/UI/Gameplay/Victory/victory_header.png";
        TextureImporter importer = AssetImporter.GetAtPath(dstPath) as TextureImporter;
        if (importer != null)
        {
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(FilterMode.Bilinear, importer.filterMode);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.IsTrue(importer.alphaIsTransparency);
            
            TextureImporterSettings texSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(texSettings);
            Assert.AreEqual(SpriteMeshType.FullRect, texSettings.spriteMeshType);
            Assert.IsFalse(texSettings.spriteGenerateFallbackPhysicsShape);
        }
    }

    [Test]
    public void Hierarchy_IsCorrect()
    {
        VictoryPopupUI.Show();
        var popup = Object.FindFirstObjectByType<VictoryPopupUI>();
        Assert.IsNotNull(popup);

        Transform overlay = popup.transform.Find("Overlay");
        Assert.IsNotNull(overlay);
        Assert.IsTrue(overlay.GetComponent<Image>().raycastTarget);
        
        Transform root = popup.transform.Find("CelebrationRoot");
        Assert.IsNotNull(root);
        
        Transform panel = root.Find("Panel");
        Assert.IsNotNull(panel);
        Assert.IsFalse(panel.GetComponent<Image>().raycastTarget);

        Transform header = panel.Find("HeaderArt");
        Assert.IsNotNull(header);
        var headerImg = header.GetComponent<Image>();
        Assert.IsFalse(headerImg.raycastTarget);
        Assert.AreEqual(Image.Type.Simple, headerImg.type);
        Assert.IsTrue(headerImg.preserveAspect);

        Transform title = header.Find("Title");
        Assert.IsNotNull(title);
        var titleRect = title.GetComponent<RectTransform>();
        Assert.AreEqual(0f, titleRect.anchoredPosition.x, "Title should be centered horizontally");
        Assert.IsTrue(titleRect.anchoredPosition.y >= -92f && titleRect.anchoredPosition.y <= -84f, "Title should be visually centered on the ribbon (around -88)");
        
        var titleTxt = title.GetComponent<TextMeshProUGUI>();
        Assert.IsNotNull(titleTxt);
        Assert.IsFalse(titleTxt.raycastTarget);
        Assert.AreEqual(TextAlignmentOptions.Center, titleTxt.alignment);
        Assert.AreEqual(TextWrappingModes.NoWrap, titleTxt.textWrappingMode, "Should be NoWrap");
        Assert.IsTrue(titleTxt.fontSizeMax <= 40f, "Max font size should not exceed 40");
        Assert.IsTrue(titleTxt.enableAutoSizing);

        Transform content = panel.Find("Content");
        Assert.IsNotNull(content);

        // HeaderArt should be rendered on top of Content
        Assert.IsTrue(header.GetSiblingIndex() > content.GetSiblingIndex(), "HeaderArt should be rendered on top of Content");
        Assert.IsNotNull(content.Find("SuccessText"));
        Assert.IsNotNull(content.Find("LevelText"));

        Transform nextBtn = panel.Find("NextButton");
        Assert.IsNotNull(nextBtn);
        var nImage = nextBtn.GetComponent<Image>();
        Assert.IsTrue(nImage.raycastTarget);
        var nBtn = nextBtn.GetComponent<Button>();
        Assert.AreEqual(nImage, nBtn.targetGraphic);
        Assert.IsNotNull(nextBtn.GetComponent<UIButtonPressScale>());

        Transform lvlSelectBtn = panel.Find("LevelSelectButton");
        Assert.IsNotNull(lvlSelectBtn);
        Assert.IsNotNull(lvlSelectBtn.GetComponent<UIButtonPressScale>());
    }
    
    [Test]
    public void NoCoinOrRewardUI()
    {
        VictoryPopupUI.Show();
        var popup = Object.FindFirstObjectByType<VictoryPopupUI>();
        
        Assert.IsNull(popup.transform.Find("CelebrationRoot/Panel/Content/CoinText"));
        Assert.IsNull(popup.transform.Find("CelebrationRoot/Panel/Content/Reward"));
    }

    [Test]
    public void HasNextReadyLevel_LogicIsCorrect()
    {
        var catalog = ScriptableObject.CreateInstance<LevelCatalog>();
        var l1 = ScriptableObject.CreateInstance<LevelData>(); l1.levelNumber = 1;
        var l2 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_02.asset");
        if (l2 != null) l2.levelNumber = 2; // Ensure levelNumber matches
        var l3 = ScriptableObject.CreateInstance<LevelData>(); l3.levelNumber = 3; l3.status = LevelStatus.Draft;
        
        catalog.levels.Add(l1);
        catalog.levels.Add(l2);
        catalog.levels.Add(l3);

        Assert.IsTrue(VictoryPopupUI.HasNextReadyLevel(catalog, 1), "Should be true because level 2 is certified");
        Assert.IsFalse(VictoryPopupUI.HasNextReadyLevel(catalog, 2), "Should be false because level 3 is not certified");
        Assert.IsFalse(VictoryPopupUI.HasNextReadyLevel(catalog, 3), "Should be false because there is no level 4");
    }
}
