using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TMPro;

public class LevelStartCardUITests
{
    private GameObject uiGo;
    private GameUI ui;
    private LevelData validLevelData;
    private GameplayUITheme theme;

    [SetUp]
    public void SetUp()
    {
        uiGo = new GameObject("GameUI");
        ui = uiGo.AddComponent<GameUI>();
        uiGo.AddComponent<Canvas>();
        uiGo.AddComponent<GraphicRaycaster>();

        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        theme.uiFont = TMP_Settings.defaultFontAsset;
        if (theme.uiFont == null) theme.uiFont = ScriptableObject.CreateInstance<TMP_FontAsset>();
        theme.panelYellow = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,1,1), Vector2.zero);
        theme.headerPurple = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,1,1), Vector2.zero);
        ui.theme = theme;

        validLevelData = ScriptableObject.CreateInstance<LevelData>();
        validLevelData.boatQueues = new BoatQueueConfig[] {
            new BoatQueueConfig {
                boatSequence = new System.Collections.Generic.List<MineralType> { MineralType.Gold }
            }
        };
        validLevelData.gates = new GateConfig[] { new GateConfig() };
    }

    [TearDown]
    public void TearDown()
    {
        LevelStartCardUI.Hide();
        if (uiGo != null) Object.DestroyImmediate(uiGo);
        if (validLevelData != null) Object.DestroyImmediate(validLevelData);
        if (theme != null) Object.DestroyImmediate(theme);
    }

    [UnityTest]
    public IEnumerator Show_WithNullData_DoesNotCrashAndReturnsFalse()
    {
        LevelStartCardUI.Show(null, 1);
        yield return null;
        Assert.IsFalse(LevelStartCardUI.IsVisible);
        Assert.IsNull(GameObject.Find("LevelStartCard"));
    }

    [UnityTest]
    public IEnumerator ShowNull_WhenAlreadyVisible_DoesNotHideExisting()
    {
        LevelStartCardUI.Show(validLevelData, 1);
        yield return null;
        Assert.IsTrue(LevelStartCardUI.IsVisible);
        
        LevelStartCardUI.Show(null, 2);
        yield return null;
        Assert.IsTrue(LevelStartCardUI.IsVisible); // Should remain true
    }

    [UnityTest]
    public IEnumerator Show_MultipleTimes_KeepsOnlyOneInstanceAndVisible()
    {
        LevelStartCardUI.Show(validLevelData, 1);
        yield return null;
        
        LevelStartCardUI.Show(validLevelData, 2);
        yield return null;
        
        var cards = Object.FindObjectsByType<LevelStartCardUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Assert.AreEqual(1, cards.Length);
        Assert.IsTrue(LevelStartCardUI.IsVisible);
    }

    [UnityTest]
    public IEnumerator Tap_BeforeAndAfter150ms_WorksCorrectly()
    {
        LevelStartCardUI.Show(validLevelData, 1);
        yield return null;
        
        var card = Object.FindFirstObjectByType<LevelStartCardUI>();
        var btn = card.GetComponentInChildren<Button>();
        
        btn.onClick.Invoke();
        Assert.IsTrue(LevelStartCardUI.IsVisible, "Should not dismiss before 150ms");
        
        yield return new WaitForSecondsRealtime(0.2f);
        btn.onClick.Invoke();
        Assert.IsFalse(LevelStartCardUI.IsVisible, "Should dismiss after 150ms");
    }

    [UnityTest]
    public IEnumerator Hide_ClearsRaycastImmediately()
    {
        LevelStartCardUI.Show(validLevelData, 1);
        yield return null;
        
        var card = Object.FindFirstObjectByType<LevelStartCardUI>();
        var cg = card.GetComponent<CanvasGroup>();
        Assert.IsTrue(cg.blocksRaycasts);
        
        LevelStartCardUI.Hide();
        // Even before Destroy completes, blocksRaycasts should be false
        Assert.IsFalse(cg.blocksRaycasts);
    }
[UnityTest]
    public IEnumerator Show_WithHint_TextDoesNotOverlap()
    {
        LevelStartCardUI.Show(validLevelData, 1);
        yield return null;

        var mechGo = GameObject.Find("MechanicHint");
        var tapGo = GameObject.Find("TapText");
        
        Assert.IsNotNull(mechGo, "MechanicHint should exist");
        Assert.IsNotNull(tapGo, "TapText should exist");

        var mechRt = mechGo.GetComponent<RectTransform>();
        var tapRt = tapGo.GetComponent<RectTransform>();
        
        Vector3[] mechCorners = new Vector3[4];
        mechRt.GetWorldCorners(mechCorners);
        float mechBottom = mechCorners[0].y; 
        
        Vector3[] tapCorners = new Vector3[4];
        tapRt.GetWorldCorners(tapCorners);
        float tapTop = tapCorners[1].y; 
        
        Assert.GreaterOrEqual(mechBottom - tapTop, 12f, "Mechanic hint and tap text should not overlap and have visual spacing (>=12px)");
    }
}

