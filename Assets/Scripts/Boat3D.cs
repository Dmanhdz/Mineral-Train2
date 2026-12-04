using UnityEngine;

public class Boat3D : MonoBehaviour
{
    [Header("Yêu Cầu Khoáng Sản")]
    public MineralType acceptedMineralType = MineralType.Gold;
    public int maxCapacity { get { return GameConstants.BoatCapacity; } }

    private int currentLoad = 0;
    private MeshRenderer _mr;
    private CargoTrayVisual _trayVisual;
    private Transform _bobTarget;
    private int _pendingFlightCount;
    private bool _awaitingSinkRegistration;
    private bool _suppressUnloadAudio;

    public System.Action<Boat3D> onBoatFull;
    public bool isSailingAway { get; private set; } = false;

    public Transform visualTransform;
    private float startY;
    private float randomOffset;
    private bool _bobTargetInitialized;

    public int CurrentLoad => currentLoad;
    public bool HasCargoTrayVisual => _trayVisual != null;
    public int PendingFlightCount => _pendingFlightCount;
    public bool AwaitingSinkRegistration => _awaitingSinkRegistration;

    private void Awake()
    {
        EnsureTrayVisual();
    }

    public void EnsureTrayVisual()
    {
        if (_trayVisual == null)
            _trayVisual = GetComponent<CargoTrayVisual>();
        if (_trayVisual == null && visualTransform != null)
            _trayVisual = gameObject.AddComponent<CargoTrayVisual>();

        if (_trayVisual != null)
        {
            _trayVisual.EnsureStructure();
            _trayVisual.SetMineralType(acceptedMineralType);
            if (_bobTarget != _trayVisual.BobPivot)
            {
                _bobTarget = _trayVisual.BobPivot;
                if (_bobTarget != null)
                {
                    startY = _bobTarget.localPosition.y;
                    _bobTargetInitialized = true;
                }
            }
        }
    }

    public void ConfigureVisual(MineralType type, Vector3 worldAwayDir)
    {
        acceptedMineralType = type;
        EnsureTrayVisual();
        if (_trayVisual != null)
        {
            _trayVisual.SetMineralType(type);
            _trayVisual.SetAwayFromRailDirection(worldAwayDir);
        }
    }

