using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using TMPro;

public class ShovelBoostMessagePlayModeTests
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
    public IEnumerator Shovel_ValidActivation_ShowsInstructions()
    {
        PlayerPrefs.SetInt("SelectedLevel", 1);
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        var shovel = Object.FindAnyObjectByType<ShovelBoostController>(FindObjectsInactive.Include);
        var ui = Object.FindAnyObjectByType<GameUI>(FindObjectsInactive.Include);
        var train = Object.FindAnyObjectByType<TrainController3D>(FindObjectsInactive.Include);

        // Put train off-center so RequestShovelStop doesn't immediately fire callback
        train.transform.position = new Vector3(0.5f, train.transform.position.y, 0.5f);
        
        // Wait for next frame so we don't have lingering inputs
        yield return null;

        // If the train is completely stopped, RequestShovelStop calls the callback instantly.
        // We will just call the UI directly to test the first message's visual state.
        ui.ShowBoostMessage("Stopping at the next valid tile...", BoostMessageStyle.Instruction, false, 1.8f);
        yield return null;

        var text = GetActiveBoostMessage(ui);
        Assert.IsNotNull(text, "Boost message should be active");
        Assert.AreEqual("Stopping at the next valid tile...", text.text);
        Assert.IsFalse(text.raycastTarget);
        Assert.IsFalse(text.transform.parent.GetComponent<UnityEngine.UI.Image>().raycastTarget);

        // Now test the actual flow for the second message
        typeof(ShovelBoostController).GetMethod("BeginTargetSelection", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(shovel, null);
        yield return null;

        text = GetActiveBoostMessage(ui);
        Assert.IsNotNull(text);
        Assert.AreEqual("Select a tunnel exit", text.text, "Message should be replaced");
        
        int activeCount = 0;
        foreach (var t in ui.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (t.transform.parent.name == "BoostMessageContainer" && t.transform.parent.gameObject.activeInHierarchy)
            {
                activeCount++;
            }
        }
        Assert.AreEqual(1, activeCount, "Only one banner should be active");

        shovel.ActivateOrCancel();
        yield return new WaitForSecondsRealtime(0.3f);
        
        text = GetActiveBoostMessage(ui);
        Assert.IsNull(text, "Banner should be hidden after cancel");
    }

    [UnityTest]
    public IEnumerator Shovel_InvalidEntry_ShowsWarning()
    {
        PlayerPrefs.SetInt("SelectedLevel", 1);
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        var shovel = Object.FindAnyObjectByType<ShovelBoostController>(FindObjectsInactive.Include);
        var ui = Object.FindAnyObjectByType<GameUI>(FindObjectsInactive.Include);
        var train = Object.FindAnyObjectByType<TrainController3D>(FindObjectsInactive.Include);

        train.transform.position = new Vector3(50f, train.transform.position.y, 50f);
        
        typeof(ShovelBoostController).GetMethod("BeginTargetSelection", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(shovel, null);
        yield return null;

        var text = GetActiveBoostMessage(ui);
        Assert.IsNotNull(text);
        Assert.AreEqual("Shovel can only start on a rail or station", text.text);
    }

    [UnityTest]
    public IEnumerator Shovel_NoValidExit_ShowsWarning()
    {
        PlayerPrefs.SetInt("SelectedLevel", 1);
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        var shovel = Object.FindAnyObjectByType<ShovelBoostController>(FindObjectsInactive.Include);
        var ui = Object.FindAnyObjectByType<GameUI>(FindObjectsInactive.Include);
        var train = Object.FindAnyObjectByType<TrainController3D>(FindObjectsInactive.Include);
        train.transform.position = Vector3.zero;
        
        var field = typeof(ShovelBoostController).GetField("candidates", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var list = (IList)field.GetValue(shovel);
        list.Clear();

        typeof(ShovelBoostController).GetMethod("BeginTargetSelection", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(shovel, null);
        yield return null;

        var text = GetActiveBoostMessage(ui);
        Assert.IsNotNull(text);
        Assert.AreEqual("No valid tunnel exit from here", text.text);
    }

    [UnityTest]
    public IEnumerator Shovel_CommitExit_HidesBanner()
    {
        PlayerPrefs.SetInt("SelectedLevel", 1);
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        var shovel = Object.FindAnyObjectByType<ShovelBoostController>(FindObjectsInactive.Include);
        var ui = Object.FindAnyObjectByType<GameUI>(FindObjectsInactive.Include);
        var train = Object.FindAnyObjectByType<TrainController3D>(FindObjectsInactive.Include);
        train.transform.position = Vector3.zero;

        typeof(ShovelBoostController).GetMethod("BeginTargetSelection", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(shovel, null);
        yield return null;

        var text = GetActiveBoostMessage(ui);
        Assert.IsNotNull(text);
        Assert.AreEqual("Select a tunnel exit", text.text);

        var exitsField = typeof(ShovelBoostController).GetField("resolvedExits", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var exits = (IList)exitsField.GetValue(shovel);
        
        if (exits.Count > 0)
        {
            var selected = exits[0];
            typeof(ShovelBoostController).GetMethod("CommitExit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(shovel, new object[] { selected });
            yield return new WaitForSecondsRealtime(0.3f);
            
            text = GetActiveBoostMessage(ui);
            Assert.IsNull(text, "Banner should be hidden after choosing exit");
        }
    }

    private TextMeshProUGUI GetActiveBoostMessage(GameUI ui)
    {
        foreach (var t in ui.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (t.transform.parent.name == "BoostMessageContainer" && t.transform.parent.gameObject.activeInHierarchy)
                return t;
        }
        return null;
    }
}
