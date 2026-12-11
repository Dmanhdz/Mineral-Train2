using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class ObstacleIntroPopupPlayModeTests
{
    [UnityTearDown]
    public IEnumerator TearDown()
    {
        GameplayTutorialUI.SuppressTutorialInTests = false;
        GameplayTutorialUI.DismissObstacleIntro();
        LevelStartCardUI.Hide();
        SettingsPopupUI.Hide();
        VictoryPopupUI.Hide();
        GameOverPopupUI.Hide();
        PlayerDataService.ResetObstacleIntroPopups();
        yield return null;
    }

    [UnityTest]
    public IEnumerator ObstacleIntroPopup_Renders3DPreview_BlocksInput_AndDismissesCleanly()
    {
        PlayerDataService.ResetObstacleIntroPopups();
        GameplayTutorialUI.SuppressTutorialInTests = false;

        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        float loaderDeadline = Time.realtimeSinceStartup + 5f;
        while (LevelLoader.Instance == null && Time.realtimeSinceStartup < loaderDeadline)
            yield return null;
        Assert.That(LevelLoader.Instance, Is.Not.Null);

        LevelData data = LevelLoader.Instance.catalog.GetLevel(14);
        Assert.That(data, Is.Not.Null);

        LevelLoader.Instance.LoadLevel(14);
        float buildDeadline = Time.realtimeSinceStartup + 5f;
        while ((LevelLoader.Instance.currentLevelId != 14 || GameObject.Find("GeneratedLevel") == null) &&
               Time.realtimeSinceStartup < buildDeadline)
        {
            yield return null;
        }

        GameObject levelRoot = GameObject.Find("GeneratedLevel");
        Assert.That(levelRoot, Is.Not.Null);
        TrainController3D train = levelRoot.GetComponentInChildren<TrainController3D>();
        Assert.That(train, Is.Not.Null);

        while (SceneLoadingScreen.IsActive)
            yield return null;
        LevelStartCardUI.Hide();

        float popupDeadline = Time.realtimeSinceStartup + 3f;
        while (!GameplayTutorialUI.IsObstacleIntroVisible && Time.realtimeSinceStartup < popupDeadline)
            yield return null;
        Assert.That(GameplayTutorialUI.IsObstacleIntroVisible, Is.True,
            "Level 14 should show the NEW ITEM! obstacle intro popup.");

        GameObject popupGo = GameObject.Find("ObstacleIntroPopup");
        Assert.That(popupGo, Is.Not.Null);

        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            GameObject stageGo = GameObject.Find("Obstacle3DPreviewStage");
            Assert.That(stageGo, Is.Not.Null, "3D preview stage should be created when graphics are enabled.");

            RawImage rawImage = null;
            foreach (RawImage ri in popupGo.GetComponentsInChildren<RawImage>(true))
            {
                if (ri != null && ri.name == "Preview3DRawImage")
                {
                    rawImage = ri;
                    break;
                }
            }
            Assert.That(rawImage, Is.Not.Null, "Preview3DRawImage should exist inside ObstacleIntroPopup.");
            Assert.That(rawImage.texture, Is.Not.Null, "Preview3DRawImage should display the live 3D RenderTexture.");
        }

        Vector3 firstDir = LiveSimulatorSnapshot.PureDirectionToWorld(data.certifiedCoreSolution[0]);
        train.SubmitProgrammaticDirection(firstDir);
        for (int f = 0; f < 5; f++)
            yield return null;
        Assert.That(train.IsMoving, Is.False, "Train input must stay blocked while NEW ITEM! popup is open.");

        Button continueBtn = null;
        foreach (Button btn in popupGo.GetComponentsInChildren<Button>(true))
        {
            if (btn != null && btn.name == "GotItButton")
            {
                continueBtn = btn;
                break;
            }
        }
        Assert.That(continueBtn, Is.Not.Null, "GotItButton (CONTINUE) should exist on ObstacleIntroPopup.");

        continueBtn.onClick.Invoke();
        yield return null;
        yield return null;

        Assert.That(GameplayTutorialUI.IsObstacleIntroVisible, Is.False);
        Assert.That(GameObject.Find("Obstacle3DPreviewStage"), Is.Null,
            "Obstacle3DPreviewStage must be destroyed after dismissing popup.");

        train.SubmitProgrammaticDirection(firstDir);
        float startDeadline = Time.realtimeSinceStartup + 2f;
        while (!train.IsMoving && Time.realtimeSinceStartup < startDeadline)
            yield return null;
        Assert.That(train.IsMoving, Is.True, "Train should start moving immediately after dismissing popup.");
    }
}