    private void Start()
    {
        randomOffset = Random.Range(0f, 100f);
        EnsureTrayVisual();

        if (_trayVisual != null)
        {
            _bobTarget = _trayVisual.BobPivot;
            if (_bobTarget != null && !_bobTargetInitialized)
            {
                startY = _bobTarget.localPosition.y;
                _bobTargetInitialized = true;
            }
            _trayVisual.SetMineralType(acceptedMineralType);
            _trayVisual.SyncLandedCount(currentLoad);
        }
        else if (visualTransform != null)
        {
            _bobTarget = visualTransform;
            startY = visualTransform.localPosition.y;
            _bobTargetInitialized = true;
            _mr = visualTransform.GetComponent<MeshRenderer>();
        }
        else
        {
            _mr = GetComponent<MeshRenderer>();
        }

        if (_mr != null)
        {
            _mr.receiveShadows = false;
            _mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Keep the receiver readable, including the purple Sapphire stage.
        SetColor(MineralSpawner3D.GetMineralColor(acceptedMineralType));
    }

    private void Update()
    {
        if (_bobTarget != null && !isSailingAway)
        {
            if (_trayVisual != null)
            {
                // Bounded bob/tilt (< 0.08f corner dip) so tray bottom stays above raised grass.
                float bobY = Mathf.Sin(Time.time * 2f + randomOffset) * 0.020f;
                _bobTarget.localPosition = new Vector3(0f, startY + bobY, 0f);
                float rollZ = Mathf.Sin(Time.time * 1.5f + randomOffset) * 2.5f;
                float pitchX = Mathf.Sin(Time.time * 1.8f + randomOffset + 1.3f) * 1.5f;
                _bobTarget.localRotation = Quaternion.Euler(pitchX, 0f, rollZ);
            }
            else
            {
                float bobY = Mathf.Sin(Time.time * 2f + randomOffset) * 0.05f;
                _bobTarget.localPosition = new Vector3(
                    _bobTarget.localPosition.x,
                    startY + bobY,
                    _bobTarget.localPosition.z
                );

                float rollZ = Mathf.Sin(Time.time * 1.5f + randomOffset) * 5f;
                float pitchX = Mathf.Sin(Time.time * 1.8f + randomOffset + 1.3f) * 3f;
                _bobTarget.localRotation = Quaternion.Euler(pitchX, 0f, rollZ);
            }
        }
    }

    public Vector3 GetSlotLandingWorldPosition(int slotIndex)
    {
        EnsureTrayVisual();
        if (_trayVisual != null)
            return _trayVisual.GetSlotLandingWorldPosition(slotIndex);
        Transform target = visualTransform != null ? visualTransform : transform;
        return target.position + Vector3.up * 0.25f;
    }

    public Quaternion GetSlotLandingWorldRotation(int slotIndex)
    {
        if (_trayVisual != null)
            return _trayVisual.GetSlotLandingWorldRotation(slotIndex);
        return transform.rotation;
    }

    public float GetSlotLandingOreScale()
    {
        return _trayVisual != null ? _trayVisual.GetLandedOreScale() : 0.20f;
    }

    public void BeginAwaitingSinkRegistration()
    {
        _awaitingSinkRegistration = true;
    }

    public void ClearAwaitingSinkRegistration()
    {
        _awaitingSinkRegistration = false;
    }

    public void RegisterDeliveryFlight()
    {
        _awaitingSinkRegistration = false;
        _pendingFlightCount++;
    }

    public void NotifyDeliveryLanded(int slotIndex)
    {
        _awaitingSinkRegistration = false;
        if (_pendingFlightCount > 0)
            _pendingFlightCount--;
        if (_trayVisual != null && slotIndex >= 0)
            _trayVisual.SetLandedSlot(slotIndex, true);
        if (Application.isPlaying)
        {
            GameVfxManager.SpawnTrayUnloadSpark(
                GetSlotLandingWorldPosition(slotIndex),
                DockVisualPalette.GetTrayAccentColor(acceptedMineralType));
            if (_bobTarget != null)
                PrimeTween.Tween.PunchScale(_bobTarget, new Vector3(0.08f, -0.06f, 0.08f), 0.16f);
        }
    }

    public void NotifyDeliverySkipped(int slotIndex)
    {
        _awaitingSinkRegistration = false;
        if (_trayVisual != null && slotIndex >= 0)
            _trayVisual.SetLandedSlot(slotIndex, true);
    }

    public void SyncLandedSlots()
    {
        if (_trayVisual != null)
            _trayVisual.SyncLandedCount(currentLoad);
    }

    public void ReceiveMineralImmediate(Color mineralColor, MineralType type)
    {
        if (isSailingAway) return;
        int slotIndex = currentLoad;
        _suppressUnloadAudio = true;
        ReceiveMineral(mineralColor, type);
        _suppressUnloadAudio = false;
        if (_trayVisual != null)
            _trayVisual.SetLandedSlot(slotIndex, true);
    }

    public void ReceiveMineral(Color mineralColor, MineralType type)
    {
        if (isSailingAway) return;

        currentLoad++;

        if (GameUI.Instance != null)
        {
            GameUI.Instance.AddScore(1);
        }

        // Khi nhận được khoáng sản đầu tiên, thuyền đổi sang màu của khoáng sản đó
        SetColor(mineralColor);

        // Lược bỏ hiệu ứng lún vì làm thuyền chìm dưới nước quá nhanh

        if (currentLoad >= maxCapacity)
        {
            isSailingAway = true;
            if (!_suppressUnloadAudio)
            {
                AudioManager.PlaySfx(SfxId.TrayFull);
                Haptics.Vibrate();
                GameVfxManager.SpawnTrayFullCelebration(
                    transform.position + Vector3.up * 0.35f,
                    DockVisualPalette.GetTrayAccentColor(acceptedMineralType));
                CameraJuiceController.Shake(0.11f, 0.18f);
            }
            if (onBoatFull != null) onBoatFull.Invoke(this);
        }
        else if (!_suppressUnloadAudio)
        {
            AudioManager.PlaySfx(SfxId.Unload);
        }
    }

    public bool CanAcceptCargo(MineralType type)
    {
        if (isSailingAway) return false;
        return (type == acceptedMineralType && currentLoad < maxCapacity);
    }

    private void SetColor(Color c)
    {
        if (_trayVisual != null)
            return;

        if (_mr != null)
        {
            Material material = _mr.material;
            Color visibleColor = Color.Lerp(c, Color.white, 0.2f);
            material.color = visibleColor;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", visibleColor);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", visibleColor * 0.35f);
            }
        }
    }
}
