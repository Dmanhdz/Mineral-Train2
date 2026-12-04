using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Collections;
using TMPro;

public class GameOverPopupPlayModeTests
{
    private GameplayUITheme theme;
    private GameObject gameUIGameObject;
    private GameUI gameUI;

    [SetUp]
    public void Setup()
    {
        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        theme.panelPurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.headerPurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.insidePurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.gameOverIcon = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonGreen = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.buttonBlue = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.uiFont = TMP_Settings.defaultFontAsset;

        gameUIGameObject = new GameObject("GameUI");
        gameUIGameObject.AddComponent<Canvas>();
        typeof(GameUI).GetProperty("Instance").SetValue(null, null);
gameUI = gameUIGameObject.AddComponent<GameUI>();
        
        typeof(GameUI).GetField("theme", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).SetValue(gameUI, theme);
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

    [UnityTest]
    public IEnumerator Show_CreatesOnePopup()
    {
        GameOverPopupUI.Show("Test 1");
        yield return null;
        GameOverPopupUI.Show("Test 2");
        yield return null;
        
        var popups = Object.FindObjectsByType<GameOverPopupUI>(FindObjectsSortMode.None);
        Assert.AreEqual(1, popups.Length, "Should only create one popup instance");
        
        Transform reasonObj = popups[0].transform.Find("PopupRoot/Panel/Content/ReasonText");
        Assert.AreEqual("Test 2", reasonObj.GetComponent<TextMeshProUGUI>().text);
    }

    [UnityTest]
    public IEnumerator Animation_ReachesTargetValues()
    {
        Time.timeScale = 0f;
        GameOverPopupUI.Show("Test");
        yield return new WaitForSecondsRealtime(0.4f);

        var popup = Object.FindAnyObjectByType<GameOverPopupUI>();
        var overlay = popup.transform.Find("Overlay").GetComponent<UnityEngine.UI.Image>();
        Assert.AreEqual(0.80f, overlay.color.a, 0.01f);

        var panel = popup.transform.Find("PopupRoot/Panel");
        Assert.AreEqual(Vector3.one, panel.localScale);

        var heart = popup.transform.Find("PopupRoot/Panel/BrokenHeart");
        Assert.AreEqual(Vector3.one, heart.localScale);
        Assert.AreEqual(Quaternion.identity, heart.localRotation);
        
        Time.timeScale = 1f;
    }
}


