using System.Collections.Generic;
using UnityEngine;

public class BoatQueue3D : MonoBehaviour
{
    [Header("=== VỊ TRÍ ĐỖ ===")]
    public Transform parkPosition;
    public float spacing = 1.5f;
    public float slideSpeed = 3f;

    [Header("=== HEIGHT ===")]
    public float waterSurfaceY = -1.0f;
    public float boatFloatHeight = -0.5f;
    public Vector3 boatSpawnOffset = new Vector3(0, 0, 1.2f);
    [HideInInspector] public bool keepBoatAboveTerrain;
    [HideInInspector] public float minimumVisualBottomY;


    [Header("=== PREFAB THUYỀN ===")]
    public GameObject boatPrefab; // Dùng 1 prefab chung, tự gán loại

    [Header("=== THIẾT LẬP THUYỀN TỪNG CHIẾC (LEVEL DESIGN) ===")]
    [Tooltip("Thêm các phần tử vào đây để quy định thứ tự thuyền. VD: Gold, Diamond, Gold... Số lượng phần tử chính là tổng số thuyền.")]
    public List<MineralType> boatSequence = new List<MineralType>() {
        MineralType.Gold,
        MineralType.Diamond,
        MineralType.Emerald,
        MineralType.Ruby
    };

    [Header("=== STACK PREVIEW ===")]
    public int previewStackCount = 2;
    public float stackStepY = 0.145f;
    public float stackScale = 0.985f;
    public float stackBackOffset = 0.015f;

    private List<Boat3D> _queue = new List<Boat3D>();
    private readonly List<Boat3D> _sinkingBoats = new List<Boat3D>();
    private readonly List<GameObject> _previewStack = new List<GameObject>();
    private int[] _prefilledCargo;
    private int _boatsCreated = 0;
    private bool _isSliding = false;
    private float _boatPivotToVisualBottom;
    private bool _hasBoatVisualOffset;

    public bool IsSliding => _isSliding;
    public int ActiveBoatIndex => IsFinished() ? boatSequence.Count : Mathf.Max(0, _boatsCreated - _queue.Count);
    public int ActiveBoatLoad => GetCurrentBoat() != null ? GetCurrentBoat().CurrentLoad : 0;

    public void KeepBoatAboveSurface(float surfaceY, float clearance = 0.08f)
    {
        keepBoatAboveTerrain = true;
        minimumVisualBottomY = surfaceY + Mathf.Max(0f, clearance);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ClearPreviewStack();
        for (int i = _sinkingBoats.Count - 1; i >= 0; i--)
        {
            if (_sinkingBoats[i] != null)
                Destroy(_sinkingBoats[i].gameObject);
        }
        _sinkingBoats.Clear();
    }

    private void Start()
    {
        _prefilledCargo = new int[boatSequence.Count];
        // Chỉ sinh 1 thuyền duy nhất tại bến
        int initialCount = Mathf.Min(boatSequence.Count, 1);
        for (int i = 0; i < initialCount; i++)
        {
            SpawnNextBoat();
        }
    }

    private void Update()
    {
        if (_isSliding)
        {
            _isSliding = false; 
            for (int i = 0; i < _queue.Count; i++)
            {
                // Thuyền luôn hướng tới vị trí đỗ (0)
                Vector3 targetPos = GetQueuePosition(0);
                Boat3D boat = _queue[i];
                if (boat == null) continue;

                float dist = Vector3.Distance(boat.transform.position, targetPos);
                if (dist > 0.01f)
                {
                    float effectiveSlideSpeed = Mathf.Max(slideSpeed, 9f);
                    boat.transform.position = Vector3.MoveTowards(
                        boat.transform.position, targetPos, effectiveSlideSpeed * Time.deltaTime);
                    _isSliding = true;
                }
            }
        }
    }

    private int GetVisiblePreviewCount()
    {
        int remainingUpcoming = Mathf.Max(0, boatSequence.Count - _boatsCreated);
        return Mathf.Min(Mathf.Max(0, previewStackCount), remainingUpcoming);
    }

    private Vector3 GetWorldAwayDir()
    {
        Vector3 worldAwayDir = (parkPosition != null ? parkPosition.position : (transform.position + transform.rotation * boatSpawnOffset)) - transform.position;
        worldAwayDir.y = 0f;
        if (worldAwayDir.sqrMagnitude < 0.0001f) worldAwayDir = transform.forward;
        return worldAwayDir.normalized;
    }

