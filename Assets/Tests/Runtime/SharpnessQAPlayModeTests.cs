using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using TMPro;
using System.Collections;
using UnityEngine.TestTools;

public class SharpnessQAPlayModeTests
{
    [UnityTest]
    public IEnumerator VerifyScenesArePixelPerfectAndUseTMP()
    {
        string[] scenes = new[] { "LevelSelect", "Gameplay" };
        foreach (string sceneName in scenes)
        {
            SceneManager.LoadScene(sceneName);
            yield return null;
            yield return null;

            // 1. Pixel perfect
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in canvases)
            {
                Assert.IsTrue(c.pixelPerfect, sceneName + " canvas " + c.name + " is not pixel perfect.");
            }

            // 2. No UI.Text
            Text[] legacyTexts = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(0, legacyTexts.Length, sceneName + " still contains legacy UI.Text components!");

            // 3. Gameplay specific
            if (sceneName == "Gameplay")
            {
                GameUI ui = GameUI.Instance;
                Assert.IsNotNull(ui, "GameUI.Instance is null");
                Assert.IsNotNull(ui.levelText, "GameUI.levelText is null");
                Assert.IsNotNull(ui.progressText, "GameUI.progressText is null");

                var topBar = ui.UiRoot.Find("TopBar");
                if (topBar != null)
                {
                    var settingsBadge = topBar.Find("SettingsBadge");
                    if (settingsBadge != null)
                    {
                        var icon = settingsBadge.Find("Icon");
                        Assert.IsNull(icon, "SettingsBadge still contains legacy Icon overlay!");
                    }
                }
                

            }

            // 4. All TMP text have correct font
            TextMeshProUGUI[] tmpros = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            GameplayUITheme theme = null;
            if (sceneName == "Gameplay" && GameUI.Instance != null) theme = GameUI.Instance.theme;
            
            // Try to find theme if not GameUI
            if (theme == null)
            {
                var lvlSelect = Object.FindFirstObjectByType<LevelSelectMapUI>(FindObjectsInactive.Include);
                if (lvlSelect != null) theme = lvlSelect.theme;
            }

            Assert.IsNotNull(theme, "Could not find theme in scene " + sceneName);
            Assert.IsNotNull(theme.uiFont, "Theme uiFont is null!");

            foreach (var tmp in tmpros)
            {
                Assert.IsNotNull(tmp.font, tmp.name + " has null font!");
                string textName = tmp.name;
                bool isDisplay = textName == "LevelText" || textName == "CountText" ||
                    textName == "Label" || textName == "Title";
                var expectedFont = isDisplay && theme.displayFont != null ? theme.displayFont : theme.uiFont;
                LevelSelectMapUI map = tmp.GetComponentInParent<LevelSelectMapUI>();
                if (map != null)
                {
                    bool usesNodeFont = textName == "LevelText" || textName == "Title" || textName == "Text";
                    expectedFont = usesNodeFont && map.mapConfig != null && map.mapConfig.nodeFont != null
                        ? map.mapConfig.nodeFont
                        : (textName == "Title" || textName == "Text") && theme.displayFont != null
                            ? theme.displayFont : theme.uiFont;
                }
                Assert.AreEqual(expectedFont, tmp.font, tmp.name + " is not using its theme font!");
            }
        }
    }
}
