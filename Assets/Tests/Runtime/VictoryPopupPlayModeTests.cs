using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class VictoryPopupPlayModeTests
{
    private GameObject loaderObj;
    private LevelLoader loader;
    private GameObject gameUIGameObject;
    private GameUI gameUI;

    [SetUp]
    public void Setup()
    {
        typeof(GameUI).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).SetValue(null, null);
        typeof(LevelLoader).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.SetValue(null, null);

        var theme = ScriptableObject.CreateInstance<GameplayUITheme>();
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
        gameUIGameObject.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

        loaderObj = new GameObject("LevelLoader");
        loaderObj.SetActive(false);
        loader = loaderObj.AddComponent<LevelLoader>();
        loader.enabled = false;
        loader.catalog = ScriptableObject.CreateInstance<LevelCatalog>();
        var l1 = ScriptableObject.CreateInstance<LevelData>(); l1.levelNumber = 1; l1.status = LevelStatus.Draft;
        loader.catalog.levels.Add(l1);
        loaderObj.SetActive(true);
    }

    [TearDown]
    public void Teardown()
    {
        VictoryPopupUI.Hide();
        if (gameUIGameObject) Object.Destroy(gameUIGameObject);
        if (loaderObj) Object.Destroy(loaderObj);
        typeof(GameUI).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).SetValue(null, null);
        Time.timeScale = 1f;
    }

    [UnityTest]
    public IEnumerator Show_CreatesOnePopup()
    {
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        VictoryPopupUI.Show();
        yield return null;
        Assert.IsTrue(VictoryPopupUI.IsVisible);
        var popups = Object.FindObjectsByType<VictoryPopupUI>(FindObjectsSortMode.None);
        Assert.AreEqual(1, popups.Length);

        VictoryPopupUI.Show();
        yield return null;
        popups = Object.FindObjectsByType<VictoryPopupUI>(FindObjectsSortMode.None);
        Assert.AreEqual(1, popups.Length);
    }

    [UnityTest]
    public IEnumerator NextButton_IsDisabled_WhenNoNextReadyLevel()
    {
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        VictoryPopupUI.Show();
        yield return null;

        var popup = Object.FindFirstObjectByType<VictoryPopupUI>();
        var nextBtn = popup.transform.Find("CelebrationRoot/Panel/NextButton").GetComponent<Button>();
        Assert.IsFalse(nextBtn.interactable);
    }

    [UnityTest]
    public IEnumerator Hide_And_Destroy_CleanUp()
    {
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        VictoryPopupUI.Show();
        yield return null;
        Assert.IsTrue(VictoryPopupUI.IsVisible);
        
        VictoryPopupUI.Hide();
        yield return null;
        Assert.IsFalse(VictoryPopupUI.IsVisible);
        Assert.IsNull(Object.FindFirstObjectByType<VictoryPopupUI>());
    }
    
    [UnityTest]
    public IEnumerator Animation_ReachesTargetValues()
    {
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        Time.timeScale = 0f; // Test unscaled time works
        VictoryPopupUI.Show();
        var popup = Object.FindFirstObjectByType<VictoryPopupUI>();
        
        var overlay = popup.transform.Find("Overlay").GetComponent<Image>();
        var panel = popup.transform.Find("CelebrationRoot/Panel");
        var header = panel.Find("HeaderArt");

        yield return new WaitForSecondsRealtime(0.4f);

        Assert.AreEqual(0.78f, overlay.color.a, 0.05f);
        Assert.AreEqual(Vector3.one, panel.localScale);
        Assert.AreEqual(Vector3.one, header.localScale);
        
        Time.timeScale = 1f;
    }
}