    private Vector3 GetQueuePosition(int slotIndex)
    {
        Vector3 basePos = transform.position;
        if (parkPosition != null) basePos = parkPosition.position;
        else basePos += transform.rotation * boatSpawnOffset;
        float targetY = boatFloatHeight;
        if (keepBoatAboveTerrain)
        {
            float pivotOffset = _hasBoatVisualOffset ? _boatPivotToVisualBottom : 0f;
            targetY = Mathf.Max(targetY, minimumVisualBottomY + pivotOffset);
        }
        basePos.y = targetY + GetVisiblePreviewCount() * stackStepY;
        return basePos + transform.forward * spacing * slotIndex;
    }

    private void SpawnNextBoat()
    {
        if (_boatsCreated >= boatSequence.Count || boatPrefab == null) return;

        int currentIndex = _boatsCreated;
        MineralType requiredType = boatSequence[currentIndex];
        _boatsCreated++;

        bool hasPreviewOrigin = _previewStack.Count > 0 && _previewStack[0] != null;
        Vector3 targetPos = GetQueuePosition(0);
        Vector3 spawnPos = hasPreviewOrigin
            ? targetPos - Vector3.up * stackStepY
            : targetPos + new Vector3(0f, 3.0f, 0f);

        Quaternion spawnRot = parkPosition != null ? parkPosition.rotation : transform.rotation;
        GameObject boatObj = Instantiate(boatPrefab, spawnPos, spawnRot);
        boatObj.transform.SetParent(transform);

        Boat3D boat = boatObj.GetComponent<Boat3D>();
        Vector3 worldAwayDir = GetWorldAwayDir();
        boat.ConfigureVisual(requiredType, worldAwayDir);

        CacheBoatVisualOffset(boatObj);
        // Re-evaluate Y after reading the prefab's actual renderer bounds so its
        // visible bottom, rather than merely its pivot, clears the grass surface.
        Vector3 resolvedTarget = GetQueuePosition(0);
        boatObj.transform.position = hasPreviewOrigin
            ? resolvedTarget - Vector3.up * stackStepY
            : resolvedTarget + Vector3.up * 3.0f;

        RefreshPreviewStack(boatObj.transform.localScale, resolvedTarget, worldAwayDir);

        boat.onBoatFull = OnBoatFull;
        int prefilled = _prefilledCargo != null && currentIndex < _prefilledCargo.Length ? _prefilledCargo[currentIndex] : 0;
        for (int i = 0; i < prefilled; i++) boat.ReceiveMineralImmediate(Color.white, requiredType);

        _queue.Add(boat);
        _isSliding = true; // Kích hoạt rơi xuống / trượt lên vị trí đầu khay
    }

    private void RefreshPreviewStack(Vector3 baseScale, Vector3 topTargetPos, Vector3 awayDir)
    {
        ClearPreviewStack();
        int visibleCount = GetVisiblePreviewCount();
        if (visibleCount <= 0) return;

        Quaternion spawnRot = parkPosition != null ? parkPosition.rotation : transform.rotation;
        for (int k = 1; k <= visibleCount; k++)
        {
            int seqIndex = _boatsCreated + (k - 1);
            if (seqIndex >= boatSequence.Count) break;

            GameObject go = new GameObject($"TrayPreview_{seqIndex}");
            go.transform.SetParent(transform, false);
            go.transform.rotation = spawnRot;
            go.transform.localScale = baseScale * Mathf.Pow(stackScale, k);
            go.transform.position = topTargetPos - Vector3.up * (stackStepY * k) + awayDir * (stackBackOffset * k);

            CargoTrayVisual previewTray = go.AddComponent<CargoTrayVisual>();
            previewTray.ConfigureAsPreviewOnly(boatSequence[seqIndex], awayDir);
            _previewStack.Add(go);
        }
    }

    private void ClearPreviewStack()
    {
        for (int i = _previewStack.Count - 1; i >= 0; i--)
        {
            if (_previewStack[i] != null)
            {
                if (Application.isPlaying) Destroy(_previewStack[i]);
                else DestroyImmediate(_previewStack[i]);
            }
        }
        _previewStack.Clear();
    }

