using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class LevelSelectionFlowEditModeTests
{
    private readonly List<Object> cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = cleanup.Count - 1; i >= 0; i--)
        {
            if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
        }
        cleanup.Clear();
    }

    [Test]
    public void ReadyLevelsAreSortedAndDraftLevelsAreSkipped()
    {
        LevelCatalog catalog = ScriptableObject.CreateInstance<LevelCatalog>();
        cleanup.Add(catalog);
        LevelData level3 = CreateLevel(3, LevelStatus.Ready);
        LevelData level2 = CreateLevel(2, LevelStatus.Draft);
        LevelData level1 = CreateLevel(1, LevelStatus.Ready);
        catalog.levels = new List<LevelData> { level3, null, level2, level1 };

        List<LevelData> ready = LevelSelectMapUI.GetReadyLevels(catalog);

        Assert.That(ready, Has.Count.EqualTo(2));
        Assert.That(ready[0].levelNumber, Is.EqualTo(1));
        Assert.That(ready[1].levelNumber, Is.EqualTo(3));
    }

    [Test]
    public void ZigzagStartsAtBottomCenterThenAlternates()
    {
        Assert.That(LevelSelectMapUI.GetNodePosition(0), Is.EqualTo(new Vector2(0f, 220f)));
        Assert.That(LevelSelectMapUI.GetNodePosition(1), Is.EqualTo(new Vector2(200f, 520f)));
        Assert.That(LevelSelectMapUI.GetNodePosition(2), Is.EqualTo(new Vector2(-200f, 820f)));
        Assert.That(LevelSelectMapUI.GetNodePosition(3), Is.EqualTo(new Vector2(200f, 1120f)));
    }

    [Test]
    public void VictoryNextButtonRequiresImmediateReadyLevel()
    {
        LevelCatalog catalog = ScriptableObject.CreateInstance<LevelCatalog>();
        cleanup.Add(catalog);
        LevelData level1 = CreateLevel(1, LevelStatus.Ready);
        LevelData level2 = CreateLevel(2, LevelStatus.Draft);
        catalog.levels = new List<LevelData> { level1, level2 };

        Assert.That(VictoryPopupUI.HasNextReadyLevel(catalog, 1), Is.False);
        level2.status = LevelStatus.Ready;
        level2.certifiedCoreSolution = new List<PureGridDirection> { PureGridDirection.North };
        level2.certifiedRulesVersion = LevelGameplayFingerprint.CurrentRulesVersion;
        level2.certifiedGameplayFingerprint = LevelGameplayFingerprint.Compute(level2);
        Assert.That(VictoryPopupUI.HasNextReadyLevel(catalog, 1), Is.True);
    }

    [Test]
    public void LevelSelectSceneContainsConfiguredCanvasAndEventSystem()
    {
        Scene scene = EditorSceneManager.OpenScene(
            "Assets/Scenes/LevelSelect.unity",
            OpenSceneMode.Additive);
        try
        {
            LevelSelectMapUI map = FindInScene<LevelSelectMapUI>(scene);
            EventSystem eventSystem = FindInScene<EventSystem>(scene);

            Assert.That(map, Is.Not.Null);
            Assert.That(map.catalog, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(map.catalog), Is.EqualTo("Assets/Scripts/LevelCatalog.asset"));
            Assert.That(map.GetComponent<Canvas>(), Is.Not.Null);
            Assert.That(map.GetComponent<GraphicRaycaster>(), Is.Not.Null);
            CanvasScaler scaler = map.GetComponent<CanvasScaler>();
            Assert.That(scaler, Is.Not.Null);
            Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1080f, 1920f)));
            Assert.That(eventSystem, Is.Not.Null);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

            private LevelData CreateLevel(int number, LevelStatus status)
    {
        LevelData level = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(level);
        level.levelNumber = number;
        level.status = status;
        
        // Give it valid minimum data so fingerprint doesn't crash
        level.gridWidth = 13;
        level.gridLength = 21;
        string[] rows = new string[21];
        for (int i = 0; i < 21; i++) rows[i] = "1111111111111";
        level.mazeDataString = string.Join("\n", rows);
        level.boatQueues = new BoatQueueConfig[0];
        level.fixedWaves = new MineralWavePlacement[] { new MineralWavePlacement { placements = new FixedMineralPlacement[0] } };
        level.bridges = new BridgeConfig[0];
        level.gates = new GateConfig[0];
        level.teleports = new TeleportConfig[0];
        
        
        if (status == LevelStatus.Ready)
        {
            level.certifiedCoreSolution = new List<PureGridDirection> { PureGridDirection.North };
            level.certifiedRulesVersion = LevelGameplayFingerprint.CurrentRulesVersion;
            level.certifiedGameplayFingerprint = LevelGameplayFingerprint.Compute(level);
        }
        return level;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T result = root.GetComponentInChildren<T>(true);
            if (result != null) return result;
        }
        return null;
    }
}


