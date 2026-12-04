using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class DeliveryDockPlayModeTests
{
    private readonly List<Object> _cleanup = new List<Object>();
    private bool _hadSelectedLevel;
    private int _previousSelectedLevel;

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        LevelStartCardUI.Hide();
        if (_hadSelectedLevel) PlayerPrefs.SetInt("SelectedLevel", _previousSelectedLevel);
        else PlayerPrefs.DeleteKey("SelectedLevel");
        PlayerPrefs.Save();

        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();

        if (SceneManager.GetActiveScene().name == "Gameplay")
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(0);
            if (op != null) yield return op;
        }
        yield return null;
    }

    private T Track<T>(T obj) where T : Object
    {
        if (obj != null) _cleanup.Add(obj);
        return obj;
    }

    private (UnloadStation3D station, BoatQueue3D queue, TrainController3D train, TrainPresentation3D presentation) BuildTestDockAndTrain(
        List<MineralType> boatSequence, int wagonCount, MineralType wagonType)
    {
#if UNITY_EDITOR
        GameObject stationPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/StationGroup.prefab");
        GameObject boatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BoatPrefab.prefab");
        GameObject trainPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/TrainHead.prefab");
        GameObject wagonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WagonPrefab.prefab");
#else
        GameObject stationPrefab = null;
        GameObject boatPrefab = null;
        GameObject trainPrefab = null;
        GameObject wagonPrefab = null;
        Assert.Ignore("Requires Editor AssetDatabase.");
#endif

        GameObject stationRoot = Track(Object.Instantiate(stationPrefab));
        stationRoot.transform.position = Vector3.zero;
        UnloadStation3D station = stationRoot.GetComponentInChildren<UnloadStation3D>();
        BoatQueue3D queue = stationRoot.GetComponentInChildren<BoatQueue3D>();
        queue.boatPrefab = boatPrefab;
        queue.boatSequence = new List<MineralType>(boatSequence);
        queue.KeepBoatAboveSurface(0.14f);

        DeliveryDockVisual dockVisual = stationRoot.GetComponent<DeliveryDockVisual>();
        if (dockVisual == null)
            dockVisual = stationRoot.AddComponent<DeliveryDockVisual>();
        dockVisual.Bind(station, queue, 0f, 0.14f, 0.03f, false, false, Vector3.forward, true);

        GameObject trainRoot = Track(Object.Instantiate(trainPrefab));
        trainRoot.transform.position = new Vector3(0f, 0.16f, -1f);
        TrainController3D train = trainRoot.GetComponent<TrainController3D>();
        train.enabled = false;
        train.bodySegmentPrefab = wagonPrefab;
        TrainPresentation3D presentation = trainRoot.GetComponent<TrainPresentation3D>();

        var segments = new List<Transform>();
        FieldInfo bodyField = typeof(TrainController3D).GetField("_bodySegments", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < wagonCount; i++)
        {
            GameObject wGo = Track(Object.Instantiate(wagonPrefab));
            wGo.transform.position = new Vector3(0f, 0.16f, -1f - i * 0.6f);
            Wagon3D w = wGo.GetComponent<Wagon3D>();
            w.SetMineral(wagonType, MineralSpawner3D.GetMineralColor(wagonType));
            segments.Add(wGo.transform);
        }
        bodyField.SetValue(train, segments);

        return (station, queue, train, presentation);
    }

    [UnityTest]
    public IEnumerator Level2_ConsecutiveDeliveries_FillSlotsSequentially_AndRejectWrongType()
    {
        _hadSelectedLevel = PlayerPrefs.HasKey("SelectedLevel");
        _previousSelectedLevel = PlayerPrefs.GetInt("SelectedLevel", 1);
        PlayerPrefs.SetInt("SelectedLevel", 2);
        PlayerPrefs.Save();

        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return null;

        float deadline = Time.realtimeSinceStartup + 5f;
        while ((LevelLoader.Instance == null || GameObject.Find("GeneratedLevel") == null) &&
               Time.realtimeSinceStartup < deadline)
            yield return null;

        if (LevelLoader.Instance.currentLevelId != 2)
            LevelLoader.Instance.LoadLevel(2);

        yield return null;
        while (SceneLoadingScreen.IsActive) yield return null;
        LevelStartCardUI.Hide();
        yield return new WaitForSeconds(0.4f);

        LevelData data = LevelLoader.Instance.catalog.GetLevel(2);
        TrainController3D train = Object.FindAnyObjectByType<TrainController3D>();
        BoatQueue3D queue = Object.FindAnyObjectByType<BoatQueue3D>();
        UnloadStation3D station = queue.transform.parent.GetComponentInChildren<UnloadStation3D>();
        Boat3D boat = queue.GetCurrentBoat();
        CargoTrayVisual tray = boat.GetComponent<CargoTrayVisual>();

        Assert.IsNotNull(boat);
        Assert.IsNotNull(tray);
        Assert.IsFalse(tray.IsSlotLanded(0));

        // Wrong mineral type must be rejected without touching slots.
        bool rejected = station.TryReceiveMineral(new MineralDeliveryItem(MineralType.Emerald, Color.green));
        Assert.IsFalse(rejected);
        Assert.AreEqual(0, boat.CurrentLoad);
        Assert.IsFalse(tray.IsSlotLanded(0));

        // Drive move 0 to reach the Gold dock and deliver ores.
        PureGridDirection dir0 = data.certifiedCoreSolution[0];
        train.SubmitProgrammaticDirection(LevelGridDirectionRules.RotationToWorldDirection((int)dir0 * 90));

        float waitUnload = Time.realtimeSinceStartup + 8f;
        while (!train.IsUnloading && Time.realtimeSinceStartup < waitUnload) yield return null;
        Assert.IsTrue(train.IsUnloading, "Train did not reach dock unload state.");

        // Wait until first 3 deliveries have flown and landed in slots 0..2.
        float waitSlots = Time.realtimeSinceStartup + 5f;
        while (!tray.IsSlotLanded(2) && Time.realtimeSinceStartup < waitSlots) yield return null;

        Assert.IsTrue(tray.IsSlotLanded(0));
        Assert.IsTrue(tray.IsSlotLanded(1));
        Assert.IsTrue(tray.IsSlotLanded(2));
        Assert.IsFalse(tray.IsSlotLanded(9));
    }

    [UnityTest]
    public IEnumerator TenthItem_WaitsForFlightCompletion_ThenSinksUnderVictoryTimer()
    {
        var (_, queue, _, presentation) = BuildTestDockAndTrain(
            new List<MineralType> { MineralType.Gold }, 10, MineralType.Gold);
        yield return null; // BoatQueue3D.Start spawns first boat.
        yield return null;

        Boat3D boat = queue.GetCurrentBoat();
        Assert.IsNotNull(boat);
        CargoTrayVisual tray = boat.GetComponent<CargoTrayVisual>();
        Assert.IsNotNull(tray);

        // Snap boat to park height immediately for deterministic timing check.
        boat.transform.position = new Vector3(boat.transform.position.x, 0.39f, boat.transform.position.z);

        // Prefill slots 0..8 directly.
        for (int i = 0; i < 9; i++)
            boat.ReceiveMineralImmediate(Color.yellow, MineralType.Gold);
        Assert.AreEqual(9, boat.CurrentLoad);
        Assert.IsFalse(boat.isSailingAway);

        // Deliver 10th item via presentation flight.
        FieldInfo bodyField = typeof(TrainController3D).GetField("_bodySegments", BindingFlags.Instance | BindingFlags.NonPublic);
        var wagons = (List<Transform>)bodyField.GetValue(presentation.GetComponent<TrainController3D>());
        Wagon3D lastWagon = wagons[0].GetComponent<Wagon3D>();

        int slot10 = boat.CurrentLoad;
        boat.ReceiveMineral(Color.yellow, MineralType.Gold);
        Assert.IsTrue(boat.isSailingAway, "10th mineral must mark boat full immediately.");
        bool started = presentation.TryPlayDelivery(lastWagon, boat, 1f, slot10);
        Assert.IsTrue(started);

        // Mid-flight (~0.15s): boat must still exist, Slot_09 not landed yet, and boat must NOT have sunk below park Y.
        float flightHalf = TrainPresentationGeometry.DeliveryDuration * 0.4f;
        float elapsed = 0f;
        while (elapsed < flightHalf)
        {
            elapsed += Time.deltaTime;
            presentation.RenderCommitted(presentation.GetComponent<TrainController3D>(), Time.deltaTime);
            yield return null;
        }
        Assert.IsTrue(boat != null, "Boat was destroyed before 10th flight landed.");
        Assert.IsFalse(tray.IsSlotLanded(9), "Slot_09 should stay hidden until flying ore lands.");
        Assert.GreaterOrEqual(boat.transform.position.y, 0.35f, "Boat started sinking before 10th flight landed.");

        // Let flight finish and observe full sink before 1.5s victory popup window.
        float simElapsed = flightHalf;
        float wallDeadline = Time.realtimeSinceStartup + 5f;
        bool sawAllTenBeforeSink = false;
        while (boat != null && simElapsed < 1.48f && Time.realtimeSinceStartup < wallDeadline)
        {
            float dt = Time.deltaTime;
            simElapsed += dt;
            presentation.RenderCommitted(presentation.GetComponent<TrainController3D>(), dt);
            if (tray.IsSlotLanded(9) && boat.transform.position.y >= 0.35f)
                sawAllTenBeforeSink = true;
            yield return null;
        }

        Assert.IsTrue(sawAllTenBeforeSink, "All 10 landed ores should be visible on the boat before sinking begins.");
        Assert.IsTrue(boat == null, $"Boat sink must finish before 1.5s victory timer (simElapsed={simElapsed:F3}s).");
        Assert.IsTrue(queue.IsFinished());
    }

    [UnityTest]
    public IEnumerator FallbackAndUndoAndBoomerangAndPrefill_KeepSlotsAndSinkSynced()
    {
        // 1) Cancelled mid-flight 10th item still completes sink via NotifyDeliveryLanded on Clear()
        var (_, queue, train, presentation) = BuildTestDockAndTrain(
            new List<MineralType> { MineralType.Gold, MineralType.Diamond }, 1, MineralType.Gold);
        yield return null;
        yield return null;

        Boat3D boat = queue.GetCurrentBoat();
        CargoTrayVisual tray = boat.GetComponent<CargoTrayVisual>();

        // Test TryPrefillCargo turns on landed slots immediately.
        Assert.IsTrue(queue.TryPrefillCargo(MineralType.Gold, out _));
        Assert.IsTrue(tray.IsSlotLanded(0));

        // Fill up to 9, then start 10th flight and cancel presentation immediately (simulating Undo/Clear).
        for (int i = 1; i < 9; i++)
            boat.ReceiveMineralImmediate(Color.yellow, MineralType.Gold);

        FieldInfo bodyField = typeof(TrainController3D).GetField("_bodySegments", BindingFlags.Instance | BindingFlags.NonPublic);
        var wagons = (List<Transform>)bodyField.GetValue(train);
        Wagon3D w = wagons[0].GetComponent<Wagon3D>();

        boat.ReceiveMineral(Color.yellow, MineralType.Gold);
        Assert.IsTrue(presentation.TryPlayDelivery(w, boat, 1f, 9));
        presentation.Clear(); // Simulates Undo cancelling active flights

        Assert.AreEqual(0, boat.PendingFlightCount, "Clear must release pending flight count.");
        Assert.IsTrue(tray.IsSlotLanded(9), "Clear must sync landed slot so tray matches currentLoad.");

        // 2) Wait for sink and verify TrackMarker dims when final boat finishes.
        DeliveryDockVisual dockVisual = queue.GetComponentInParent<DeliveryDockVisual>();
        Boat3D secondBoat = queue.GetCurrentBoat();
        Assert.IsNotNull(secondBoat);
        for (int i = 0; i < 10; i++)
            secondBoat.ReceiveMineralImmediate(Color.cyan, MineralType.Diamond);

        float waitEnd = Time.realtimeSinceStartup + 2.0f;
        while (!queue.IsFinished() && Time.realtimeSinceStartup < waitEnd)
            yield return null;

        yield return null; // LateUpdate dims TrackMarker
        dockVisual.RefreshState(false);

        Renderer outer = dockVisual.TrackMarkerRoot.Find("OuterX_0_0").GetComponent<Renderer>();
        var mpb = new MaterialPropertyBlock();
        outer.GetPropertyBlock(mpb);
        Color actualOuter = mpb.GetColor("_BaseColor");
        Assert.Less(Vector4.Distance(actualOuter, DockVisualPalette.TrackMarkerDimOuter), 0.02f,
            "TrackMarker should dim once all boats in queue are finished.");
    }
}
