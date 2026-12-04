using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class VisualPolishPlayModeTests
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
    public IEnumerator Gameplay_VisualPolish_LightingVfxAndMineralAnimation_WorkCleanly()
    {
        PlayerPrefs.SetInt("HighestUnlockedLevel", 1);
        PlayerPrefs.SetInt("SelectedLevel", 1);
        yield return SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Single);
        yield return null;
        yield return null;

        LevelStartCardUI.Hide();
        yield return null;

        // 1. URP Global Volume + Bloom + ColorAdjustments + Camera post-processing
        GameObject volGo = GameObject.Find("RuntimePostProcessVolume");
        Assert.IsNotNull(volGo, "LightingFixer did not create RuntimePostProcessVolume.");
        Volume volume = volGo.GetComponent<Volume>();
        Assert.IsNotNull(volume, "RuntimePostProcessVolume missing Volume component.");
        Assert.IsTrue(volume.isGlobal);
        Assert.IsNotNull(volume.sharedProfile);
        Assert.IsTrue(volume.sharedProfile.TryGet<Bloom>(out _), "Bloom override missing in VolumeProfile.");
        Assert.IsTrue(volume.sharedProfile.TryGet<ColorAdjustments>(out _), "ColorAdjustments override missing in VolumeProfile.");

        Camera mainCam = Camera.main;
        Assert.IsNotNull(mainCam);
        UniversalAdditionalCameraData camData = mainCam.GetComponent<UniversalAdditionalCameraData>();
        Assert.IsNotNull(camData);
        Assert.IsTrue(camData.renderPostProcessing, "Camera.main renderPostProcessing should be enabled.");

        // 2. Locomotive steam VFX attached
        TrainController3D train = Object.FindFirstObjectByType<TrainController3D>();
        Assert.IsNotNull(train);
        Assert.IsNotNull(train.GetComponent<LocomotiveSteamVfx>(), "LocomotiveSteamVfx missing on train.");

        // 3. Procedural pickup particle burst spawns cleanly
        GameVfxManager.SpawnMineralPickupBurst(train.transform.position, Color.yellow);
        GameObject burst = GameObject.Find("VFX_MineralPickup");
        Assert.IsNotNull(burst, "VFX_MineralPickup ParticleSystem should spawn.");
        Assert.IsNotNull(burst.GetComponent<ParticleSystem>());

        // 4. Mineral3D rotates smoothly over time
        Time.timeScale = 1f;
        Mineral3D mineral = Object.FindFirstObjectByType<Mineral3D>();
        Assert.IsNotNull(mineral, "Active Mineral3D missing in Level 1.");
        Quaternion startRot = mineral.transform.localRotation;
        yield return new WaitForSeconds(0.12f);
        Assert.Greater(Quaternion.Angle(startRot, mineral.transform.localRotation), 0.1f, "Mineral3D should rotate smoothly.");
    }

    [UnityTest]
    public IEnumerator Home_VisualPolish_AttachesUIShineDecorator()
    {
        yield return SceneManager.LoadSceneAsync("Home", LoadSceneMode.Single);
        yield return null;
        yield return null;

        HomeUI home = Object.FindFirstObjectByType<HomeUI>();
        Assert.IsNotNull(home);
        Transform playBtn = home.transform.Find("SafeArea/PlayButton");
        Assert.IsNotNull(playBtn);
        Assert.IsNotNull(playBtn.GetComponent<UIShineDecorator>(), "UIShineDecorator missing on Home PlayButton.");
    }
}

