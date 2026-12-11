using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class Level14VisualQAPlayModeTests
{
    private const int LevelNumber = 14;
    private const int DecisionsToExercise = 3;

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        GameplayTutorialUI.SuppressTutorialInTests = false;
        GameplayTutorialUI.DismissObstacleIntro();
        LevelStartCardUI.Hide();
        SettingsPopupUI.Hide();
        VictoryPopupUI.Hide();
        GameOverPopupUI.Hide();
        yield return null;
    }

    [UnityTest]
    public IEnumerator CertifiedTurnsStayAlignedAndCaptureGameView()
    {
        GameplayTutorialUI.SuppressTutorialInTests = true;
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        float loaderDeadline = Time.realtimeSinceStartup + 5f;
        while (LevelLoader.Instance == null && Time.realtimeSinceStartup < loaderDeadline)
            yield return null;
        Assert.That(LevelLoader.Instance, Is.Not.Null, "Gameplay scene did not create LevelLoader.");

        LevelData data = LevelLoader.Instance.catalog.GetLevel(LevelNumber);
        Assert.That(data, Is.Not.Null);
        Assert.That(data.IsCertifiedReady, Is.True, "Level 14 certification is stale.");
        Assert.That(data.certifiedCoreSolution, Has.Count.GreaterThanOrEqualTo(DecisionsToExercise));
        Assert.That(
            PureGameplaySimulator.TryCreate(data, out PureGameplaySimulator simulator, out List<string> errors),
            Is.True,
            string.Join("\n", errors));

        LevelLoader.Instance.LoadLevel(LevelNumber);
        float buildDeadline = Time.realtimeSinceStartup + 5f;
        while ((LevelLoader.Instance.currentLevelId != LevelNumber ||
                GameObject.Find("GeneratedLevel") == null) &&
               Time.realtimeSinceStartup < buildDeadline)
        {
            yield return null;
        }

        Assert.That(LevelLoader.Instance.currentLevelId, Is.EqualTo(LevelNumber));
        GameObject levelRoot = GameObject.Find("GeneratedLevel");
        Assert.That(levelRoot, Is.Not.Null, "Level 14 did not build through LevelGenerator.");

        TrainController3D train = levelRoot.GetComponentInChildren<TrainController3D>();
        RuntimeLevelGrid runtimeGrid = levelRoot.GetComponent<RuntimeLevelGrid>();
        Assert.That(train, Is.Not.Null);
        Assert.That(runtimeGrid, Is.Not.Null);
        Assert.That(Camera.main, Is.Not.Null);

        while (SceneLoadingScreen.IsActive)
            yield return null;
        LevelStartCardUI.Hide();
        GameplayTutorialUI.DismissObstacleIntro();
        yield return null;

        train.speed = 30f;

        for (int i = 0; i < DecisionsToExercise; i++)
        {
            PureGridDirection decision = data.certifiedCoreSolution[i];
            PureMoveResult pureMove = simulator.TryAdvance(decision);
            Assert.That(pureMove.accepted, Is.True, $"Pure decision {i} failed: {pureMove.message}");

            train.SubmitProgrammaticDirection(ToWorldDirection(decision));
            float startDeadline = Time.realtimeSinceStartup + 2f;
            while (!train.IsMoving && Time.realtimeSinceStartup < startDeadline)
                yield return null;
            Assert.That(train.IsMoving, Is.True, $"Runtime decision {i} never started.");

            float stopDeadline = Time.realtimeSinceStartup + 5f;
            while (train.IsMoving && Time.realtimeSinceStartup < stopDeadline)
                yield return null;
            Assert.That(train.IsMoving, Is.False, $"Runtime decision {i} never reached a stop point.");

            float settleDeadline = Time.realtimeSinceStartup + 10f;
            while (train.IsUnloading && Time.realtimeSinceStartup < settleDeadline)
                yield return null;
            Assert.That(train.IsUnloading, Is.False, $"Runtime decision {i} never finished Station unloading.");
            yield return null;

            Vector2Int runtimeCell = runtimeGrid.WorldToCell(train.transform.position);
            Assert.That(
                runtimeCell,
                Is.EqualTo(new Vector2Int(simulator.HeadCell.x, simulator.HeadCell.z)),
                $"Cell mismatch after certified decision {i}.");
            Assert.That(ToPureDirection(train.CurrentDirection), Is.EqualTo(simulator.Direction));
            Assert.That(train.CargoCount, Is.EqualTo(simulator.CargoCount));
            Assert.That(GameManager.Instance.isGameOver, Is.EqualTo(simulator.IsGameOver));
            Assert.That(GameManager.Instance.isLevelComplete, Is.EqualTo(simulator.IsComplete));
        }

        yield return CaptureScreenshot("Level14_after_three_turns.png");
    }

    private static IEnumerator CaptureScreenshot(string fileName)
    {
        string directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Artifacts", "QA");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, fileName);
        if (File.Exists(path)) File.Delete(path);

        Camera camera = Camera.main;
        Assert.That(camera, Is.Not.Null, "Cannot capture Game View without a main camera.");
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            yield break;

        const int width = 540;
        const int height = 960;
        RenderTexture renderTexture = RenderTexture.GetTemporary(
            width,
            height,
            24,
            RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Default);
        Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        try
        {
            camera.targetTexture = renderTexture;
            camera.Render();
            RenderTexture.active = renderTexture;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply(false, false);
            byte[] png = image.EncodeToPNG();
            File.WriteAllBytes(path, png);

            Color32[] pixels = image.GetPixels32();
            Color32 first = pixels[0];
            int differentPixels = 0;
            for (int i = 1; i < pixels.Length; i++)
            {
                Color32 pixel = pixels[i];
                if (Mathf.Abs(pixel.r - first.r) +
                    Mathf.Abs(pixel.g - first.g) +
                    Mathf.Abs(pixel.b - first.b) > 12)
                    differentPixels++;
            }

            Assert.That(png.Length, Is.GreaterThan(5000), $"Screenshot is unexpectedly small: {path}");
            Assert.That(differentPixels, Is.GreaterThan(width * height / 100),
                $"Rendered Game View is nearly blank: {path}");
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(renderTexture);
            Object.DestroyImmediate(image);
        }

        yield return null;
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
