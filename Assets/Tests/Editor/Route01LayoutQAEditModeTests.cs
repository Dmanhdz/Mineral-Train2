using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor;
using UnityEngine.UI;
using TMPro;

public class Route01LayoutQAEditModeTests
{
    private const string Route01TexturePath = "Assets/UI/LevelSelect/Routes/Route01_GreenQuarry_RiverPort/Route01_GreenQuarry_RiverPort_BG.png";
    private const string TransitionTexturePath = "Assets/UI/LevelSelect/Transitions/Route01_to_Route02.png";
    private const string TransitionGuid = "42c9e8c087a16934a9a3ae18ae606354";

        private LevelSelectMapSegmentData LoadRoute01()
    {
        return AssetDatabase.LoadAssetAtPath<LevelSelectMapSegmentData>("Assets/LevelData/LevelSelect/Route01_Segment.asset");
    }

    private LevelSelectMapSegmentData LoadRoute02()
    {
        return AssetDatabase.LoadAssetAtPath<LevelSelectMapSegmentData>("Assets/LevelData/LevelSelect/Route02_Segment.asset");
    }

    private GameplayUITheme LoadTheme()
    {
        return AssetDatabase.LoadAssetAtPath<GameplayUITheme>("Assets/UI/CommonUI/GameplayUITheme.asset");
    }

    [Test]
    public void Route01_HasExactCoordinatesAndProperties()
    {
        var route01 = LoadRoute01();
        Assert.IsNotNull(route01, "Route01 asset not found at expected path.");
        Assert.AreEqual(1, route01.firstLevel);
        Assert.AreEqual(8, route01.lastLevel);
        Assert.IsNotNull(route01.normalizedNodePositions);
        Assert.AreEqual(8, route01.normalizedNodePositions.Length, "Should have exactly 8 positions for levels 1-8.");

        Vector2[] expected = new Vector2[]
        {
            new Vector2(0.54f, 0.08f),
            new Vector2(0.70f, 0.19f),
            new Vector2(0.76f, 0.31f),
            new Vector2(0.44f, 0.43f),
            new Vector2(0.22f, 0.55f),
            new Vector2(0.35f, 0.67f),
            new Vector2(0.84f, 0.80f),
            new Vector2(0.68f, 0.91f)
        };

        for (int i = 0; i < 8; i++)
        {
            var pos = route01.normalizedNodePositions[i];
            Assert.IsTrue(pos.x >= 0f && pos.x <= 1f, $"Node {i+1} X out of bounds: {pos.x}");
            Assert.IsTrue(pos.y >= 0f && pos.y <= 1f, $"Node {i+1} Y out of bounds: {pos.y}");
            Assert.AreEqual(expected[i].x, pos.x, 0.001f, $"Node {i+1} X mismatch.");
            Assert.AreEqual(expected[i].y, pos.y, 0.001f, $"Node {i+1} Y mismatch.");
        }
    }

