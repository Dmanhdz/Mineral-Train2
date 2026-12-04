using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class ShovelBoostController : MonoBehaviour
{
    private sealed class ExitCandidate
    {
        public int x;
        public int z;
        public int rotationY;
    }

    private sealed class ResolvedExit
    {
        public ExitCandidate candidate;
        public Vector3 worldPosition;
        public Vector3 placementDirection;
        public GameObject marker;
    }

    private static readonly Vector2Int[] GridDirections =
    {
        new Vector2Int(0, -1),
        new Vector2Int(1, 0),
        new Vector2Int(0, 1),
        new Vector2Int(-1, 0)
    };

    private LevelData levelData;
    private TrainController3D train;
    private RuntimeLevelGrid runtimeGrid;
    private string[] rows;
    private float pathTopY;
    private int remainingUses;
    private bool unlimitedUses = true;
    private bool isWaitingForGridCenter;
    private bool isTargeting;
    private readonly List<ExitCandidate> candidates = new List<ExitCandidate>();

    private readonly List<ResolvedExit> resolvedExits = new List<ResolvedExit>();

    private GameObject entryHole;
    private GameObject exitHole;

    public int RemainingUses => BoostInventoryHelper.GetRemainingUses(PlayerDataService.BoostKind.Shovel, unlimitedUses, remainingUses);
    public bool HasUnlimitedUses => unlimitedUses;
    public bool IsLocked => BoostInventoryHelper.IsLocked(PlayerDataService.BoostKind.Shovel, unlimitedUses);
    public bool NewlyUnlockedGiftGranted { get; private set; }
    public bool IsWaitingForGridCenter => isWaitingForGridCenter;
    public bool IsTargeting => isTargeting;
    public bool CanRequest =>
        train != null &&
        !IsLocked &&
        (unlimitedUses || RemainingUses > 0) &&
        candidates.Count > 0 &&
        train.CanRequestShovel &&
        (GameManager.Instance == null || (!GameManager.Instance.isGameOver && !GameManager.Instance.isLevelComplete));

    public void Configure(LevelData data, TrainController3D trainController, string[] gridRows, float surfaceY)
    {
        levelData = data;
        train = trainController;
        runtimeGrid = trainController != null ? trainController.RuntimeGrid : null;
        rows = gridRows;
        pathTopY = surfaceY;
        remainingUses = data != null ? Mathf.Max(0, data.shovelUses) : 0;
        unlimitedUses = BoostInventoryHelper.ShouldStartUnlimited();
        NewlyUnlockedGiftGranted = BoostInventoryHelper.TryGrantFirstUnlockGift(PlayerDataService.BoostKind.Shovel, unlimitedUses);
        BuildCandidates();
    }

    private void OnEnable() => PlayerDataService.OnBoostCountChanged += OnBoostCountChanged;
    private void OnDisable() => PlayerDataService.OnBoostCountChanged -= OnBoostCountChanged;
    private void OnBoostCountChanged(PlayerDataService.BoostKind kind, int _) { if (kind == PlayerDataService.BoostKind.Shovel) RefreshUI(); }

    private void Start()
    {
        if (GameUI.Instance != null) GameUI.Instance.BindShovel(this);
    }

    private void OnDestroy()
    {
        if (isWaitingForGridCenter || isTargeting)
        {
            if (GameUI.Instance != null) GameUI.Instance.HideBoostMessage();
        }
        ClearMarkers();
        DestroyRuntimeObject(entryHole);
        DestroyRuntimeObject(exitHole);
        if (GameUI.Instance != null) GameUI.Instance.UnbindShovel(this);
    }

    private void Update()
    {
        if ((isWaitingForGridCenter || isTargeting) &&
            GameManager.Instance != null &&
            (GameManager.Instance.isGameOver || GameManager.Instance.isLevelComplete))
        {
            CancelSelection();
            return;
        }

        if (!isTargeting || Pointer.current == null || !Pointer.current.press.wasPressedThisFrame) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(Pointer.current.position.ReadValue());
        RaycastHit[] hits = Physics.RaycastAll(ray, 500f);
        for (int h = 0; h < hits.Length; h++)
        {
            for (int i = 0; i < resolvedExits.Count; i++)
            {
                if (!IsMarkerHit(resolvedExits[i].marker, hits[h].collider)) continue;
                CommitExit(resolvedExits[i]);
                return;

            }
        }
    }

    public void ActivateOrCancel()
    {
        if (isWaitingForGridCenter || isTargeting)
        {
            CancelSelection();
            return;
        }

        if (BoostInventoryHelper.TryOpenBuyPopupIfEmpty(PlayerDataService.BoostKind.Shovel, unlimitedUses, remainingUses, RefreshUI))
            return;

        if (!CanRequest) return;

        isWaitingForGridCenter = true;
        RefreshUI();
        if (GameUI.Instance != null) GameUI.Instance.ShowBoostMessage("Stopping at the next valid tile...", BoostMessageStyle.Instruction, false, 1.8f);
        if (!train.RequestShovelStop(BeginTargetSelection))
        {
            isWaitingForGridCenter = false;
            RefreshUI();
        }
    }

    public void CancelSelection()
    {
        isWaitingForGridCenter = false;
        isTargeting = false;
        if (train != null) train.CancelShovelStop();
        ClearMarkers();
        RefreshUI();
        if (GameUI.Instance != null) GameUI.Instance.HideBoostMessage();
    }

    private void BeginTargetSelection()
    {
        isWaitingForGridCenter = false;
        isTargeting = true;

        Vector2Int entryCell = WorldToGrid(train.transform.position);
        if (!IsShovelEntryCell(entryCell.x, entryCell.y))
        {
            Debug.LogWarning("Shovel can only open its entry tunnel on an ordinary rail or Station cell.");
            CancelSelection();
            if (GameUI.Instance != null) GameUI.Instance.ShowBoostMessage("Shovel can only start on a rail or station", BoostMessageStyle.Warning, false, 2.5f);
            return;
        }

        ResolveAndShowValidExits();

        if (resolvedExits.Count == 0)
        {
            Debug.LogWarning("Shovel has no valid ordinary junction exit from this position.");
            CancelSelection();
            if (GameUI.Instance != null) GameUI.Instance.ShowBoostMessage("No valid tunnel exit from here", BoostMessageStyle.Warning, false, 2.5f);
            return;
        }

        if (GameUI.Instance != null) GameUI.Instance.ShowBoostMessage("Select a tunnel exit", BoostMessageStyle.Instruction, false, 2.5f);
        RefreshUI();
    }

    private void CommitExit(ResolvedExit selected)
    {
        if (!isTargeting || selected == null || (!unlimitedUses && RemainingUses <= 0)) return;

        ClearMarkers();
        isTargeting = false;
        if (GameUI.Instance != null) GameUI.Instance.HideBoostMessage();

        Vector3 entryPosition = train.transform.position;
        entryHole = CreateTunnelPortal("ShovelEntry", entryPosition);
        exitHole = CreateTunnelPortal("ShovelExit", selected.worldPosition);

        bool started = train.BeginShovelTravel(
            selected.worldPosition,
            selected.placementDirection,
            OnHeadEmerged,
            OnAllWagonsEmerged);

        if (!started)
        {
            DismissPortal(entryHole);
            DismissPortal(exitHole);
            entryHole = null;
            exitHole = null;

            train.CancelShovelStop();
            RefreshUI();
            return;
        }

        train.ClearUndoHistory();
        BoostInventoryHelper.ConsumeUse(PlayerDataService.BoostKind.Shovel, unlimitedUses, ref remainingUses);
        AudioManager.PlaySfx(SfxId.BoostUse);
        Haptics.Vibrate();
        RefreshUI();
    }

    private void OnHeadEmerged()
    {
        DismissPortal(entryHole);
        entryHole = null;

        RefreshUI();
    }

    private void OnAllWagonsEmerged()
    {
        DismissPortal(exitHole);
        exitHole = null;

        RefreshUI();
    }

    private void BuildCandidates()
    {
        candidates.Clear();
        if (levelData == null || rows == null || rows.Length != levelData.gridLength) return;

        if (levelData.shovelExits != null && levelData.shovelExits.Length > 0)
        {
            foreach (ShovelExitConfig configured in levelData.shovelExits)
            {
                if (configured == null || !IsShovelExitCell(configured.x, configured.z)) continue;
                candidates.Add(new ExitCandidate
                {
                    x = configured.x,
                    z = configured.z,
                    rotationY = configured.exitRotationY
                });
            }
            return;
        }

        // Receiving Stations are entry-only. Existing levels use their visible
        // ordinary junction dots as Shovel exits until explicit exits are authored.
        for (int z = 0; z < levelData.gridLength; z++)
        {
            for (int x = 0; x < levelData.gridWidth; x++)
            {
                if (IsPlainTrack(x, z) && CountTrackNeighbors(x, z) >= 3)
                    candidates.Add(new ExitCandidate { x = x, z = z, rotationY = -1 });
            }
        }
    }

    private void ResolveAndShowValidExits()
    {
        ClearMarkers();
        if (train == null) return;

        Vector2Int currentCell = WorldToGrid(train.transform.position);
        foreach (ExitCandidate candidate in candidates)
        {
            if (candidate.x == currentCell.x && candidate.z == currentCell.y) continue;

            Vector3 world = LevelGridUtility.GetWorldPosition(
                candidate.x,
                candidate.z,
                train.pathTrainY,
                levelData.gridWidth,
                levelData.gridLength);

            if (train.IsConsistAtPosition(world, 0.35f)) continue;
            if (HasBlockingObject(world)) continue;
            if (!TryResolvePlacementDirection(candidate, out Vector3 direction)) continue;

            ResolvedExit resolved = new ResolvedExit
            {
                candidate = candidate,
                worldPosition = world,
                placementDirection = direction
            };
            resolved.marker = CreateExitMarker(resolved);
            resolvedExits.Add(resolved);
        }
    }

    private bool TryResolvePlacementDirection(ExitCandidate candidate, out Vector3 worldDirection)
    {
        worldDirection = Vector3.zero;

        if (candidate.rotationY != -1)
        {
            Vector3 forced = LevelGridDirectionRules.RotationToWorldDirection(candidate.rotationY);

            if (!CanLeaveExit(candidate.x, candidate.z, forced)) return false;
            worldDirection = forced;
            return true;
        }

        foreach (Vector2Int gridDirection in GridDirections)
        {
            Vector3 direction = GridToWorldDirection(gridDirection);
            if (!CanLeaveExit(candidate.x, candidate.z, direction)) continue;
            worldDirection = direction;
            return true;
        }

        return false;
    }

    private bool CanLeaveExit(int exitX, int exitZ, Vector3 worldDirection)
    {
        Vector2Int forward = WorldToGridDirection(worldDirection);
        return IsTrack(exitX + forward.x, exitZ + forward.y);
    }

    private bool HasBlockingObject(Vector3 world)
    {
        Vector2Int cell = WorldToGrid(world);
        if (runtimeGrid != null && runtimeGrid.IsSpecialTrack(cell)) return true;

        Collider[] hits = Physics.OverlapSphere(world, 0.24f);
        foreach (Collider hit in hits)
        {
            if (hit.GetComponentInParent<Mineral3D>() != null)
                return true;
        }
        return false;
    }

    private GameObject CreateExitMarker(ResolvedExit resolved)
    {

        GameObject marker = new GameObject(
            $"ShovelExitMarker_{resolved.candidate.x}_{resolved.candidate.z}",
            typeof(BoostTargetMarkerView));
        marker.transform.SetParent(transform, false);
        marker.transform.position = new Vector3(
            resolved.worldPosition.x,
            pathTopY,
            resolved.worldPosition.z);

        GameplayUITheme theme = GameUI.Instance != null ? GameUI.Instance.theme : null;
        Color primary = theme != null
            ? theme.shovelTargetPrimary
            : new Color(1f, 0.62f, 0.08f, 1f);
        Color secondary = theme != null
            ? theme.shovelTargetSecondary
            : new Color(1f, 0.91f, 0.45f, 1f);
        Sprite icon = theme != null ? theme.shovelBoostIcon : null;
        BoostTargetMarkerView view = marker.GetComponent<BoostTargetMarkerView>();
        view.Initialize(
            BoostTargetMarkerStyle.ShovelExit,
            primary,
            secondary,
            resolved.placementDirection,
            icon);
        view.PlayShow();
        return marker;
    }

    private GameObject CreateTunnelPortal(string objectName, Vector3 position)
    {
        GameplayUITheme theme = GameUI.Instance != null ? GameUI.Instance.theme : null;
        Color opening = theme != null
            ? theme.tunnelOpeningColor
            : new Color(0.12f, 0.075f, 0.055f, 1f);
        Color rim = theme != null
            ? theme.tunnelRimColor
            : new Color(0.65f, 0.30f, 0.12f, 1f);
        Color glow = theme != null
            ? theme.tunnelGlowColor
            : new Color(1f, 0.40f, 0.08f, 0.35f);
        GameObject portal = TunnelPortalView.Create(
            objectName,
            new Vector3(position.x, pathTopY, position.z),
            pathTopY,
            opening,
            rim,
            glow);
        portal.transform.SetParent(transform, true);
        return portal;
    }



    private void ClearMarkers()
    {

        foreach (ResolvedExit exit in resolvedExits)
        {
            if (exit.marker == null) continue;
            BoostTargetMarkerView view = exit.marker.GetComponent<BoostTargetMarkerView>();
            if (view != null)
            {
                view.DisableInteraction();
                view.DismissAndDestroy();
            }
            else
            {
                DestroyRuntimeObject(exit.marker);
            }
        }
        resolvedExits.Clear();
    }

    private static bool IsMarkerHit(GameObject marker, Collider collider)
    {
        return marker != null && collider != null &&
            (collider.transform == marker.transform ||
             collider.transform.IsChildOf(marker.transform));
    }

    private static void DismissPortal(GameObject portal)

    {
        if (portal == null) return;
        TunnelPortalView view = portal.GetComponent<TunnelPortalView>();
        if (view != null) view.DismissAndDestroy();
        else DestroyRuntimeObject(portal);
    }


    private void RefreshUI()
    {
        if (GameUI.Instance != null) GameUI.Instance.UpdateShovelDisplay(this);
    }

    private Vector2Int WorldToGrid(Vector3 world)
    {
        if (runtimeGrid != null) return runtimeGrid.WorldToCell(world);

        float offsetX = (levelData.gridWidth - 1) * 0.5f;
        float offsetZ = (levelData.gridLength - 1) * 0.5f;
        int x = Mathf.RoundToInt(world.x + offsetX);
        int z = Mathf.RoundToInt(offsetZ - world.z);
        return new Vector2Int(x, z);
    }

    private int CountTrackNeighbors(int x, int z)
    {
        if (runtimeGrid != null)
            return runtimeGrid.CountTrackNeighbors(new Vector2Int(x, z));

        int count = 0;
        foreach (Vector2Int direction in GridDirections)
            if (IsTrack(x + direction.x, z + direction.y)) count++;
        return count;
    }

    private bool IsPlainTrack(int x, int z)
    {
        if (runtimeGrid != null) return runtimeGrid.IsPlainTrack(new Vector2Int(x, z));

        if (!IsInsideGrid(x, z)) return false;
        char cell = rows[z][x];
        return cell == '0' || cell == '8';
    }

    private bool IsStation(int x, int z)
    {
        if (runtimeGrid != null) return runtimeGrid.GetCell(new Vector2Int(x, z)) == '4';
        return IsInsideGrid(x, z) && rows[z][x] == '4';
    }

    private bool IsShovelEntryCell(int x, int z)
    {
        return IsPlainTrack(x, z) || IsStation(x, z);
    }

    private bool IsShovelExitCell(int x, int z)
    {
        return IsPlainTrack(x, z);
    }

    private bool IsTrack(int x, int z)
    {
        if (runtimeGrid != null) return runtimeGrid.IsTrack(new Vector2Int(x, z));

        if (!IsInsideGrid(x, z)) return false;
        return LevelGridCellRules.IsTrack(rows[z][x]);

    }

    private bool IsInsideGrid(int x, int z)
    {
        if (runtimeGrid != null) return runtimeGrid.IsInside(new Vector2Int(x, z));
        return x >= 0 && x < levelData.gridWidth && z >= 0 && z < levelData.gridLength;
    }

    private static Vector3 GridToWorldDirection(Vector2Int gridDirection)
    {
        return LevelGridDirectionRules.CellToWorldDirection(gridDirection);
    }

    private static Vector2Int WorldToGridDirection(Vector3 worldDirection)
    {
        return LevelGridDirectionRules.WorldToCellDelta(worldDirection);
    }

    private static void DestroyRuntimeObject(UnityEngine.Object target)
    {
        if (target == null) return;
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
