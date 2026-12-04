using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections.Generic;

public class LevelSelectModularPreviewTests
{
    [UnityTest]
    public IEnumerator VerifyModularSpacingAndCapture()
    {
        LogAssert.ignoreFailingMessages = false;
        yield return SceneManager.LoadSceneAsync("LevelSelect_ModularPreview");
        yield return null;
        
        LevelSelectMapUI mapUI = Object.FindAnyObjectByType<LevelSelectMapUI>();
        Assert.IsNotNull(mapUI, "MapUI not found");
        
        List<LevelData> readyLevels = LevelSelectMapUI.GetReadyLevels(mapUI.catalog);
        RectTransform content = mapUI.GetComponentInChildren<ScrollRect>().content;
        
        // 1. Spacing check
        List<Vector2> nodePositions = new List<Vector2>();
        for (int i = 0; i < 15; i++)
        {
            Transform node = content.Find($"Node_{readyLevels[i].levelNumber}");
            Assert.IsNotNull(node, $"Node {i+1} not found");
            nodePositions.Add(node.GetComponent<RectTransform>().anchoredPosition);
        }
        
        for (int i = 1; i < 15; i++)
        {
            float dist = Vector2.Distance(nodePositions[i], nodePositions[i-1]);
            // Wait! Vertical distance vs Straight distance. The prompt said "cách nhau ðúng 240 px". 
            // In the config, I used globalY = 120 + (n-1)*240. So the Y distance is exactly 240.
            // But distance could be more if X is different. The prompt might mean Y distance or straight line distance.
            // Let's assert Y distance is 240.
            float yDist = Mathf.Abs(nodePositions[i].y - nodePositions[i-1].y);
            Assert.IsTrue(Mathf.Abs(yDist - 240f) <= 1f, $"Y Distance between {i} and {i+1} is {yDist} (Expected 240)");
        }
        
        // 2. Capture Area 7-10
        Canvas canvas = mapUI.GetComponentInParent<Canvas>();
        Camera cam = new GameObject("RenderCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Color;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 1 << canvas.gameObject.layer;
        
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        
        RenderTexture rtFull = new RenderTexture(1080, 1920, 24);
        cam.targetTexture = rtFull;
        
        ScrollRect scrollRect = mapUI.GetComponentInChildren<ScrollRect>();
        // Scroll so Y=1920 is exactly in the middle. Viewport is 1920, content is 3840.
        // Mid of viewport at seam = content.anchoredPosition.y = 1920 - 1920/2 = 960.
        // normalizedPos = 960 / (3840 - 1920) = 0.5f.
        scrollRect.verticalNormalizedPosition = 0.5f; 
        yield return null; 
        
        cam.Render();
        Texture2D texSeam = new Texture2D(1080, 1920, TextureFormat.RGB24, false);
        RenderTexture.active = rtFull;
        texSeam.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0);
        texSeam.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes("Assets/Preview_Seam_7_10.png", texSeam.EncodeToPNG());
        
        Assert.IsTrue(File.Exists("Assets/Preview_Seam_7_10.png"));
    }
}
