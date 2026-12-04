using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class BoomerangBoostController : MonoBehaviour
{
    private sealed class StationTarget
    {
        public UnloadStation3D station;
        public GameObject marker;
    }

    private TrainController3D train;
    private int remainingUses;
    private bool unlimitedUses = true;
    private bool isWaitingForGridCenter;
    private bool isWaitingForConfirmation;

    private bool isDelivering;
    private readonly List<StationTarget> stationTargets = new List<StationTarget>();

    public int RemainingUses => BoostInventoryHelper.GetRemainingUses(PlayerDataService.BoostKind.Boomerang, unlimitedUses, remainingUses);
    public bool HasUnlimitedUses => unlimitedUses;
    public bool IsLocked => BoostInventoryHelper.IsLocked(PlayerDataService.BoostKind.Boomerang, unlimitedUses);
    public bool NewlyUnlockedGiftGranted { get; private set; }
    public bool IsWaitingForGridCenter => isWaitingForGridCenter;
    public bool IsWaitingForConfirmation => isWaitingForConfirmation;
    public bool IsDelivering => isDelivering;
    public bool CanRequest =>
        train != null &&
        !IsLocked &&
        (unlimitedUses || RemainingUses > 0) &&
        !isDelivering &&
        train.CanRequestBoomerang &&
        (GameManager.Instance == null || (!GameManager.Instance.isGameOver && !GameManager.Instance.isLevelComplete));

    public void Configure(TrainController3D trainController, int uses)
    {
        train = trainController;
        remainingUses = Mathf.Max(0, uses);
        unlimitedUses = BoostInventoryHelper.ShouldStartUnlimited();
        NewlyUnlockedGiftGranted = BoostInventoryHelper.TryGrantFirstUnlockGift(PlayerDataService.BoostKind.Boomerang, unlimitedUses);
    }

    private void OnEnable() => PlayerDataService.OnBoostCountChanged += OnBoostCountChanged;
    private void OnDisable() => PlayerDataService.OnBoostCountChanged -= OnBoostCountChanged;
    private void OnBoostCountChanged(PlayerDataService.BoostKind kind, int _) { if (kind == PlayerDataService.BoostKind.Boomerang) RefreshUI(); }

    private void Start()
    {
        if (GameUI.Instance != null) GameUI.Instance.BindBoomerang(this);
    }

    private void Update()
    {
        if ((isWaitingForGridCenter || isWaitingForConfirmation) &&
            GameManager.Instance != null &&
            (GameManager.Instance.isGameOver || GameManager.Instance.isLevelComplete))
        {
            CancelConfirmation();
            return;
        }

        if (!isWaitingForConfirmation || Pointer.current == null || !Pointer.current.press.wasPressedThisFrame)
            return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        Camera cam = Camera.main;
        if (cam == null)
        {
            CancelConfirmation();
            return;
        }

        Ray ray = cam.ScreenPointToRay(Pointer.current.position.ReadValue());
        RaycastHit[] hits = Physics.RaycastAll(ray, 500f);
        foreach (RaycastHit hit in hits)
        {
            foreach (StationTarget target in stationTargets)
            {
                if (!IsMarkerHit(target.marker, hit.collider)) continue;
                ConfirmDelivery(target.station);
                return;

            }
        }

        CancelConfirmation();
    }

    private void OnDestroy()
    {
        ClearStationTargets();
        if (GameUI.Instance != null)
        {

            GameUI.Instance.UnbindBoomerang(this);
            GameUI.Instance.HideBoostMessage();
        }
    }

    public void ActivateOrCancel()
    {
        if (isWaitingForGridCenter || isWaitingForConfirmation)
        {
            CancelConfirmation();
            return;
        }

        if (BoostInventoryHelper.TryOpenBuyPopupIfEmpty(PlayerDataService.BoostKind.Boomerang, unlimitedUses, remainingUses, RefreshUI))
            return;

        if ((!unlimitedUses && RemainingUses <= 0) || IsLocked || train == null || isDelivering || !train.CanRequestBoomerang) return;

        if (train.CargoCount == 0)
        {
            if (GameUI.Instance != null)
                GameUI.Instance.ShowBoostMessage("No fruits to send! Try later", BoostMessageStyle.Warning, false);
            return;
        }

        isWaitingForGridCenter = true;
        RefreshUI();
        if (!train.RequestBoomerangStop(BeginConfirmation))
        {
            isWaitingForGridCenter = false;
            RefreshUI();
        }
    }

    private void BeginConfirmation()
    {
        isWaitingForGridCenter = false;

        if (train == null || train.CargoCount == 0)
        {
            train?.CancelBoomerangStop();
            if (GameUI.Instance != null)
                GameUI.Instance.ShowBoostMessage("No fruits to send! Try later", BoostMessageStyle.Warning, false);
            RefreshUI();
            return;
        }

        BuildStationTargets();
        if (stationTargets.Count == 0)
        {
            train.CancelBoomerangStop();
            if (GameUI.Instance != null)
                GameUI.Instance.ShowBoostMessage("No matching delivery point! Try later", BoostMessageStyle.Warning, false);
            RefreshUI();
            return;
        }

        isWaitingForConfirmation = true;
        if (GameUI.Instance != null)
            GameUI.Instance.ShowBoostMessage("Select a delivery point", BoostMessageStyle.Instruction, false, 2.5f);
        RefreshUI();
    }

    private void ConfirmDelivery(UnloadStation3D selectedStation)
    {
        if (!isWaitingForConfirmation || train == null || selectedStation == null ||
            (!unlimitedUses && RemainingUses <= 0)) return;
        if (!StationCanReceiveCurrentCargo(selectedStation))
        {
            CancelConfirmation();
            if (GameUI.Instance != null)
                GameUI.Instance.ShowBoostMessage("No matching delivery point! Try later", BoostMessageStyle.Warning, false);
            return;
        }

        if (train.CargoCount == 0)
        {
            CancelConfirmation();
            if (GameUI.Instance != null)
                GameUI.Instance.ShowBoostMessage("No fruits to send! Try later", BoostMessageStyle.Warning, false);
            return;
        }

        if (!BoostInventoryHelper.ConsumeUse(PlayerDataService.BoostKind.Boomerang, unlimitedUses, ref remainingUses))
        {
            CancelConfirmation();
            return;
        }

        if (!train.BeginBoomerangDelivery())
        {
            CancelConfirmation();
            return;
        }

        train.ClearUndoHistory();
        AudioManager.PlaySfx(SfxId.BoostUse);
        Haptics.Vibrate();
        isWaitingForGridCenter = false;
        isWaitingForConfirmation = false;
        isDelivering = true;
        ClearStationTargets();
        if (GameUI.Instance != null) GameUI.Instance.HideBoostMessage();
        RefreshUI();
        StartCoroutine(DeliverToStation(selectedStation));
    }

    public void CancelConfirmation()
    {
        if (isDelivering) return;
        isWaitingForGridCenter = false;
        isWaitingForConfirmation = false;
        ClearStationTargets();
        if (train != null) train.CancelBoomerangStop();
        if (GameUI.Instance != null) GameUI.Instance.HideBoostMessage();
        RefreshUI();
    }

    private IEnumerator DeliverToStation(UnloadStation3D station)
    {
        while (station != null && train != null)
        {
            Boat3D currentBoat = station.GetCurrentBoat();
            if (currentBoat == null || currentBoat.isSailingAway) break;

            if (!train.TryGetBoomerangCargoTarget(currentBoat.acceptedMineralType, out int wagonIndex, out MineralDeliveryItem item))
                break;

            Vector3 targetPos = station.GetNextSlotLandingWorldPosition();
            train.RemoveBoomerangWagonAt(wagonIndex);
            yield return AnimateDelivery(item, targetPos);

            if (!station.TryReceiveMineral(item, out Boat3D deliveredBoat, out int landedSlot))
            {
                train.AddBodySegment(item.color, item.type);
                break;
            }
            deliveredBoat.NotifyDeliverySkipped(landedSlot);

            // A full front Boat advances the queue synchronously. The next loop
            // therefore attempts the new front Boat in the same Boomerang use.
            yield return null;
        }

        if (train != null)
            train.FinalizeBoomerangDelivery(train.CargoCount > 0);
        isDelivering = false;
        RefreshUI();
    }

    private IEnumerator AnimateDelivery(MineralDeliveryItem item, Vector3 destination)
    {
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.name = "BoomerangMineralDelivery";
        visual.transform.SetParent(transform, true);
        visual.transform.position = item.worldPosition;
        visual.transform.localScale = Vector3.one * 0.28f;

        Collider collider = visual.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        Renderer renderer = visual.GetComponent<Renderer>();
        Material material = CreateColoredMaterial(item.color);
        if (renderer != null) renderer.sharedMaterial = material;

        Vector3 start = item.worldPosition;
        Vector3 midpoint = Vector3.Lerp(start, destination, 0.5f) + Vector3.up * 1.1f;
        float elapsed = 0f;
        const float duration = 0.32f;
        while (visual != null && elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            Vector3 a = Vector3.Lerp(start, midpoint, t);
            Vector3 b = Vector3.Lerp(midpoint, destination, t);
            visual.transform.position = Vector3.Lerp(a, b, t);
            visual.transform.Rotate(0f, 720f * Time.deltaTime, 0f, Space.World);
            elapsed += Time.deltaTime;
            yield return null;
        }

        DestroyRuntimeObject(visual);
        DestroyRuntimeObject(material);
    }

    private void BuildStationTargets()
    {
        ClearStationTargets();
        IEnumerable<UnloadStation3D> stations = train != null && train.RuntimeGrid != null
            ? train.RuntimeGrid.GetStations()
            : FindObjectsByType<UnloadStation3D>(FindObjectsSortMode.None);
        foreach (UnloadStation3D station in stations)
        {
            if (station == null || !StationCanReceiveCurrentCargo(station)) continue;
            stationTargets.Add(new StationTarget
            {
                station = station,
                marker = CreateStationMarker(station)
            });
        }
    }

    private bool StationCanReceiveCurrentCargo(UnloadStation3D station)
    {
        Boat3D boat = station != null ? station.GetCurrentBoat() : null;
        return boat != null && !boat.isSailingAway && train.HasCargoOfType(boat.acceptedMineralType);
    }

    private static int FindMatchingCargoIndex(List<MineralDeliveryItem> cargo, MineralType type)
    {
        for (int i = cargo.Count - 1; i >= 0; i--)
        {
            if (cargo[i].type == type) return i;
        }
        return -1;
    }

    private GameObject CreateStationMarker(UnloadStation3D station)

    {
        GameObject marker = new GameObject("BoomerangStationTarget", typeof(BoostTargetMarkerView));
        marker.transform.SetParent(transform, false);
        // The selection halo belongs to the Station tile. The raised delivery
        // target is intended for flying cargo and appears offset under the
        // pitched gameplay camera.
        Vector3 stationCenter = station.transform.position;
        marker.transform.position = new Vector3(
            stationCenter.x,
            stationCenter.y + 0.08f,
            stationCenter.z);

        GameplayUITheme theme = GameUI.Instance != null ? GameUI.Instance.theme : null;
        Color primary = theme != null
            ? theme.boomerangTargetPrimary
            : new Color(0.08f, 0.78f, 0.96f, 1f);
        Color secondary = theme != null
            ? theme.boomerangTargetSecondary
            : new Color(1f, 0.67f, 0.16f, 1f);
        BoostTargetMarkerView view = marker.GetComponent<BoostTargetMarkerView>();
        view.Initialize(
            BoostTargetMarkerStyle.BoomerangStation,
            primary,
            secondary,
            Vector3.zero,
            null);
        view.PlayShow();
        return marker;
    }



    private void ClearStationTargets()

    {
        foreach (StationTarget target in stationTargets)
        {
            if (target.marker == null) continue;
            BoostTargetMarkerView view = target.marker.GetComponent<BoostTargetMarkerView>();
            if (view != null)
            {
                view.DisableInteraction();
                view.DismissAndDestroy();
            }
            else
            {
                DestroyRuntimeObject(target.marker);
            }
        }
        stationTargets.Clear();
    }



    private static bool IsMarkerHit(GameObject marker, Collider collider)
    {
        return marker != null && collider != null &&
            (collider.transform == marker.transform ||
             collider.transform.IsChildOf(marker.transform));
    }

    private static Material CreateColoredMaterial(Color color)
    {

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;
        Material material = new Material(shader) { color = color };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        return material;
    }

    private void RefreshUI()
    {
        if (GameUI.Instance != null) GameUI.Instance.UpdateBoomerangDisplay(this);
    }

    private static void DestroyRuntimeObject(Object target)
    {
        if (target == null) return;
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
