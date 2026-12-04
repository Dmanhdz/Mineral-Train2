using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class AiLabAndLiveSolverPlayModeTests
{
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        PlayerDataService.ResetAll();
        HomeUI.SuppressAutoDailyPopupInTests = true;
        GameplayTutorialUI.SuppressTutorialInTests = true;
        PlayerDataService.UseLevelDataBoostsForTests = false;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        LevelStartCardUI.Hide();
        HomeUI.SuppressAutoDailyPopupInTests = false;
        GameplayTutorialUI.SuppressTutorialInTests = false;
        PlayerDataService.UseLevelDataBoostsForTests = false;
        PlayerDataService.ResetAll();
        yield return null;
    }

    [UnityTest]
    public IEnumerator Gameplay_AiLabHint_CapturesLiveState_And_DrawsAStarPath()
    {
        PlayerPrefs.SetInt("HighestUnlockedLevel", 1);
        PlayerPrefs.SetInt("SelectedLevel", 1);
        yield return SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Single);
        yield return null;
        yield return null;

        LevelStartCardUI.Hide();
        yield return null;

        GameUI ui = GameUI.Instance;
        Assert.IsNotNull(ui, "GameUI.Instance missing.");

        GridAlgorithmHudUI hud = ui.UiRoot.GetComponentInChildren<GridAlgorithmHudUI>(true);
        Assert.IsNotNull(hud, "GridAlgorithmHudUI was not attached to GameUI.");

        Button toggleBtn = hud.transform.Find("AiLabToggleButton")?.GetComponent<Button>();
        Assert.IsNotNull(toggleBtn, "AiLabToggleButton missing.");
        toggleBtn.onClick.Invoke();
        yield return null;

        Assert.IsTrue(hud.IsPanelOpen, "AI Lab panel should open when toggled.");
        Assert.IsTrue(hud.RunHint(), "AI Hint should solve live Level 1 state via A*.");

        GridPathOverlay3D overlay = Object.FindFirstObjectByType<GridPathOverlay3D>();
        Assert.IsNotNull(overlay, "GridPathOverlay3D was not created.");
        Assert.Greater(overlay.PointCount, 1, "3D path overlay should have > 1 points.");
    }
}

