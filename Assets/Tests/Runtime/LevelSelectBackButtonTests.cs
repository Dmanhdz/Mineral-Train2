using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;
using System.Collections;
using System.IO;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class LevelSelectBackButtonTests
{
    private IEnumerator TestButton(Transform btnObj, string name)
    {
        Assert.IsNotNull(btnObj, name + " not found");
        UIButtonPressScale pressScale = btnObj.GetComponent<UIButtonPressScale>();
        Assert.IsNotNull(pressScale, name + " UIButtonPressScale missing");

        Vector3 origScale = btnObj.localScale;
        PointerEventData pData = new PointerEventData(EventSystem.current);
        
        pressScale.OnPointerDown(pData);
        yield return new WaitForSecondsRealtime(0.15f);
        Assert.Less(btnObj.localScale.x, origScale.x, name + " did not scale down on PointerDown");
        
        pressScale.OnPointerUp(pData);
        yield return new WaitForSecondsRealtime(0.15f);
        Assert.GreaterOrEqual(btnObj.localScale.x, origScale.x * 0.99f, name + " did not scale back up");
    }

    private void CaptureScreen(Camera cam, string path, int width, int height)
    {
        RenderTexture rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;
        cam.Render();
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        rt.Release();
    }

    [UnityTest]
    public IEnumerator TestBackButtonVisualsAndClick()
    {
        SceneManager.LoadScene("LevelSelect");
        yield return null;
        yield return null;

        LevelSelectMapUI mapUI = Object.FindAnyObjectByType<LevelSelectMapUI>(FindObjectsInactive.Include);
        Assert.IsNotNull(mapUI, "LevelSelectMapUI not found");

        Canvas canvas = mapUI.GetComponentInParent<Canvas>();
        Camera cam = new GameObject("RenderCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Color;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 1 << canvas.gameObject.layer;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1080, 1920);
        yield return null;

        // Normal State
        CaptureScreen(cam, "Assets/Preview_Normal_1080x1920.png", 1080, 1920);
        CaptureScreen(cam, "Assets/Preview_Normal_1080x2400.png", 1080, 2400);

        Transform content = mapUI.transform.Find("SafeArea/ScrollView/Viewport/Content");
        if (content == null) content = mapUI.transform.Find("ScrollView/Viewport/Content");
        
        Transform node1 = content.Find("Node_1");
        PointerEventData pData = new PointerEventData(EventSystem.current);
        
        if (node1 != null)
        {
            var pScale = node1.GetComponent<UIButtonPressScale>();
            pScale.OnPointerDown(pData);
            yield return new WaitForSecondsRealtime(0.15f);
            
            // Pressed State
            CaptureScreen(cam, "Assets/Preview_Pressed_1080x1920.png", 1080, 1920);
            
            pScale.OnPointerUp(pData);
            yield return new WaitForSecondsRealtime(0.15f);
            
            // Released State
            CaptureScreen(cam, "Assets/Preview_Released_1080x1920.png", 1080, 1920);
        }

        yield return TestButton(mapUI.transform.Find("HeaderBase/HeaderSafeArea/Content/BackButton"), "BackButton");
        yield return TestButton(mapUI.transform.Find("HeaderBase/HeaderSafeArea/Content/SettingsButton"), "SettingsButton");
        
        if (node1 != null) yield return TestButton(node1, "Node_1");

        int currentLevel = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);
        Transform nodeCurrent = content.Find("Node_" + currentLevel);
        if (nodeCurrent != null) yield return TestButton(nodeCurrent, "NodeCurrent");

                Transform nodeLocked = content.Find("Node_15");
        if (nodeLocked != null)
        {
            var lScale = nodeLocked.GetComponent<UIButtonPressScale>();
            lScale.OnPointerDown(pData);
            yield return new WaitForSecondsRealtime(0.15f);
            CaptureScreen(cam, "Assets/Preview_Locked_Pressed_1080x1920.png", 1080, 1920);
            lScale.OnPointerUp(pData);
            yield return new WaitForSecondsRealtime(0.15f);
        }

        // Simulate click
        Transform settingsBtnObj = mapUI.transform.Find("HeaderBase/HeaderSafeArea/Content/SettingsButton");
        settingsBtnObj.GetComponent<Button>().onClick.Invoke();
        yield return null;
        
        Transform backBtnObj = mapUI.transform.Find("HeaderBase/HeaderSafeArea/Content/BackButton");
        backBtnObj.GetComponent<Button>().onClick.Invoke();
        yield return null;
    }
}