    private void CacheBoatVisualOffset(GameObject boatObject)
    {
        if (_hasBoatVisualOffset || boatObject == null) return;

        Boat3D boat = boatObject.GetComponent<Boat3D>();
        CargoTrayVisual tray = boatObject.GetComponent<CargoTrayVisual>();
        if (tray != null && tray.HullRenderers != null && tray.HullRenderers.Length > 0)
        {
            Bounds hullBounds = tray.HullRenderers[0].bounds;
            for (int i = 1; i < tray.HullRenderers.Length; i++)
            {
                if (tray.HullRenderers[i] != null)
                    hullBounds.Encapsulate(tray.HullRenderers[i].bounds);
            }
            _boatPivotToVisualBottom = Mathf.Max(0f, boatObject.transform.position.y - hullBounds.min.y);
            _hasBoatVisualOffset = true;
            return;
        }

        Renderer[] renderers = boatObject.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        _boatPivotToVisualBottom = Mathf.Max(0f, boatObject.transform.position.y - bounds.min.y);
        _hasBoatVisualOffset = true;
    }

    private void OnBoatFull(Boat3D boat)
    {
        _queue.Remove(boat);

        // Hiệu ứng thuyền chìm xuống nước (chờ tia khoáng sản thứ 10 đáp vào slot)
        boat.BeginAwaitingSinkRegistration();
        StartCoroutine(WaitAndSinkRoutine(boat));

        _isSliding = true;
        SpawnNextBoat();

        if (IsFinished())
        {
            Debug.Log("🎉 HOÀN THÀNH TẤT CẢ CHUYẾN TÀU TẠI BẾN NÀY!");
        }
    }

    private System.Collections.IEnumerator WaitAndSinkRoutine(Boat3D boat)
    {
        if (boat == null) yield break;
        _sinkingBoats.Add(boat);

        // Yield 1 frame so TrainController3D can register the 10th delivery flight synchronously.
        yield return null;
        if (boat == null) yield break;

        if (boat.AwaitingSinkRegistration)
            boat.ClearAwaitingSinkRegistration();

        float maxWait = TrainPresentationGeometry.DeliveryDuration + 0.35f;
        float waited = 0f;
        while (boat != null && boat.PendingFlightCount > 0 && waited < maxWait)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        if (boat == null) yield break;
        boat.SyncLandedSlots();

        const float settleDuration = 0.10f;
        float settle = 0f;
        while (boat != null && settle < settleDuration)
        {
            settle += Time.deltaTime;
            yield return null;
        }

        if (boat == null) yield break;

        const float sinkDuration = 0.85f;
        float timer = 0f;
        Vector3 startPos = boat.transform.position;
        Vector3 endPos = startPos + new Vector3(0f, waterSurfaceY - 3f, 0f);

        while (timer < sinkDuration)
        {
            if (boat == null) break;
            float u = Mathf.Clamp01(timer / sinkDuration);
            boat.transform.position = Vector3.Lerp(startPos, endPos, u * u);
            timer += Time.deltaTime;
            yield return null;
        }

        _sinkingBoats.Remove(boat);
        if (boat != null) Destroy(boat.gameObject);
    }


    public bool TryPrefillCargo(MineralType type, out Vector3 targetPosition)
    {
        targetPosition = parkPosition != null ? parkPosition.position : transform.position;

        foreach (var boat in _queue)
        {
            if (boat != null && boat.CanAcceptCargo(type))
            {
                int slotIndex = boat.CurrentLoad;
                Vector3 slotPos = boat.HasCargoTrayVisual
                    ? boat.GetSlotLandingWorldPosition(slotIndex)
                    : boat.transform.position;
                boat.ReceiveMineralImmediate(Color.white, type);
                targetPosition = slotPos;
                return true;
            }
        }

        int capacity = boatPrefab != null ? boatPrefab.GetComponent<Boat3D>().maxCapacity : GameConstants.BoatCapacity;
        for (int i = _boatsCreated; i < boatSequence.Count; i++)
        {
            if (boatSequence[i] == type && _prefilledCargo[i] < capacity)
            {
                _prefilledCargo[i]++;
                return true;
            }
        }
        return false;
    }

    public bool IsFinished()
    {
        return _boatsCreated >= boatSequence.Count && _queue.Count == 0;
    }

    public MineralType? GetNextRequiredCargoType()
    {
        if (boatPrefab == null || boatPrefab.GetComponent<Boat3D>() == null)
        {
            UnityEngine.Debug.LogError("BoatQueue3D missing boatPrefab or Boat3D component! Cannot process queue.");
            return null; // Trả về null để ngắt unloading
        }
        Boat3D boat = GetCurrentBoat();
        if (boat != null) return boat.acceptedMineralType;
        if (_boatsCreated < boatSequence.Count) return boatSequence[_boatsCreated];
        return null;
    }

    public Boat3D GetCurrentBoat()
    {
        if (_queue.Count > 0 && !_queue[0].isSailingAway)
            return _queue[0];
        return null;
    }
}
