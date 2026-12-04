using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.IO;

public class SharpnessSerializationEditModeTests
{
    [Test]
    public void SceneSerialization_IsCleanAndCorrect()
    {
        string currentScene = EditorSceneManager.GetActiveScene().path;
        
        try
        {
            // Verify Migration Scripts are deleted
            string[] deletedScripts = new[] {
                "Assets/Editor/FindTMPro.cs",
                "Assets/Editor/FixUIFonts.cs",
                "Assets/Editor/HardcodeGameUIPrefab.cs",
                "Assets/Editor/HardcodeGameUIScene.cs",
                "Assets/Editor/ImportTMPPackage.cs",
                "Assets/Editor/TMPMigrator.cs",
                "Assets/Editor/UltimateFix.cs"
            };
            foreach (var script in deletedScripts)
            {
                Assert.IsFalse(File.Exists(script), $"Migration script {script} was not deleted!");
                Assert.IsFalse(File.Exists(script + ".meta"), $"Meta file {script}.meta was not deleted!");
            }

            // Verify no legacy runtime font or Resources.Load
            string[] scriptPaths = Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories);
            foreach (var path in scriptPaths)
            {
                string content = File.ReadAllText(path);
                Assert.IsFalse(content.Contains("LegacyRuntime.ttf"), $"Found LegacyRuntime.ttf in {path}");
                Assert.IsFalse(content.Contains("Resources.Load<TMP_FontAsset>"), $"Found Resources.Load<TMP_FontAsset> in {path}");
            }
            
            string[] editorScriptPaths = Directory.GetFiles("Assets/Editor", "*.cs", SearchOption.AllDirectories);
            foreach (var path in editorScriptPaths)
            {
                if (path.Contains("SharpnessSerializationEditModeTests")) continue;
                string content = File.ReadAllText(path);
                Assert.IsFalse(content.Contains("LegacyRuntime.ttf"), $"Found LegacyRuntime.ttf in {path}");
            }

            // Check Gameplay scene
            Scene gameplay = EditorSceneManager.OpenScene("Assets/Scenes/Gameplay.unity", OpenSceneMode.Single);
            GameUI ui = Object.FindFirstObjectByType<GameUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(ui, "GameUI is null in Gameplay scene.");
            
            Assert.IsNotNull(ui.levelText, "GameUI.levelText is null!");
            Assert.IsNotNull(ui.progressText, "GameUI.progressText is null!");
            
            Assert.IsNotNull(ui.theme, "GameUI.theme is null!");
            Assert.IsNotNull(ui.theme.uiFont, "GameplayUITheme.uiFont is null!");

            Assert.AreEqual(ui.theme.displayFont != null ? ui.theme.displayFont : ui.theme.uiFont,
                ui.levelText.font, "levelText is not using the theme display font!");
            Assert.AreEqual(ui.theme.uiFont, ui.progressText.font, "progressText is not using theme.uiFont!");

            Text[] legacyTexts = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(0, legacyTexts.Length, "Gameplay scene still has UnityEngine.UI.Text");

            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in canvases)
            {
                Assert.IsTrue(c.pixelPerfect, $"Canvas {c.name} is not Pixel Perfect in Gameplay!");
            }

            // Check LevelSelect scene
            Scene levelSelect = EditorSceneManager.OpenScene("Assets/Scenes/LevelSelect.unity", OpenSceneMode.Single);
            
            legacyTexts = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(0, legacyTexts.Length, "LevelSelect scene still has UnityEngine.UI.Text");

            canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in canvases)
            {
                Assert.IsTrue(c.pixelPerfect, $"Canvas {c.name} is not Pixel Perfect in LevelSelect!");
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(currentScene))
            {
                EditorSceneManager.OpenScene(currentScene, OpenSceneMode.Single);
            }
        }
    }
}
