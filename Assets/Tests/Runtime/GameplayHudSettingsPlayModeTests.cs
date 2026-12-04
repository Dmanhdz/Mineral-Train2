using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TMPro;

public class GameplayHudSettingsPlayModeTests
{
    private readonly string[] settingKeys =
    {
        GameSettingsService.MusicEnabledKey,
        GameSettingsService.SoundEnabledKey,
        GameSettingsService.HapticsEnabledKey,
        GameSettingsService.LanguageIndexKey
    };

    private bool[] hadSetting;
    private int[] settingValues;
    private bool hadHighestUnlockedLevel;
    private int highestUnlockedLevel;
    private bool hadSelectedLevel;
    private int selectedLevel;
    private float originalTimeScale;
    private float originalVolume;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        originalTimeScale = Time.timeScale;
        originalVolume = AudioListener.volume;
        Time.timeScale = 1f;
        SettingsPopupUI.Hide();

        hadHighestUnlockedLevel = PlayerPrefs.HasKey("HighestUnlockedLevel");
        highestUnlockedLevel = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);
        hadSelectedLevel = PlayerPrefs.HasKey("SelectedLevel");
        selectedLevel = PlayerPrefs.GetInt("SelectedLevel", 1);

        hadSetting = new bool[settingKeys.Length];
        settingValues = new int[settingKeys.Length];
        for (int i = 0; i < settingKeys.Length; i++)
        {
            hadSetting[i] = PlayerPrefs.HasKey(settingKeys[i]);
            settingValues[i] = PlayerPrefs.GetInt(settingKeys[i], 0);
            PlayerPrefs.DeleteKey(settingKeys[i]);
        }
        PlayerPrefs.Save();
        GameSettingsService.ApplySoundSetting();

        yield return SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Single);
        yield return null;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        SettingsPopupUI.Hide();
        Time.timeScale = originalTimeScale;
        AudioListener.volume = originalVolume;

        for (int i = 0; i < settingKeys.Length; i++)
        {
            if (hadSetting[i]) PlayerPrefs.SetInt(settingKeys[i], settingValues[i]);
            else PlayerPrefs.DeleteKey(settingKeys[i]);
        }
        if (hadHighestUnlockedLevel) PlayerPrefs.SetInt("HighestUnlockedLevel", highestUnlockedLevel);
        else PlayerPrefs.DeleteKey("HighestUnlockedLevel");
        if (hadSelectedLevel) PlayerPrefs.SetInt("SelectedLevel", selectedLevel);
        else PlayerPrefs.DeleteKey("SelectedLevel");
        PlayerPrefs.Save();
        yield return null;
    }

    [UnityTest]
    public IEnumerator TopHudUsesSnackyDashHierarchyAndKeepsProgressCalculation()
    {
        GameUI ui = GameUI.Instance;
        Assert.IsNotNull(ui);
        Transform topBar = ui.UiRoot.Find("TopBar");
        Assert.IsNotNull(topBar);
        Assert.IsNull(topBar.Find("MenuButton"), "TopBar must not contain a standalone MenuButton.");

        Transform settings = topBar.Find("SettingsBadge");
        Assert.IsNotNull(settings);
        Assert.IsNotNull(settings.GetComponent<Button>());
        Assert.AreEqual(ui.theme.menuButton, settings.GetComponent<Image>().sprite);
        Assert.That(((RectTransform)settings).rect.width, Is.GreaterThanOrEqualTo(82f));
        Assert.That(((RectTransform)settings).rect.height, Is.GreaterThanOrEqualTo(82f));

        Transform progressBackground = topBar.Find("ProgressBarBG");
        Assert.IsNotNull(progressBackground);
        Transform progressTrack = progressBackground.Find("ProgressTrack");
        Assert.IsNull(progressTrack, "ProgressTrack should have been removed.");
        Assert.AreEqual(ui.theme.progressBg, progressBackground.GetComponent<Image>().sprite);
        Assert.AreEqual(ui.theme.progressFill, ui.progressBarFill.sprite);
        Assert.AreEqual(progressBackground, ui.progressBarFill.transform.parent, "Fill must be direct child of ProgressBarBG");
        Assert.AreEqual(progressBackground, ui.progressText.transform.parent, "Text must be direct child of ProgressBarBG");
        Assert.Greater(ui.progressText.transform.GetSiblingIndex(), ui.progressBarFill.transform.GetSiblingIndex());

        ui.UpdateProgress(0, 100);
        Assert.AreEqual(0f, ui.progressBarFill.fillAmount, 0.001f);
        Assert.AreEqual("0%", ui.progressText.text);
        ui.UpdateProgress(25, 100);
        Assert.AreEqual(0.25f, ui.progressBarFill.fillAmount, 0.001f);
        Assert.AreEqual("25%", ui.progressText.text);
        ui.UpdateProgress(1, 2);
        Assert.AreEqual(0.5f, ui.progressBarFill.fillAmount, 0.001f);
        Assert.AreEqual("50%", ui.progressText.text);
        ui.UpdateProgress(100, 100);
        Assert.AreEqual(1f, ui.progressBarFill.fillAmount, 0.001f);
        Assert.AreEqual("100%", ui.progressText.text);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SettingsButtonOpensOneBlockingPopupAndCloseRestoresTimeScale()
    {
        Time.timeScale = 0.65f;
        Button settingsButton = GameUI.Instance.UiRoot.Find("TopBar/SettingsBadge").GetComponent<Button>();
        settingsButton.onClick.Invoke();
        yield return null;

        SettingsPopupUI popup = SettingsPopupUI.Instance;
        Assert.IsNotNull(popup);
        Assert.AreEqual(0f, Time.timeScale);
        Assert.IsTrue(popup.GetComponent<CanvasGroup>().blocksRaycasts);
        Assert.IsTrue(popup.transform.Find("Overlay").GetComponent<Image>().raycastTarget);
        Assert.AreEqual(GameUI.Instance.UiRoot, popup.transform.parent, "Popup must live inside MobileSafeArea.");

        SettingsPopupUI duplicate = SettingsPopupUI.Show(GameUI.Instance.theme);
        Assert.AreSame(popup, duplicate);
        Assert.AreEqual(1, Object.FindObjectsByType<SettingsPopupUI>(FindObjectsSortMode.None).Length);

        Button closeButton = popup.transform.Find("SettingsPanel/CloseButton").GetComponent<Button>();
        closeButton.onClick.Invoke();
        yield return null;
        Assert.IsFalse(SettingsPopupUI.IsVisible);
        Assert.AreEqual(0.65f, Time.timeScale, 0.001f);
    }

    [UnityTest]
    public IEnumerator TogglesPersistAndDoNotResetLevelProgress()
    {
        GameUI ui = GameUI.Instance;
        ui.UpdateProgress(1, 2);

        SettingsPopupUI popup = SettingsPopupUI.Show(ui.theme);
        yield return null;
        Transform content = popup.transform.Find("SettingsPanel/SettingsBody");
        Button music = content.Find("MusicToggleGroup/MusicToggle").GetComponent<Button>();
        Button sound = content.Find("SoundToggleGroup/SoundToggle").GetComponent<Button>();
        Button haptics = content.Find("HapticsToggleGroup/HapticsToggle").GetComponent<Button>();

        music.onClick.Invoke();
        sound.onClick.Invoke();
        haptics.onClick.Invoke();
        Assert.IsFalse(GameSettingsService.MusicEnabled);
        Assert.IsFalse(GameSettingsService.SoundEnabled);
        Assert.IsFalse(GameSettingsService.HapticsEnabled);
        Assert.AreEqual(0, PlayerPrefs.GetInt(GameSettingsService.MusicEnabledKey));
        Assert.AreEqual(0, PlayerPrefs.GetInt(GameSettingsService.SoundEnabledKey));
        Assert.AreEqual(0, PlayerPrefs.GetInt(GameSettingsService.HapticsEnabledKey));
        Assert.AreEqual(0f, AudioListener.volume, 0.001f);

        popup.Close();
        yield return null;
        Assert.AreEqual(0.5f, ui.progressBarFill.fillAmount, 0.001f);
        Assert.AreEqual("50%", ui.progressText.text);

        PlayerPrefs.DeleteKey("HighestUnlockedLevel");
        PlayerPrefs.DeleteKey("SelectedLevel");
        PlayerPrefs.Save();
        Assert.IsFalse(GameSettingsService.MusicEnabled, "Resetting level progress must not clear settings.");
        Assert.IsFalse(GameSettingsService.SoundEnabled);
        Assert.IsFalse(GameSettingsService.HapticsEnabled);

        SettingsPopupUI reopened = SettingsPopupUI.Show(ui.theme);
        yield return null;
        Transform reopenedContent = reopened.transform.Find("SettingsPanel/SettingsBody");
        Assert.AreEqual("OFF", reopenedContent.Find("MusicToggleGroup/MusicToggle/State").GetComponent<TextMeshProUGUI>().text);
        Assert.AreEqual("OFF", reopenedContent.Find("SoundToggleGroup/SoundToggle/State").GetComponent<TextMeshProUGUI>().text);
        Assert.AreEqual("OFF", reopenedContent.Find("HapticsToggleGroup/HapticsToggle/State").GetComponent<TextMeshProUGUI>().text);
        reopened.Close();
    }

    [UnityTest]
    public IEnumerator BackToLevelsRestoresNormalTimeBeforeSceneLoad()
    {
        SettingsPopupUI popup = SettingsPopupUI.Show(GameUI.Instance.theme);
        yield return null;
        Assert.AreEqual(0f, Time.timeScale);

        Button backButton = popup.transform.Find(
            "SettingsPanel/SettingsBody/BackToLevelsButton").GetComponent<Button>();
        backButton.onClick.Invoke();
        Assert.AreEqual(1f, Time.timeScale);
        float deadline = Time.realtimeSinceStartup + 5f;
        while ((SceneManager.GetActiveScene().name != "LevelSelect" || SceneLoadingScreen.IsActive) &&
               Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }
        Assert.AreEqual("LevelSelect", SceneManager.GetActiveScene().name);
    }
}





