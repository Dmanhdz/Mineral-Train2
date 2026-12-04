using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using TMPro;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class BannerQAPlayModeTests
{
    [UnityTearDown]
    public IEnumerator TearDown()
    {
        var markers = Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None);
        foreach (var m in markers) if (m != null) Object.Destroy(m.gameObject);
        var uis = Object.FindObjectsByType<GameUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var ui in uis) if (ui != null) Object.Destroy(ui.gameObject);
        
        var go = new GameObject();
        Scene testScene = SceneManager.CreateScene("EmptyTestScene");
        SceneManager.SetActiveScene(testScene);
        var asyncUnload = SceneManager.UnloadSceneAsync("Gameplay");
        if (asyncUnload != null)
        {
            while (!asyncUnload.isDone) yield return null;
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator BoostMessage_Instruction_LooksAndBehavesCorrectly()
    {
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        var ui = Object.FindAnyObjectByType<GameUI>(FindObjectsInactive.Include);
        Assert.IsNotNull(ui, "GameUI not found");

        ui.ShowBoostMessage("Select a delivery point", BoostMessageStyle.Instruction, true);
        
        var text = GetText(ui, "Select a delivery point");
        var img = text.transform.parent.GetComponent<Image>();
        var cg = text.transform.parent.GetComponent<CanvasGroup>();

        Assert.AreEqual(ui.theme.headerPurple, img.sprite, "Instruction bg should be headerPurple");
        Assert.AreEqual(Color.white, text.color, "Instruction text should be white");
        Assert.AreEqual(Image.Type.Simple, img.type, "Image type should be simple");
        Assert.IsTrue(img.preserveAspect, "Preserve aspect should be true");
        Assert.AreEqual(new Vector2(580, 140), img.rectTransform.sizeDelta, "Container size should be 580x140");
        Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, "Instruction should not wrap");
        
        text.ForceMeshUpdate();
        Assert.AreEqual(1, text.textInfo.lineCount, "Select a delivery point should fit in one line");

        Assert.IsFalse(img.raycastTarget);
        Assert.IsFalse(text.raycastTarget);

        // Wait for animation to finish
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.AreEqual(1f, cg.alpha, "Alpha should be 1 after animation");
        Assert.AreEqual(Vector3.one, text.transform.parent.localScale, "Scale should be 1 after animation");
        
        // It's persistent, so wait longer
        yield return new WaitForSecondsRealtime(2.6f);
        Assert.IsTrue(text.transform.parent.gameObject.activeInHierarchy, "Persistent message should remain active");

        // Now call hide
        ui.HideBoostMessage();
        yield return new WaitForSecondsRealtime(0.25f);
        Assert.IsFalse(text.transform.parent.gameObject.activeInHierarchy, "Should be hidden after hide animation");
    }

    [UnityTest]
    public IEnumerator BoostMessage_Warning_LooksAndBehavesCorrectly()
    {
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        var ui = Object.FindAnyObjectByType<GameUI>(FindObjectsInactive.Include);
        ui.ShowBoostMessage("No fruits to send! Try later", BoostMessageStyle.Warning, false);
        
        var text = GetText(ui, "No fruits to send! Try later");
        var img = text.transform.parent.GetComponent<Image>();
        var cg = text.transform.parent.GetComponent<CanvasGroup>();

        Assert.AreEqual(ui.theme.headerYellow, img.sprite, "Warning bg should be headerYellow");
        Assert.AreEqual(ui.theme.boostMessageTextColor, text.color, "Warning text should be boostMessageTextColor");
        Assert.AreEqual(TextWrappingModes.Normal, text.textWrappingMode, "Warning should wrap normally");
        Assert.AreEqual(TextOverflowModes.Ellipsis, text.overflowMode, "Warning should use ellipsis overflow");
        
        text.ForceMeshUpdate();
        Assert.LessOrEqual(text.textInfo.lineCount, 2, "Warning text should not exceed two lines");
        
        // Auto-hide check
        yield return new WaitForSecondsRealtime(2.3f);
        Assert.IsTrue(text.transform.parent.gameObject.activeInHierarchy, "Message should be active before 2.5s duration");
        
        // Wait another 0.5s to cover the 0.2s fade out
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.IsFalse(text.transform.parent.gameObject.activeInHierarchy, "Message should be hidden after 2.5s + fade out");
    }

    private TextMeshProUGUI GetText(GameUI ui, string search)
    {
        foreach (var t in ui.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (t.text == search) return t;
        }
        return null;
    }
}
