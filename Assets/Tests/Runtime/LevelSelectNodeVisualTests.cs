using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections.Generic;

public class LevelSelectNodeVisualTests
{
    [UnityTest]
    public IEnumerator TestHighestUnlockedLevelsAndCapture()
    {
        LogAssert.ignoreFailingMessages = false;
        
        int[] testLevels = { 1, 8, 9, 15 };
        
        foreach (int h in testLevels)
        {
            PlayerPrefs.SetInt("HighestUnlockedLevel", h);
            PlayerPrefs.Save();
            
            yield return SceneManager.LoadSceneAsync("LevelSelect_ModularPreview");
            yield return null;
            
            LevelSelectMapUI mapUI = Object.FindAnyObjectByType<LevelSelectMapUI>();
            Assert.IsNotNull(mapUI, "MapUI not found");
            
            RectTransform content = mapUI.GetComponentInChildren<ScrollRect>().content;
            
            // Basic asserts
            for (int i = 1; i <= 15; i++)
            {
                Transform node = content.Find($"Node_{i}");
                Assert.IsNotNull(node, $"Node {i} not found");
                
                Button btn = node.GetComponent<Button>();
                bool expectedUnlocked = i <= h;
                Assert.AreEqual(expectedUnlocked, btn.interactable, $"Node {i} interactable mismatch for Highest={h}");
                
                Transform lockIcon = node.Find("LockIcon");
                Transform checkmark = node.Find("Checkmark");
                Transform glow = node.Find("HighlightGlow");
                LevelNodePulse pulse = node.GetComponent<LevelNodePulse>();
                
                if (i < h) {
                    Assert.IsNotNull(checkmark, $"Node {i} should have checkmark");
                    Assert.IsNull(lockIcon, $"Node {i} should not be locked");
                    Assert.IsNull(pulse, $"Node {i} should not pulse");
                } else if (i == h) {
                    Assert.IsNull(checkmark, $"Node {i} should not have checkmark yet");
                    Assert.IsNull(lockIcon, $"Node {i} should not be locked");
                    Assert.IsNotNull(glow, $"Node {i} should have glow");
                    Assert.IsNotNull(pulse, $"Node {i} should pulse");
                } else {
                    Assert.IsNull(checkmark, $"Node {i} should not have checkmark");
                    Assert.IsNotNull(lockIcon, $"Node {i} should be locked");
                    Assert.IsNull(pulse, $"Node {i} should not pulse");
                }
            }
            
            // Capture
            Canvas canvas = mapUI.GetComponentInParent<Canvas>();
            Camera cam = new GameObject("RenderCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Color;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << canvas.gameObject.layer;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            
            RenderTexture rtFull = new RenderTexture(1080, 1920, 24);
            RenderTexture rtSmall = new RenderTexture(540, 960, 24);
            cam.targetTexture = rtFull;
            
            ScrollRect scrollRect = mapUI.GetComponentInChildren<ScrollRect>();
            // Scroll to center the current level node
            Transform current = content.Find($"Node_{h}");
            float targetY = current.GetComponent<RectTransform>().anchoredPosition.y;
            // Mid of viewport is targetY. So content anchoredPosition y = targetY - 1920/2.
            float yPos = targetY - 960f;
            float maxScroll = content.rect.height - 1920f;
            scrollRect.verticalNormalizedPosition = Mathf.Clamp01(yPos / maxScroll);
            yield return null; 
            
            cam.Render();
            Texture2D texOut = new Texture2D(1080, 1920, TextureFormat.RGB24, false);
            RenderTexture.active = rtFull;
            texOut.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0);
            texOut.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes($"Assets/Preview_Level_{h}.png", texOut.EncodeToPNG());
            
            Object.Destroy(cam.gameObject);
        }
    }
}

