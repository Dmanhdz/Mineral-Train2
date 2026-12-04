using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class LevelSelectMapQAPlayModeTests
{
    private bool hasHighestUnlocked;
    private int backupHighestUnlocked;
    
    private bool hasSelectedLevel;
    private int backupSelected;

    [SetUp]
    public void Setup()
    {
        if (!SceneManager.GetSceneByName("LevelSelectMapQATest").isLoaded)
            SceneManager.CreateScene("LevelSelectMapQATest");
        hasHighestUnlocked = PlayerPrefs.HasKey("HighestUnlockedLevel");
        if (hasHighestUnlocked) backupHighestUnlocked = PlayerPrefs.GetInt("HighestUnlockedLevel");
        
        hasSelectedLevel = PlayerPrefs.HasKey("SelectedLevel");
        if (hasSelectedLevel) backupSelected = PlayerPrefs.GetInt("SelectedLevel");
    }

    [TearDown]
    public void Teardown()
    {
        if (hasHighestUnlocked) PlayerPrefs.SetInt("HighestUnlockedLevel", backupHighestUnlocked);
        else PlayerPrefs.DeleteKey("HighestUnlockedLevel");
        
        if (hasSelectedLevel) PlayerPrefs.SetInt("SelectedLevel", backupSelected);
        else PlayerPrefs.DeleteKey("SelectedLevel");
        
        PlayerPrefs.Save();
    }

    [UnityTearDown]
    public IEnumerator UnityTearDown()
    {
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.name == "LevelSelect" || scene.name == "Gameplay")
            {
                var op = SceneManager.UnloadSceneAsync(scene);
                if (op != null) yield return op;
            }
        }
        
        var roots = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        foreach (var go in roots)
        {
            if (go.scene.name == null && go.transform.parent == null && go.name != "Code-based tests runner")
            {
                UnityEngine.Object.Destroy(go);
            }
        }
        yield return null;
    }

    private IEnumerator LoadSceneWithHighestLevel(int highest)
    {
        LevelSelectMapUI[] existingMaps = Object.FindObjectsByType<LevelSelectMapUI>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (LevelSelectMapUI map in existingMaps)
        {
            Scene scene = map.gameObject.scene;
            if (!scene.isLoaded) continue;
            AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
            if (unload != null) yield return unload;
        }
        while (SceneLoadingScreen.IsActive)
            yield return null;
        PlayerPrefs.SetInt("HighestUnlockedLevel", highest);
        PlayerPrefs.Save();
        yield return SceneManager.LoadSceneAsync("LevelSelect", LoadSceneMode.Additive);
        yield return null;
    }

    [UnityTest]
    public IEnumerator MapConfig_ValidationAndRendering()
    {
        yield return LoadSceneWithHighestLevel(15);
        LevelSelectMapUI ui = Object.FindAnyObjectByType<LevelSelectMapUI>();
        Assert.IsNotNull(ui.mapConfig, "MapConfig should be assigned");
        
        var content = ui.GetComponentInChildren<ScrollRect>().content;
        Assert.AreEqual(3840f, content.rect.height, "Content height should be 3840");

        var bgs = content.GetComponentsInChildren<Image>();
        int bgCount = 0;
        foreach(var bg in bgs) {
            if (bg.name.StartsWith("BG_") || bg.name.StartsWith("Transition_"))
            {
                bgCount++;
                Assert.IsFalse(bg.raycastTarget, $"{bg.name} must not block map input.");
            }
        }
        Assert.AreEqual(2, bgCount, "Should have exactly 2 modular backgrounds");
        
        // Background order
        var route01 = content.Find("BG_mod_seg1");
        var route02 = content.Find("BG_mod_seg2");
        Assert.IsNotNull(route01, "Modular Route01 background should exist");
        Assert.IsNotNull(route02, "Modular Route02 background should exist");
        Assert.IsNull(content.Find("Transition_mod_tr1"), "Directly joined segments must not create a transition image");
        
        Assert.AreEqual(0, route01.GetSiblingIndex());
        Assert.AreEqual(1, route02.GetSiblingIndex());

        // Header check (optional - only if scene has TitleHeader)
        var header = ui.transform.Find("SafeArea/TitleHeader");
        var scroll = ui.transform.Find("SafeArea/ScrollView");
        if (header != null && scroll != null)
        {
            Assert.IsTrue(header.GetSiblingIndex() > scroll.GetSiblingIndex(), "Header should be rendered above ScrollView");
        }

        int nodeCount = 0;
        foreach (Transform child in content)
        {
            if (child.name.StartsWith("Node_")) 
            {
                nodeCount++;
            }
        }
        Assert.AreEqual(15, nodeCount, "Should have 15 nodes");
    }

    [UnityTest]
    public IEnumerator MapUI_AcceptanceStates_Hul1_8_9_15()
    {
        int[] acceptanceLevels = { 1, 8, 9, 15 };
        Color currentColor = new Color(1f, 0.62f, 0.10f, 1f);
        Color completedColor = new Color(0.18f, 0.72f, 0.30f, 1f);
        Color lockedColor = new Color(0.28f, 0.30f, 0.30f, 1f);

        foreach (int highest in acceptanceLevels)
        {
            yield return LoadSceneWithHighestLevel(highest);
            LevelSelectMapUI ui = Object.FindAnyObjectByType<LevelSelectMapUI>();
            RectTransform content = ui.GetComponentInChildren<ScrollRect>().content;

            for (int level = 1; level <= 15; level++)
            {
                Transform node = content.Find($"Node_{level}");
                Assert.IsNotNull(node, $"HUL {highest}: Node_{level} missing.");

                bool isCurrent = level == highest;
                bool isCompleted = level < highest;
                bool isUnlocked = level <= highest;
                Button button = node.GetComponent<Button>();
                UICircleGraphic outer = node.GetComponent<UICircleGraphic>();
                Assert.AreEqual(isUnlocked, button.interactable, $"HUL {highest}: Node_{level} interactable mismatch.");

                if (isCurrent)
                {
                    Assert.AreEqual(Color.Lerp(currentColor, Color.black, 0.20f), outer.color);
                    Assert.IsNotNull(node.GetComponent<LevelNodePulse>());
                    Assert.IsNotNull(node.Find("Indicator")?.GetComponent<UITriangleGraphic>());
                    Assert.AreEqual(154f, node.GetComponent<RectTransform>().sizeDelta.x, 0.01f);
                }
                else if (isCompleted)
                {
                    Assert.AreEqual(Color.Lerp(completedColor, Color.black, 0.20f), outer.color);
                    Assert.IsNotNull(node.Find("Checkmark"));
                }
                else
                {
                    Assert.AreEqual(Color.Lerp(lockedColor, Color.black, 0.20f), outer.color);
                    Assert.IsNotNull(node.Find("LockIcon"));
                    Assert.IsNull(node.Find("LevelText"));
                }
            }

            Scene levelSelectScene = SceneManager.GetSceneByName("LevelSelect");
            AsyncOperation unload = SceneManager.UnloadSceneAsync(levelSelectScene);
            if (unload != null) yield return unload;
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator MapUI_NodeInteraction_HighestOverCap()
    {
        yield return LoadSceneWithHighestLevel(16); // Level 15 is max ready
        var ui = Object.FindAnyObjectByType<LevelSelectMapUI>();
        var content = ui.GetComponentInChildren<ScrollRect>().content;
        
        Button btn15 = content.Find("Node_15").GetComponent<Button>();
        Assert.IsTrue(btn15.interactable, "Max ready level should be interactable");
        
        // Should have Indicator since it acts as 'current'
        Assert.IsNotNull(btn15.transform.Find("Indicator"), "Max level should have indicator if highest unlocked exceeds max");
    }

    [UnityTest]
    public IEnumerator MapUI_NodeInteraction_Clicking()
    {
        yield return LoadSceneWithHighestLevel(9);
        var ui = Object.FindAnyObjectByType<LevelSelectMapUI>();
        var content = ui.GetComponentInChildren<ScrollRect>().content;
        
        Button btn8 = content.Find("Node_8").GetComponent<Button>(); // Completed
        Button btn9 = content.Find("Node_9").GetComponent<Button>(); // Current
        Button btn10 = content.Find("Node_10").GetComponent<Button>(); // Locked

        int nodeCount = 0;
        foreach (Transform child in content)
        {
            if (!child.name.StartsWith("Node_")) continue;
            nodeCount++;
            UICircleGraphic outer = child.GetComponent<UICircleGraphic>();
            Button nodeButton = child.GetComponent<Button>();
            Assert.IsNotNull(outer, $"{child.name} must render with UICircleGraphic.");
            Assert.IsNull(child.GetComponent<Image>(), $"{child.name} must not contain a default Image.");
            Assert.AreSame(outer, nodeButton.targetGraphic, $"{child.name} targetGraphic must be its outer circle.");
            Assert.IsNotNull(child.GetComponent<Shadow>(), $"{child.name} must have a shadow.");
            Assert.IsNotNull(child.Find("Face")?.GetComponent<UICircleGraphic>());
            Assert.IsNotNull(child.Find("Highlight")?.GetComponent<UICircleGraphic>());
        }
        Assert.AreEqual(15, nodeCount);

        Assert.IsTrue(btn8.interactable, "Completed level should be replayable");
        Assert.IsTrue(btn9.interactable, "Current level should be interactable");
        Assert.IsFalse(btn10.interactable, "Locked level should not be interactable");

        Transform completedNode = btn8.transform;
        Transform currentNode = btn9.transform;
        Transform lockedNode = btn10.transform;
        Assert.IsNotNull(completedNode.Find("Checkmark"));
        Assert.IsNull(completedNode.Find("LockIcon"));
        Assert.IsNotNull(currentNode.GetComponent<LevelNodePulse>());
        Assert.IsNotNull(currentNode.Find("Indicator")?.GetComponent<UITriangleGraphic>());
        Assert.IsNull(lockedNode.Find("LevelText"));
        Assert.IsNotNull(lockedNode.Find("LockIcon"));

        TextMeshProUGUI completedText = completedNode.Find("LevelText").GetComponent<TextMeshProUGUI>();
        TextMeshProUGUI currentText = currentNode.Find("LevelText").GetComponent<TextMeshProUGUI>();
        var expectedNodeFont = ui.mapConfig != null && ui.mapConfig.nodeFont != null
            ? ui.mapConfig.nodeFont : ui.theme.uiFont;
        Assert.AreSame(expectedNodeFont, completedText.font);
        Assert.AreSame(expectedNodeFont, currentText.font);
        Assert.AreEqual(TextAlignmentOptions.Center, completedText.alignment);
        Assert.AreEqual(TextAlignmentOptions.Center, currentText.alignment);
        Assert.IsFalse(completedText.raycastTarget);
        Assert.IsFalse(currentText.raycastTarget);

        PlayerPrefs.SetInt("SelectedLevel", 0);
        btn8.onClick.Invoke();
        float selectionDeadline = Time.realtimeSinceStartup + 3f;
        while (PlayerPrefs.GetInt("SelectedLevel", 0) != 8 &&
               Time.realtimeSinceStartup < selectionDeadline)
            yield return null;
        Assert.AreEqual(8, PlayerPrefs.GetInt("SelectedLevel"));
    }

    [UnityTest]
    public IEnumerator MapUI_InvalidConfig_UsesLegacyFallback()
    {
        yield return LoadSceneWithHighestLevel(15);
        LevelSelectMapUI ui = Object.FindAnyObjectByType<LevelSelectMapUI>();
        ui.mapConfig = null;
        
        var method = typeof(LevelSelectMapUI).GetMethod("BuildMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        
        foreach (Transform child in ui.transform) UnityEngine.Object.Destroy(child.gameObject);
        yield return null;
        
        LogAssert.Expect(LogType.Error, "MapConfig or segments list is null.");
        LogAssert.Expect(LogType.Error, "MapConfig validation failed. Falling back to legacy procedural map.");
        method.Invoke(ui, null);
        yield return null;

        // BuildMap recreates the ScrollView hierarchy, so re-fetch content
        var scrollRect = ui.GetComponentInChildren<ScrollRect>();
        Assert.IsNotNull(scrollRect, "ScrollRect should exist after BuildMap");
        var content = scrollRect.content;
        Assert.IsNotNull(content, "Content should exist after BuildMap");
        
        // Legacy fallback creates Background as child of content
        bool hasBg = false;
        foreach (Transform child in content) {
            if (child.name == "Background") { hasBg = true; break; }
        }
        Assert.IsTrue(hasBg, "Legacy background should exist under content");
    }
}
