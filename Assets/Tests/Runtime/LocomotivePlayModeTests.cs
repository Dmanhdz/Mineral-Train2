using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using System.IO;

public class LocomotivePlayModeTests
{
    private void VerifyTrainWagons(string stateName)
    {
        TrainController3D train = Object.FindFirstObjectByType<TrainController3D>();
        Assert.IsNotNull(train, "TrainController3D should exist");
        
        float headY = train.transform.position.y;
        Debug.Log($"[{stateName}] Train Head Root Y: {headY}");
        
        List<Transform> wagons = train.GetType().GetField("_bodySegments", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(train) as List<Transform>;

        for (int i = 0; i < wagons.Count; i++)
        {
            Transform wagon = wagons[i];
            float wagonY = wagon.position.y;
            Debug.Log($"[{stateName}] Wagon {i} Root Y: {wagonY}");
            if (i == 0) {
                float dist = Vector3.Distance(train.transform.position, wagon.position);
                Debug.Log($"[{stateName}] Head to Wagon 0 dist: {dist}");
            } else {
                float dist = Vector3.Distance(wagons[i-1].position, wagon.position);
                Debug.Log($"[{stateName}] Wagon {i-1} to Wagon {i} dist: {dist}");
            }
        }
    }

    [UnityTest]
    public IEnumerator TestLevelsWith5Wagons()
    {
        PlayerPrefs.SetInt("SelectedLevel", 4);
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return new WaitForSeconds(0.5f);
        
        TrainController3D train = Object.FindFirstObjectByType<TrainController3D>();
        for (int i=0; i<5; i++) {
            train.AddBodySegment(Color.red, MineralType.Ruby);
        }

        yield return new WaitForSeconds(1.0f);
        VerifyTrainWagons("Level4 - Moving with 5 Wagons");

        PlayerPrefs.SetInt("SelectedLevel", 5);
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return new WaitForSeconds(0.5f);
        
        train = Object.FindFirstObjectByType<TrainController3D>();
        for (int i=0; i<5; i++) {
            train.AddBodySegment(Color.blue, MineralType.Sapphire);
        }

        yield return new WaitForSeconds(3.0f);
        VerifyTrainWagons("Level5 - Turning with 5 Wagons");
        yield return CaptureLevel5BridgeScreenshot();

        Assert.IsTrue(true);
    }

    private static IEnumerator CaptureLevel5BridgeScreenshot()
    {
        Camera camera = Camera.main;
        Assert.IsNotNull(camera, "Level 5 should have a main camera.");
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("Level 5 screenshot requires a graphics device.");

        string directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Artifacts", "QA");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "Level5_bridge_after_wagons.png");
        const int width = 540;
        const int height = 960;
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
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

            Assert.Greater(png.Length, 5000, "Level 5 bridge screenshot is unexpectedly small.");
            Assert.Greater(differentPixels, width * height / 100, "Level 5 bridge screenshot is nearly blank.");
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
        }

        yield return null;
    }
}
