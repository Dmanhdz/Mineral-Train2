using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class BoostWorldFxIntegrationPlayModeTests
{
        [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        LevelStartCardUI.Hide();

        ShovelBoostController shovel = Object.FindAnyObjectByType<ShovelBoostController>();
        if (shovel != null) shovel.CancelSelection();

        BoomerangBoostController boomerang = Object.FindAnyObjectByType<BoomerangBoostController>();
        if (boomerang != null) boomerang.CancelConfirmation();

        foreach (BoostTargetMarkerView marker in Object.FindObjectsByType<BoostTargetMarkerView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (marker != null) Object.Destroy(marker.gameObject);
        foreach (TunnelPortalView portal in Object.FindObjectsByType<TunnelPortalView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (portal != null) Object.Destroy(portal.gameObject);

        GeneratedLevelMarker[] levels = Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (GeneratedLevelMarker level in levels)
        {
            if (level != null) Object.Destroy(level.gameObject);
        }

        GameObject testUndo = GameObject.Find("GameplayScreenshotUndoController");
        if (testUndo != null) Object.Destroy(testUndo);

        yield return null;
        yield return null;

        Assert.AreEqual(0, Object.FindObjectsByType<GeneratedLevelMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "Scene cleanup failed: GeneratedLevelMarker still exists.");
    }

    [UnityTest]
    public IEnumerator ShovelSelection_CreatesOneMarkerPerValidExit()
    {
        yield return LoadGameplay();
        ShovelBoostController shovel = Object.FindAnyObjectByType<ShovelBoostController>();
        TrainController3D train = Object.FindAnyObjectByType<TrainController3D>();
        train.transform.position = Vector3.zero;

        InvokePrivate(shovel, "BeginTargetSelection");
        yield return new WaitForSecondsRealtime(0.24f);

        int resolvedCount = GetListCount(shovel, "resolvedExits");
        BoostTargetMarkerView[] markers = shovel.GetComponentsInChildren<BoostTargetMarkerView>(true);
        Assert.That(resolvedCount, Is.GreaterThan(0));
        Assert.AreEqual(resolvedCount, markers.Length);
        foreach (BoostTargetMarkerView marker in markers)
        {
            Assert.AreEqual(BoostTargetMarkerStyle.ShovelExit, marker.Style);
            Assert.IsNotNull(marker.transform.Find("DirectionArrow"));
            Assert.IsTrue(marker.HitArea.enabled);
        }
    }

        [UnityTest]
    public IEnumerator CommitExit_DisablesTargetsAndCreatesBothPortals()
    {
        yield return LoadGameplay();
        ShovelBoostController shovel = Object.FindAnyObjectByType<ShovelBoostController>();
        TrainController3D train = Object.FindAnyObjectByType<TrainController3D>();

        // 3. Set up train on a valid rail (Vector3.zero is often a valid 0,0 grid center if it's track)
        LevelData levelData = GetPrivateField<LevelData>(shovel, "levelData");
        Assert.IsNotNull(levelData, "LevelData is missing");
                
        // Let train settle/initialize its path
        yield return null;
        
        // 4. Assert preconditions
        Assert.IsTrue(train.CanRequestShovel, "Train cannot request shovel!");
        Assert.IsFalse((bool)GetPrivateField<bool>(train, "isMoving"), "Train should not be moving");

        // Make sure Shovel can be requested (unlimited uses)
        shovel.GetType().GetField("unlimitedUses", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(shovel, true);

        // 5. Activate flow
        shovel.ActivateOrCancel();
        yield return null; // Wait for RequestShovelStop to invoke callback
        
        bool isTargeting = (bool)GetPrivateField<bool>(shovel, "isTargeting");
        Assert.IsTrue(isTargeting, "Shovel should be in targeting mode");

        object selected = GetFirstListItem(shovel, "resolvedExits");
        GameObject marker = (GameObject)selected.GetType().GetField("marker").GetValue(selected);
        Collider targetCollider = marker.transform.Find("HitArea").GetComponent<Collider>();
        
        // 7. Commit
        InvokePrivate(shovel, "CommitExit", selected);

        // 8. Assertions
        Assert.IsFalse(targetCollider.enabled);
        Assert.AreEqual(0, GetListCount(shovel, "resolvedExits"));
        Assert.IsNotNull(GetPrivateField<GameObject>(shovel, "entryHole"));
        Assert.IsNotNull(GetPrivateField<GameObject>(shovel, "exitHole"));
        Assert.IsNotNull(GetPrivateField<GameObject>(shovel, "entryHole").GetComponent<TunnelPortalView>());
        Assert.IsNotNull(GetPrivateField<GameObject>(shovel, "exitHole").GetComponent<TunnelPortalView>());
        Assert.IsTrue((bool)GetPrivateField<bool>(train, "isTunneling"), "Train should have started shovel travel");
    }

    [UnityTest]
    public IEnumerator FailedShovelTravel_LeavesNoPortal()
    {
        yield return LoadGameplay();
        ShovelBoostController shovel = Object.FindAnyObjectByType<ShovelBoostController>();
        TrainController3D train = Object.FindAnyObjectByType<TrainController3D>();

                yield return null;

        shovel.GetType().GetField("unlimitedUses", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(shovel, true);
        shovel.ActivateOrCancel();
        yield return null;

        object selected = GetFirstListItem(shovel, "resolvedExits");
        
        // Intentionally break the train's ability to travel
        train.GetType().GetField("shovelControlsLocked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(train, false);
        
        InvokePrivate(shovel, "CommitExit", selected);

        Assert.IsNull(GetPrivateField<GameObject>(shovel, "entryHole"));
        Assert.IsNull(GetPrivateField<GameObject>(shovel, "exitHole"));
        Assert.IsFalse((bool)GetPrivateField<bool>(train, "isTunneling"), "Train should NOT be traveling");
    }

    [UnityTest]
    public IEnumerator BoomerangSelection_CreatesOnlyMatchingStationTargets()
    {
        yield return LoadGameplay();
        BoomerangBoostController boomerang = Object.FindAnyObjectByType<BoomerangBoostController>();
        TrainController3D train = Object.FindAnyObjectByType<TrainController3D>();
        yield return EnsureCargoForBoomerang(train);

        InvokePrivate(boomerang, "BuildStationTargets");
        yield return new WaitForSecondsRealtime(0.24f);

        object targets = GetPrivateField<object>(boomerang, "stationTargets");
        int count = (int)targets.GetType().GetProperty("Count").GetValue(targets);
        Assert.That(count, Is.GreaterThan(0));
        for (int i = 0; i < count; i++)
        {
            object target = targets.GetType().GetProperty("Item").GetValue(targets, new object[] { i });
            UnloadStation3D station = (UnloadStation3D)target.GetType().GetField("station").GetValue(target);
            Boat3D boat = station.GetCurrentBoat();
            Assert.IsNotNull(boat);
            Assert.IsTrue(train.HasCargoOfType(boat.acceptedMineralType));
            GameObject marker = (GameObject)target.GetType().GetField("marker").GetValue(target);
            Assert.AreEqual(BoostTargetMarkerStyle.BoomerangStation, marker.GetComponent<BoostTargetMarkerView>().Style);
            Assert.IsNull(marker.transform.Find("DirectionArrow"));
        }

        Assert.AreEqual(count, boomerang.GetComponentsInChildren<BoostTargetMarkerView>(true).Length);
    }

        [UnityTest]
    public IEnumerator VisualQA_CapturesCartoonMarkersAndPortals()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Visual QA requires a graphics device.");

        yield return LoadGameplay();
        Directory.CreateDirectory("Artifacts/BoostWorldFx");
        Camera camera = Camera.main;
        Assert.IsNotNull(camera);
        ShovelBoostController shovel = Object.FindAnyObjectByType<ShovelBoostController>();
        TrainController3D train = Object.FindAnyObjectByType<TrainController3D>();
        
        shovel.GetType().GetField("unlimitedUses", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(shovel, true);
        shovel.ActivateOrCancel();
        yield return new WaitForSecondsRealtime(0.24f);
        yield return Capture(camera, "Artifacts/BoostWorldFx/ShovelTargetSelection_1080x1920.png", 1080, 1920);
        yield return Capture(camera, "Artifacts/BoostWorldFx/ShovelTargetSelection_Notch_1080x2400.png", 1080, 2400);

        object selected = GetFirstListItem(shovel, "resolvedExits");
        InvokePrivate(shovel, "CommitExit", selected);
        yield return new WaitForSecondsRealtime(0.04f);
        yield return Capture(camera, "Artifacts/BoostWorldFx/ShovelPortalOpen_1080x1920.png", 1080, 1920);
        yield return new WaitForSecondsRealtime(0.11f);
        yield return Capture(camera, "Artifacts/BoostWorldFx/TrainEnteringTunnel_1080x1920.png", 1080, 1920);

        BoomerangBoostController boomerang = Object.FindAnyObjectByType<BoomerangBoostController>();
        float tunnelDeadline = Time.realtimeSinceStartup + 5f;
        while ((bool)GetPrivateField<bool>(train, "isTunneling") && Time.realtimeSinceStartup < tunnelDeadline)
            yield return null;
        yield return EnsureCargoForBoomerang(train);
        InvokePrivate(boomerang, "BuildStationTargets");
        yield return new WaitForSecondsRealtime(0.24f);
        
        BoostTargetMarkerView[] markers = boomerang.GetComponentsInChildren<BoostTargetMarkerView>(true);
        Assert.That(markers.Length, Is.GreaterThan(0), "Expected Boomerang markers to be generated for QA capture!");
        yield return Capture(camera, "Artifacts/BoostWorldFx/BoomerangStationTargets_1080x1920.png", 1080, 1920);
    }

    private static IEnumerator LoadGameplay()
    {
        PlayerPrefs.SetInt("SelectedLevel", 1);
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;
        yield return null;
        LevelStartCardUI.Hide();
    }

    private static IEnumerator EnsureCargoForBoomerang(TrainController3D train)
    {
        if (train.CargoCount > 0) yield break;

        while (SceneLoadingScreen.IsActive)
            yield return null;
        LevelStartCardUI.Hide();

        Assert.That(train.RuntimeGrid, Is.Not.Null);
        List<Vector3> dirs = train.RuntimeGrid.GetValidDirections(train.transform.position);
        Assert.That(dirs, Is.Not.Null.And.Not.Empty, "Train has no valid track direction to establish trail history.");
        Vector3 moveDir = dirs.Contains(Vector3.right) ? Vector3.right : dirs[0];

        float previousSpeed = train.speed;
        train.speed = 30f;
        train.SubmitProgrammaticDirection(moveDir);
        float startDeadline = Time.realtimeSinceStartup + 2f;
        while (!train.IsMoving && Time.realtimeSinceStartup < startDeadline)
            yield return null;

        float stopDeadline = Time.realtimeSinceStartup + 4f;
        while (train.IsMoving && Time.realtimeSinceStartup < stopDeadline)
            yield return null;
        train.speed = previousSpeed;

        train.AddBodySegment(Color.yellow, MineralType.Gold);
        train.AddBodySegment(Color.black, MineralType.Diamond);
        train.AddBodySegment(Color.red, MineralType.Ruby);
        Assert.That(train.CargoCount, Is.EqualTo(3), "Failed to attach cargo wagons onto retained trail.");
    }

    private static IEnumerator Capture(Camera camera, string path, int width, int height)
    {
        RenderTexture texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        float previousAspect = camera.aspect;
        camera.targetTexture = texture;
        camera.aspect = (float)width / height;
        camera.Render();
        RenderTexture.active = texture;
        Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        camera.targetTexture = previousTarget;
        camera.aspect = previousAspect;
        RenderTexture.active = previousActive;
        Object.Destroy(image);
        texture.Release();
        Object.Destroy(texture);
        yield return null;
    }

    private static int GetListCount(object target, string fieldName)
    {
        object list = GetPrivateField<object>(target, fieldName);
        return (int)list.GetType().GetProperty("Count").GetValue(list);
    }

    private static object GetFirstListItem(object target, string fieldName)
    {
        object list = GetPrivateField<object>(target, fieldName);
        Assert.That((int)list.GetType().GetProperty("Count").GetValue(list), Is.GreaterThan(0));
        return list.GetType().GetProperty("Item").GetValue(list, new object[] { 0 });
    }

    private static void InvokePrivate(object target, string methodName, params object[] arguments)
    {
        target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, arguments);
    }

    private static T GetPrivateField<T>(object target, string fieldName)
    {
        return (T)target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(target);
    }
}

