    [Test]
    public void Route02_HasExactCoordinatesAndProperties()
    {
        LevelSelectMapSegmentData route02 = LoadRoute02();
        Assert.IsNotNull(route02, "Route02 asset not found at expected path.");
        Assert.AreEqual(9, route02.firstLevel);
        Assert.AreEqual(15, route02.lastLevel);

        Vector2[] expected =
        {
            new Vector2(0.60f, 0.12f),
            new Vector2(0.40f, 0.22f),
            new Vector2(0.57f, 0.37f),
            new Vector2(0.63f, 0.52f),
            new Vector2(0.40f, 0.67f),
            new Vector2(0.64f, 0.81f),
            new Vector2(0.55f, 0.93f)
        };

        Assert.AreEqual(expected.Length, route02.normalizedNodePositions.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i].x, route02.normalizedNodePositions[i].x, 0.001f, $"Node {i + 9} X mismatch.");
            Assert.AreEqual(expected[i].y, route02.normalizedNodePositions[i].y, 0.001f, $"Node {i + 9} Y mismatch.");
        }
    }

    [Test]
    public void LevelNodes_UseProceduralVisualsForEveryState()
    {
        GameplayUITheme theme = LoadTheme();
        Assert.IsNotNull(theme);
        Assert.IsNotNull(theme.uiFont);

        GameObject uiObject = new GameObject("NodeVisualTestUI", typeof(RectTransform));
        GameObject contentObject = new GameObject("Content", typeof(RectTransform));
        contentObject.transform.SetParent(uiObject.transform, false);
        LevelSelectMapUI ui = uiObject.AddComponent<LevelSelectMapUI>();
        ui.content = contentObject.GetComponent<RectTransform>();
        ui.theme = theme;

        MethodInfo createNode = typeof(LevelSelectMapUI).GetMethod(
            "CreateLevelNode",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(createNode);

        GameObject current = (GameObject)createNode.Invoke(
            ui,
            new object[] { 9, Vector2.zero, true, true, false, true });
        GameObject completed = (GameObject)createNode.Invoke(
            ui,
            new object[] { 8, Vector2.zero, true, false, true, true });
        GameObject unlocked = (GameObject)createNode.Invoke(
            ui,
            new object[] { 10, Vector2.zero, true, false, false, true });
        GameObject locked = (GameObject)createNode.Invoke(
            ui,
            new object[] { 11, Vector2.zero, false, false, false, true });

        AssertProceduralNodeRoot(current, true, 154f, new Color(1f, 0.62f, 0.10f, 1f));
        AssertProceduralNodeRoot(completed, true, 134f, new Color(0.18f, 0.72f, 0.30f, 1f));
        AssertProceduralNodeRoot(unlocked, true, 134f, new Color(0.16f, 0.55f, 0.90f, 1f));
        AssertProceduralNodeRoot(locked, false, 134f, new Color(0.28f, 0.30f, 0.30f, 1f));

        AssertLevelText(current, theme, new Color(0.24f, 0.15f, 0.13f, 1f));
        AssertLevelText(completed, theme, Color.white);
        AssertLevelText(unlocked, theme, Color.white);
        Assert.IsNull(locked.transform.Find("LevelText"));

        Transform lockIcon = locked.transform.Find("LockIcon");
        Assert.IsNotNull(lockIcon);
        Assert.AreEqual(3, lockIcon.GetComponentsInChildren<UICircleGraphic>(true).Length);
        Assert.AreEqual(2, lockIcon.GetComponentsInChildren<UIRoundedRectGraphic>(true).Length);
        Assert.AreEqual(
            locked.transform.Find("Face").GetComponent<UICircleGraphic>().color,
            lockIcon.Find("ShackleInner").GetComponent<UICircleGraphic>().color);

        Transform checkmark = completed.transform.Find("Checkmark");
        Assert.IsNotNull(checkmark);
        Assert.AreEqual(2, checkmark.GetComponentsInChildren<UIRoundedRectGraphic>(true).Length);
        Assert.IsNull(current.transform.Find("Checkmark"));
        Assert.IsNull(unlocked.transform.Find("Checkmark"));
        Assert.IsNull(current.transform.Find("LockIcon"));
        Assert.IsNull(completed.transform.Find("LockIcon"));

        LevelNodePulse pulse = current.GetComponent<LevelNodePulse>();
        Assert.IsNotNull(pulse);
        Assert.AreSame(current.transform.Find("HighlightGlow"), pulse.target);
        Assert.AreNotSame(current.transform, pulse.target, "Pulse must not overwrite the button press scale.");
        Transform indicator = current.transform.Find("Indicator");
        Assert.IsNotNull(indicator);
        UITriangleGraphic triangle = indicator.GetComponent<UITriangleGraphic>();
        Assert.IsNotNull(triangle);
        Assert.IsFalse(triangle.raycastTarget);
        Assert.AreEqual(new Color(1f, 0.88f, 0.12f, 1f), triangle.color);
        Assert.Greater(indicator.GetComponent<RectTransform>().anchoredPosition.y, 0f);
        UICircleGraphic glow = current.transform.Find("HighlightGlow").GetComponent<UICircleGraphic>();
        Assert.IsFalse(glow.raycastTarget);
        Assert.AreEqual(new Color(1f, 1f, 1f, 0.4f), glow.color);
        Assert.AreEqual(142f, glow.rectTransform.sizeDelta.x, .01f);
        foreach (GameObject other in new[] { completed, unlocked, locked })
        {
            Assert.IsNull(other.GetComponent<LevelNodePulse>());
            Assert.IsNull(other.transform.Find("HighlightGlow"));
        }

        Object.DestroyImmediate(uiObject);
    }

    private static void AssertProceduralNodeRoot(
        GameObject node,
        bool interactable,
        float expectedSize,
        Color stateColor)
    {
        UICircleGraphic outer = node.GetComponent<UICircleGraphic>();
        Button button = node.GetComponent<Button>();
        Shadow shadow = node.GetComponent<Shadow>();
        Assert.IsNotNull(outer);
        Assert.IsNull(node.GetComponent<Image>(), "Node root must not contain a default Image.");
        Assert.IsTrue(outer.raycastTarget);
        Assert.AreEqual(Color.Lerp(stateColor, Color.black, 0.20f), outer.color);
        Assert.IsNotNull(button);
        Assert.AreSame(outer, button.targetGraphic);
        Assert.AreEqual(interactable, button.interactable);
        Assert.IsNotNull(shadow);
        Assert.AreEqual(new Color(0f, 0f, 0f, 0.4f), shadow.effectColor);
        Assert.AreEqual(new Vector2(0f, -6f), shadow.effectDistance);
        Assert.AreEqual(Selectable.Transition.None, button.transition);
        Assert.IsNotNull(node.GetComponent<UIButtonPressScale>());
        Assert.AreEqual(expectedSize, node.GetComponent<RectTransform>().sizeDelta.x, 0.01f);
        Assert.AreEqual(expectedSize, node.GetComponent<RectTransform>().sizeDelta.y, 0.01f);

        UICircleGraphic face = node.transform.Find("Face").GetComponent<UICircleGraphic>();
        UICircleGraphic highlight = node.transform.Find("Highlight").GetComponent<UICircleGraphic>();
        Assert.AreEqual(Color.Lerp(stateColor, Color.white, 0.14f), face.color);
        Assert.AreEqual(new Color(1f, 1f, 1f, 0.18f), highlight.color);
        Assert.IsFalse(face.raycastTarget);
        Assert.IsFalse(highlight.raycastTarget);
        Assert.AreEqual(expectedSize - 18f, face.rectTransform.sizeDelta.x, 0.01f);
        Assert.AreEqual(expectedSize - 36f, highlight.rectTransform.sizeDelta.x, 0.01f);
        Assert.AreEqual(10f, highlight.rectTransform.anchoredPosition.y, 0.01f);

        foreach (Graphic graphic in node.GetComponentsInChildren<Graphic>(true))
        {
            if (graphic != outer) Assert.IsFalse(graphic.raycastTarget, $"{graphic.name} must not receive raycasts.");
        }
    }

    private static void AssertLevelText(GameObject node, GameplayUITheme theme, Color expectedColor)
    {
        TextMeshProUGUI text = node.transform.Find("LevelText").GetComponent<TextMeshProUGUI>();
        Assert.AreSame(theme.uiFont, text.font);
        Assert.AreEqual(TextAlignmentOptions.Center, text.alignment);
        Assert.AreEqual(FontStyles.Bold, text.fontStyle);
        Assert.IsTrue(text.enableAutoSizing);
        Assert.AreEqual(26f, text.fontSizeMin, 0.01f);
        Assert.AreEqual(50f, text.fontSizeMax, 0.01f);
        Assert.AreEqual(expectedColor, text.color);
        Assert.IsFalse(text.raycastTarget);
    }

    [Test]
    public void TransitionImporter_MatchesRoute01StandaloneAndPreservesProductionSettings()
    {
        var route01Importer = AssetImporter.GetAtPath(Route01TexturePath) as TextureImporter;
        var transitionImporter = AssetImporter.GetAtPath(TransitionTexturePath) as TextureImporter;
        Assert.IsNotNull(route01Importer, "Route01 texture importer not found.");
        Assert.IsNotNull(transitionImporter, "Transition texture importer not found.");

        TextureImporterPlatformSettings route01Standalone =
            route01Importer.GetPlatformTextureSettings("Standalone");
        TextureImporterPlatformSettings transitionStandalone =
            transitionImporter.GetPlatformTextureSettings("Standalone");
        AssertPlatformSettingsEqual(route01Standalone, transitionStandalone, "Standalone");

        AssertMobileAstc6x6(transitionImporter.GetPlatformTextureSettings("Android"), "Android");
        AssertMobileAstc6x6(transitionImporter.GetPlatformTextureSettings("iPhone"), "iOS");

        Assert.AreEqual(TransitionGuid, AssetDatabase.AssetPathToGUID(TransitionTexturePath));
        transitionImporter.GetSourceTextureWidthAndHeight(out int width, out int height);
        Assert.AreEqual(1080, width);
        Assert.AreEqual(360, height);
        Assert.IsFalse(transitionImporter.mipmapEnabled);
        Assert.AreEqual(FilterMode.Bilinear, transitionImporter.filterMode);
        Assert.AreEqual(TextureWrapMode.Clamp, transitionImporter.wrapMode);
        Assert.AreEqual(TextureImporterAlphaSource.None, transitionImporter.alphaSource);

        var textureSettings = new TextureImporterSettings();
        transitionImporter.ReadTextureSettings(textureSettings);
        Assert.AreEqual(SpriteMeshType.FullRect, textureSettings.spriteMeshType);
    }

    [Test]
    public void TwoSegments_WithNullTransitions_IsRejectedAndUsesLegacyFallback()
    {
        LevelSelectMapConfig productionConfig = AssetDatabase.LoadAssetAtPath<LevelSelectMapConfig>(
            "Assets/LevelData/LevelSelect/LevelSelectMapConfig.asset");
        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
        Assert.IsNotNull(productionConfig);
        Assert.AreEqual(2, productionConfig.segmentsBottomToTop.Count);

        LevelSelectMapConfig invalidConfig = ScriptableObject.CreateInstance<LevelSelectMapConfig>();
        invalidConfig.segmentHeight = productionConfig.segmentHeight;
        invalidConfig.segmentsBottomToTop = new List<LevelSelectMapSegmentData>(productionConfig.segmentsBottomToTop);
        invalidConfig.transitions = null;

        GameObject uiObject = new GameObject("NullTransitionsTest", typeof(RectTransform));
        LevelSelectMapUI ui = uiObject.AddComponent<LevelSelectMapUI>();
        ui.mapConfig = invalidConfig;
        ui.catalog = catalog;

        LogAssert.Expect(LogType.Error, "MapConfig transitions list is required for 2 segments. expected: 1, actual: null.");
        LogAssert.Expect(LogType.Error, "MapConfig validation failed. Falling back to legacy procedural map.");
        InvokeBuildMap(ui);

        Transform content = uiObject.transform.Find("SafeArea/ScrollView/Viewport/Content");
        Assert.IsNotNull(content);
        Assert.IsNotNull(content.Find("Background"), "Invalid config should render the legacy fallback background.");

        Object.DestroyImmediate(uiObject);
        Object.DestroyImmediate(invalidConfig);
    }

    [Test]
    public void OneSegment_WithNullTransitions_IsAccepted()
    {
        LevelSelectMapConfig productionConfig = AssetDatabase.LoadAssetAtPath<LevelSelectMapConfig>(
            "Assets/LevelData/LevelSelect/LevelSelectMapConfig.asset");
        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
        LevelSelectMapSegmentData route01 = LoadRoute01();

        LevelSelectMapConfig oneSegmentConfig = ScriptableObject.CreateInstance<LevelSelectMapConfig>();
        oneSegmentConfig.segmentHeight = productionConfig.segmentHeight;
        oneSegmentConfig.segmentsBottomToTop = new List<LevelSelectMapSegmentData> { route01 };
        oneSegmentConfig.transitions = null;

        var readyLevels = new List<LevelData>();
        foreach (LevelData level in LevelSelectMapUI.GetReadyLevels(catalog))
        {
            if (level.levelNumber <= route01.lastLevel) readyLevels.Add(level);
        }

        GameObject uiObject = new GameObject("SingleSegmentNullTransitionsTest", typeof(RectTransform));
        LevelSelectMapUI ui = uiObject.AddComponent<LevelSelectMapUI>();
        ui.mapConfig = oneSegmentConfig;

        MethodInfo validation = typeof(LevelSelectMapUI).GetMethod(
            "IsConfigValidForLevels",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(validation);
        Assert.IsTrue((bool)validation.Invoke(ui, new object[] { readyLevels }));

        Object.DestroyImmediate(uiObject);
        Object.DestroyImmediate(oneSegmentConfig);
    }

    private static void AssertPlatformSettingsEqual(
        TextureImporterPlatformSettings expected,
        TextureImporterPlatformSettings actual,
        string platform)
    {
        Assert.AreEqual(expected.overridden, actual.overridden, $"{platform} override mismatch.");
        Assert.AreEqual(expected.format, actual.format, $"{platform} format mismatch.");
        Assert.AreEqual(expected.textureCompression, actual.textureCompression, $"{platform} compression mismatch.");
        Assert.AreEqual(expected.compressionQuality, actual.compressionQuality, $"{platform} quality mismatch.");
        Assert.AreEqual(expected.maxTextureSize, actual.maxTextureSize, $"{platform} max size mismatch.");
        Assert.AreEqual(expected.resizeAlgorithm, actual.resizeAlgorithm, $"{platform} resize algorithm mismatch.");
        Assert.AreEqual(expected.crunchedCompression, actual.crunchedCompression, $"{platform} crunch mismatch.");
        Assert.AreEqual(expected.allowsAlphaSplitting, actual.allowsAlphaSplitting, $"{platform} alpha split mismatch.");
    }

    private static void AssertMobileAstc6x6(TextureImporterPlatformSettings settings, string platform)
    {
        Assert.IsTrue(settings.overridden, $"{platform} override should remain enabled.");
        Assert.AreEqual(TextureImporterFormat.ASTC_6x6, settings.format, $"{platform} should remain ASTC 6x6.");
        Assert.AreEqual(TextureImporterCompression.CompressedHQ, settings.textureCompression, $"{platform} should remain CompressedHQ.");
        Assert.AreEqual(100, settings.compressionQuality, $"{platform} quality should remain 100.");
    }

    private static void InvokeBuildMap(LevelSelectMapUI ui)
    {
        MethodInfo buildMap = typeof(LevelSelectMapUI).GetMethod(
            "BuildMap",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(buildMap);
        buildMap.Invoke(ui, null);
    }

    [Test]
    public void LevelSelectMapUI_DoesNotMutateAssetAndBuildsCorrectLayout()
    {
        var config = AssetDatabase.LoadAssetAtPath<LevelSelectMapConfig>("Assets/LevelData/LevelSelect/LevelSelectMapConfig.asset");
        Assert.IsNotNull(config, "MapConfig not found.");
        Assert.IsNotNull(config.transitions, "Transitions list should exist.");
        Assert.AreEqual(1, config.transitions.Count, "Should have 1 transition.");

        var route01 = LoadRoute01();
        var originalPos = route01.normalizedNodePositions.Clone() as Vector2[];

        GameObject uiObj = new GameObject("TestUI");
        uiObj.AddComponent<RectTransform>();
        
        GameObject header = new GameObject("TitleHeader", typeof(RectTransform));
        header.transform.SetParent(uiObj.transform, false);
        
                LevelSelectMapUI ui = uiObj.AddComponent<LevelSelectMapUI>();
        ui.mapConfig = config;
        ui.catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
        ui.theme = LoadTheme();

        InvokeBuildMap(ui);

        for (int i = 0; i < 8; i++)
        {
            Assert.AreEqual(originalPos[i].x, route01.normalizedNodePositions[i].x, 0.0001f, "UI Mutated the asset X!");
            Assert.AreEqual(originalPos[i].y, route01.normalizedNodePositions[i].y, 0.0001f, "UI Mutated the asset Y!");
        }

        var allComponents = uiObj.GetComponentsInChildren<Component>(true);
        foreach (var comp in allComponents)
        {
            Assert.AreNotEqual("UIRailwayConnection", comp.GetType().Name, "Should NOT have UIRailwayConnection");
            Assert.AreNotEqual("UIVerticalFadeImage", comp.GetType().Name, "Should NOT have UIVerticalFadeImage");
        }

        var content = uiObj.transform.Find("SafeArea/ScrollView/Viewport/Content");
        Assert.IsNotNull(content, "Content not found");
        var contentRt = content.GetComponent<RectTransform>();
        Assert.AreEqual(4200f, contentRt.sizeDelta.y, 0.1f, "Content height should be 4200");

        var bgs = uiObj.GetComponentsInChildren<Image>(true);
        int bgCount = 0;
        bool hasRoute1 = false;
        bool hasTransition = false;
        bool hasRoute2 = false;

        foreach (var bg in bgs)
        {
            if (bg.name.StartsWith("BG_") || bg.name.StartsWith("Transition_")) 
            {
                bgCount++;
                Assert.IsFalse(bg.raycastTarget, "Background image should have raycastTarget = false");
                
                var rt = bg.GetComponent<RectTransform>();
                if (bg.name == "BG_Route01") { hasRoute1 = true; Assert.AreEqual(0f, rt.anchoredPosition.y, 0.1f); }
                if (bg.name == "Transition_Route01_to_Route02") { hasTransition = true; Assert.AreEqual(1920f, rt.anchoredPosition.y, 0.1f); Assert.AreEqual(360f, rt.sizeDelta.y, 0.1f); }
                if (bg.name == "BG_Route02") { hasRoute2 = true; Assert.AreEqual(2280f, rt.anchoredPosition.y, 0.1f); }
            }
        }
        Assert.AreEqual(3, bgCount, "Should have exactly 3 background/transition images.");
        Assert.IsTrue(hasRoute1 && hasTransition && hasRoute2, "Missing expected segments");

        // Nodes
        int nodeCount = 0;
                foreach (var rt in uiObj.GetComponentsInChildren<RectTransform>(true))
        {
            if (rt.name.StartsWith("Node_"))
            {
                nodeCount++;
                UICircleGraphic nodeCircle = rt.GetComponent<UICircleGraphic>();
                Button nodeButton = rt.GetComponent<Button>();
                Assert.IsNotNull(nodeCircle, $"{rt.name} must use UICircleGraphic.");
                Assert.IsNull(rt.GetComponent<Image>(), $"{rt.name} must not use Image.");
                Assert.IsTrue(nodeCircle.raycastTarget);
                Assert.AreSame(nodeCircle, nodeButton.targetGraphic, $"{rt.name} targetGraphic mismatch.");
                Assert.IsNotNull(rt.Find("Face").GetComponent<UICircleGraphic>());
                Assert.IsNotNull(rt.Find("Highlight").GetComponent<UICircleGraphic>());
                Transform label = rt.Find("LevelText");
                if (label != null)
                    Assert.AreSame(config.nodeFont != null ? config.nodeFont : ui.theme.uiFont,
                        label.GetComponent<TextMeshProUGUI>().font);

                float y = rt.anchoredPosition.y;
                Assert.IsFalse(y > 1920f && y < 2280f, "Node is inside transition area!");
                int num = int.Parse(rt.name.Replace("Node_", ""));
                if (num <= 8) Assert.IsTrue(y <= 1920f, "Route 01 node too high");
                else Assert.IsTrue(y >= 2280f, "Route 02 node too low");
            }
        }
        Assert.AreEqual(15, nodeCount, "Should have 15 nodes.");

        GameObject.DestroyImmediate(uiObj);
    }
}
