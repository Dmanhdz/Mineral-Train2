using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using System;
using System.Collections;


public enum CommandReceiptStatus { Ignored_UI, Rejected_Opposite, Buffered, Consumed_AtWaypoint, Rejected_Blocked }
public struct CommandReceipt { public CommandReceiptStatus status; public string reason; }
public enum TrainSimulationOutcome { None, Running, WaitingForDirection, SelfCollision, DeadEnd, GeometryBlocked, SetupFailed }


public partial class TrainController3D : MonoBehaviour
{
    [Range(0.1f, 0.45f)]
    public float cornerRadiusRatio = 0.42f;

    [Min(0f)]
    public float couplingClearance = 0.025f;

    public bool logBlockedMotion = false;
    public bool enableDiagnosticLog = false;
    public TrainSimulationOutcome currentOutcome = TrainSimulationOutcome.None;
        
    public sealed class TunnelTrailLeg
    {
        public List<Vector3> points;
        public float totalLength;
        public Vector3 fallbackDir;
    }

    private sealed class TunnelWagonState
    {
        public Vector3 originalScale;
        public Collider[] colliders;
        public float emergenceProgress;
        public List<TunnelTrailLeg> entryLegs;
    }

    private sealed class UndoWagonPose
    {
        public Transform wagon;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;
    }

    private sealed class UndoPickup
    {
        public Transform wagon;
        public MineralDeliveryItem mineral;
    }

    private sealed class UndoGatePose
    {
        public RuntimeLevelGrid.GateRuntimeState state;
    }

                public class UndoSnapshot
    {
        public float time;
        public float distance;
        public Vector3 headPos;
        public Quaternion headRot;
        public Vector3 headRenderPos;
        public Quaternion headRenderRot;
        public System.Collections.Generic.Dictionary<Transform, float> wagonDist = new System.Collections.Generic.Dictionary<Transform, float>();
    }

    private sealed class UndoMoveRecord
    {
        public Vector3 headStartPosition;
        public Quaternion headStartRotation;
        public Vector3 headStartRenderPos;
        public Quaternion headStartRenderRot;
        public Vector3 startDirection;
        public MagnetBoostController magnetController;
        public MagnetBoostController.RuntimeState magnetStartState;
        public readonly List<UndoSnapshot> frameSnapshots = new List<UndoSnapshot>();
        public readonly List<UndoWagonPose> wagonStartPoses = new List<UndoWagonPose>();
        public readonly List<UndoPickup> pickups = new List<UndoPickup>();
        public readonly List<UndoGatePose> gateStartPoses = new List<UndoGatePose>();
        public List<Vector3> gridTrailSnapshot;
        public System.Collections.Generic.Dictionary<int, float> cornerTrimsSnapshot;
        public System.Collections.Generic.Dictionary<int, float> playbackTrimsSnapshot;
        public int pointsDroppedSnapshot;
        public System.Collections.Generic.Dictionary<Transform, float> wagonDistancesSnapshot;
        public System.Collections.Generic.List<Vector3> routePoints = new System.Collections.Generic.List<Vector3>();
        public System.Collections.Generic.List<Vector3> futurePoints = new System.Collections.Generic.List<Vector3>();
        public float startHeadPathD;
        public float routeOriginD;
        public float cornerRadius;
        public bool hasInitialTurnCurve;
        public TrackGeometry.PathSegment initialTurnCurve;
        public float initialTurnStartD;
        public bool playbackHasInitialTurnCurve;
        public TrackGeometry.PathSegment playbackInitialTurnCurve;
        public float playbackInitialTurnStartD;
        public bool hadCommittedIncomingRoute;
    }

    public float speed = 4f;
    public float gridSize = 1f;

    [Header("=== CAO DO CHAY ===")]
    [HideInInspector] public float pathTrainY = 0.16f;
    [HideInInspector] public float bridgeTrainY = 0.87f;

    [Header("=== PROFILE A/B ===")]
    public bool useCompactProfile = true;
    public Vector3 compactHeadScaleMultiplier = new Vector3(0.9f, 0.9f, 0.9f);
    public Vector3 compactBodyScaleMultiplier = new Vector3(0.82f, 0.82f, 0.82f);
    
    private Vector3 _baselineHeadScale;
    private Vector3 _baselineBodyScale;
    
    [Header("=== TOA TÀU ===")]
    public GameObject bodySegmentPrefab;
    [Tooltip("Khoảng cách giữa các toa tàu")]
    public float headToFirstDistance = 0.87f;
    public float wagonToWagonDistance = 0.80f;

    [Header("=== MOBILE INPUT ===")]
    [Min(20f)] public float minimumSwipeDistance = 45f;
    [Range(0.2f, 1.5f)] public float maximumSwipeDuration = 0.9f;

    // --- Biến di chuyển ---
    private Vector3 currentDirection = Vector3.forward; // (0, 0, 1)
    private Vector3 bufferedDirection = Vector3.forward;
    private bool hasBufferedInput = false;
    private Vector3 targetPosition;
    private bool isMoving = false;
    private bool isGeometryBlocked = false;
    private bool shovelStopRequested = false;
    private bool shovelControlsLocked = false;
    private bool isTunneling = false;
    private float _unconsumedTime;
    private Action shovelReadyCallback;
    private bool boomerangStopRequested = false;
    private bool boomerangControlsLocked = false;
    private bool boomerangResumeOnCancel = false;
    private Action boomerangReadyCallback;
    private bool undoStopRequested = false;
    private bool undoControlsLocked = false;
    private bool undoResumeOnCancel = false;
    private bool isUndoing = false;
    private Action undoReadyCallback;
    private bool isTrackingSwipe;
    private Vector2 swipeStartPosition;
    private double swipeStartTime;

    // Vệt di chuyển để toa sau bám theo
    private List<Vector3> _gridTrail = new List<Vector3>();
    private System.Collections.Generic.Dictionary<int, float> _cornerTrims = new System.Collections.Generic.Dictionary<int, float>();
    public int _pointsDropped = 0;
    private List<Transform> _bodySegments = new List<Transform>();
    private readonly Dictionary<Transform, TunnelWagonState> _tunnelWagons =
        new Dictionary<Transform, TunnelWagonState>();
    private Vector3 tunnelExitPosition;
    private Vector3 tunnelEntryPosition;
    private Vector3 tunnelEntryDirection;
    private bool suppressPortalAtCurrentCell;
    private Action allTunnelWagonsEmergedCallback;
    private readonly Stack<UndoMoveRecord> _undoHistory = new Stack<UndoMoveRecord>();
    private UndoMoveRecord activeMoveRecord;
    private UndoMoveRecord activeSettlingRecord;
    private float _currentRecordTime;
    private MagnetBoostController magnetController;
    private RuntimeLevelGrid runtimeGrid;
    private TrainGridNavigator gridNavigator;
    private bool missingGridReported;
    private const int MaxUndoHistory = 32;

    // === TRẠNG THÁI DỠ HÀNG ===
    private bool isUnloading = false;
    private float unloadTimer = 0f;
    private UnloadStation3D currentStation = null;
    private UnloadStation3D pendingTunnelStation = null;

    public int WagonCount => _bodySegments.Count;
    public int CargoCount => _bodySegments.Count;
    public RuntimeLevelGrid RuntimeGrid => runtimeGrid;
    public bool HasUndoHistory => _undoHistory.Count > 0 || activeMoveRecord != null;
    public bool CanRequestShovel =>
        !isUnloading &&
        !isTunneling &&
        !shovelControlsLocked &&
        !shovelStopRequested &&
        !boomerangControlsLocked &&
        !boomerangStopRequested &&
        !undoControlsLocked &&
        !undoStopRequested &&
        !isUndoing &&
        _tunnelWagons.Count == 0;

    public bool HasCargoOfType(MineralType type)
    {
        foreach (Transform segment in _bodySegments)
        {
            Wagon3D wagon = segment != null ? segment.GetComponent<Wagon3D>() : null;
            if (wagon != null && wagon.mineralType == type) return true;
        }
        return false;
    }
    public bool CanRequestBoomerang =>
        !isUnloading &&
        !isTunneling &&
        !shovelControlsLocked &&
        !shovelStopRequested &&
        !boomerangControlsLocked &&
        !boomerangStopRequested &&
        !undoControlsLocked &&
        !undoStopRequested &&
        !isUndoing &&
        _tunnelWagons.Count == 0;
    public bool CanRequestUndo =>
        !isUnloading &&
        !isTunneling &&
        !shovelControlsLocked &&
        !shovelStopRequested &&
        !boomerangControlsLocked &&
        !boomerangStopRequested &&
        !undoControlsLocked &&
        !undoStopRequested &&
        !isUndoing &&
        _tunnelWagons.Count == 0 &&
        HasUndoHistory;
    public bool CanActivateMagnet =>
        !isUnloading &&
        !isTunneling &&
        !shovelControlsLocked &&
        !shovelStopRequested &&
        !boomerangControlsLocked &&
        !boomerangStopRequested &&
        !undoControlsLocked &&
        !undoStopRequested &&
        !isUndoing &&
        _tunnelWagons.Count == 0;
    public bool CanMagnetAttract => isMoving && CanActivateMagnet;

    public void ConfigureGrid(RuntimeLevelGrid grid)
    {
        runtimeGrid = grid;
        gridNavigator = grid != null ? new TrainGridNavigator(grid) : null;
        if (grid != null) gridSize = grid.TileSize;
        missingGridReported = false;
    }

    private bool EnsureGridNavigator()
    {
        if (gridNavigator != null) return true;

        RuntimeLevelGrid parentGrid = GetComponentInParent<RuntimeLevelGrid>();
        if (parentGrid != null)
        {
            ConfigureGrid(parentGrid);
            return true;
        }

        if (!missingGridReported)
        {
            missingGridReported = true;
            Debug.LogError("TrainController3D requires RuntimeLevelGrid for navigation.", this);
        }
        return false;
    }


    public bool ValidateAndClearSetupFailed(TrainSimulationOutcome targetOutcome = TrainSimulationOutcome.WaitingForDirection)
    {
        if (currentOutcome != TrainSimulationOutcome.SetupFailed) return true;
        
        foreach (Transform wagon in _bodySegments)
        {
            if (wagon == null) continue;
            if (!_wagonCurrentDistances.TryGetValue(wagon, out float d))
            {
                if (enableDiagnosticLog) UnityEngine.Debug.LogError($"[Recovery Failed] Wagon {wagon.name} missing D cursor after repair. Validation aborted.");
                return false;
            }
            if (float.IsNaN(d) || float.IsInfinity(d))
            {
                if (enableDiagnosticLog) UnityEngine.Debug.LogError($"[Recovery Failed] Wagon {wagon.name} has InvalidNumericCursor {d} after repair. Validation aborted.");
                return false;
            }
        }
        
        currentOutcome = targetOutcome;
        return true;
    }

