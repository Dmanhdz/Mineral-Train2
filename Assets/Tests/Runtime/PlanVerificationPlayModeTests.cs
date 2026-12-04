using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public class PlanVerificationPlayModeTests
{
    private const string ReferencesPath = "Assets/Scripts/LevelRuntimeReferences.asset";
    private readonly List<GameObject> _disabledExistingRoots = new List<GameObject>();
    private GameObject _builtRoot;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        foreach (GeneratedLevelMarker marker in
                 Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsSortMode.None))
        {
            if (marker == null || !marker.gameObject.activeSelf) continue;
            _disabledExistingRoots.Add(marker.gameObject);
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
        if (_builtRoot != null)
        {
            _builtRoot.SetActive(false);
            Object.Destroy(_builtRoot);
        }

        yield return null;

        foreach (GameObject root in _disabledExistingRoots)
        {
            if (root != null) root.SetActive(true);
        }
        _disabledExistingRoots.Clear();
    }

    [UnityTest]
    public IEnumerator Level01_StartCommand_Left_AcceptedAndMovesIntoCorridor()
    {
        yield return VerifyStartCommand("Assets/LevelData/Level_01.asset", Vector3.left);
    }

    [UnityTest]
    public IEnumerator Level01_StartCommand_Right_AcceptedAndMovesIntoCorridor()
    {
        yield return VerifyStartCommand("Assets/LevelData/Level_01.asset", Vector3.right);
    }

    [UnityTest]
    public IEnumerator Level06_StartCommand_Left_AcceptedAndMovesIntoCorridor()
    {
        yield return VerifyStartCommand("Assets/LevelData/Level_06.asset", Vector3.left);
    }

    [UnityTest]
    public IEnumerator Level06_StartCommand_Right_AcceptedAndMovesIntoCorridor()
    {
        yield return VerifyStartCommand("Assets/LevelData/Level_06.asset", Vector3.right);
    }

    private IEnumerator VerifyStartCommand(string levelPath, Vector3 commandDir)
    {
        LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(levelPath);
        LevelRuntimeReferences references = AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>(ReferencesPath);

        Assert.That(data, Is.Not.Null, $"Missing level asset: {levelPath}");
        Assert.That(references, Is.Not.Null, $"Missing runtime references: {ReferencesPath}");

        _builtRoot = LevelGridUtility.BuildLevel(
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

        Assert.That(_builtRoot, Is.Not.Null, $"BuildLevel failed for {levelPath}");
        _builtRoot.name = "PlanStartVerificationRoot";
        _builtRoot.SetActive(true);

        // Allow Start() to initialize TrainController3D
        yield return null;
        yield return null;

        TrainController3D train = _builtRoot.GetComponentInChildren<TrainController3D>();
        RuntimeLevelGrid runtimeGrid = _builtRoot.GetComponent<RuntimeLevelGrid>();
        Assert.That(train, Is.Not.Null);
        Assert.That(runtimeGrid, Is.Not.Null);
        Assert.That(train.currentOutcome, Is.EqualTo(TrainSimulationOutcome.WaitingForDirection),
            $"Unexpected outcome immediately after Start on {levelPath}: {train.currentOutcome}");

        Vector3 startPos = train.transform.position;
        CommandReceipt receipt = train.SubmitTestCommand(commandDir);
        Assert.That(receipt.status, Is.EqualTo(CommandReceiptStatus.Consumed_AtWaypoint),
            $"Expected Consumed_AtWaypoint on {levelPath} with {commandDir}, got {receipt.status} ({receipt.reason})");

        // Simulate 1.0s of runtime Update() frames
        float elapsed = 0f;
        while (elapsed < 1.0f)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        float movedDistance = Vector3.Distance(
            new Vector3(startPos.x, 0f, startPos.z),
            new Vector3(train.transform.position.x, 0f, train.transform.position.z));

        Assert.That(movedDistance, Is.GreaterThan(0.95f),
            $"{levelPath} train failed to advance into corridor after {commandDir}.");
        Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.SetupFailed));
        Assert.That(train.currentOutcome, Is.Not.EqualTo(TrainSimulationOutcome.GeometryBlocked));
    }
}
