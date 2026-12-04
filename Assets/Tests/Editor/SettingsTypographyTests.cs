using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SettingsTypographyTests
{
    private GameplayUITheme theme;
    private GameObject testRoot;
    private Texture2D borderTexture;
    private Sprite borderSprite;
    
    [SetUp]
    public void SetUp()
    {
        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        theme.settingsPrimaryTextColor = new Color(0.23f, 0.14f, 0.31f, 1f);
        theme.settingsSelectorTextColor = new Color(0.10f, 0.23f, 0.38f, 1f);
        theme.settingsMutedTextColor = new Color(0.30f, 0.24f, 0.36f, 0.85f);
        
        testRoot = new GameObject("TestRoot");
        var canvas = testRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
    }
    
    [TearDown]
    public void TearDown()
    {
        SettingsPopupUI.Hide();
        Object.DestroyImmediate(testRoot);
        Object.DestroyImmediate(theme);
        if (borderSprite != null) Object.DestroyImmediate(borderSprite);
        if (borderTexture != null) Object.DestroyImmediate(borderTexture);
    }
    
    [Test]
    public void SettingsPopup_TermsStayAboveTheRealSpriteFooter()
    {
        borderTexture = new Texture2D(1008,420);
        borderSprite = Sprite.Create(borderTexture,new Rect(0,0,1008,420),new Vector2(.5f,.5f),
            100f,0,SpriteMeshType.FullRect,new Vector4(200,160,200,160));
        theme.settingsBackground = borderSprite;
        var popup = SettingsPopupUI.Show(theme);
        popup.transform.SetParent(testRoot.transform,false);
        Canvas.ForceUpdateCanvases();
        var panel = (RectTransform)popup.transform.Find("SettingsPanel");
        var body = (RectTransform)panel.Find("SettingsBody");
        var terms = (RectTransform)body.Find("TermsAndPrivacy");
        var image = panel.GetComponent<Image>();
        float imagePpu = image.pixelsPerUnit * image.pixelsPerUnitMultiplier;
        float footerHeight = borderSprite.border.y/imagePpu;
        float termsBottomFromPanelTop = -body.offsetMax.y-terms.anchoredPosition.y+terms.sizeDelta.y*.5f;
        float termsBottomPadding = panel.rect.height-termsBottomFromPanelTop;
        Assert.That(termsBottomPadding-footerHeight,Is.EqualTo(42f).Within(.01f),
            "Text belongs above the protected bottom cap, not inside its curved/shadow band.");
        Assert.That(borderSprite.border.x/imagePpu,Is.LessThanOrEqualTo(100.01f),
            "The compact popup must not inherit the shared artwork's oversized 200-unit side caps.");
        Assert.That(body.offsetMin.y,Is.EqualTo(termsBottomPadding).Within(.01f));
    }

    [Test]
    public void SettingsPopup_PanelFitsLastRowInsteadOfStretchingToScreenBottom()
    {
        var popup = SettingsPopupUI.Show(theme);
        popup.transform.SetParent(testRoot.transform, false);
        Canvas.ForceUpdateCanvases();
        var panel = (RectTransform)popup.transform.Find("SettingsPanel");
        var body = (RectTransform)panel.Find("SettingsBody");
        var terms = (RectTransform)body.Find("TermsAndPrivacy");
        float lastRowBottom = -body.offsetMax.y - terms.anchoredPosition.y + terms.sizeDelta.y*.5f;
        Assert.That(panel.anchorMin, Is.EqualTo(new Vector2(.5f,.5f)));
        Assert.That(panel.anchorMax, Is.EqualTo(panel.anchorMin));
        Assert.That(panel.rect.height-lastRowBottom, Is.EqualTo(42f).Within(.01f),
            "Only the designed bottom padding may remain below Terms & Privacy.");
        Assert.That(panel.rect.width, Is.EqualTo(840f).Within(.01f));
        Assert.That(panel.GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced));
    }

    [TestCase(1080f,1920f)]
    [TestCase(1080f,2400f)]
    [TestCase(900f,1200f)]
    [TestCase(1920f,1080f)]
    public void SettingsPopup_ShortViewportUsesUniformFitWithoutClipping(float width,float height)
    {
        var popup = SettingsPopupUI.Show(theme);
        var viewport=(RectTransform)popup.transform;
        viewport.SetParent(testRoot.transform,false);
        viewport.anchorMin=viewport.anchorMax=new Vector2(.5f,.5f);
        viewport.sizeDelta=new Vector2(width,height);
        Canvas.ForceUpdateCanvases();
        var fit=typeof(SettingsPopupUI).GetMethod("FitPanelToViewport",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        fit.Invoke(popup,null);
        var panel=(RectTransform)popup.transform.Find("SettingsPanel");
        Assert.That(panel.localScale.x,Is.EqualTo(panel.localScale.y).Within(.000001f));
        Assert.That(panel.localScale.x,Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
        Assert.That(panel.rect.width*panel.localScale.x,Is.LessThanOrEqualTo(width*.93f+.01f));
        Assert.That(panel.rect.height*panel.localScale.y,Is.LessThanOrEqualTo(height*.93f+.01f));
    }

    [Test]
    public void SettingsPopup_LabelsAndToggles_HaveCorrectTypography()
    {
        var popup = SettingsPopupUI.Show(theme);
        popup.transform.SetParent(testRoot.transform, false);
        
        // 1. Check Section labels (MUSIC, HAPTICS, SOUND)
        var musicLabel = popup.transform.Find("SettingsPanel/SettingsBody/MusicToggleGroup/Label");
        Assert.IsNotNull(musicLabel);
        var musicText = musicLabel.GetComponent<TextMeshProUGUI>();
        Assert.AreEqual(theme.settingsPrimaryTextColor, musicText.color);
        Assert.IsNull(musicLabel.GetComponent<Shadow>(), "Section label should not have a shadow");
        
        // 2. Check Toggle ON/OFF
        var method = typeof(SettingsPopupUI).GetMethod("RefreshToggleVisuals", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        // Fake state to ON
        GameSettingsService.SetMusicEnabled(true);
        method.Invoke(popup, null);
        var musicButtonObj = popup.transform.Find("SettingsPanel/SettingsBody/MusicToggleGroup/MusicToggle");
        var musicGraphic = musicButtonObj.GetComponent<UICircleGraphic>();
        Assert.AreEqual(new Color(0.20f, 0.82f, 0.35f, 1f), musicGraphic.color);
        
        var musicState = musicButtonObj.Find("State");
        var stateShadow = musicState.GetComponent<Shadow>();
        Assert.IsNotNull(stateShadow);
        Assert.AreEqual(new Color(0f, 0f, 0f, 0.25f), stateShadow.effectColor);
        
        // Fake state to OFF
        GameSettingsService.SetMusicEnabled(false);
        // Force refresh
        method.Invoke(popup, null);
        Assert.AreEqual(new Color(0.32f, 0.34f, 0.40f, 1f), musicGraphic.color);
        
        // 3. Language Selector
        var langSelector = popup.transform.Find("SettingsPanel/SettingsBody/LanguageSelector");
        var langLabel = langSelector.Find("Label");
        Assert.AreEqual(theme.settingsSelectorTextColor, langLabel.GetComponent<TextMeshProUGUI>().color);
        Assert.IsNull(langLabel.GetComponent<Shadow>(), "Language text should have no shadow");
        
        var prevArrow = langSelector.Find("PreviousLanguage").GetComponent<UITriangleGraphic>();
        Assert.GreaterOrEqual(prevArrow.color.a, 0.9f);
        Assert.AreEqual(new Vector2(34.5f, 39.1f), prevArrow.rectTransform.sizeDelta);
        Assert.IsFalse(prevArrow.raycastTarget);
        
        // 4. Help Button
        var helpBtn = popup.transform.Find("SettingsPanel/SettingsBody/HelpButton/Label");
        Assert.AreEqual(theme.settingsPrimaryTextColor, helpBtn.GetComponent<TextMeshProUGUI>().color);
        
        // 5. Terms & Privacy
        var termsLabel = popup.transform.Find("SettingsPanel/SettingsBody/TermsAndPrivacy");
        Assert.AreEqual(theme.settingsMutedTextColor, termsLabel.GetComponent<TextMeshProUGUI>().color);
        Assert.IsNull(termsLabel.GetComponent<Shadow>());
    }

    [Test]
    public void SettingsPopup_ShowMultipleTimes_DoesNotDuplicateShadows()
    {
        var popup = SettingsPopupUI.Show(theme);
        popup.transform.SetParent(testRoot.transform, false);

        var title = popup.transform.Find("SettingsPanel/Header/Title");
        var shadows = title.GetComponents<Shadow>();
        Assert.AreEqual(1, shadows.Length);

        SettingsPopupUI.Hide();
        
        var popup2 = SettingsPopupUI.Show(theme);
        popup2.transform.SetParent(testRoot.transform, false);

        var title2 = popup2.transform.Find("SettingsPanel/Header/Title");
        var shadows2 = title2.GetComponents<Shadow>();
        Assert.AreEqual(1, shadows2.Length);
    }
}