    private void Start()
    {
        _baselineHeadScale = transform.localScale;
        if (bodySegmentPrefab != null) _baselineBodyScale = bodySegmentPrefab.transform.localScale;
        
        if (useCompactProfile)
        {
            transform.localScale = Vector3.Scale(_baselineHeadScale, compactHeadScaleMultiplier);
            if (enableDiagnosticLog) UnityEngine.Debug.Log($"[Profile] Applied compactHeadScaleMultiplier {compactHeadScaleMultiplier} -> {transform.localScale}");
        }
        EnsureGridNavigator();
        if (Application.isPlaying && GetComponent<LocomotiveSteamVfx>() == null)
            gameObject.AddComponent<LocomotiveSteamVfx>();
        // Khởi tạo hướng đi mặc định từ Rotation của Transform (được xoay sẵn bởi LevelBuilder)
        currentDirection = CardinalHeading(transform.forward);
        bufferedDirection = currentDirection;

        // Khởi tạo vị trí
        if (gridNavigator != null)
        {
            Vector3 snapped = gridNavigator.SnapToGrid(transform.position);
            snapped.y = gridNavigator.IsBridge(transform.position) && RuntimeGrid.IsOverpassDirection(transform.position, transform.forward) ? bridgeTrainY : pathTrainY;
            transform.position = snapped;

            List<Vector3> startValidDirs = GetValidDirections(transform.position);
            if (startValidDirs.Count > 0 && !startValidDirs.Contains(currentDirection))
            {
                Vector3 alignedDir = startValidDirs.Contains(-currentDirection) ? -currentDirection : startValidDirs[0];
                transform.rotation = Quaternion.LookRotation(alignedDir, Vector3.up);
                currentDirection = alignedDir;
                bufferedDirection = alignedDir;
                snapped.y = gridNavigator.IsBridge(transform.position) && RuntimeGrid.IsOverpassDirection(transform.position, transform.forward) ? bridgeTrainY : pathTrainY;
                transform.position = snapped;
            }
        }
        targetPosition = transform.position;
        _gridTrail.Add(transform.position);

        // Bắt đầu game sẽ đứng yên chờ người chơi bấm phím
        currentOutcome = TrainSimulationOutcome.WaitingForDirection;
        isMoving = false;
            isGeometryBlocked = false;
}

    private void Update()
    {
        _motionTickId++;
        _unconsumedTime = SimulationClock.DeltaTime;
        if (isTunneling || shovelControlsLocked || boomerangControlsLocked || undoControlsLocked || isUndoing) return;
        if (!SimulationClock.isSimulating && GameManager.Instance != null && (GameManager.Instance.isGameOver || GameManager.Instance.isLevelComplete)) return;
        if (currentOutcome == TrainSimulationOutcome.SelfCollision || currentOutcome == TrainSimulationOutcome.DeadEnd || currentOutcome == TrainSimulationOutcome.SetupFailed) return;

        if (pendingTunnelStation != null && _tunnelWagons.Count == 0)
        {
            if (!BeginStationUnloading(pendingTunnelStation))
            {
                pendingTunnelStation = null;
                ProcessNextWaypoint();
            }
        }

        HandleInput();

        RunMotionPhase();
    }

                                

                private System.Collections.Generic.Dictionary<Transform, float> _wagonCurrentDistances = new System.Collections.Generic.Dictionary<Transform, float>();

    
    

    

    

    

    

    

                


    
    
    
    


        

    

                
    private System.Collections.Generic.List<TrackGeometry.PathSegment> _currentPathSegments;

    


            private struct WagonPlan
    {
        public float dist;
        
        public Vector3 pos;
        public Quaternion rot;
    }

        

    private float GetAvailableTrailDistance()
    {
        float distance = 0f;
        Vector3 currentPoint = transform.position;
        for (int i = 0; i < _gridTrail.Count; i++)
        {
            Vector3 nextPoint = _gridTrail[i];
            distance += Vector3.Distance(currentPoint, nextPoint);
            currentPoint = nextPoint;
        }
        return distance;
    }



    private void EndStationUnloading()
    {
        isUnloading = false;
        currentStation = null;
        ProcessNextWaypoint();
    }

    private void HandleUnloading()
    {
        if (currentStation == null || currentStation.boatQueue == null)
        {
            EndStationUnloading();
            return;
        }

        MineralType? nextRequiredNullable = currentStation.boatQueue.GetNextRequiredCargoType();
        if (nextRequiredNullable == null) { EndStationUnloading(); return; }
        MineralType nextRequired = nextRequiredNullable.Value;
        if (!HasCargoOfType(nextRequired))
        {
            EndStationUnloading();
            return;
        }

        unloadTimer += SimulationClock.DeltaTime;
        if (unloadTimer >= 0.5f) // Cứ 0.5s xả 1 toa
        {
            unloadTimer = 0f;
            
            Boat3D boat = currentStation.GetCurrentBoat();
            if (boat == null || boat.isSailingAway) 
            {
                if (currentStation.boatQueue.IsFinished())
                {
                    EndStationUnloading();
                }
                return;
            }

            MineralType requiredType = boat.acceptedMineralType;
            int wagonIndexToRemove = -1;
            Color cargoColor = Color.white;

            // Tìm toa cuối cùng khớp màu
            for (int i = _bodySegments.Count - 1; i >= 0; i--)
            {
                Wagon3D wagon = _bodySegments[i].GetComponent<Wagon3D>();
                if (wagon != null && wagon.mineralType == requiredType)
                {
                    wagonIndexToRemove = i;
                    cargoColor = wagon.mineralColor;
                    break;
                }
            }

            MineralDeliveryItem delivery = new MineralDeliveryItem(requiredType, cargoColor);
            if (wagonIndexToRemove != -1 && currentStation != null &&
                currentStation.TryReceiveMineral(delivery, out Boat3D deliveredBoat, out int landedSlot))
            {
                // Xoá toa (kể cả khi toa đuôi vẫn đang trồi lên từ hầm)
                Transform wagonToDestroy = _bodySegments[wagonIndexToRemove];
                bool wasInTunnel = _tunnelWagons.TryGetValue(wagonToDestroy, out TunnelWagonState tunnelState);
                if (wasInTunnel)
                {
                    _tunnelWagons.Remove(wagonToDestroy);
                    wagonToDestroy.position = transform.position;
                    wagonToDestroy.localScale = tunnelState.originalScale;
                }
                _wagonCurrentDistances.Remove(wagonToDestroy);
                PlaySuccessfulDelivery(wagonToDestroy, deliveredBoat, landedSlot);
                _bodySegments.RemoveAt(wagonIndexToRemove);
                _idleSettlingComplete = false;
                Destroy(wagonToDestroy.gameObject);
                if (wasInTunnel && _tunnelWagons.Count == 0)
                {
                    System.Action callback = allTunnelWagonsEmergedCallback;
                    allTunnelWagonsEmergedCallback = null;
                    callback?.Invoke();
                }
            }
            else
            {
                // Không thể giao cargo cho receiver hiện tại.
                // Rejection must use the same resume/branch-consumption path as
                // every other unload exit; otherwise the head remains idle.
                EndStationUnloading();
            }
        }
    }


    public Vector3? programmaticInput = null;

    /// <summary>Read-only accessor for test and diagnostic use.</summary>
        public bool IsMoving => isMoving;

    /// <summary>True while the runtime is resolving timed Station deliveries.</summary>
    public bool IsUnloading => isUnloading;

    /// <summary>True while one or more wagons are still transiting or emerging from a tunnel.</summary>
    public bool HasTunnelWagons => _tunnelWagons.Count > 0;

    /// <summary>Current logical grid direction for test snapshot comparison.</summary>
    public Vector3 CurrentDirection => currentDirection;

    /// <summary>Read-only list of attached wagon transforms.</summary>
    public IReadOnlyList<Transform> BodySegments => _bodySegments;

    /// <summary>True when the train can accept a direction decision right now.</summary>
    public bool IsReadyForDecision =>
        !isMoving && !isUnloading && !isTunneling && !isUndoing && !isGeometryBlocked &&
        currentOutcome != TrainSimulationOutcome.SelfCollision &&
        currentOutcome != TrainSimulationOutcome.DeadEnd;

