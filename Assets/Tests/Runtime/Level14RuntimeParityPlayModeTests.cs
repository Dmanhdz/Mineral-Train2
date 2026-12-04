using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public class Level14RuntimeParityPlayModeTests
{
    private const string LevelPath = "Assets/LevelData/Level_14.asset";
    private const string ReferencesPath = "Assets/Scripts/LevelRuntimeReferences.asset";

    private readonly List<GameObject> disabledExistingRoots = new List<GameObject>();
    private GameObject builtRoot;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        foreach (GeneratedLevelMarker marker in
                 Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None))
        {
            if (marker == null || !marker.gameObject.activeSelf) continue;
            disabledExistingRoots.Add(marker.gameObject);
            marker.gameObject.SetActive(false);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.isGameOver = false;
            GameManager.Instance.isLevelComplete = false;
        }

        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        LevelStartCardUI.Hide();
        if (builtRoot != null)
        {
            builtRoot.SetActive(false);
            Object.Destroy(builtRoot);
        }

        yield return null;

        foreach (GameObject root in disabledExistingRoots)
        {
            if (root != null) root.SetActive(true);
        }
        disabledExistingRoots.Clear();
    }

    [UnityTest]
    public IEnumerator FirstCertifiedDecision_MatchesBuiltRuntimeSnapshot()
    {
        LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(LevelPath);
        LevelRuntimeReferences references =
            AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>(ReferencesPath);

        Assert.That(data, Is.Not.Null, $"Missing real Level 14 asset at {LevelPath}.");
        Assert.That(references, Is.Not.Null, $"Missing runtime references at {ReferencesPath}.");
        Assert.That(data.certifiedCoreSolution, Is.Not.Null.And.Not.Empty);
        Assert.That(
            PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator simulator, out List<string> errors),
            Is.True,
            string.Join("\n", errors));

        PureGridDirection firstDecision = data.certifiedCoreSolution[0];
        PureMoveResult pureMove = simulator.TryAdvance(firstDecision);
        Assert.That(pureMove.accepted, Is.True, pureMove.message);

        builtRoot = LevelGridUtility.BuildLevel(
            data,
            references,
            0.03f,
            0.03f,
            0f,
            TerrainMode.Legacy,
            null,
            null,
            references.waterMaterial,
            null,
            null,
            null,
            prefab => Object.Instantiate(prefab));

        Assert.That(builtRoot, Is.Not.Null, "The real BuildLevel pipeline failed for Level 14.");
        builtRoot.name = "Level14RuntimeParity";
        builtRoot.SetActive(true);
        yield return null;
        yield return null;

        TrainController3D train = builtRoot.GetComponentInChildren<TrainController3D>();
        RuntimeLevelGrid runtimeGrid = builtRoot.GetComponent<RuntimeLevelGrid>();
        Assert.That(train, Is.Not.Null);
        Assert.That(runtimeGrid, Is.Not.Null);

        while (SceneLoadingScreen.IsActive)
            yield return null;
        LevelStartCardUI.Hide();

        train.speed = 30f;
        train.SubmitProgrammaticDirection(ToWorldDirection(firstDecision));

        float startDeadline = Time.realtimeSinceStartup + 2f;
        while (!train.IsMoving && Time.realtimeSinceStartup < startDeadline)
            yield return null;
        Assert.That(train.IsMoving, Is.True, "Level 14 runtime train never accepted the first certified decision.");

        float stopDeadline = Time.realtimeSinceStartup + 4f;
        while (train.IsMoving && Time.realtimeSinceStartup < stopDeadline)
            yield return null;
        Assert.That(train.IsMoving, Is.False, "Level 14 runtime train did not reach the matching stop point.");
        yield return null;

        Vector2Int runtimeCell = runtimeGrid.WorldToCell(train.transform.position);
        PureGridDirection runtimeDirection = ToPureDirection(train.CurrentDirection);
        bool runtimeComplete = GameManager.Instance != null && GameManager.Instance.isLevelComplete;
        bool runtimeGameOver = GameManager.Instance != null && GameManager.Instance.isGameOver;

        Assert.That(runtimeCell, Is.EqualTo(new Vector2Int(simulator.HeadCell.x, simulator.HeadCell.z)));
        Assert.That(runtimeDirection, Is.EqualTo(simulator.Direction));
        Assert.That(train.CargoCount, Is.EqualTo(simulator.CargoCount));
        Assert.That(runtimeComplete, Is.EqualTo(simulator.IsComplete));
        Assert.That(runtimeGameOver, Is.EqualTo(simulator.IsGameOver));
    }

    private static Vector3 ToWorldDirection(PureGridDirection direction)
    {
        return LevelGridDirectionRules.RotationToWorldDirection((int)direction * 90);
    }

    private static PureGridDirection ToPureDirection(Vector3 direction)
    {
        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.z))
            return direction.x > 0f ? PureGridDirection.East : PureGridDirection.West;
        return direction.z > 0f ? PureGridDirection.North : PureGridDirection.South;
    }
}
