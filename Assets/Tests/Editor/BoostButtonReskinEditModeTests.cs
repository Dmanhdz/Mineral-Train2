using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BoostButtonReskinEditModeTests
{
    private GameObject gameUIGameObject;
    private GameUI gameUI;
    private GameplayUITheme theme;

    [SetUp]
    public void Setup()
    {
        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        // Mock sprites
        theme.boostButtonBg = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.boostButtonDisabledBg = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.shovelBoostIcon = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.boomerangBoostIcon = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.undoBoostIcon = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.magnetBoostIcon = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.boostLockOverlay = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        theme.boostCountBadgeBg = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);

        gameUIGameObject = new GameObject("GameUI");
        gameUI = gameUIGameObject.AddComponent<GameUI>();
        gameUI.theme = theme;
    }

    [TearDown]
    public void Teardown()
    {
        if (gameUIGameObject != null)
        {
            Object.DestroyImmediate(gameUIGameObject);
        }
        if (theme != null)
        {
            Object.DestroyImmediate(theme);
        }
    }

    [Test]
    public void Theme_HasAll8NewSprites()
    {
        Assert.IsNotNull(theme.boostButtonBg);
        Assert.IsNotNull(theme.boostButtonDisabledBg);
        Assert.IsNotNull(theme.shovelBoostIcon);
        Assert.IsNotNull(theme.boomerangBoostIcon);
        Assert.IsNotNull(theme.undoBoostIcon);
        Assert.IsNotNull(theme.magnetBoostIcon);
        Assert.IsNotNull(theme.boostLockOverlay);
        Assert.IsNotNull(theme.boostCountBadgeBg);
    }

    [Test]
    public void CreateBoostButton_UsesCorrectHierarchyAndRaycast()
    {
        // Use reflection to call private CreateBoostButton
        var method = typeof(GameUI).GetMethod("CreateBoostButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var refsObj = method.Invoke(gameUI, new object[] { "TestButton", 0.5f, theme.shovelBoostIcon, 126f });
        
        Transform root = gameUI.transform.Find("MobileSafeArea/TestButton") ?? gameUI.transform.Find("TestButton");
        Assert.IsNotNull(root, "Button root should exist");

        var btn = root.GetComponent<Button>();
        Assert.IsNotNull(btn, "Root must have Button");
        Assert.IsNull(root.GetComponent<Image>(), "Root must NOT have Image");

        var pressScale = root.GetComponent<UIButtonPressScale>();
        Assert.IsNotNull(pressScale, "Root must have UIButtonPressScale component");

        // Verify hierarchy order: SelectedGlow should be before Background (index 0 and 1)
        Transform glow = root.Find("SelectedGlow");
        Assert.IsNotNull(glow);
        Assert.IsFalse(glow.GetComponent<Image>().raycastTarget);
        Assert.IsNotNull(glow.GetComponent<Image>().sprite, "SelectedGlow must have a sprite (boostButtonBg)");
        Assert.AreEqual(0, glow.GetSiblingIndex(), "SelectedGlow must be at index 0 (behind Background)");

        Transform bg = root.Find("Background");
        Assert.IsNotNull(bg, "Background child missing");
        var bgImage = bg.GetComponent<Image>();
        Assert.IsTrue(bgImage.raycastTarget, "Background must be raycast target");
        Assert.AreEqual(btn.targetGraphic, bgImage, "Button targetGraphic must be Background");
        Assert.AreEqual(1, bg.GetSiblingIndex(), "Background must be at index 1");

        Transform icon = root.Find("Icon");
        Assert.IsNotNull(icon);
        Assert.IsFalse(icon.GetComponent<Image>().raycastTarget);
        RectTransform iconRect = icon.GetComponent<RectTransform>();
        Assert.AreEqual(new Vector2(0.5f, 0.5f), iconRect.anchorMin);
        Assert.AreEqual(Vector2.zero, iconRect.anchoredPosition);

        Transform label = root.Find("Label");
        Assert.IsNull(label, "Label should not exist in icon-only design");

        Transform badge = root.Find("CountBadge");
        Assert.IsNotNull(badge);
        Assert.IsFalse(badge.GetComponent<Image>().raycastTarget);

        Transform countText = badge.Find("CountText");
        Assert.IsNotNull(countText);
        Assert.IsFalse(countText.GetComponent<TextMeshProUGUI>().raycastTarget);

        Transform lockOverlay = root.Find("LockOverlay");
        Assert.IsNotNull(lockOverlay);
        Assert.IsFalse(lockOverlay.GetComponent<Image>().raycastTarget);
    }

    [Test]
    public void CreateBoostButton_CheckLayout()
    {
        var method = typeof(GameUI).GetMethod("CreateBoostButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method.Invoke(gameUI, new object[] { "LayoutButton", 0.125f, theme.shovelBoostIcon, 126f });

        Transform root = gameUI.transform.Find("MobileSafeArea/LayoutButton") ?? gameUI.transform.Find("LayoutButton");
        RectTransform rt = root.GetComponent<RectTransform>();

        Assert.AreEqual(new Vector2(0.125f, 0f), rt.anchorMin);
        Assert.AreEqual(new Vector2(0.125f, 0f), rt.anchorMax);
        Assert.AreEqual(new Vector2(174f, 179f), rt.sizeDelta);
        Assert.AreEqual(110f, rt.anchoredPosition.y);
    }

    [Test]
    public void BoostButtons_UseCorrectIconSize()
    {
        var method = typeof(GameUI).GetMethod("EnsureShovelButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method.Invoke(gameUI, null);

        Transform root = gameUI.transform.Find("MobileSafeArea/ShovelBoostButton") ?? gameUI.transform.Find("ShovelBoostButton");
        Assert.IsNotNull(root);

        Transform icon = root.Find("Icon");
        Assert.IsNotNull(icon);
        RectTransform iconRt = icon.GetComponent<RectTransform>();
        
        Assert.AreEqual(new Vector2(126f, 126f), iconRt.sizeDelta, "Shovel icon should be 126x126");
        Assert.AreEqual(new Vector2(0.5f, 0.5f), iconRt.anchorMin);
        Assert.AreEqual(new Vector2(0.5f, 0.5f), iconRt.anchorMax);
        Assert.AreEqual(Vector2.zero, iconRt.anchoredPosition);
        
        var img = icon.GetComponent<UnityEngine.UI.Image>();
        Assert.IsTrue(img.preserveAspect);
        Assert.IsFalse(img.raycastTarget);
    }
}