    /// <summary>Returns a copy of the cargo mineral types currently loaded on attached wagons.</summary>
    public List<MineralType> GetLoadedCargoTypes()
    {
        var cargo = new List<MineralType>(_bodySegments.Count);
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            Transform seg = _bodySegments[i];
            if (seg == null) continue;
            Wagon3D wagon = seg.GetComponent<Wagon3D>();
            if (wagon != null)
                cargo.Add(wagon.mineralType);
        }
        return cargo;
    }

    /// <summary>Submit a cardinal direction programmatically (for PlayMode tests).
    /// Unlike programmaticInput, this is only consumed when the train is idle at a junction.</summary>
    public void SubmitProgrammaticDirection(Vector3 direction)
    {
        if (LevelStartCardUI.IsVisible || SceneLoadingScreen.IsActive || GameplayTutorialUI.IsObstacleIntroVisible) return;
        programmaticInput = direction;
    }

    private void HandleInput()
    {
        if (LevelStartCardUI.IsVisible || SceneLoadingScreen.IsActive || GameplayTutorialUI.IsObstacleIntroVisible)
        {
            programmaticInput = null;
            isTrackingSwipe = false;
            return;
        }
        Vector3 input = Vector3.zero;
        if (programmaticInput.HasValue)
        {
            input = programmaticInput.Value;
            programmaticInput = null;
        }
        else
        {
            input = ReadKeyboardDirection();
            if (input == Vector3.zero) input = ReadSwipeDirection();
        }


        if (input == Vector3.zero) return;

        SubmitDirection(input);
    }

    private Vector3 ReadKeyboardDirection()
    {
        if (Keyboard.current == null) return Vector3.zero;

        Vector3 dir = Vector3.zero;
        if (Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame)
            dir = Vector3.forward;
        else if (Keyboard.current.sKey.wasPressedThisFrame || Keyboard.current.downArrowKey.wasPressedThisFrame)
            dir = Vector3.back;
        else if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame)
            dir = Vector3.left;
        else if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame)
            dir = Vector3.right;
            
        if (enableDiagnosticLog && dir != Vector3.zero) Debug.Log($"[Diagnostic] Keyboard input recognized: {dir}");
        return dir;
    }

    private Vector3 ReadSwipeDirection()
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return Vector3.zero;

        Vector2 pointerPosition = pointer.position.ReadValue();
        if (pointer.press.wasPressedThisFrame)
        {
            isTrackingSwipe = !IsScreenPositionOverUI(pointerPosition);
            if (isTrackingSwipe)
            {
                swipeStartPosition = pointerPosition;
                swipeStartTime = Time.unscaledTimeAsDouble;
            }
            return Vector3.zero;
        }

        if (!isTrackingSwipe || !pointer.press.wasReleasedThisFrame) return Vector3.zero;

        isTrackingSwipe = false;
        double duration = Time.unscaledTimeAsDouble - swipeStartTime;
        if (duration > maximumSwipeDuration) return Vector3.zero;

        float adaptiveThreshold = Mathf.Clamp(
            Mathf.Min(Screen.width, Screen.height) * 0.045f,
            minimumSwipeDistance,
            minimumSwipeDistance * 2.2f);
        return GetCardinalDirectionFromSwipe(pointerPosition - swipeStartPosition, adaptiveThreshold);
    }

    public static Vector3 GetCardinalDirectionFromSwipe(Vector2 delta, float minimumDistance)
    {
        if (delta.magnitude < Mathf.Max(1f, minimumDistance)) return Vector3.zero;
        if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
            return delta.x > 0f ? Vector3.right : Vector3.left;
        return delta.y > 0f ? Vector3.forward : Vector3.back;
    }

    private static bool IsScreenPositionOverUI(Vector2 screenPosition, ref GameObject hitObject)
    {
        if (EventSystem.current == null) return false;

        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        {
            position = screenPosition
        };
        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerData, results);
        if (results.Count > 0)
        {
            hitObject = results[0].gameObject;
            return true;
        }
        return false;
    }
    
    private static bool IsScreenPositionOverUI(Vector2 screenPosition)
    {
        GameObject dummy = null;
        return IsScreenPositionOverUI(screenPosition, ref dummy);
    }

    private CommandReceipt SubmitDirection(Vector3 input)
    {
        if (isUnloading)
        {
            if (enableDiagnosticLog) Debug.Log($"[Diagnostic] SubmitDirection: Input {input} buffered. Reason: isUnloading = true");
            bufferedDirection = input;
            hasBufferedInput = true;
            return new CommandReceipt { status = CommandReceiptStatus.Buffered, reason = "isUnloading" };
        }

        bool hasMovingHistory = HasIncomingMotion();
        // After a branch is committed, new input belongs to the next choice.
        // The logical heading still points into this waypoint until arrival.
        Vector3 inputHeading = currentDirection;
        if (_isBranchCommitted && _committedNextDirection.sqrMagnitude > 0.5f &&
            Vector3.Distance(_committedTargetPosition, targetPosition) < 0.001f)
            inputHeading = _committedNextDirection;
        if (isMoving && hasMovingHistory && input == -inputHeading)
        {
            if (enableDiagnosticLog) Debug.Log($"[Diagnostic] SubmitDirection: Input {input} rejected. Reason: Opposite to committed movement {inputHeading}");
            return new CommandReceipt { status = CommandReceiptStatus.Rejected_Opposite, reason = "Opposite to current movement" };
        }

        bufferedDirection = input;
        hasBufferedInput = true;

        bool atLogicWaypoint = _gridTrail.Count > 0 && Vector3.Distance(transform.position, _gridTrail[0]) < 0.001f;

        if (!isMoving || (isGeometryBlocked && atLogicWaypoint) || (!hasMovingHistory && atLogicWaypoint))
        {
            System.Collections.Generic.List<Vector3> validDirs = GetValidDirections(transform.position);
            // A record can exist before any displacement. Preserve the initial
            // facing policy until real movement, not a rebased absolute D.
            // When at spawn with no consist behind the head, any valid track exit is permitted.
            if (hasMovingHistory || _bodySegments.Count > 0)
            {
                Vector3 incoming = hasMovingHistory ? currentDirection : (_initialChoiceFacingCaptured ? _initialChoiceFacing : currentDirection);
                validDirs.Remove(-CardinalHeading(incoming));
            }
            Vector3 bridgeDirection = CardinalHeading(currentDirection.sqrMagnitude > 0.5f ? currentDirection : transform.forward);
            if (gridNavigator != null && gridNavigator.IsBridge(transform.position) && validDirs.Contains(bridgeDirection))
            {
                validDirs.Clear();
                validDirs.Add(bridgeDirection);
            }

            if (validDirs.Contains(input))
            {
                if (IsBlockedCorridorChoice(transform.position, input, validDirs))
                {
                    hasBufferedInput = false;
                    if (enableDiagnosticLog) Debug.Log($"[Diagnostic] SubmitDirection: Input {input} rejected. Reason: Corridor leads to blocked gate/tunnel ahead.");
                    return new CommandReceipt { status = CommandReceiptStatus.Rejected_Blocked, reason = "Blocked by directional obstacle ahead" };
                }
                InitializeMotionVisual();
                TrackGeometry.PathSegment initialCurve = default;
                bool needsCurve = false;
                if (IsInputTargetOccupied(input))
                {
                    if (!isMoving && hasMovingHistory)
                    {
                        FinalizeActiveMove();
                        currentOutcome = TrainSimulationOutcome.SelfCollision;
                        if (!SimulationClock.isSimulating && GameManager.Instance != null)
                            GameManager.Instance.TriggerGameOver("Tàu đâm vào toa của chính nó!");
                        isMoving = false;
                        isGeometryBlocked = false;
                        hasBufferedInput = false;
                        return new CommandReceipt { status = CommandReceiptStatus.Consumed_AtWaypoint, reason = "SelfCollision into occupied target" };
                    }
                    return new CommandReceipt { status = CommandReceiptStatus.Buffered, reason = "Occupied target" };
                }
                if (!hasMovingHistory && !TryPrepareInitialTurn(input, out initialCurve, out needsCurve))
                    return new CommandReceipt { status = CommandReceiptStatus.Buffered, reason = "Unsafe initial heading sweep" };
                if (enableDiagnosticLog) Debug.Log($"[Diagnostic] SubmitDirection: Input {input} ACCEPTED! State: isMoving={isMoving}, isGeometryBlocked={isGeometryBlocked}, atLogicWaypoint={atLogicWaypoint}, isUnloading={isUnloading}");
                if (activeMoveRecord == null) BeginMoveRecord();
                if (!hasMovingHistory && !_initialChoiceFacingCaptured)
                {
                    _initialChoiceFacing = currentDirection;
                    _initialChoiceFacingCaptured = true;
                }
                currentDirection = input;
                hasBufferedInput = false;

                if (!hasMovingHistory)
                {
                    _hasInitialTurnCurve = needsCurve;
                    _initialTurnCurve = initialCurve;
                    _initialTurnStartD = _headPathD;
                    _pathKeyValid = false;
                }

                CalculateNextTarget();
                currentOutcome = TrainSimulationOutcome.Running;
                isMoving = true;
                
                isGeometryBlocked = false;
                _blockedFramesCount = 0;
                _blockedMotionReported = false;
                return new CommandReceipt { status = CommandReceiptStatus.Consumed_AtWaypoint, reason = "ACCEPTED" };
            }
            else
            {
                if (enableDiagnosticLog) 
                {
                    string dirs = string.Join(", ", validDirs);
                    Debug.Log($"[Diagnostic] SubmitDirection: Input {input} buffered/waiting. Reason: Not in valid directions ({dirs}). Logical Position: {transform.position}");
                }
                return new CommandReceipt { status = CommandReceiptStatus.Buffered, reason = "Not in valid directions" };
            }
        }
        else
        {
            if (enableDiagnosticLog)
            {
                Debug.Log($"[Diagnostic] SubmitDirection: Input {input} buffered/waiting. Reason: Train is moving ({isMoving}) AND not blocked at logic waypoint (blocked: {isGeometryBlocked}, atWaypoint: {atLogicWaypoint}). Logical Position: {transform.position}");
            }
            return new CommandReceipt { status = CommandReceiptStatus.Buffered, reason = "Train is moving" };
        }
    }
    
    public CommandReceipt SubmitTestCommand(Vector3 direction)
    {
        return SubmitDirection(direction);
    }

                            

    private bool CheckBodyCollision()
    {
        if (_bodySegments.Count == 0) return false;

        // Quét tất cả các toa tàu (trừ toa đầu tiên đôi khi nằm sát đuôi khi vừa sinh ra)
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            if (_bodySegments[i] == null || _tunnelWagons.ContainsKey(_bodySegments[i])) continue;

            // Bỏ qua nếu chênh lệch độ cao quá lớn (vd: 1 phần trên cầu, 1 phần dưới cầu)
            if (Mathf.Abs(transform.position.y - _bodySegments[i].position.y) > 0.2f)
                continue;

            float dist = Vector3.Distance(transform.position, _bodySegments[i].position);
            if (dist < 0.3f)
            {
                currentOutcome = TrainSimulationOutcome.SelfCollision;
                if (!SimulationClock.isSimulating && GameManager.Instance != null) GameManager.Instance.TriggerGameOver("Tàu đâm vào toa của chính nó!");
                isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;
                // TODO: Gọi UI Game Over ở đây sau
                return true;
            }
        }
        return false;
    }

        private void OnArriveAtGridPoint()
    {
        // Trail insert and snapshot are now done in MoveAll.
        float maxDist = GetMaxOccupiedTrailDistance();
        if (!float.IsNaN(maxDist))
        {
            float maxDistanceToKeep = maxDist + 3.0f;
            float accum = 0f;
            for (int i = 0; i < _gridTrail.Count - 1; i++)
            {
                accum += Vector3.Distance(_gridTrail[i], _gridTrail[i+1]);
                if (accum > maxDistanceToKeep)
                {
                    // Keep the far endpoint of the segment crossing the retention
                    // boundary. Its near endpoint may still be ahead of an occupied
                    // fillet, so dropping that incoming leg changes poses at fixed D.
                    int keepCount = i + 2;
                    float removedPrefixD = 0f;

                    for (int j = keepCount; j < _gridTrail.Count; j++)
                        removedPrefixD += Vector3.Distance(_gridTrail[j - 1], _gridTrail[j]);

                    _routeOriginD += removedPrefixD;
                    int droppedCount = _gridTrail.Count - keepCount;
                    _pointsDropped += droppedCount;
                    _gridTrail.RemoveRange(keepCount, droppedCount);
                    _pathKeyValid = false;
                    break;
                }
            }
        }
        else
        {
            if (enableDiagnosticLog) UnityEngine.Debug.LogWarning("[Invariant Violation] History pruning skipped due to missing cursor. Rest of arrival will proceed normally.");
        }

        if (shovelStopRequested)
        {
            FinalizeActiveMove();
            isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;
            shovelStopRequested = false;
            shovelControlsLocked = true;
            Action ready = shovelReadyCallback;
            shovelReadyCallback = null;
            ready?.Invoke();
            return;
        }

        if (boomerangStopRequested)
        {
            FinalizeActiveMove();
            isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;
            boomerangStopRequested = false;
            boomerangControlsLocked = true;
            Action ready = boomerangReadyCallback;
            boomerangReadyCallback = null;
            ready?.Invoke();
            return;
        }

        if (undoStopRequested)
        {
            FinalizeActiveMove();
            isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;
            undoStopRequested = false;
            undoControlsLocked = true;
            Action ready = undoReadyCallback;
            undoReadyCallback = null;
            ready?.Invoke();
            return;
        }

        CheckMinerals();

        UnloadStation3D station = gridNavigator != null ? gridNavigator.GetStation(transform.position) : null;
        if (station != null && _bodySegments.Count > 0)
        {
            if (BeginStationUnloading(station))
            {
                FinalizeActiveMove();
                return;
            }
        }

        if (gridNavigator != null)
        {
            float tailClearDelay = !SimulationClock.isSimulating && _bodySegments.Count > 0
                ? Mathf.Clamp((_bodySegments.Count * BaseGap(false)) / Mathf.Max(speed, 1f), 0f, 0.45f)
                : 0f;
            gridNavigator.NotifyTrainEntered(transform.position, tailClearDelay);
        }

        if (!suppressPortalAtCurrentCell &&
            gridNavigator != null &&
            gridNavigator.TryGetTunnelDestination(
                transform.position,
                currentDirection,
                out Vector2Int portalSrcCell,
                out Vector2Int portalDestCell,
                out Vector3 portalDestWorld,
                out Vector3 portalExitDir,
                out bool portalIsJunction,
                out bool portalIsDeadEnd))
        {
            RelocateThroughPairedTunnel(
                portalSrcCell,
                portalDestCell,
                portalDestWorld,
                portalExitDir,
                portalIsJunction,
                portalIsDeadEnd);
            return;
        }
        suppressPortalAtCurrentCell = false;

        List<Vector3> validDirs = GetValidDirections(transform.position);
        validDirs.Remove(-currentDirection);

        bool onBridge = gridNavigator != null && gridNavigator.IsBridge(transform.position);

        if (onBridge && validDirs.Contains(currentDirection))
        {
            validDirs.Clear();
            validDirs.Add(currentDirection);
        }

        Vector3 committedDir = Vector3.zero;
        if (_isBranchCommitted && Vector3.Distance(_committedTargetPosition, targetPosition) < 0.001f)
        {
            committedDir = _committedNextDirection;
        }

        if (validDirs.Count > 1)
        {
            if (committedDir.sqrMagnitude > 0.5f && validDirs.Contains(committedDir) &&
                !IsBlockedCorridorChoice(transform.position, committedDir, validDirs))
            {
                FinalizeActiveMove();
                BeginMoveRecord();
                currentDirection = committedDir;
                if (hasBufferedInput && bufferedDirection == currentDirection) hasBufferedInput = false;
                CalculateNextTarget();
            }
            else if (hasBufferedInput && validDirs.Contains(bufferedDirection) &&
                     !IsBlockedCorridorChoice(transform.position, bufferedDirection, validDirs))
            {
                FinalizeActiveMove();
                BeginMoveRecord();
                currentDirection = bufferedDirection;
                hasBufferedInput = false;
                CalculateNextTarget();
            }
            else
            {
                if (hasBufferedInput && validDirs.Contains(bufferedDirection) &&
                    IsBlockedCorridorChoice(transform.position, bufferedDirection, validDirs))
                    hasBufferedInput = false;
                FinalizeActiveMove();
                isMoving = false;
                isGeometryBlocked = false;
                currentOutcome = TrainSimulationOutcome.WaitingForDirection;
            }
        }
        else if (validDirs.Count == 1)
        {
            currentDirection = validDirs[0];
            if (hasBufferedInput && bufferedDirection == currentDirection)
                hasBufferedInput = false;
            CalculateNextTarget();
        }
        else
        {
            FinalizeActiveMove();
            currentOutcome = TrainSimulationOutcome.DeadEnd;
            if (!SimulationClock.isSimulating && GameManager.Instance != null) GameManager.Instance.TriggerGameOver("Tàu lao vào ngõ cụt!");
            isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;
        }
    }

    private List<Vector3> GetValidDirections(Vector3 worldPos)
    {
        return EnsureGridNavigator()
            ? gridNavigator.GetValidDirections(worldPos)
            : new List<Vector3>();
    }

    private bool IsBlockedCorridorChoice(Vector3 worldPos, Vector3 candidateDir, List<Vector3> availableDirs)
    {
        if (gridNavigator == null || availableDirs == null || availableDirs.Count <= 1)
            return false;
        if (!gridNavigator.LeadsToBlockedCorridorDeadEnd(worldPos, candidateDir))
            return false;

        for (int i = 0; i < availableDirs.Count; i++)
        {
            if (Vector3.Dot(availableDirs[i], candidateDir) > 0.9f) continue;
            if (!gridNavigator.LeadsToBlockedCorridorDeadEnd(worldPos, availableDirs[i]))
                return true;
        }

        return false;
    }

        private void CalculateNextTarget()
    {
        _isBranchCommitted = false;
        if (!EnsureGridNavigator())
        {
            targetPosition = transform.position;
            isMoving = false;
            isGeometryBlocked = false;
            return;
        }

        targetPosition = gridNavigator.CalculateNextTarget(
            transform.position,
            currentDirection,
            pathTrainY,
            bridgeTrainY);
            
        if (enableDiagnosticLog)
        {
            Debug.Log($"[Diagnostic] CalculateNextTarget: From {transform.position} along {currentDirection} -> targetPosition {targetPosition}");
            if (Vector3.Distance(transform.position, targetPosition) < 0.001f)
            {
                Debug.Log($"[Diagnostic] CalculateNextTarget ERROR: Target is same as current! This will cause mapping not advancing.");
            }
        }
    }

        private void UpdateRotation(Transform t, Vector3 dir, bool instant = false, float dt = 0f)
    {
        if (dir != Vector3.zero)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            if (instant) t.rotation = targetRot;
            else t.rotation = Quaternion.Lerp(t.rotation, targetRot, dt * 15f);
        }
    }

    private void UpdateSegmentLayer(GameObject segment, Vector3 moveDir)
    {
        if (EnsureGridNavigator()) gridNavigator.UpdateSegmentLayer(segment, moveDir);
    }

        private void BeginMoveRecord()
    {
        if (activeMoveRecord != null || isUndoing || _tunnelWagons.Count > 0) return;

        activeSettlingRecord = null;
        _currentRecordTime = 0f;

        UndoMoveRecord record = new UndoMoveRecord
        {
            headStartPosition = transform.position,
            headStartRotation = transform.rotation,
            headStartRenderPos = HeadVisualPosition,
            headStartRenderRot = _headVisualRotation,
            startDirection = currentDirection
        };

        if (magnetController != null)
        {
            record.magnetController = magnetController;
            record.magnetStartState = magnetController.CaptureRuntimeState();
        }

        foreach (Transform wagon in _bodySegments)
        {
            if (wagon == null) continue;
            record.wagonStartPoses.Add(new UndoWagonPose
            {
                wagon = wagon,
                position = wagon.position,
                rotation = wagon.rotation,
                scale = wagon.localScale
            });
        }

        if (gridNavigator != null)
        {
            foreach (var gateState in gridNavigator.CaptureGateStates())
            {
                record.gateStartPoses.Add(new UndoGatePose
                {
                    state = gateState
                });
            }
        }

        record.gridTrailSnapshot = new System.Collections.Generic.List<Vector3>(_gridTrail);
        record.cornerTrimsSnapshot = new System.Collections.Generic.Dictionary<int, float>(_cornerTrims);
        record.pointsDroppedSnapshot = _pointsDropped;
        record.wagonDistancesSnapshot = new System.Collections.Generic.Dictionary<Transform, float>(_wagonCurrentDistances);
        record.startHeadPathD = _headPathD;
        record.routeOriginD = _routeOriginD;
        record.hasInitialTurnCurve = _hasInitialTurnCurve;
        record.initialTurnCurve = _initialTurnCurve;
        record.initialTurnStartD = _initialTurnStartD;
        record.hadCommittedIncomingRoute = HasIncomingMotion();
        record.cornerRadius = CornerRadius;

        activeMoveRecord = record;
        RecordFrameSnapshot();
    }

                    private void RecordFrameSnapshot()
    {
        UndoMoveRecord targetRecord = activeMoveRecord ?? activeSettlingRecord;
        if (targetRecord == null) return;

        Vector3 headPos = transform.position;
        Quaternion headRot = transform.rotation;
        float distance = 0f;

        if (targetRecord.frameSnapshots.Count > 0)
        {
            UndoSnapshot last = targetRecord.frameSnapshots[targetRecord.frameSnapshots.Count - 1];
            float delta = Vector3.Distance(last.headPos, headPos);
            distance = last.distance + delta;

            if (targetRecord.frameSnapshots.Count >= 2 &&
                Vector3.Distance(headPos, targetPosition) > 0.0005f &&
                (_currentRecordTime - last.time) < 0.012f &&
                delta < 0.025f)
            {
                return;
            }

            bool stateChanged = false;
            if (delta > 0.0001f || Quaternion.Angle(last.headRot, headRot) > 0.1f)
            {
                stateChanged = true;
            }
            else
            {
                for (int i = 0; i < _bodySegments.Count; i++)
                {
                    Transform w = _bodySegments[i];
                    if (w == null) continue;
                    if (_wagonCurrentDistances.TryGetValue(w, out float wd))
                    {
                        if (!last.wagonDist.TryGetValue(w, out float lastWd) || Mathf.Abs(lastWd - wd) > 0.0001f)
                        {
                            stateChanged = true;
                            break;
                        }
                    }
                }
            }

            if (!stateChanged) return;
        }

        UndoSnapshot snap = new UndoSnapshot
        {
            time = _currentRecordTime,
            distance = distance,
            headPos = headPos,
            headRot = headRot,
            headRenderPos = HeadVisualPosition,
            headRenderRot = _headVisualRotation,
            wagonDist = new Dictionary<Transform, float>(_bodySegments.Count)
        };

        for (int i = 0; i < _bodySegments.Count; i++)
        {
            Transform w = _bodySegments[i];
            if (w == null) continue;
            if (_wagonCurrentDistances.TryGetValue(w, out float wd))
                snap.wagonDist[w] = wd;
        }
        targetRecord.frameSnapshots.Add(snap);
    }

    private void RegisterActivePickup(Transform wagon, MineralDeliveryItem mineral)
    {
        if (activeMoveRecord == null || wagon == null) return;
        activeMoveRecord.pickups.Add(new UndoPickup
        {
            wagon = wagon,
            mineral = mineral
        });
    }

                    private void FinalizeActiveMove()
    {
        if (activeMoveRecord == null) return;

        RecordFrameSnapshot();

        activeMoveRecord.futurePoints.Clear();
        Vector3 lastRecorded = activeMoveRecord.routePoints.Count > 0
            ? activeMoveRecord.routePoints[activeMoveRecord.routePoints.Count - 1]
            : (activeMoveRecord.gridTrailSnapshot != null && activeMoveRecord.gridTrailSnapshot.Count > 0
                ? activeMoveRecord.gridTrailSnapshot[0]
                : transform.position);
        if (Vector3.Distance(lastRecorded, targetPosition) > 0.00001f)
        {
            activeMoveRecord.futurePoints.Add(targetPosition);
            lastRecorded = targetPosition;
        }
        for (int i = 0; i < _lookaheadPoints.Count; i++)
        {
            Vector3 p = _lookaheadPoints[i];
            if (Vector3.Distance(lastRecorded, p) > 0.00001f)
            {
                activeMoveRecord.futurePoints.Add(p);
                lastRecorded = p;
            }
        }

        bool completedMovement = activeMoveRecord.frameSnapshots.Count > 1;
        if (completedMovement || activeMoveRecord.pickups.Count > 0)
        {
            _undoHistory.Push(activeMoveRecord);
            TrimUndoHistory();
        }

        activeSettlingRecord = activeMoveRecord;
        activeMoveRecord = null;

        if (completedMovement)
            magnetController?.OnMoveCompleted();
    }

    private void TrimUndoHistory()
    {
        if (_undoHistory.Count <= MaxUndoHistory) return;

        UndoMoveRecord[] newestFirst = _undoHistory.ToArray();
        _undoHistory.Clear();
        int keep = Mathf.Min(MaxUndoHistory, newestFirst.Length);
        for (int i = keep - 1; i >= 0; i--)
            _undoHistory.Push(newestFirst[i]);
    }

        public void ClearUndoHistory()
    {
        activeMoveRecord = null;
        activeSettlingRecord = null;
        _undoHistory.Clear();
    }

    public bool RequestUndoStop(Action onReady)
    {
        if (!CanRequestUndo || onReady == null) return false;

        hasBufferedInput = false;
        undoResumeOnCancel = isMoving;
        if (isMoving)
        {
            undoStopRequested = true;
            undoReadyCallback = onReady;
        }
        else
        {
            FinalizeActiveMove();
            if (_undoHistory.Count == 0) return false;
            undoControlsLocked = true;
            onReady.Invoke();
        }
        return true;
    }

    public void CancelUndoStop()
    {
        bool shouldResume = undoResumeOnCancel;
        undoStopRequested = false;
        undoControlsLocked = false;
        undoResumeOnCancel = false;
        undoReadyCallback = null;

        if (shouldResume && !isMoving && currentDirection != Vector3.zero)
        {
            List<Vector3> validDirections = GetValidDirections(transform.position);
            if (validDirections.Contains(currentDirection))
            {
                CalculateNextTarget();
                currentOutcome = TrainSimulationOutcome.Running;
                isMoving = true;
            }
        }
    }

        public bool BeginUndoLastMove(System.Action onComplete)
    {
        if (!undoControlsLocked || isUndoing || _undoHistory.Count == 0) return false;
        activeSettlingRecord = null;
        StartCoroutine(UndoLastMoveRoutine(_undoHistory.Pop(), onComplete));
        return true;
    }

    
    private static Vector3 EvaluatePositionOnTrail(System.Collections.Generic.List<Vector3> trail, float distance)
    {
        if (trail == null || trail.Count == 0) return Vector3.zero;

        Vector3 currentPoint = trail[0];
        float remainingDistance = distance;

        for (int i = 0; i < trail.Count; i++)
        {
            Vector3 nextPoint = trail[i];
            float distToNext = Vector3.Distance(currentPoint, nextPoint);

            if (distToNext > 0.0001f)
            {
                if (remainingDistance <= distToNext)
                    return Vector3.Lerp(currentPoint, nextPoint, remainingDistance / distToNext);
                remainingDistance -= distToNext;
            }
            currentPoint = nextPoint;
        }

        if (remainingDistance > 0.0001f)
        {
            Vector3 last = trail.Count > 0 ? trail[trail.Count - 1] : Vector3.zero;
            Vector3 prev = trail.Count > 1 ? trail[trail.Count - 2] : Vector3.zero;
            Vector3 dir = (Vector3.Distance(last, prev) > 0.0001f) ? (last - prev).normalized : Vector3.back;
            return last + dir * remainingDistance;
        }

        return currentPoint;
    }

        private static Vector3 EvaluateSmoothPositionOnTrail(System.Collections.Generic.List<Vector3> trail, float distance, float radius = 0.25f)
    {
        Vector3 p0 = EvaluatePositionOnTrail(trail, distance - radius);
        Vector3 p2 = EvaluatePositionOnTrail(trail, distance + radius);
        return (p0 + p2) * 0.5f;
    }

    private static Vector3 EvaluateSmoothTangent(System.Collections.Generic.List<Vector3> trail, float dist, float halfLen, Vector3 defaultFwd)
    {
        Vector3 lookAhead = EvaluateSmoothPositionOnTrail(trail, Mathf.Max(0f, dist - halfLen), 0.25f);
        Vector3 lookBehind = EvaluateSmoothPositionOnTrail(trail, dist + halfLen, 0.25f);
        Vector3 dir = (lookAhead - lookBehind);
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : defaultFwd;
    }

                    private System.Collections.IEnumerator UndoLastMoveRoutine(UndoMoveRecord record, System.Action onComplete)
    {
        isUndoing = true;
        ClearTrainPresentation();
        isMoving = false;
            isGeometryBlocked = false;
            isUnloading = false;
        currentStation = null;
        pendingTunnelStation = null;
        hasBufferedInput = false;

        System.Collections.Generic.List<UndoWagonPose> survivingWagons = new System.Collections.Generic.List<UndoWagonPose>();
        foreach (UndoWagonPose pose in record.wagonStartPoses)
        {
            if (pose.wagon == null) continue;
            survivingWagons.Add(pose);
        }

        System.Collections.Generic.List<MineralDeliveryItem> mineralsToRestore = new System.Collections.Generic.List<MineralDeliveryItem>();
        foreach (UndoPickup pickup in record.pickups)
        {
            if (pickup.wagon == null || !_bodySegments.Remove(pickup.wagon)) continue;
            mineralsToRestore.Add(pickup.mineral);
            pickup.wagon.gameObject.SetActive(false);
            Destroy(pickup.wagon.gameObject);
        }

        float totalDist = record.frameSnapshots.Count > 0 ? record.frameSnapshots[record.frameSnapshots.Count - 1].distance : 0f;
        float duration = Mathf.Clamp(totalDist / Mathf.Max(speed * 1.5f, 0.1f), 0.18f, 1.8f);

        System.Collections.Generic.List<Vector3> playbackTrail = new System.Collections.Generic.List<Vector3>();
        if (record.gridTrailSnapshot != null)
        {
            for (int i = record.gridTrailSnapshot.Count - 1; i >= 0; i--)
            {
                playbackTrail.Add(record.gridTrailSnapshot[i]);
            }
        }
        foreach (Vector3 p in record.routePoints)
        {
            if (playbackTrail.Count == 0 || Vector3.Distance(playbackTrail[playbackTrail.Count - 1], p) > 0.001f)
                playbackTrail.Add(p);
        }
        foreach (Vector3 p in record.futurePoints)
        {
            if (playbackTrail.Count == 0 || Vector3.Distance(playbackTrail[playbackTrail.Count - 1], p) > 0.001f)
                playbackTrail.Add(p);
        }
        
        System.Collections.Generic.Dictionary<int, float> playbackTrims = record.playbackTrimsSnapshot != null ? record.playbackTrimsSnapshot : record.cornerTrimsSnapshot;
        System.Collections.Generic.List<TrackGeometry.PathSegment> playbackSegments = TrackGeometry.BuildPath(playbackTrail, record.cornerRadius, -1f, playbackTrims, record.pointsDroppedSnapshot, true);
        if (record.playbackHasInitialTurnCurve)
            InsertInitialTurnCurve(playbackSegments, record.playbackInitialTurnCurve, record.playbackInitialTurnStartD - record.routeOriginD);

        float elapsed = 0f;
        while (elapsed < duration && record.frameSnapshots.Count > 1)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            
            float targetTime = Mathf.Lerp(record.frameSnapshots[record.frameSnapshots.Count - 1].time, record.frameSnapshots[0].time, eased);
            
            int idx1 = 0;
            for (int i = 0; i < record.frameSnapshots.Count - 1; i++)
            {
                if (record.frameSnapshots[i].time <= targetTime && record.frameSnapshots[i+1].time >= targetTime)
                {
                    idx1 = i;
                    break;
                }
            }
            int idx2 = Mathf.Min(idx1 + 1, record.frameSnapshots.Count - 1);
            
            UndoSnapshot s1 = record.frameSnapshots[idx1];
            UndoSnapshot s2 = record.frameSnapshots[idx2];
            
            float segLen = s2.time - s1.time;
            float frac = segLen > 0.0001f ? (targetTime - s1.time) / segLen : 0f;

            transform.position = Vector3.Lerp(s1.headPos, s2.headPos, frac);
            transform.rotation = Quaternion.Slerp(s1.headRot, s2.headRot, frac);
            ApplyHeadVisual(Vector3.Lerp(s1.headRenderPos, s2.headRenderPos, frac), Quaternion.Slerp(s1.headRenderRot, s2.headRenderRot, frac));

            foreach (UndoWagonPose pose in survivingWagons)
            {
                Transform w = pose.wagon;
                if (w == null) continue;
                
                if (s1.wagonDist.TryGetValue(w, out float d1) && s2.wagonDist.TryGetValue(w, out float d2))
                {
                    float interpDist = Mathf.Lerp(d1, d2, frac);
                    float sWagon = TrackGeometry.PolylineDistanceToArcLength(playbackSegments, interpDist - record.routeOriginD);
                    TrackGeometry.EvaluateAtArcLength(playbackSegments, sWagon, out Vector3 pos, out Vector3 tangent);
                    w.position = pos;
                    w.rotation = ClampCornerRotation(FlatRotation(tangent), sWagon, playbackSegments);
                }
                w.localScale = pose.scale;
            }
            elapsed += SimulationClock.DeltaTime;
            yield return null;
        }

        transform.position = record.headStartPosition;
        transform.rotation = record.headStartRotation;
        ApplyHeadVisual(record.headStartRenderPos, record.headStartRenderRot);
        _headOffsetVelocity = Vector3.zero;
        
        foreach (UndoWagonPose pose in survivingWagons)
        {
            if (pose.wagon == null) continue;
            pose.wagon.position = pose.position;
            pose.wagon.rotation = pose.rotation;
            pose.wagon.localScale = pose.scale;
        }

        foreach (UndoGatePose gatePose in record.gateStartPoses)
        {
            gridNavigator?.RestoreGateState(gatePose.state);
        }

        if (record.magnetController != null)
            record.magnetController.RestoreRuntimeState(record.magnetStartState);

        MineralSpawner3D spawner = MineralSpawner3D.Instance;
        if (spawner != null)
        {
            foreach (MineralDeliveryItem mineral in mineralsToRestore)
                spawner.RestoreMineral(mineral);
        }

        _bodySegments.RemoveAll(wagon => wagon == null);
        if (record.gridTrailSnapshot != null)
        {
            _gridTrail = new System.Collections.Generic.List<Vector3>(record.gridTrailSnapshot);
            _cornerTrims = new System.Collections.Generic.Dictionary<int, float>(record.cornerTrimsSnapshot);
            _pointsDropped = record.pointsDroppedSnapshot;
            _wagonCurrentDistances = new System.Collections.Generic.Dictionary<Transform, float>(record.wagonDistancesSnapshot);
            _routeOriginD = record.routeOriginD;
        }
        else
        {
            _gridTrail.Clear();
            _pointsDropped = 0;
            _gridTrail.Add(transform.position);
        }

        currentDirection = record.startDirection;
        _hasCommittedIncomingRoute = record.hadCommittedIncomingRoute;
        _initialChoiceFacingCaptured = false;
        _hasInitialTurnCurve = record.hasInitialTurnCurve;
        _initialTurnCurve = record.initialTurnCurve;
        _initialTurnStartD = record.initialTurnStartD;
        bufferedDirection = currentDirection;
        targetPosition = transform.position;
        _headPathD = record.startHeadPathD;
        _pathKeyValid = false;
        UpdatePathSegments();
        _lastCommittedHeadD = _headPathD;
        undoResumeOnCancel = false;
        undoControlsLocked = false;
        isUndoing = false;
        if (currentOutcome != TrainSimulationOutcome.SetupFailed || ValidateAndClearSetupFailed(TrainSimulationOutcome.WaitingForDirection))
        {
            currentOutcome = TrainSimulationOutcome.WaitingForDirection;
        }

        if (!SimulationClock.isSimulating && GameManager.Instance != null) GameManager.Instance.RecoverFromUndo();
        onComplete?.Invoke();
    }

    private static float GetPathLength(List<Vector3> path)
    {
        float length = 0f;
        for (int i = 1; i < path.Count; i++) length += Vector3.Distance(path[i - 1], path[i]);
        return length;
    }

    private static List<Vector3> BuildReversePath(List<Vector3> path, Vector3 currentPosition)
    {
        List<Vector3> reversePath = new List<Vector3> { currentPosition };
        if (path == null) return reversePath;
        for (int i = path.Count - 1; i >= 0; i--)
        {
            if (Vector3.Distance(reversePath[reversePath.Count - 1], path[i]) > 0.001f)
                reversePath.Add(path[i]);
        }
        return reversePath;
    }

    private static Vector3 GetPointOnPath(List<Vector3> path, float t)
    {
        if (path == null || path.Count == 0) return Vector3.zero;
        float total = GetPathLength(path);
        if (total <= 0.001f) return path[path.Count - 1];
        float remaining = total * Mathf.Clamp01(t);
        for (int i = 1; i < path.Count; i++)
        {
            float segment = Vector3.Distance(path[i - 1], path[i]);
            if (remaining <= segment)
                return Vector3.Lerp(path[i - 1], path[i], segment > 0f ? remaining / segment : 1f);
            remaining -= segment;
        }
        return path[path.Count - 1];
    }

    private bool CanFinishTunnelAtCurrentStop()
    {
        float requiredDistance = GetTotalTargetTrailDistance();
        return GetAvailableTrailDistance() + 0.001f >= requiredDistance;
    }

    private bool BeginStationUnloading(UnloadStation3D station)
    {
        if (station == null || station.boatQueue == null || _bodySegments.Count == 0) return false;
        
        MineralType? nextRequiredNullable = station.boatQueue.GetNextRequiredCargoType();
        if (nextRequiredNullable == null) return false;
        MineralType nextRequired = nextRequiredNullable.Value;
        if (!HasCargoOfType(nextRequired)) return false;

        pendingTunnelStation = null;
        isMoving = false;
        isGeometryBlocked = false;
        isUnloading = true;
        unloadTimer = 0f;
        currentStation = station;
        return true;
    }

    public bool RequestShovelStop(Action onReady)
    {
        if (!CanRequestShovel || onReady == null) return false;

        hasBufferedInput = false;
        if (isMoving)
        {
            shovelStopRequested = true;
            shovelReadyCallback = onReady;
        }
        else
        {
            shovelControlsLocked = true;
            onReady.Invoke();
        }
        return true;
    }

    public void CancelShovelStop()
    {
        shovelStopRequested = false;
        shovelControlsLocked = false;
        shovelReadyCallback = null;
    }

    public bool RequestBoomerangStop(Action onReady)
    {
        if (!CanRequestBoomerang || onReady == null) return false;

        hasBufferedInput = false;
        boomerangResumeOnCancel = isMoving;
        if (isMoving)
        {
            boomerangStopRequested = true;
            boomerangReadyCallback = onReady;
        }
        else
        {
            boomerangControlsLocked = true;
            onReady.Invoke();
        }
        return true;
    }

    public void CancelBoomerangStop()
    {
        bool shouldResume = boomerangResumeOnCancel;
        boomerangStopRequested = false;
        boomerangControlsLocked = false;
        boomerangResumeOnCancel = false;
        boomerangReadyCallback = null;

        if (shouldResume && !isMoving && currentDirection != Vector3.zero)
        {
            if (_tunnelWagons.Count == 0) CheckMinerals();
            List<Vector3> validDirections = GetValidDirections(transform.position);
            if (validDirections.Contains(currentDirection))
            {
                CalculateNextTarget();
                currentOutcome = TrainSimulationOutcome.Running;
                isMoving = true;
            }
        }
    }

    public bool BeginBoomerangDelivery()
    {
        if (!boomerangControlsLocked || _bodySegments.Count == 0)
            return false;

        targetPosition = transform.position;
        isMoving = false;
        isGeometryBlocked = false;
        hasBufferedInput = false;
        boomerangStopRequested = false;
        boomerangControlsLocked = true;
        boomerangResumeOnCancel = false;
        boomerangReadyCallback = null;
        return true;
    }

    public bool TryGetBoomerangCargoTarget(MineralType requiredType, out int wagonIndex, out MineralDeliveryItem item)
    {
        for (int i = _bodySegments.Count - 1; i >= 0; i--)
        {
            Transform segment = _bodySegments[i];
            if (segment == null) continue;
            Wagon3D wagon = segment.GetComponent<Wagon3D>();
            if (wagon != null && wagon.mineralType == requiredType)
            {
                wagonIndex = i;
                item = new MineralDeliveryItem(
                    wagon.mineralType,
                    GetCargoColor(segment),
                    segment.position,
                    segment.rotation);
                return true;
            }
        }

        wagonIndex = -1;
        item = default;
        return false;
    }

    public void RemoveBoomerangWagonAt(int wagonIndex)
    {
        if (wagonIndex < 0 || wagonIndex >= _bodySegments.Count)
            return;

        Transform wagonToDestroy = _bodySegments[wagonIndex];
        _bodySegments.RemoveAt(wagonIndex);
        if (wagonToDestroy != null)
        {
            _wagonCurrentDistances.Remove(wagonToDestroy);
            _wagonLastVelocity.Remove(wagonToDestroy);
            _wagonLastDt.Remove(wagonToDestroy);
            _wagonLastVelocityFrame.Remove(wagonToDestroy);
            _tunnelWagons.Remove(wagonToDestroy);
            wagonToDestroy.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(wagonToDestroy.gameObject);
            else DestroyImmediate(wagonToDestroy.gameObject);
        }
        _idleSettlingComplete = false;
    }

    public List<MineralDeliveryItem> CommitBoomerangCargo()
    {
        if (!boomerangControlsLocked || _bodySegments.Count == 0)
            return new List<MineralDeliveryItem>();

        List<MineralDeliveryItem> snapshot = new List<MineralDeliveryItem>(_bodySegments.Count);
        foreach (Transform segment in _bodySegments)
        {
            if (segment == null) return new List<MineralDeliveryItem>();
            Wagon3D wagon = segment.GetComponent<Wagon3D>();
            if (wagon == null) return new List<MineralDeliveryItem>();

            snapshot.Add(new MineralDeliveryItem(
                wagon.mineralType,
                GetCargoColor(segment),
                segment.position,
                segment.rotation));
        }

        foreach (Transform segment in _bodySegments)
        {
            segment.gameObject.SetActive(false);
            Destroy(segment.gameObject);
        }

        _bodySegments.Clear();
        targetPosition = transform.position;
        isMoving = false;
        isGeometryBlocked = false;
        hasBufferedInput = false;
        boomerangStopRequested = false;
        // Stay locked until the selected Station has processed the snapshot and
        // any undelivered wagons have been restored.
        boomerangControlsLocked = true;
        boomerangResumeOnCancel = false;
        boomerangReadyCallback = null;
        return snapshot;
    }

    public void RestoreBoomerangCargo(IReadOnlyList<MineralDeliveryItem> cargo)
    {
        if (cargo == null) return;
        for (int i = 0; i < cargo.Count; i++)
            AddBodySegment(cargo[i].color, cargo[i].type);
    }

    
    public void ReviveAndRefill()
    {
        StartCoroutine(ReviveAndRefillRoutine());
    }

    private System.Collections.IEnumerator ReviveAndRefillRoutine()
    {
        bool ready = false;
        if (RequestUndoStop(() => ready = true))
        {
            while (!ready) yield return null;
            bool undoDone = false;
            if (BeginUndoLastMove(() => undoDone = true))
            {
                while (!undoDone) yield return null;
            }
        }

        int removeCount = Mathf.CeilToInt(_bodySegments.Count * 0.3f);
        if (removeCount <= 0) yield break;

        List<Transform> toRemove = new List<Transform>();
        for (int i = 0; i < removeCount; i++)
        {
            if (_bodySegments.Count == 0) break;
            int lastIndex = _bodySegments.Count - 1;
            toRemove.Add(_bodySegments[lastIndex]);
            _bodySegments.RemoveAt(lastIndex);
        }

        BoatQueue3D[] queues = FindObjectsByType<BoatQueue3D>(FindObjectsSortMode.None);

        foreach (Transform wagon in toRemove)
        {
            Wagon3D comp = wagon.GetComponent<Wagon3D>();
            if (comp == null) 
            {
                Destroy(wagon.gameObject);
                continue;
            }

            Vector3 targetPos = wagon.position + Vector3.up * 5f;
            foreach (BoatQueue3D q in queues)
            {
                if (q.TryPrefillCargo(comp.mineralType, out Vector3 tPos))
                {
                    targetPos = tPos;
                    break;
                }
            }
            
            StartCoroutine(FlyWagonToTarget(wagon.gameObject, targetPos));
        }
    }

    private System.Collections.IEnumerator FlyWagonToTarget(GameObject wagon, Vector3 target)
    {
        wagon.transform.SetParent(null);
        Vector3 initialScale = wagon.transform.localScale;
        Vector3 startPos = wagon.transform.position;
        Vector3 midPos = Vector3.Lerp(startPos, target, 0.5f) + Vector3.up * 4f;
        
        float duration = 0.8f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += SimulationClock.DeltaTime;
            float t = elapsed / duration;
            Vector3 m1 = Vector3.Lerp(startPos, midPos, t);
            Vector3 m2 = Vector3.Lerp(midPos, target, t);
            wagon.transform.position = Vector3.Lerp(m1, m2, t);
            wagon.transform.localScale = Vector3.Lerp(initialScale, Vector3.zero, t);
            yield return null;
        }
        Destroy(wagon);
    }

    public void FinalizeBoomerangDelivery(bool restoredCargo)
    {
        if (!restoredCargo || _bodySegments.Count == 0)
        {
            _gridTrail.Clear();
            _pointsDropped = 0;
            _gridTrail.Add(transform.position);
            ResetRouteAfterTeleport();
        }
        _idleSettlingComplete = false;
        isMoving = false;
        isGeometryBlocked = false;
        hasBufferedInput = false;
        targetPosition = transform.position;
        currentOutcome = TrainSimulationOutcome.WaitingForDirection;
        boomerangControlsLocked = false;
    }

    private static Color GetCargoColor(Transform segment)
    {
        Wagon3D wagon = segment != null ? segment.GetComponent<Wagon3D>() : null;
        if (wagon != null) return wagon.mineralColor;
        return Color.white;
    }

    public bool IsConsistAtPosition(Vector3 worldPosition, float radius)
    {
        if (HorizontalDistance(transform.position, worldPosition) <= radius) return true;
        foreach (Transform segment in _bodySegments)
        {
            if (segment != null && HorizontalDistance(segment.position, worldPosition) <= radius) return true;
        }
        return false;
    }

    public bool BeginShovelTravel(
        Vector3 exitWorldPosition,
        Vector3 placementDirection,
        Action onHeadEmerged,
        Action onAllWagonsEmerged)
    {
        if (!shovelControlsLocked || isTunneling) return false;
        if (placementDirection.sqrMagnitude < 0.5f) return false;

        placementDirection = new Vector3(
            Mathf.Round(placementDirection.x),
            0f,
            Mathf.Round(placementDirection.z)).normalized;
        StartCoroutine(ShovelTravelRoutine(
            exitWorldPosition,
            placementDirection,
            onHeadEmerged,
            onAllWagonsEmerged));
        return true;
    }

    private IEnumerator ShovelTravelRoutine(
        Vector3 exitWorldPosition,
        Vector3 placementDirection,
        Action onHeadEmerged,
        Action onAllWagonsEmerged)
    {
        isTunneling = true;
        isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;

        List<Transform> consist = new List<Transform> { transform };
        consist.AddRange(_bodySegments);
        List<Vector3> originalScales = new List<Vector3>();
        List<Collider> headColliders = new List<Collider>();
        Dictionary<Transform, List<Collider>> wagonColliders =
            new Dictionary<Transform, List<Collider>>();

        foreach (Transform member in consist)
        {
            originalScales.Add(member != null ? member.localScale : Vector3.one);
            if (member == null) continue;
            foreach (Collider collider in member.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled) continue;
                collider.enabled = false;
                if (member == transform) headColliders.Add(collider);
                else
                {
                    if (!wagonColliders.TryGetValue(member, out List<Collider> stored))
                    {
                        stored = new List<Collider>();
                        wagonColliders[member] = stored;
                    }
                    stored.Add(collider);
                }
            }
        }

        for (int i = 0; i < consist.Count; i++)
        {
            Transform member = consist[i];
            if (member == null) continue;
            yield return AnimateTunnelScale(member, member.localScale, Vector3.zero, -0.18f, 0.12f);
        }

        Vector3 headExit = new Vector3(exitWorldPosition.x, pathTrainY, exitWorldPosition.z);
        Quaternion exitRotation = Quaternion.LookRotation(placementDirection, Vector3.up);
        Vector3 belowExit = headExit + Vector3.down * 0.18f;

        // Only the locomotive emerges now. Wagons remain below this exact exit
        // and are released later by the distance travelled by the locomotive.
        transform.position = belowExit;
        transform.rotation = exitRotation;
        transform.localScale = Vector3.zero;
        yield return AnimateTunnelScale(transform, Vector3.zero, originalScales[0], 0.18f, 0.16f);

        foreach (Collider collider in headColliders)
        {
            if (collider != null) collider.enabled = true;
        }

        _tunnelWagons.Clear();
        tunnelExitPosition = headExit;

        for (int i = 0; i < _bodySegments.Count; i++)
        {
            Transform wagon = _bodySegments[i];
            if (wagon == null) continue;

            wagon.position = belowExit;
            wagon.rotation = exitRotation;
            wagon.localScale = Vector3.zero;
            wagonColliders.TryGetValue(wagon, out List<Collider> storedColliders);
            _tunnelWagons[wagon] = new TunnelWagonState
            {
                originalScale = originalScales[i + 1],
                colliders = storedColliders != null ? storedColliders.ToArray() : Array.Empty<Collider>(),
                emergenceProgress = 0f
            };
        }

        _cornerTrims.Clear();
        _gridTrail.Clear();
        _pointsDropped = 0;
        _gridTrail.Add(headExit);
        ResetRouteAfterTeleport();
        
        float currentD = 0f;
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            Transform wagon = _bodySegments[i];
            if (wagon == null) continue;
            currentD -= BaseGap(i == 0);
            _wagonCurrentDistances[wagon] = currentD;
        }

        // The player chooses the direction after the head appears. Hidden wagons
        // do not reserve a reverse direction because they are still underground.
        currentDirection = Vector3.zero;
        bufferedDirection = Vector3.zero;
        targetPosition = transform.position;
        shovelControlsLocked = false;
        isTunneling = false;
        ValidateAndClearSetupFailed(TrainSimulationOutcome.WaitingForDirection);
        onHeadEmerged?.Invoke();

        if (_tunnelWagons.Count == 0)
            onAllWagonsEmerged?.Invoke();
        else
            allTunnelWagonsEmergedCallback = onAllWagonsEmerged;
    }

    private void RelocateThroughPairedTunnel(
        Vector2Int srcCell,
        Vector2Int destCell,
        Vector3 destWorld,
        Vector3 exitDir,
        bool isJunction,
        bool isDeadEnd)
    {
        Vector3 headExit = new Vector3(destWorld.x, pathTrainY, destWorld.z);
        Vector3 entryWorld = gridNavigator != null && gridNavigator.Grid != null
            ? gridNavigator.Grid.CellToWorld(srcCell, pathTrainY)
            : transform.position;
        tunnelEntryPosition = new Vector3(entryWorld.x, pathTrainY, entryWorld.z);
        tunnelEntryDirection = currentDirection.sqrMagnitude > 0.1f ? currentDirection.normalized : transform.forward;

        List<Vector3> preTunnelTrail = new List<Vector3>(_gridTrail.Count + 1);
        if (_gridTrail.Count == 0 || Vector3.Distance(_gridTrail[0], tunnelEntryPosition) > 0.05f)
            preTunnelTrail.Add(tunnelEntryPosition);
        for (int i = 0; i < _gridTrail.Count; i++)
            preTunnelTrail.Add(_gridTrail[i]);
        float preTrailLength = 0f;
        for (int i = 0; i < preTunnelTrail.Count - 1; i++)
            preTrailLength += Vector3.Distance(preTunnelTrail[i], preTunnelTrail[i + 1]);
        TunnelTrailLeg newLeg = new TunnelTrailLeg
        {
            points = preTunnelTrail,
            totalLength = preTrailLength,
            fallbackDir = tunnelEntryDirection
        };

        // Check surface wagon collision at destination portal before teleporting
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            Transform wagon = _bodySegments[i];
            if (wagon == null || _tunnelWagons.ContainsKey(wagon)) continue;
            if (Mathf.Abs(wagon.position.y - headExit.y) <= 0.25f &&
                HorizontalDistance(headExit, wagon.position) < 0.35f)
            {
                FinalizeActiveMove();
                currentOutcome = TrainSimulationOutcome.SelfCollision;
                if (!SimulationClock.isSimulating && GameManager.Instance != null)
                    GameManager.Instance.TriggerGameOver("Tàu đâm vào toa của chính nó!");
                isMoving = false;
                isGeometryBlocked = false;
                hasBufferedInput = false;
                return;
            }
        }

        ClearUndoHistory();
        suppressPortalAtCurrentCell = true;
        gridNavigator?.TriggerTunnelPulse(srcCell, destCell);

        Vector3 orientDir = exitDir.sqrMagnitude > 0.1f
            ? exitDir
            : (currentDirection.sqrMagnitude > 0.1f ? currentDirection : transform.forward);
        Quaternion exitRotation = Quaternion.LookRotation(orientDir, Vector3.up);
        Vector3 belowExit = headExit + Vector3.down * 0.18f;

        transform.position = headExit;
        transform.rotation = exitRotation;
        UpdateSegmentLayer(gameObject, orientDir);

        var existingTunnelStates = new Dictionary<Transform, TunnelWagonState>(_tunnelWagons);
        _tunnelWagons.Clear();
        tunnelExitPosition = headExit;

        for (int i = 0; i < _bodySegments.Count; i++)
        {
            Transform wagon = _bodySegments[i];
            if (wagon == null) continue;

            bool wasAlreadyInTunnel = existingTunnelStates.TryGetValue(wagon, out TunnelWagonState preserved);
            Vector3 origScale;
            Collider[] cols;
            List<TunnelTrailLeg> legs;
            if (wasAlreadyInTunnel)
            {
                origScale = preserved.originalScale;
                cols = preserved.colliders;
                if (preserved.entryLegs != null && preserved.entryLegs.Count > 0)
                {
                    int cap = Mathf.Min(preserved.entryLegs.Count + 1, 6);
                    legs = new List<TunnelTrailLeg>(cap) { newLeg };
                    for (int l = 0; l < preserved.entryLegs.Count && legs.Count < 6; l++)
                        legs.Add(preserved.entryLegs[l]);
                }
                else
                {
                    legs = null;
                    wagon.position = belowExit;
                    wagon.rotation = exitRotation;
                    wagon.localScale = Vector3.zero;
                }
            }
            else
            {
                origScale = wagon.localScale;
                cols = wagon.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < cols.Length; c++)
                {
                    if (cols[c] != null) cols[c].enabled = false;
                }
                legs = new List<TunnelTrailLeg> { newLeg };
            }

            _tunnelWagons[wagon] = new TunnelWagonState
            {
                originalScale = origScale,
                colliders = cols ?? Array.Empty<Collider>(),
                emergenceProgress = 0f,
                entryLegs = legs
            };
        }

        _cornerTrims.Clear();
        _gridTrail.Clear();
        _pointsDropped = 0;
        _gridTrail.Add(headExit);
        ResetRouteAfterTeleport();

        float currentD = 0f;
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            Transform wagon = _bodySegments[i];
            if (wagon == null) continue;
            currentD -= BaseGap(i == 0);
            _wagonCurrentDistances[wagon] = currentD;
        }

        CheckMinerals();

        if (isDeadEnd)
        {
            currentOutcome = TrainSimulationOutcome.DeadEnd;
            if (!SimulationClock.isSimulating && GameManager.Instance != null)
                GameManager.Instance.TriggerGameOver("Tàu lao vào ngõ cụt!");
            isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;
            return;
        }

        if (isJunction)
        {
            currentDirection = Vector3.zero;
            bufferedDirection = Vector3.zero;
            hasBufferedInput = false;
            targetPosition = transform.position;
            isMoving = false;
            isGeometryBlocked = false;
            currentOutcome = TrainSimulationOutcome.WaitingForDirection;
            return;
        }

        currentDirection = exitDir;
        if (hasBufferedInput && bufferedDirection == currentDirection)
            hasBufferedInput = false;
        CalculateNextTarget();
        isMoving = true;
    }

    private static IEnumerator AnimateTunnelScale(
        Transform target,
        Vector3 fromScale,
        Vector3 toScale,
        float verticalOffset,
        float duration)
    {
        Vector3 startPosition = target.position;
        Vector3 endPosition = startPosition + Vector3.up * verticalOffset;
        float elapsed = 0f;
        while (target != null && elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            target.localScale = Vector3.Lerp(fromScale, toScale, t);
            target.position = Vector3.Lerp(startPosition, endPosition, t);
            elapsed += SimulationClock.DeltaTime;
            yield return null;
        }

        if (target != null)
        {
            target.localScale = toScale;
            target.position = endPosition;
        }
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        Vector2 delta = new Vector2(a.x - b.x, a.z - b.z);
        return delta.magnitude;
    }

    // === QUẢN LÝ KHOÁNG SẢN & TOA TÀU ===
    
    
    private bool CheckAndReleasePendingTools()
    {
        if (shovelStopRequested)
        {
            FinalizeActiveMove();
            isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;
            shovelStopRequested = false;
            shovelControlsLocked = true;
            System.Action ready = shovelReadyCallback;
            shovelReadyCallback = null;
            ready?.Invoke();
            return true;
        }
        if (boomerangStopRequested)
        {
            FinalizeActiveMove();
            isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;
            boomerangStopRequested = false;
            boomerangControlsLocked = true;
            System.Action ready = boomerangReadyCallback;
            boomerangReadyCallback = null;
            ready?.Invoke();
            return true;
        }
        if (undoStopRequested)
        {
            FinalizeActiveMove();
            isMoving = false;
            isGeometryBlocked = false;
            hasBufferedInput = false;
            undoStopRequested = false;
            undoControlsLocked = true;
            System.Action ready = undoReadyCallback;
            undoReadyCallback = null;
            ready?.Invoke();
            return true;
        }
        return false;
    }

    private void ProcessNextWaypoint()
    {
        List<Vector3> validDirs = GetValidDirections(transform.position);
        validDirs.Remove(-currentDirection);
        bool onBridge = gridNavigator != null && gridNavigator.IsBridge(transform.position);
        if (onBridge && validDirs.Contains(currentDirection))
        {
            validDirs.Clear();
            validDirs.Add(currentDirection);
        }

        Vector3 committedDir = Vector3.zero;
        if (_isBranchCommitted && Vector3.Distance(_committedTargetPosition, targetPosition) < 0.001f)
        {
            committedDir = _committedNextDirection;
        }

        if (validDirs.Count > 1)
        {
            if (committedDir.sqrMagnitude > 0.5f && validDirs.Contains(committedDir) &&
                !IsBlockedCorridorChoice(transform.position, committedDir, validDirs))
            {
                if (activeMoveRecord == null) BeginMoveRecord();
                currentDirection = committedDir;
                if (hasBufferedInput && bufferedDirection == currentDirection) hasBufferedInput = false;
                CalculateNextTarget();
                currentOutcome = TrainSimulationOutcome.Running;
                isMoving = true;
                isGeometryBlocked = false;
            }
            else if (hasBufferedInput && validDirs.Contains(bufferedDirection) &&
                     !IsBlockedCorridorChoice(transform.position, bufferedDirection, validDirs))
            {
                if (activeMoveRecord == null) BeginMoveRecord();
                currentDirection = bufferedDirection;
                hasBufferedInput = false;
                CalculateNextTarget();
                currentOutcome = TrainSimulationOutcome.Running;
                isMoving = true;
                isGeometryBlocked = false;
            }
            else
            {
                if (hasBufferedInput && validDirs.Contains(bufferedDirection) &&
                    IsBlockedCorridorChoice(transform.position, bufferedDirection, validDirs))
                    hasBufferedInput = false;
                isMoving = false;
                isGeometryBlocked = false;
                currentOutcome = TrainSimulationOutcome.WaitingForDirection;
            }
        }
        else if (validDirs.Count == 1)
        {
            if (activeMoveRecord == null) BeginMoveRecord();
            currentDirection = validDirs[0];
            if (hasBufferedInput && bufferedDirection == currentDirection)
                hasBufferedInput = false;
            CalculateNextTarget();
            currentOutcome = TrainSimulationOutcome.Running;
            isMoving = true;
            isGeometryBlocked = false;
        }
        else
        {
            currentOutcome = TrainSimulationOutcome.DeadEnd;
            if (!SimulationClock.isSimulating && GameManager.Instance != null) GameManager.Instance.TriggerGameOver("Tàu lao vào ngõ cụt!");
            isMoving = false;
            isGeometryBlocked = false;
        }
    }
