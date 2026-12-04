using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MagnetBoostController : MonoBehaviour
{
    public readonly struct RuntimeState
    {
        public readonly bool isActive;
        public readonly int remainingMoves;

        public RuntimeState(bool isActive, int remainingMoves)
        {
            this.isActive = isActive;
            this.remainingMoves = remainingMoves;
        }
    }

    private TrainController3D train;
    private int durationMoves = 3;
    private float radiusTiles = 2f;
    private int remainingMoves;
    private bool isActive;
    private int remainingUses;
    private bool unlimitedUses = true;
    private bool hasLastPulsePosition;
    private Vector3 lastPulsePosition;
    private GameObject rangeIndicator;
    private LineRenderer rangeLine;
    private Material rangeMaterial;

    public int RemainingUses => BoostInventoryHelper.GetRemainingUses(PlayerDataService.BoostKind.Magnet, unlimitedUses, remainingUses);
    public bool HasUnlimitedUses => unlimitedUses;
    public bool IsLocked => BoostInventoryHelper.IsLocked(PlayerDataService.BoostKind.Magnet, unlimitedUses);
    public bool NewlyUnlockedGiftGranted { get; private set; }
    public bool IsActive => isActive;
    public int RemainingMoves => remainingMoves;
    public float RadiusTiles => radiusTiles;
    public bool CanRequest =>
        train != null &&
        !IsLocked &&
        (unlimitedUses || RemainingUses > 0) &&
        !isActive &&
        train.CanActivateMagnet &&
        (GameManager.Instance == null ||
         (!GameManager.Instance.isGameOver && !GameManager.Instance.isLevelComplete));

    public void Configure(TrainController3D trainController, int moves, float radiusInTiles)
    {
        if (train != null && train != trainController)
            train.UnregisterMagnetBoost(this);

        train = trainController;
        durationMoves = Mathf.Max(1, moves);
        radiusTiles = Mathf.Max(0.1f, radiusInTiles);
        remainingMoves = 0;
        isActive = false;
        remainingUses = 1;
        unlimitedUses = BoostInventoryHelper.ShouldStartUnlimited();
        NewlyUnlockedGiftGranted = BoostInventoryHelper.TryGrantFirstUnlockGift(PlayerDataService.BoostKind.Magnet, unlimitedUses);
        hasLastPulsePosition = false;
        train?.RegisterMagnetBoost(this);
        if (rangeIndicator != null)
        {
            RebuildRangeIndicator();
            rangeIndicator.SetActive(false);
        }
    }

    private void OnEnable() => PlayerDataService.OnBoostCountChanged += OnBoostCountChanged;
    private void OnDisable() => PlayerDataService.OnBoostCountChanged -= OnBoostCountChanged;
    private void OnBoostCountChanged(PlayerDataService.BoostKind kind, int _) { if (kind == PlayerDataService.BoostKind.Magnet) RefreshUI(); }

    private void Start()
    {
        if (GameUI.Instance != null) GameUI.Instance.BindMagnet(this);
    }

    private void Update()
    {
        UpdateRangeIndicator();
        if (!isActive || train == null || !train.CanMagnetAttract) return;
        if (GameManager.Instance != null &&
            (GameManager.Instance.isGameOver || GameManager.Instance.isLevelComplete)) return;

        float pulseDistance = Mathf.Max(0.05f, train.gridSize * 0.2f);
        Vector3 currentPosition = train.transform.position;
        if (hasLastPulsePosition && HorizontalDistance(currentPosition, lastPulsePosition) < pulseDistance)
            return;

        AttractNearbyMinerals();
        lastPulsePosition = currentPosition;
        hasLastPulsePosition = true;
    }

    private void OnDestroy()
    {
        train?.UnregisterMagnetBoost(this);
        DestroyRuntimeObject(rangeMaterial);
        if (GameUI.Instance != null) GameUI.Instance.UnbindMagnet(this);
    }

    public void Activate()
    {
        if (!isActive && BoostInventoryHelper.TryOpenBuyPopupIfEmpty(PlayerDataService.BoostKind.Magnet, unlimitedUses, remainingUses, RefreshUI))
            return;

        if (!CanRequest) return;
        if (!BoostInventoryHelper.ConsumeUse(PlayerDataService.BoostKind.Magnet, unlimitedUses, ref remainingUses))
            return;

        isActive = true;
        AudioManager.PlaySfx(SfxId.BoostUse);
        Haptics.Vibrate();
        remainingMoves = durationMoves;
        hasLastPulsePosition = false;
        EnsureRangeIndicator();
        UpdateRangeIndicator();
        RefreshUI();

        if (GameUI.Instance != null)
            GameUI.Instance.ShowBoostMessage(LocalizationService.Format("boost.magnet_active", durationMoves), BoostMessageStyle.Instruction, false);
    }

    public void OnMoveCompleted()
    {
        if (!isActive) return;

        remainingMoves = Mathf.Max(0, remainingMoves - 1);
        if (remainingMoves == 0)
        {
            isActive = false;
            hasLastPulsePosition = false;
            if (rangeIndicator != null) rangeIndicator.SetActive(false);
        }
        RefreshUI();
    }

    public RuntimeState CaptureRuntimeState()
    {
        return new RuntimeState(isActive, remainingMoves);
    }

    public void RestoreRuntimeState(RuntimeState state)
    {
        isActive = state.isActive && state.remainingMoves > 0;
        remainingMoves = isActive ? Mathf.Clamp(state.remainingMoves, 1, durationMoves) : 0;
        hasLastPulsePosition = false;
        if (isActive) EnsureRangeIndicator();
        UpdateRangeIndicator();
        RefreshUI();
    }

    private void EnsureRangeIndicator()
    {
        if (rangeIndicator != null) return;

        rangeIndicator = new GameObject("MagnetRangeIndicator");
        rangeIndicator.transform.SetParent(transform, false);
        rangeLine = rangeIndicator.AddComponent<LineRenderer>();
        rangeLine.useWorldSpace = false;
        rangeLine.loop = true;
        rangeLine.positionCount = 64;
        rangeLine.widthMultiplier = Mathf.Max(0.07f, train.gridSize * 0.11f);
        rangeLine.numCornerVertices = 4;
        rangeLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rangeLine.receiveShadows = false;

        // LineRenderer vertex color controls the animated transparency. Keep the
        // material alpha opaque so the two alpha values are not multiplied down.
        rangeMaterial = CreateTransparentMaterial(Color.white);
        rangeLine.sharedMaterial = rangeMaterial;
        RebuildRangeIndicator();
    }

    private void RebuildRangeIndicator()
    {
        if (rangeLine == null || train == null) return;

        float radius = radiusTiles * train.gridSize;
        for (int i = 0; i < rangeLine.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / rangeLine.positionCount;
            rangeLine.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }
    }

    private void UpdateRangeIndicator()
    {
        if (rangeIndicator == null) return;

        bool shouldShow = isActive && train != null && train.CanActivateMagnet;
        rangeIndicator.SetActive(shouldShow);
        if (!shouldShow) return;

        rangeIndicator.transform.position = train.transform.position + Vector3.up * 0.05f;
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 3.2f) * 0.025f;
        rangeIndicator.transform.localScale = Vector3.one * pulse;

        float alpha = 0.65f + (Mathf.Sin(Time.unscaledTime * 3.2f) + 1f) * 0.075f;
        Color lineColor = new Color(0.02f, 0.72f, 0.54f, alpha);
        rangeLine.startColor = lineColor;
        rangeLine.endColor = lineColor;
    }

    private void AttractNearbyMinerals()
    {
        float worldRadius = radiusTiles * train.gridSize;
        float maxVerticalDifference = Mathf.Max(0.22f, train.gridSize * 0.25f);
        Collider[] hits = Physics.OverlapSphere(
            train.transform.position,
            worldRadius,
            ~0,
            QueryTriggerInteraction.Collide);

        HashSet<Mineral3D> unique = new HashSet<Mineral3D>();
        List<Mineral3D> minerals = new List<Mineral3D>();
        foreach (Collider hit in hits)
        {
            Mineral3D mineral = hit != null ? hit.GetComponentInParent<Mineral3D>() : null;
            if (mineral == null || mineral.IsCollected || !unique.Add(mineral)) continue;
            if (Mathf.Abs(mineral.transform.position.y - train.transform.position.y) > maxVerticalDifference)
                continue;
            minerals.Add(mineral);
        }

        minerals.Sort((a, b) =>
        {
            float distanceA = (a.transform.position - train.transform.position).sqrMagnitude;
            float distanceB = (b.transform.position - train.transform.position).sqrMagnitude;
            int distanceOrder = distanceA.CompareTo(distanceB);
            return distanceOrder != 0 ? distanceOrder : a.GetInstanceID().CompareTo(b.GetInstanceID());
        });

        foreach (Mineral3D mineral in minerals)
        {
            if (mineral == null || mineral.IsCollected) continue;
            Vector3 startPosition = mineral.transform.position;
            Color color = mineral.mineralColor;
            if (train.TryCollectMineral(mineral, out _))
                StartCoroutine(AnimateAttraction(startPosition, color));
        }
    }

    private IEnumerator AnimateAttraction(Vector3 startPosition, Color color)
    {
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.name = "MagnetMineralTrail";
        visual.transform.SetParent(transform, true);
        visual.transform.position = startPosition;
        visual.transform.localScale = Vector3.one * 0.22f;

        Collider visualCollider = visual.GetComponent<Collider>();
        if (visualCollider != null) Destroy(visualCollider);
        Renderer visualRenderer = visual.GetComponent<Renderer>();
        Material material = CreateColoredMaterial(color);
        if (visualRenderer != null) visualRenderer.sharedMaterial = material;

        const float duration = 0.24f;
        float elapsed = 0f;
        while (visual != null && train != null && elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            Vector3 destination = train.transform.position + Vector3.up * 0.25f;
            Vector3 midpoint = Vector3.Lerp(startPosition, destination, 0.5f) + Vector3.up * 0.65f;
            Vector3 first = Vector3.Lerp(startPosition, midpoint, eased);
            Vector3 second = Vector3.Lerp(midpoint, destination, eased);
            visual.transform.position = Vector3.Lerp(first, second, eased);
            visual.transform.localScale = Vector3.one * Mathf.Lerp(0.22f, 0.08f, eased);
            elapsed += Time.deltaTime;
            yield return null;
        }

        DestroyRuntimeObject(visual);
        DestroyRuntimeObject(material);
    }

    private void RefreshUI()
    {
        if (GameUI.Instance != null) GameUI.Instance.UpdateMagnetDisplay(this);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        Vector2 delta = new Vector2(a.x - b.x, a.z - b.z);
        return delta.magnitude;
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

    private static Material CreateTransparentMaterial(Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        Material material = new Material(shader) { color = color };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = 3000;
        return material;
    }

    private static void DestroyRuntimeObject(Object target)
    {
        if (target == null) return;
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
