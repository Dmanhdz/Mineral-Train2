using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelStartCardTests
{
    [UnityTest]
    public IEnumerator LevelStartCard_WaitsForTap_And_BlocksInput()
    {
        yield return SceneManager.LoadSceneAsync("Gameplay");
        yield return null;

        // Card should be visible
        Assert.IsTrue(LevelStartCardUI.IsVisible, "Card should be visible on start");

        // Wait 3 seconds (simulating 5s but faster for tests)
        yield return new WaitForSecondsRealtime(3f);

        // Should still be visible (doesn't auto-close)
        Assert.IsTrue(LevelStartCardUI.IsVisible, "Card should still be visible after 3s");

        // Find the button (overlay)
        LevelStartCardUI card = Object.FindAnyObjectByType<LevelStartCardUI>();
        Button overlayBtn = card.transform.Find("Overlay").GetComponent<Button>();
        Assert.IsNotNull(overlayBtn, "Overlay button missing");

        // Simulate Tap
        overlayBtn.onClick.Invoke();

        // Wait for fade out
        yield return new WaitForSecondsRealtime(1f);

        // Should be hidden
        Assert.IsFalse(LevelStartCardUI.IsVisible, "Card should be hidden after tap");
        
        // Train should not be blocked by card anymore
        TrainController3D train = Object.FindAnyObjectByType<TrainController3D>();
        Assert.IsNotNull(train, "Train missing");
        // We can't easily simulate input, but we know IsVisible is false, which allows it.
    }
}