private readonly Collider[] _mineralOverlapBuffer = new Collider[16];

private void CheckMinerals()
    {
        if (SimulationClock.isSimulating) return;
        Vector3 mineralCheckPos = new Vector3(transform.position.x, transform.position.y + 0.035f, transform.position.z);
        int hitCount = Physics.OverlapSphereNonAlloc(mineralCheckPos, 0.2f, _mineralOverlapBuffer);
        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _mineralOverlapBuffer[i];
            if (hit == null) continue;
            Mineral3D mineral = hit.GetComponentInParent<Mineral3D>();
            if (mineral != null) TryCollectMineral(mineral, out _);
        }
    }

    public bool TryCollectMineral(Mineral3D mineral, out MineralDeliveryItem pickup)
    {
        pickup = default;
        if (mineral == null || mineral.IsCollected) return false;

        pickup = new MineralDeliveryItem(
            mineral.mineralType,
            mineral.mineralColor,
            mineral.transform.position,
            mineral.transform.rotation);
        MineralType cargoType = mineral.mineralType == MineralType.Mystery
            ? GetRandomNeededType()
            : mineral.mineralType;
        Color cargoColor = mineral.mineralType == MineralType.Mystery
            ? MineralSpawner3D.GetMineralColor(cargoType)
            : mineral.mineralColor;
        
        Transform wagon = AddBodySegment(cargoColor, cargoType);
        if (wagon == null) 
        {
            if (enableDiagnosticLog)
            {
                UnityEngine.Debug.LogWarning($"[Diagnostic] Failed to collect mineral {mineral.name} at {mineral.transform.position}. Reason: {_lastSpawnFailureReason}");
            }
            return false;
        }

        RegisterActivePickup(wagon, pickup);
        mineral.Collect();
        return true;
    }

    public void RegisterMagnetBoost(MagnetBoostController controller)
    {
        magnetController = controller;
    }

    public void UnregisterMagnetBoost(MagnetBoostController controller)
    {
        if (magnetController == controller) magnetController = null;
    }
    private MineralType GetRandomNeededType()
    {
        System.Collections.Generic.Dictionary<MineralType, int> required = new System.Collections.Generic.Dictionary<MineralType, int>();
        BoatQueue3D[] queues = FindObjectsByType<BoatQueue3D>(FindObjectsSortMode.None);
        foreach (BoatQueue3D q in queues)
        {
            if (q == null || q.boatSequence == null) continue;
            foreach (MineralType t in q.boatSequence)
            {
                if (t != MineralType.Mystery)
                {
                    if (!required.ContainsKey(t)) required[t] = 0;
                    required[t] += GameConstants.BoatCapacity;
                }
            }
        }
        
        Wagon3D[] allWagons = FindObjectsByType<Wagon3D>(FindObjectsSortMode.None);
        foreach (Wagon3D w in allWagons)
        {
            if (w != null && required.ContainsKey(w.mineralType))
                required[w.mineralType]--;
        }
        
        Boat3D[] allBoats = FindObjectsByType<Boat3D>(FindObjectsSortMode.None);
        foreach (Boat3D b in allBoats)
        {
            if (b != null && required.ContainsKey(b.acceptedMineralType))
            {
                var field = typeof(Boat3D).GetField("currentLoad", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null)
                {
                    int load = (int)field.GetValue(b);
                    required[b.acceptedMineralType] -= load;
                }
            }
        }
        
        System.Collections.Generic.List<MineralType> validTypes = new System.Collections.Generic.List<MineralType>();
        foreach (var kvp in required)
        {
            if (kvp.Value > 0) validTypes.Add(kvp.Key);
        }
        
        if (validTypes.Count > 0)
            return validTypes[UnityEngine.Random.Range(0, validTypes.Count)];
            
        return MineralType.Gold;
    }

    

    private Transform AddBodySegmentInternal(Color color, MineralType type, Vector3 position, Quaternion rotation)
    {
        if (bodySegmentPrefab == null) return null;

        GameObject newWagon = Instantiate(bodySegmentPrefab, position, rotation);
        newWagon.transform.SetParent(transform.parent, true);
        
        if (useCompactProfile)
        {
            newWagon.transform.localScale = Vector3.Scale(_baselineBodyScale, compactBodyScaleMultiplier);
            if (enableDiagnosticLog) UnityEngine.Debug.Log($"[Profile] Applied compactBodyScaleMultiplier {compactBodyScaleMultiplier} -> {newWagon.transform.localScale} to {newWagon.name}");
        }
        
        Vector3 authoredScale = newWagon.transform.localScale;
        
        // Cập nhật loại khoáng sản cho toa tàu
        Wagon3D wagonComponent = newWagon.GetComponent<Wagon3D>();
        if (wagonComponent == null) wagonComponent = newWagon.AddComponent<Wagon3D>();
        wagonComponent.SetMineral(type, color);

        _bodySegments.Add(newWagon.transform);

        if (_tunnelWagons.Count > 0)
        {
            Collider[] enabledColliders = Array.FindAll(
                newWagon.GetComponentsInChildren<Collider>(),
                collider => collider != null && collider.enabled);
            foreach (Collider collider in enabledColliders)
                collider.enabled = false;

            newWagon.transform.position = tunnelExitPosition + Vector3.down * 0.18f;
            newWagon.transform.localScale = Vector3.zero;
            _tunnelWagons[newWagon.transform] = new TunnelWagonState
            {
                originalScale = authoredScale,
                colliders = enabledColliders,
                emergenceProgress = 0f
            };
        }
        return newWagon.transform;
    }
}


















public static class SimulationClock
{
    public static bool isSimulating = false;
    public static float simulatedDeltaTime = 0.016f;
    public static int simulatedFrameCount = 0;
    public static float DeltaTime => isSimulating ? simulatedDeltaTime : UnityEngine.Time.deltaTime;
    public static int FrameCount => isSimulating ? simulatedFrameCount : UnityEngine.Time.frameCount;
}
