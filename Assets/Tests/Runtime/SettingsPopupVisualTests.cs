using NUnit.Framework;
using System.Collections;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TMPro;

public class SettingsPopupVisualTests
{
    private GameObject popupObj;
    private CanvasScaler canvasScaler;
    private Vector2 originalResolution;
    private Canvas canvas;
    
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (popupObj != null) Object.DestroyImmediate(popupObj);
        if (canvasScaler != null)
        {
            canvasScaler.referenceResolution = originalResolution;
        }
        yield return null;
    }

    private void ForceResolution(int width, int height, bool safeArea)
    {
        var ui = Object.FindFirstObjectByType<GameUI>();
        Assert.IsNotNull(ui, "GameUI missing");
        
        canvas = ui.GetComponentInParent<Canvas>();
        Assert.IsNotNull(canvas, "Canvas missing");

        canvasScaler = canvas.GetComponent<CanvasScaler>();
        if (canvasScaler != null)
        {
            originalResolution = canvasScaler.referenceResolution;
            // Force the canvas to simulate a specific aspect ratio
            // Since we can't physically resize the Editor window reliably in tests,
            // we will resize the UI Root manually for the test's duration
            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        }

        // Force UI Root size
        RectTransform rootRt = ui.GetComponent<RectTransform>();
        rootRt.sizeDelta = new Vector2(width, height);
        
        // Force the parent container to exact pixel sizes so we don't depend on batchmode screen size
        var safeAreaComp = Object.FindFirstObjectByType<MobileSafeArea>();
        if (safeAreaComp != null)
        {
            RectTransform saRect = safeAreaComp.GetComponent<RectTransform>();
            // Use center anchor so sizeDelta acts as absolute pixel size
            saRect.anchorMin = new Vector2(0.5f, 0.5f);
            saRect.anchorMax = new Vector2(0.5f, 0.5f);
            saRect.pivot = new Vector2(0.5f, 0.5f);
            
            if (safeArea)
            {
                // Simulate notch by shrinking the height
                saRect.sizeDelta = new Vector2(width, height - 200);
            }
            else
            {
                saRect.sizeDelta = new Vector2(width, height);
            }
            saRect.anchoredPosition = Vector2.zero;
        }
        
        Canvas.ForceUpdateCanvases();
    }

    [UnityTest]
    public IEnumerator SettingsPopup_ContentIsVisibleAndNotCulled_StandardResolution()
    {
        yield return RunVisibilityTest(1080, 1920, false);
    }

    [UnityTest]
    public IEnumerator SettingsPopup_ContentIsVisibleAndNotCulled_NotchResolution()
    {
        yield return RunVisibilityTest(1080, 2400, true);
    }

    private IEnumerator RunVisibilityTest(int width, int height, bool notch)
    {
        ForceResolution(width, height, notch);
        
        var ui = Object.FindFirstObjectByType<GameUI>();
        SettingsPopupUI.Show(ui.theme);
        yield return null; // wait one frame for layout
        Canvas.ForceUpdateCanvases(); // Force layout update again just in case

        var popup = Object.FindFirstObjectByType<SettingsPopupUI>();
        Assert.IsNotNull(popup, "SettingsPopupUI missing");
        popupObj = popup.gameObject;

        string[] elementsToVerify = new string[] 
        { 
            "MusicToggleGroup/MusicToggle", "HapticsToggleGroup/HapticsToggle", "SoundToggleGroup/SoundToggle", 
            "LanguageSelector", "BackToLevelsButton"
        };

        RectTransform body = null;
        Transform bodyTransform = popup.transform.Find("SettingsPanel/SettingsBody");
        if (bodyTransform != null) body = bodyTransform.GetComponent<RectTransform>();
        Assert.IsNotNull(body, "SettingsBody missing");

        Rect bodyRect = GetScreenRect(body);

        foreach (var name in elementsToVerify)
        {
            Transform t = bodyTransform.Find(name);
            Assert.IsNotNull(t, $"Element {name} not found in SettingsBody.");
            GameObject go = t.gameObject;
            Assert.IsTrue(go.activeInHierarchy, $"{name} is not active in hierarchy.");
            
            var cr = go.GetComponent<CanvasRenderer>();
            if (cr != null)
            {
                Assert.IsFalse(cr.cull, $"{name} CanvasRenderer is culled!");
                Assert.Greater(cr.GetAlpha(), 0f, $"{name} alpha is 0!");
            }

            var rt = go.GetComponent<RectTransform>();
            Assert.IsNotNull(rt, $"{name} missing RectTransform");

            Rect elementRect = GetScreenRect(rt);
            
            // Check if element is completely inside body rect (with small tolerance)
            float tolerance = 2.0f;
            bool insideX = elementRect.xMin >= bodyRect.xMin - tolerance && elementRect.xMax <= bodyRect.xMax + tolerance;
            bool insideY = elementRect.yMin >= bodyRect.yMin - tolerance && elementRect.yMax <= bodyRect.yMax + tolerance;
            
            Assert.IsTrue(insideX && insideY, $"{name} bounds {elementRect} not fully inside body bounds {bodyRect}!");
        }

        SettingsPopupUI.Hide();
        yield return null;
    }

    private Rect GetScreenRect(RectTransform rt)
    {
        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        foreach (var c in corners)
        {
            if (c.x < minX) minX = c.x;
            if (c.x > maxX) maxX = c.x;
            if (c.y < minY) minY = c.y;
            if (c.y > maxY) maxY = c.y;
        }
        return new Rect(minX, minY, maxX - minX, maxY - minY);
    }
}


