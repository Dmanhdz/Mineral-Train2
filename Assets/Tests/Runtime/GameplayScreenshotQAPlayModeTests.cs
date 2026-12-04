using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

public class GameplayScreenshotQAPlayModeTests
{
    private GameObject testControllerObject;
    private Canvas screenshotCanvas;
    private RenderMode previousCanvasRenderMode;
    private Camera previousCanvasCamera;
    private float previousCanvasPlaneDistance;

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (screenshotCanvas != null)
        {
            screenshotCanvas.renderMode = previousCanvasRenderMode;
            screenshotCanvas.worldCamera = previousCanvasCamera;
            screenshotCanvas.planeDistance = previousCanvasPlaneDistance;
        }

        LevelStartCardUI.Hide();
        SettingsPopupUI.Hide();
        GameUI ui = GameUI.Instance;
        if (ui != null)
        {
            UndoBoostController undo = Object.FindAnyObjectByType<UndoBoostController>();
            if (undo != null) ui.HideUndoConfirmation(undo);
        }

        if (testControllerObject != null)
            Object.Destroy(testControllerObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator MainCamera_SettingsAndUndoModal_RenderDistinctQAStates()
    {
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        GameUI ui = GameUI.Instance;
        Assert.IsNotNull(ui, "Gameplay scene did not create GameUI.");
        Camera camera = Camera.main;
        Assert.IsNotNull(camera, "Gameplay scene did not create a main camera.");
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Screenshot QA requires a graphics device and is skipped in -nographics runs.");

        LevelStartCardUI.Hide();
        yield return null;

        Canvas canvas = ui.GetComponentInParent<Canvas>();
        Assert.IsNotNull(canvas, "Gameplay scene did not create a UI canvas.");
        screenshotCanvas = canvas;
        previousCanvasRenderMode = canvas.renderMode;
        previousCanvasCamera = canvas.worldCamera;
        previousCanvasPlaneDistance = canvas.planeDistance;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = Mathf.Max(camera.nearClipPlane + 0.5f, 1f);

        string baselinePath = GetArtifactPath("Gameplay_screenshot_baseline.png");
        string cameraPath = GetArtifactPath("Gameplay_main_camera.png");
        string settingsPath = GetArtifactPath("Gameplay_settings_popup.png");
        string undoPath = GetArtifactPath("Gameplay_undo_modal.png");
        DeleteArtifacts(baselinePath, cameraPath, settingsPath, undoPath);


        yield return CaptureCameraScreenshot(camera, cameraPath);
        AssertScreenshotIsVisible(cameraPath);


        yield return CaptureCameraScreenshot(camera, baselinePath);
        AssertScreenshotIsVisible(baselinePath);

        SettingsPopupUI.Show(ui.theme);
        yield return null;

        yield return CaptureCameraScreenshot(camera, settingsPath);
        AssertScreenshotIsVisible(settingsPath);
        AssertScreenshotsDiffer(baselinePath, settingsPath, "Settings popup did not change the Game View.");
        SettingsPopupUI.Hide();
        yield return null;

        UndoBoostController undoController = Object.FindAnyObjectByType<UndoBoostController>();
        if (undoController == null)
        {
            testControllerObject = new GameObject("GameplayScreenshotUndoController");
            undoController = testControllerObject.AddComponent<UndoBoostController>();
        }

        ui.ShowUndoConfirmation(undoController);
        yield return null;

        yield return CaptureCameraScreenshot(camera, undoPath);
        AssertScreenshotIsVisible(undoPath);
        AssertScreenshotsDiffer(baselinePath, undoPath, "Undo confirmation did not change the Game View.");
        ui.HideUndoConfirmation(undoController);
    }


    private static IEnumerator CaptureCameraScreenshot(Camera camera, string path)
    {
        // WaitForEndOfFrame never resumes in Editor batch mode. The fixture's
        // canvas uses this camera, so an explicit render captures the same UI.
        yield return null;
        Canvas.ForceUpdateCanvases();
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        RenderTexture target = RenderTexture.GetTemporary(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height), 24);
        Texture2D image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
        }
    }

    private static void AssertScreenshotIsVisible(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Assert.That(bytes.Length, Is.GreaterThan(5000), "Screenshot is unexpectedly small: " + path);

        Texture2D image = new Texture2D(2, 2, TextureFormat.RGB24, false);
        try
        {
            Assert.IsTrue(image.LoadImage(bytes), "Screenshot is not a readable PNG: " + path);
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

            Assert.That(differentPixels, Is.GreaterThan(pixels.Length / 100),
                "Screenshot is nearly blank: " + path);
        }
        finally
        {
            Object.DestroyImmediate(image);
        }
    }

    private static void AssertScreenshotsDiffer(string firstPath, string secondPath, string message)
    {
        Texture2D first = LoadScreenshot(firstPath);
        Texture2D second = LoadScreenshot(secondPath);
        try
        {
            Assert.AreEqual(first.width, second.width, message);
            Assert.AreEqual(first.height, second.height, message);

            Color32[] firstPixels = first.GetPixels32();
            Color32[] secondPixels = second.GetPixels32();
            int differentPixels = 0;
            for (int i = 0; i < firstPixels.Length; i++)
            {
                if (Mathf.Abs(firstPixels[i].r - secondPixels[i].r) +
                    Mathf.Abs(firstPixels[i].g - secondPixels[i].g) +
                    Mathf.Abs(firstPixels[i].b - secondPixels[i].b) > 18)
                    differentPixels++;
            }

            Assert.That(differentPixels, Is.GreaterThan(firstPixels.Length / 100), message);
        }
        finally
        {
            Object.DestroyImmediate(first);
            Object.DestroyImmediate(second);
        }
    }

    private static Texture2D LoadScreenshot(string path)
    {
        Texture2D image = new Texture2D(2, 2, TextureFormat.RGB24, false);
        Assert.IsTrue(image.LoadImage(File.ReadAllBytes(path)), "Could not load screenshot: " + path);
        return image;
    }

    private static string GetArtifactPath(string fileName)
    {
        string directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Artifacts", "QA");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, fileName);
    }

    private static void DeleteArtifacts(params string[] paths)
    {
        foreach (string path in paths)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}

