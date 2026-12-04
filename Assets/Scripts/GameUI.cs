using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public enum BoostMessageStyle
{
    Instruction,
    Warning
}

public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    [Header("Theme")]
    public GameplayUITheme theme;

    [Header("Top Bar")]
    public TextMeshProUGUI levelText;
    public Image progressBarFill;
    public TextMeshProUGUI progressText;

    private int currentTargetScore = 1;
    private int currentScore = 0;
    private ShovelBoostController shovelController;
    private BoostButtonRefs shovelRefs;
    private BoomerangBoostController boomerangController;
    private BoostButtonRefs boomerangRefs;
    private UndoBoostController undoController;
    private BoostButtonRefs undoRefs;
    private UndoBoostController undoConfirmationController;
    private GameObject undoConfirmationRoot;
    private CanvasGroup undoConfirmationGroup;
    private RectTransform undoConfirmationCard;
    private RectTransform undoConfirmationSafeAreaContent;
    private Image undoConfirmationOverlay;
    private EventTrigger undoConfirmationOverlayTrigger;
    private Button undoConfirmButton;
    private Button undoCancelButton;
    private Coroutine undoConfirmationRoutine;
    private MagnetBoostController magnetController;
    private BoostButtonRefs magnetRefs;
    private TextMeshProUGUI boostMessageText;
    private CanvasGroup boostMessageGroup;
    private Coroutine hideMessageRoutine;
    private RectTransform safeAreaRoot;
    private Button settingsButton;
    private int currentLevelId = 1;
    private TextMeshProUGUI undoConfirmTitleText;
    private TextMeshProUGUI undoConfirmDescText;
    private TextMeshProUGUI undoConfirmBtnText;
    private TextMeshProUGUI undoCancelBtnText;

    private void OnEnable()
    {
        LocalizationService.OnLanguageChanged += HandleLanguageChanged;
    }

    private void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void HandleLanguageChanged()
    {
        SetLevel(currentLevelId);
        if (undoConfirmTitleText != null) undoConfirmTitleText.text = LocalizationService.Get("undo.title");
        if (undoConfirmDescText != null) undoConfirmDescText.text = LocalizationService.Get("undo.desc");
        if (undoConfirmBtnText != null) undoConfirmBtnText.text = LocalizationService.Get("undo.confirm");
        if (undoCancelBtnText != null) undoCancelBtnText.text = LocalizationService.Get("common.cancel");
    }

    private struct BoostButtonRefs
    {
        public Button button;
        public Image background;
        public Image selectedGlow;
        public Image icon;
        public Image countBadge;
        public TextMeshProUGUI countText;
        public Image lockOverlay;
    }

        private void Awake()

    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnsureSafeAreaRoot();
    }

    private void OnDestroy()
    {
        if (undoConfirmationRoutine != null)
            StopCoroutine(undoConfirmationRoutine);
        undoConfirmationRoutine = null;
        undoConfirmationController = null;
        if (Instance == this) Instance = null;
    }

    private void EnsureSafeAreaRoot()
    {
        if (safeAreaRoot != null) return;

        Transform existing = transform.Find("MobileSafeArea");
        if (existing != null)
        {
            safeAreaRoot = existing as RectTransform;
            if (existing.GetComponent<MobileSafeArea>() == null)
                existing.gameObject.AddComponent<MobileSafeArea>();
            return;
        }

        GameObject safeAreaObject = new GameObject(
            "MobileSafeArea",
            typeof(RectTransform),
            typeof(MobileSafeArea));
        safeAreaObject.layer = gameObject.layer;
        safeAreaObject.transform.SetParent(transform, false);
        safeAreaRoot = safeAreaObject.GetComponent<RectTransform>();

        // Preserve the authored UI hierarchy while making every HUD element
        // respect notches, rounded corners and the Android navigation inset.
        Transform[] existingChildren = new Transform[transform.childCount - 1];
        int index = 0;
        foreach (Transform child in transform)
        {
            if (child == safeAreaRoot) continue;
            existingChildren[index++] = child;
        }
        foreach (Transform child in existingChildren)
            child.SetParent(safeAreaRoot, false);
    }

    private Transform GetUiRoot()
    {
        if (safeAreaRoot == null) EnsureSafeAreaRoot();
        return safeAreaRoot != null ? safeAreaRoot : transform;
    }

    public Transform UiRoot => GetUiRoot();

    private void Start()
    {
        ApplyCompactTopBarLayout();
        EnsureSettingsButton();
        EnsureShovelButton();
        EnsureBoomerangButton();
        EnsureUndoButton();
        EnsureMagnetButton();
        GridAlgorithmHudUI.Attach(this, safeAreaRoot, theme);
        if (LevelLoader.Instance != null)
        {
            SetLevel(LevelLoader.Instance.currentLevelId);
        }
        UpdateProgress(0, 100); // Default placeholder
    }

    private void ApplyCompactTopBarLayout()
    {
        RectTransform topBar = GetUiRoot().Find("TopBar") as RectTransform;
        if (topBar == null) return;

        topBar.anchorMin = new Vector2(0f, 1f);
        topBar.anchorMax = new Vector2(1f, 1f);
        topBar.pivot = new Vector2(0.5f, 1f);
        topBar.anchoredPosition = new Vector2(0f, -16f);
        topBar.sizeDelta = new Vector2(0f, 140f);

        RectTransform levelBadge = topBar.Find("LevelBadge") as RectTransform;
        if (levelBadge != null)
        {
            levelBadge.anchorMin = levelBadge.anchorMax = new Vector2(0f, 0.5f);
            levelBadge.pivot = new Vector2(0f, 0.5f);
            levelBadge.anchoredPosition = new Vector2(24f, 0f);
            levelBadge.sizeDelta = new Vector2(138f, 128f);
            var img = levelBadge.GetComponent<Image>();
            if (img != null && theme != null)
            {
                img.sprite = theme.levelBadgeBg;
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
                img.raycastTarget = false;
            }
        }

        RectTransform progressBackground = topBar.Find("ProgressBarBG") as RectTransform;
        if (progressBackground != null)
        {
            progressBackground.anchorMin = new Vector2(0.5f, 0.5f);
            progressBackground.anchorMax = new Vector2(0.5f, 0.5f);
            progressBackground.pivot = new Vector2(0.5f, 0.5f);
            progressBackground.anchoredPosition = Vector2.zero;
            progressBackground.sizeDelta = new Vector2(690f, 98f);

            var bgImg = progressBackground.GetComponent<Image>();
            if (bgImg != null && theme != null)
            {
                bgImg.sprite = theme.progressBg;
                bgImg.type = Image.Type.Simple;
                bgImg.preserveAspect = true;
                bgImg.color = Color.white;
                bgImg.raycastTarget = false;
            }

            var shadow = progressBackground.GetComponent<UnityEngine.UI.Shadow>();
            if (shadow != null)
            {
                if (Application.isPlaying) Destroy(shadow);
                else DestroyImmediate(shadow);
            }
        }

        Transform oldTrack = progressBackground != null ? progressBackground.Find("ProgressTrack") : null;
        if (oldTrack != null)
        {
            if (progressBarFill != null && progressBarFill.transform.parent == oldTrack)
                progressBarFill.transform.SetParent(progressBackground, false);
            if (progressText != null && progressText.transform.parent == oldTrack)
                progressText.transform.SetParent(progressBackground, false);

            if (Application.isPlaying) Destroy(oldTrack.gameObject);
            else DestroyImmediate(oldTrack.gameObject);
        }

        if (progressBarFill != null && theme != null)
        {
            progressBarFill.transform.SetParent(progressBackground, false);
            progressBarFill.sprite = theme.progressFill;
            progressBarFill.type = Image.Type.Filled;
            progressBarFill.fillMethod = Image.FillMethod.Horizontal;
            progressBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressBarFill.color = Color.white;
            progressBarFill.raycastTarget = false;

            RectTransform fillRt = progressBarFill.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0.5f, 0.5f);
            fillRt.anchorMax = new Vector2(0.5f, 0.5f);
            fillRt.pivot = new Vector2(0.5f, 0.5f);
            fillRt.anchoredPosition = Vector2.zero;
            fillRt.sizeDelta = new Vector2(520f, 38f);
        }

        if (levelText != null)
        {
            levelText.font = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
            levelText.alignment = TextAlignmentOptions.Center;
            levelText.fontStyle = FontStyles.Bold;
            levelText.color = new Color(0.24f, 0.15f, 0.13f, 1f);
            levelText.raycastTarget = false;
            levelText.enableAutoSizing = true;
            levelText.fontSizeMin = 18;
            levelText.fontSizeMax = 28;
            levelText.textWrappingMode = TextWrappingModes.NoWrap;

            var shadow = levelText.GetComponent<UnityEngine.UI.Shadow>();
            if (shadow == null) shadow = levelText.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(1f, 1f, 1f, 0.6f);
            shadow.effectDistance = new Vector2(0f, -2f);

            RectTransform rt = levelText.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8f, 8f);
            rt.offsetMax = new Vector2(-8f, -8f);
        }

        if (progressText != null)
        {
            progressText.transform.SetParent(progressBackground, false);
            progressText.transform.SetAsLastSibling();
            progressText.font = theme != null ? theme.uiFont : null;
            progressText.alignment = TextAlignmentOptions.Center;
            progressText.textWrappingMode = TextWrappingModes.NoWrap;
            progressText.fontSize = 30;
            progressText.fontStyle = FontStyles.Bold;
            progressText.color = Color.white;
            progressText.raycastTarget = false;
            progressText.enableAutoSizing = false;

            var shadow = progressText.GetComponent<UnityEngine.UI.Shadow>();
            if (shadow == null) shadow = progressText.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(2f, -2f);

            RectTransform ptRect = progressText.rectTransform;
            ptRect.anchorMin = Vector2.zero;
            ptRect.anchorMax = Vector2.one;
            ptRect.offsetMin = Vector2.zero;
            ptRect.offsetMax = Vector2.zero;
        }
    }

    private void EnsureSettingsButton()
    {
        Transform topBar = GetUiRoot().Find("TopBar");
        Transform badge = topBar != null ? topBar.Find("SettingsBadge") : null;
        if (badge == null)
        {
            GameObject badgeObject = new GameObject(
                "SettingsBadge",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            badgeObject.layer = gameObject.layer;
            badgeObject.transform.SetParent(topBar != null ? topBar : GetUiRoot(), false);
            badge = badgeObject.transform;
        }

        RectTransform rect = badge as RectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-24f, 0f);
        rect.sizeDelta = new Vector2(106f, 110f);

        Image graphic = badge.GetComponent<Image>();
        if (graphic == null) graphic = badge.gameObject.AddComponent<Image>();
        graphic.sprite = theme != null ? theme.menuButton : null;
        graphic.type = Image.Type.Simple;
        graphic.preserveAspect = true;
        graphic.color = Color.white;
        graphic.raycastTarget = true;

        var shadow = badge.GetComponent<Shadow>();
        if (shadow != null)
        {
            if (Application.isPlaying) Destroy(shadow);
            else DestroyImmediate(shadow);
        }

        settingsButton = badge.GetComponent<Button>();
        if (settingsButton == null) settingsButton = badge.gameObject.AddComponent<Button>();
        settingsButton.targetGraphic = graphic;
        settingsButton.onClick.RemoveListener(OpenSettings);
        settingsButton.onClick.AddListener(OpenSettings);

        // Remove old children
        Transform labelTransform = badge.Find("Label");
        if (labelTransform != null)
        {
            if (Application.isPlaying) Destroy(labelTransform.gameObject);
            else DestroyImmediate(labelTransform.gameObject);
        }

        TextMeshProUGUI icon = badge.GetComponentInChildren<TextMeshProUGUI>(true);
        if (icon != null)
        {
            if (Application.isPlaying) Destroy(icon.gameObject);
            else DestroyImmediate(icon.gameObject);
        }

        Transform iconTransform = badge.Find("GearIcon");
        if (iconTransform != null)
        {
            if (Application.isPlaying) Destroy(iconTransform.gameObject);
            else DestroyImmediate(iconTransform.gameObject);
        }

        Transform oldMenu = GetUiRoot().Find("TopBar/MenuButton");
        if (oldMenu != null)
        {
            if (Application.isPlaying) Destroy(oldMenu.gameObject);
            else DestroyImmediate(oldMenu.gameObject);
        }
    }

    private void OpenSettings()
    {
        SettingsPopupUI.Show(theme);
    }

    private void Update()
    {
        // Train state can change after tunnel emergence or unloading without a
        // new UI binding event. Keep the boost button state in sync.
        if (shovelController != null) UpdateShovelDisplay(shovelController);
                if (boomerangController != null) UpdateBoomerangDisplay(boomerangController);
        if (undoController != null) UpdateUndoDisplay(undoController);
        if (magnetController != null) UpdateMagnetDisplay(magnetController);
    }

    public void SetLevel(int levelId)
    {
        currentLevelId = levelId;
        if (levelText != null)
        {
            levelText.text = LocalizationService.Format("hud.level", levelId);
        }
    }

    public void UpdateProgress(int current, int max)
    {
        currentScore = current;
        currentTargetScore = max;

        float pct = max > 0 ? (float)current / max : 0f;

        if (progressBarFill != null)
        {
            progressBarFill.fillAmount = pct;
        }

        if (progressText != null)
        {
            progressText.text = $"{Mathf.RoundToInt(pct * 100)}%";
        }
    }

    // Call this when a boat finishes loading or mineral is delivered
    public void AddScore(int amount = 1)
    {
        currentScore += amount;
        UpdateProgress(currentScore, currentTargetScore);
    }

    public void BindShovel(ShovelBoostController controller)
    {
        shovelController = controller;
        EnsureShovelButton();
        if (shovelRefs.button != null) shovelRefs.button.gameObject.SetActive(true);
        UpdateShovelDisplay(controller);
        if (controller != null && !controller.IsLocked && controller.NewlyUnlockedGiftGranted && shovelRefs.button != null)
            GameplayTutorialUI.ShowBoostUnlock(PlayerDataService.BoostKind.Shovel, shovelRefs.button.GetComponent<RectTransform>(), theme);
    }

    public void UnbindShovel(ShovelBoostController controller)
    {
        if (shovelController != controller) return;
        shovelController = null;
        if (shovelRefs.button != null) shovelRefs.button.gameObject.SetActive(false);
    }

    public void UpdateShovelDisplay(ShovelBoostController controller)
    {
        if (controller == null || controller != shovelController) return;
        EnsureShovelButton();

        bool isLocked = controller.IsLocked;
        bool canCancel = controller.IsWaitingForGridCenter || controller.IsTargeting;
        bool isSelecting = controller.IsTargeting;
        bool isEmptyBuy = !isLocked && !controller.HasUnlimitedUses && controller.RemainingUses <= 0 &&
                          (GameManager.Instance == null || (!GameManager.Instance.isGameOver && !GameManager.Instance.isLevelComplete));
        bool interactable = !isLocked && (canCancel || controller.CanRequest || isEmptyBuy);
        bool showDisabledVisual = isLocked || (!interactable && !isEmptyBuy);
        SetBoostButtonState(
            ref shovelRefs,
            theme != null ? theme.shovelBoostIcon : null,
            controller.HasUnlimitedUses,
            controller.RemainingUses.ToString(),
            isSelecting,
            showDisabledVisual,
            interactable,
            isLocked,
            isEmptyBuy);
    }

    private void EnsureShovelButton()
    {
        if (shovelRefs.button != null) return;

        shovelRefs = CreateBoostButton(
            "ShovelBoostButton",
            0.125f,
            theme != null ? theme.shovelBoostIcon : null);

        shovelRefs.button.onClick.AddListener(OnShovelPressed);
        shovelRefs.button.gameObject.SetActive(shovelController != null);
    }

    private void OnShovelPressed()
    {
        GameplayTutorialUI.DismissBoostUnlock();
        if (shovelController != null) shovelController.ActivateOrCancel();
    }

    public void BindBoomerang(BoomerangBoostController controller)
    {
        boomerangController = controller;
        EnsureBoomerangButton();
        boomerangRefs.button.gameObject.SetActive(true);
        UpdateBoomerangDisplay(controller);
        if (controller != null && !controller.IsLocked && controller.NewlyUnlockedGiftGranted && boomerangRefs.button != null)
            GameplayTutorialUI.ShowBoostUnlock(PlayerDataService.BoostKind.Boomerang, boomerangRefs.button.GetComponent<RectTransform>(), theme);
    }

    public void UnbindBoomerang(BoomerangBoostController controller)
    {
        if (boomerangController != controller) return;
        boomerangController = null;
        if (boomerangRefs.button != null) boomerangRefs.button.gameObject.SetActive(false);
    }

    public void UpdateBoomerangDisplay(BoomerangBoostController controller)
    {
        if (controller == null || controller != boomerangController) return;
        EnsureBoomerangButton();

        bool isLocked = controller.IsLocked;
        bool canCancel = controller.IsWaitingForGridCenter || controller.IsWaitingForConfirmation;
        bool isSelecting = controller.IsWaitingForConfirmation;
        bool isEmptyBuy = !isLocked && !controller.HasUnlimitedUses && controller.RemainingUses <= 0 &&
                          (GameManager.Instance == null || (!GameManager.Instance.isGameOver && !GameManager.Instance.isLevelComplete));
        bool interactable = !isLocked && (canCancel || controller.CanRequest || isEmptyBuy);
        bool showDisabledVisual = isLocked || (!interactable && !isEmptyBuy);
        SetBoostButtonState(
            ref boomerangRefs,
            theme != null ? theme.boomerangBoostIcon : null,
            controller.HasUnlimitedUses,
            controller.RemainingUses.ToString(),
            isSelecting,
            showDisabledVisual,
            interactable,
            isLocked,
            isEmptyBuy);
    }

    public void ShowBoostMessage(string message, BoostMessageStyle style, bool persistent, float duration = 2.5f)
    {
        EnsureBoostMessage();
        if (hideMessageRoutine != null)
        {
            StopCoroutine(hideMessageRoutine);
            hideMessageRoutine = null;
        }

        var img = boostMessageText.transform.parent.GetComponent<UnityEngine.UI.Image>();
        var shadow = boostMessageText.GetComponent<UnityEngine.UI.Shadow>();

        if (style == BoostMessageStyle.Instruction)
        {
            if (theme != null) img.sprite = theme.headerPurple;
            boostMessageText.color = Color.white;
            boostMessageText.textWrappingMode = TextWrappingModes.NoWrap;
            if (shadow != null) shadow.effectColor = new Color(0f, 0f, 0f, 0.30f);
        }
        else
        {
            if (theme != null) img.sprite = theme.headerYellow;
            boostMessageText.color = theme != null ? theme.boostMessageTextColor : new Color(0.22f, 0.08f, 0.32f, 1f);
            boostMessageText.textWrappingMode = TextWrappingModes.Normal;
            if (shadow != null) shadow.effectColor = new Color(0f, 0f, 0f, 0.20f);
        }

        boostMessageText.text = message;
        boostMessageText.transform.parent.gameObject.SetActive(true);

        hideMessageRoutine = StartCoroutine(AnimateBoostMessage(persistent, duration));
    }

    private System.Collections.IEnumerator AnimateBoostMessage(bool persistent, float duration)
    {
        boostMessageText.transform.parent.localScale = new Vector3(0.92f, 0.92f, 1f);
        boostMessageGroup.alpha = 0f;

        float t = 0;
        while (t < 0.15f)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / 0.15f);
            boostMessageGroup.alpha = p;
            float s = Mathf.Lerp(0.92f, 1f, p);
            boostMessageText.transform.parent.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        boostMessageGroup.alpha = 1f;
        boostMessageText.transform.parent.localScale = Vector3.one;

        if (!persistent)
        {
            yield return new WaitForSecondsRealtime(duration);
            t = 0;
            while (t < 0.20f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / 0.20f);
                boostMessageGroup.alpha = 1f - p;
                yield return null;
            }
            boostMessageGroup.alpha = 0f;
            boostMessageText.transform.parent.gameObject.SetActive(false);
        }

        if (!persistent) hideMessageRoutine = null;
    }

    public void HideBoostMessage()
    {
        if (hideMessageRoutine != null)
        {
            StopCoroutine(hideMessageRoutine);
            hideMessageRoutine = null;
        }
        if (boostMessageText != null && boostMessageGroup != null && boostMessageText.transform.parent.gameObject.activeInHierarchy)
        {
            hideMessageRoutine = StartCoroutine(AnimateHideBoostMessage());
        }
    }

    private System.Collections.IEnumerator AnimateHideBoostMessage()
    {
        float t = 0;
        float startAlpha = boostMessageGroup.alpha;
        while (t < 0.20f)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / 0.20f);
            boostMessageGroup.alpha = Mathf.Lerp(startAlpha, 0f, p);
            yield return null;
        }
        boostMessageGroup.alpha = 0f;
        boostMessageText.transform.parent.gameObject.SetActive(false);
        hideMessageRoutine = null;
    }

    public void BindUndo(UndoBoostController controller)
    {
        undoController = controller;
        EnsureUndoButton();
        undoRefs.button.gameObject.SetActive(true);
        UpdateUndoDisplay(controller);
        if (controller != null && !controller.IsLocked && controller.NewlyUnlockedGiftGranted && undoRefs.button != null)
            GameplayTutorialUI.ShowBoostUnlock(PlayerDataService.BoostKind.Undo, undoRefs.button.GetComponent<RectTransform>(), theme);
    }

    public void UnbindUndo(UndoBoostController controller)
    {
        if (undoController != controller) return;
        HideUndoConfirmation(controller);
        undoController = null;
        if (undoRefs.button != null) undoRefs.button.gameObject.SetActive(false);
    }

    public void UpdateUndoDisplay(UndoBoostController controller)
    {
        if (controller == null || controller != undoController) return;
        EnsureUndoButton();

        bool isLocked = controller.IsLocked;
        bool canCancel = controller.IsWaitingForGridCenter || controller.IsWaitingForConfirmation;
        bool isSelecting = controller.IsWaitingForConfirmation;
        bool isEmptyBuy = !isLocked && !controller.HasUnlimitedUses && controller.RemainingUses <= 0 &&
                          (GameManager.Instance == null || (!GameManager.Instance.isGameOver && !GameManager.Instance.isLevelComplete));
        bool interactable = !isLocked && (canCancel || controller.CanRequest || isEmptyBuy);
        bool showDisabledVisual = isLocked || (!interactable && !isEmptyBuy);
        SetBoostButtonState(
            ref undoRefs,
            theme != null ? theme.undoBoostIcon : null,
            controller.HasUnlimitedUses,
            controller.RemainingUses.ToString(),
            isSelecting,
            showDisabledVisual,
            interactable,
            isLocked,
            isEmptyBuy);
    }

    public void BindMagnet(MagnetBoostController controller)
    {
        magnetController = controller;
        EnsureMagnetButton();
        magnetRefs.button.gameObject.SetActive(true);
        UpdateMagnetDisplay(controller);
        if (controller != null && !controller.IsLocked && controller.NewlyUnlockedGiftGranted && magnetRefs.button != null)
            GameplayTutorialUI.ShowBoostUnlock(PlayerDataService.BoostKind.Magnet, magnetRefs.button.GetComponent<RectTransform>(), theme);
    }

    public void UnbindMagnet(MagnetBoostController controller)
    {
        if (magnetController != controller) return;
        magnetController = null;
        if (magnetRefs.button != null) magnetRefs.button.gameObject.SetActive(false);
    }

    public void UpdateMagnetDisplay(MagnetBoostController controller)
    {
        if (controller == null || controller != magnetController) return;
        EnsureMagnetButton();

        bool isLocked = controller.IsLocked;
        bool isActive = controller.IsActive;
        bool isEmptyBuy = !isLocked && !isActive && !controller.HasUnlimitedUses && controller.RemainingUses <= 0 &&
                          (GameManager.Instance == null || (!GameManager.Instance.isGameOver && !GameManager.Instance.isLevelComplete));
        bool hideBadge = !isActive && controller.HasUnlimitedUses;
        string badgeText = isActive ? controller.RemainingMoves.ToString() : controller.RemainingUses.ToString();
        bool buttonInteractable = !isLocked && !isActive && (controller.CanRequest || isEmptyBuy);
        bool showDisabledVisual = isLocked || (!controller.CanRequest && !isActive && !isEmptyBuy);
        SetBoostButtonState(
            ref magnetRefs,
            theme != null ? theme.magnetBoostIcon : null,
            hideBadge,
            badgeText,
            isActive, // isSelecting (Glow on when active)
            showDisabledVisual, // showDisabledVisual (normal visual when active or buying)
            buttonInteractable,
            isLocked,
            isEmptyBuy);
    }

    public void ShowUndoConfirmation(UndoBoostController controller)
    {
        if (controller == null) return;

        undoConfirmationController = controller;
        EnsureUndoConfirmationButtons();
        undoConfirmationRoot.transform.SetAsLastSibling();
        undoConfirmationRoot.SetActive(true);
        undoConfirmationGroup.blocksRaycasts = true;
        undoConfirmationGroup.interactable = true;

        if (undoConfirmationRoutine != null)
            StopCoroutine(undoConfirmationRoutine);
        undoConfirmationGroup.alpha = 0f;
        undoConfirmationCard.localScale = new Vector3(0.92f, 0.92f, 1f);
        if (Application.isPlaying)
            undoConfirmationRoutine = StartCoroutine(AnimateUndoConfirmation());
        else
        {
            undoConfirmationGroup.alpha = 1f;
            undoConfirmationCard.localScale = Vector3.one;
        }
    }

    public void HideUndoConfirmation(UndoBoostController controller)
    {
        if (controller == null || undoConfirmationController != controller) return;

        if (undoConfirmationRoutine != null)
            StopCoroutine(undoConfirmationRoutine);
        undoConfirmationRoutine = null;

        if (undoConfirmationGroup != null)
        {
            undoConfirmationGroup.alpha = 0f;
            undoConfirmationGroup.blocksRaycasts = false;
            undoConfirmationGroup.interactable = false;
        }
        if (undoConfirmationCard != null)
            undoConfirmationCard.localScale = Vector3.one;
        if (undoConfirmationRoot != null)
            undoConfirmationRoot.SetActive(false);
        undoConfirmationController = null;
    }

    private IEnumerator AnimateUndoConfirmation()
    {
        const float duration = 0.20f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            undoConfirmationGroup.alpha = progress;

            float scaleProgress = progress < 0.7f
                ? Mathf.Lerp(0.92f, 1.03f, progress / 0.7f)
                : Mathf.Lerp(1.03f, 1f, (progress - 0.7f) / 0.3f);
            undoConfirmationCard.localScale = new Vector3(scaleProgress, scaleProgress, 1f);
            yield return null;
        }

        undoConfirmationGroup.alpha = 1f;
        undoConfirmationCard.localScale = Vector3.one;
        undoConfirmationRoutine = null;
    }



    private void EnsureBoomerangButton()
    {
        if (boomerangRefs.button != null) return;

        boomerangRefs = CreateBoostButton(
            "BoomerangBoostButton",
            0.375f,
            theme != null ? theme.boomerangBoostIcon : null);
        boomerangRefs.button.onClick.AddListener(OnBoomerangPressed);
        boomerangRefs.button.gameObject.SetActive(boomerangController != null);
    }

    private void EnsureUndoButton()
    {
        if (undoRefs.button != null) return;

        undoRefs = CreateBoostButton(
            "UndoBoostButton",
            0.625f,
            theme != null ? theme.undoBoostIcon : null);
        undoRefs.button.onClick.AddListener(OnUndoPressed);
        undoRefs.button.gameObject.SetActive(undoController != null);
    }

    private void EnsureMagnetButton()
    {
        if (magnetRefs.button != null) return;

        magnetRefs = CreateBoostButton(
            "MagnetBoostButton",
            0.875f,
            theme != null ? theme.magnetBoostIcon : null);
        magnetRefs.button.onClick.AddListener(OnMagnetPressed);
        magnetRefs.button.gameObject.SetActive(magnetController != null);
    }

    private void EnsureUndoConfirmationButtons()
    {
        if (undoConfirmationRoot != null) return;

        undoConfirmationRoot = new GameObject(
            "UndoConfirmationRoot",
            typeof(RectTransform),
            typeof(CanvasGroup));
                undoConfirmationRoot.layer = gameObject.layer;
        undoConfirmationRoot.transform.SetParent(transform, false);

        RectTransform rootRect = undoConfirmationRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        undoConfirmationGroup = undoConfirmationRoot.GetComponent<CanvasGroup>();
        undoConfirmationGroup.alpha = 0f;
        undoConfirmationGroup.blocksRaycasts = false;
        undoConfirmationGroup.interactable = false;

                        GameObject overlayObject = new GameObject(

            "Overlay",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(EventTrigger));
        overlayObject.layer = gameObject.layer;
        overlayObject.transform.SetParent(undoConfirmationRoot.transform, false);
        RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        undoConfirmationOverlay = overlayObject.GetComponent<Image>();
        undoConfirmationOverlay.color = new Color(0.08f, 0.04f, 0.12f, 0.48f);
        undoConfirmationOverlay.raycastTarget = true;
        undoConfirmationOverlayTrigger = overlayObject.GetComponent<EventTrigger>();
        EventTrigger.Entry overlayClick = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerClick
        };
        overlayClick.callback.AddListener(data =>
        {
            PointerEventData pointer = data as PointerEventData;
            if (pointer == null || !RectTransformUtility.RectangleContainsScreenPoint(
                    undoConfirmationCard,
                    pointer.position,
                    pointer.pressEventCamera))
                OnUndoCancelPressed();
        });
        undoConfirmationOverlayTrigger.triggers.Add(overlayClick);

                GameObject cardObject = new GameObject(

            "Card",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        cardObject.layer = gameObject.layer;

        GameObject safeAreaContentObject = new GameObject(
            "SafeAreaContent",
            typeof(RectTransform),
            typeof(MobileSafeArea));
        safeAreaContentObject.layer = gameObject.layer;
        safeAreaContentObject.transform.SetParent(undoConfirmationRoot.transform, false);
        undoConfirmationSafeAreaContent = safeAreaContentObject.GetComponent<RectTransform>();
        undoConfirmationSafeAreaContent.anchorMin = Vector2.zero;
        undoConfirmationSafeAreaContent.anchorMax = Vector2.one;
        undoConfirmationSafeAreaContent.offsetMin = Vector2.zero;
        undoConfirmationSafeAreaContent.offsetMax = Vector2.zero;

        cardObject.transform.SetParent(safeAreaContentObject.transform, false);
        undoConfirmationCard = cardObject.GetComponent<RectTransform>();
        undoConfirmationCard.anchorMin = new Vector2(0.5f, 0.5f);
        undoConfirmationCard.anchorMax = new Vector2(0.5f, 0.5f);
        undoConfirmationCard.pivot = new Vector2(0.5f, 0.5f);
        undoConfirmationCard.anchoredPosition = Vector2.zero;
        undoConfirmationCard.sizeDelta = new Vector2(720f, 410f);
        Image cardImage = cardObject.GetComponent<Image>();
        cardImage.type = Image.Type.Sliced;
        cardImage.sprite = theme != null ? theme.panelPurple : null;
        cardImage.color = cardImage.sprite != null
            ? Color.white
            : new Color(0.19f, 0.12f, 0.30f, 1f);
        cardImage.raycastTarget = false;

        GameObject headerObject = new GameObject(
            "Header",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        headerObject.layer = gameObject.layer;
        headerObject.transform.SetParent(cardObject.transform, false);
        RectTransform headerRect = headerObject.GetComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0.5f, 1f);
        headerRect.anchorMax = new Vector2(0.5f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.anchoredPosition = new Vector2(0f, -20f);
        headerRect.sizeDelta = new Vector2(640f, 110f);
        Image headerImage = headerObject.GetComponent<Image>();
        headerImage.type = Image.Type.Sliced;
        headerImage.sprite = theme != null ? theme.headerPurple : null;
        headerImage.color = headerImage.sprite != null
            ? Color.white
            : new Color(0.35f, 0.20f, 0.43f, 1f);
        headerImage.raycastTarget = false;

        undoConfirmTitleText = CreateUndoConfirmationText(
            "Title",
            headerObject.transform,
            LocalizationService.Get("undo.title"),
            38,
            new Color(1f, 0.84f, 0.20f, 1f),
            new Vector2(600f, 92f));
        undoConfirmTitleText.enableAutoSizing = true;
        undoConfirmTitleText.fontSizeMin = 30f;
        undoConfirmTitleText.fontSizeMax = 42f;
        undoConfirmTitleText.textWrappingMode = TextWrappingModes.NoWrap;
        AddUndoConfirmationShadow(undoConfirmTitleText, new Color(0.10f, 0.05f, 0.14f, 0.65f));

        undoConfirmDescText = CreateUndoConfirmationText(
            "Description",
            cardObject.transform,
            LocalizationService.Get("undo.desc"),
            29,
            new Color(0.32f, 0.20f, 0.40f, 1f),
            new Vector2(620f, 68f));
        undoConfirmDescText.rectTransform.anchoredPosition = new Vector2(0f, 15f);
        undoConfirmDescText.fontStyle = FontStyles.Normal;
        undoConfirmDescText.fontSizeMin = 27f;
        undoConfirmDescText.fontSizeMax = 30f;
        undoConfirmDescText.textWrappingMode = TextWrappingModes.Normal;
        undoConfirmDescText.maxVisibleLines = 2;
        undoConfirmDescText.overflowMode = TextOverflowModes.Ellipsis;

        undoConfirmButton = CreateUndoConfirmationButton(
            "UndoButton",
            cardObject.transform,
            new Vector2(-130f, -118f),
            theme != null ? theme.buttonYellow : null,
            LocalizationService.Get("undo.confirm"),
            32,
            new Color(0.23f, 0.14f, 0.31f, 1f));
        undoConfirmBtnText = undoConfirmButton.GetComponentInChildren<TextMeshProUGUI>(true);
        undoConfirmButton.onClick.RemoveListener(OnUndoConfirmPressed);
        undoConfirmButton.onClick.AddListener(OnUndoConfirmPressed);

        undoCancelButton = CreateUndoConfirmationButton(
            "CancelButton",
            cardObject.transform,
            new Vector2(130f, -118f),
            theme != null ? theme.buttonBlue : null,
            LocalizationService.Get("common.cancel"),
            30,
            Color.white);
        undoCancelBtnText = undoCancelButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (undoCancelBtnText != null) AddUndoConfirmationShadow(undoCancelBtnText, new Color(0f, 0f, 0f, 0.35f));
        undoCancelButton.onClick.RemoveListener(OnUndoCancelPressed);
        undoCancelButton.onClick.AddListener(OnUndoCancelPressed);

        undoConfirmationRoot.SetActive(false);
    }

    private Button CreateUndoConfirmationButton(
        string objectName,
        Transform parent,
        Vector2 position,
        Sprite sprite,
        string label,
        int fontSize,
        Color labelColor)
    {
        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(UIButtonPressScale));
        buttonObject.layer = gameObject.layer;
        buttonObject.transform.SetParent(parent, false);
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = position;
        buttonRect.sizeDelta = new Vector2(230f, 86f);

        Image background = buttonObject.GetComponent<Image>();
        background.type = Image.Type.Sliced;
        background.sprite = sprite;
        background.color = sprite != null ? Color.white : new Color(0.25f, 0.18f, 0.38f, 1f);
        background.raycastTarget = true;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.ColorTint;

        TextMeshProUGUI text = CreateUndoConfirmationText(
            "Text",
            buttonObject.transform,
            label,
            fontSize,
            labelColor,
            new Vector2(202f, 68f));
        text.fontStyle = FontStyles.Bold;
        text.enableAutoSizing = true;
        text.fontSizeMin = Mathf.Max(22f, fontSize - 8f);
        text.fontSizeMax = fontSize + 2f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        if (label == "CANCEL")
            AddUndoConfirmationShadow(text, new Color(0f, 0f, 0f, 0.35f));
        return button;
    }

    private TextMeshProUGUI CreateUndoConfirmationText(
        string objectName,
        Transform parent,
        string value,
        int fontSize,
        Color color,
        Vector2 size)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = theme != null ? theme.uiFont : null;
        text.text = value;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static void AddUndoConfirmationShadow(TextMeshProUGUI text, Color color)
    {
        Shadow shadow = text.GetComponent<Shadow>();
        if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = color;
        shadow.effectDistance = new Vector2(1f, -2f);
    }


    private void EnsureBoostMessage()
    {
        if (boostMessageText != null) return;

        GameObject messageObject = new GameObject(
            "BoostMessageContainer",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        messageObject.layer = gameObject.layer;
        messageObject.transform.SetParent(GetUiRoot(), false);

        RectTransform rect = messageObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.78f);
        rect.anchorMax = new Vector2(0.5f, 0.78f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(580f, 140f);

        Image img = messageObject.GetComponent<Image>();
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
        img.color = Color.white;
        img.raycastTarget = false;

        boostMessageGroup = messageObject.AddComponent<CanvasGroup>();
        boostMessageGroup.alpha = 0f;

        GameObject textObject = new GameObject("TextMeshProUGUI", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(messageObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(44f, 22f);
        textRect.offsetMax = new Vector2(-44f, -22f);

        boostMessageText = textObject.GetComponent<TextMeshProUGUI>();
        boostMessageText.font = theme != null ? theme.uiFont : null;
        boostMessageText.alignment = TextAlignmentOptions.Center;
        boostMessageText.fontStyle = FontStyles.Bold;
        boostMessageText.fontSize = 34;
        boostMessageText.enableAutoSizing = true;
        boostMessageText.fontSizeMin = 26;
        boostMessageText.fontSizeMax = 36;
        boostMessageText.color = theme != null ? theme.boostMessageTextColor : new Color(0.22f, 0.08f, 0.32f, 1f);
        boostMessageText.raycastTarget = false;
        boostMessageText.textWrappingMode = TextWrappingModes.Normal;
        boostMessageText.overflowMode = TextOverflowModes.Ellipsis;
        boostMessageText.lineSpacing = -5f;

        var shadow = textObject.AddComponent<UnityEngine.UI.Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.25f);
        shadow.effectDistance = new Vector2(1f, -2f);

        messageObject.SetActive(false);
    }

        private BoostButtonRefs CreateBoostButton(

        string objectName,
        float horizontalAnchor,
        Sprite iconSprite,
        float iconSize = 126f)
    {
        BoostButtonRefs refs = new BoostButtonRefs();

        // Root button object (no Image on root — Background is a child)
        GameObject root = new GameObject(objectName, typeof(RectTransform), typeof(Button), typeof(UIButtonPressScale));
        root.layer = gameObject.layer;
        root.transform.SetParent(GetUiRoot(), false);

        RectTransform rect = root.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(horizontalAnchor, 0f);
        rect.anchorMax = new Vector2(horizontalAnchor, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 110f);
        rect.sizeDelta = new Vector2(174f, 179f);

        // SelectedGlow (Created first so it renders BEHIND Background)
        GameObject glowObj = new GameObject("SelectedGlow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        glowObj.layer = gameObject.layer;
        glowObj.transform.SetParent(root.transform, false);
        RectTransform glowRect = glowObj.GetComponent<RectTransform>();
        glowRect.anchorMin = Vector2.zero;
        glowRect.anchorMax = Vector2.one;
        glowRect.sizeDelta = new Vector2(16f, 16f); // Slightly larger
        glowRect.anchoredPosition = Vector2.zero;
        refs.selectedGlow = glowObj.GetComponent<Image>();
        refs.selectedGlow.type = Image.Type.Simple;
        refs.selectedGlow.preserveAspect = true;
        if (theme != null) refs.selectedGlow.sprite = theme.boostButtonBg;
        refs.selectedGlow.color = new Color(0.16f, 0.62f, 0.91f, 0.6f); // cyan alpha 0.60
        refs.selectedGlow.raycastTarget = false;
        glowObj.SetActive(false);

        // Background
        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bgObj.layer = gameObject.layer;
        bgObj.transform.SetParent(root.transform, false);
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.sizeDelta = Vector2.zero;
        bgRect.anchoredPosition = Vector2.zero;
        refs.background = bgObj.GetComponent<Image>();
        refs.background.type = Image.Type.Simple;
        refs.background.preserveAspect = true;
        if (theme != null) refs.background.sprite = theme.boostButtonBg;
        refs.background.raycastTarget = true;

        // Icon (Centered)
        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconObj.layer = gameObject.layer;
        iconObj.transform.SetParent(root.transform, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = new Vector2(iconSize, iconSize);
        iconRect.anchoredPosition = Vector2.zero;
        refs.icon = iconObj.GetComponent<Image>();
        refs.icon.preserveAspect = true;
        refs.icon.raycastTarget = false;
        if (iconSprite != null) refs.icon.sprite = iconSprite;

        // CountBadge
        GameObject badgeObj = new GameObject("CountBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        badgeObj.layer = gameObject.layer;
        badgeObj.transform.SetParent(root.transform, false);
        RectTransform badgeRect = badgeObj.GetComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(1f, 1f);
        badgeRect.anchorMax = new Vector2(1f, 1f);
        badgeRect.pivot = new Vector2(0.5f, 0.5f);
        badgeRect.anchoredPosition = new Vector2(-8f, -8f);
        badgeRect.sizeDelta = new Vector2(48f, 52f);
        refs.countBadge = badgeObj.GetComponent<Image>();
        refs.countBadge.type = Image.Type.Simple;
        refs.countBadge.preserveAspect = true;
        if (theme != null) refs.countBadge.sprite = theme.boostCountBadgeBg;
        refs.countBadge.raycastTarget = false;

        // CountText inside badge
        GameObject countTextObj = new GameObject("CountText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        countTextObj.layer = gameObject.layer;
        countTextObj.transform.SetParent(badgeObj.transform, false);
        RectTransform countRect = countTextObj.GetComponent<RectTransform>();
        countRect.anchorMin = Vector2.zero;
        countRect.anchorMax = Vector2.one;
        countRect.sizeDelta = Vector2.zero;
        countRect.anchoredPosition = Vector2.zero;
        refs.countText = countTextObj.GetComponent<TextMeshProUGUI>();
        refs.countText.font = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        refs.countText.alignment = TextAlignmentOptions.Center;
        refs.countText.fontStyle = FontStyles.Bold;
        refs.countText.fontSize = 24;
        refs.countText.enableAutoSizing = true;
        refs.countText.fontSizeMin = 16;
        refs.countText.fontSizeMax = 26;
        refs.countText.color = Color.white;
        refs.countText.raycastTarget = false;
        badgeObj.SetActive(false); // hidden by default (unlimited)

        // LockOverlay (default hidden)
        GameObject lockObj = new GameObject("LockOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        lockObj.layer = gameObject.layer;
        lockObj.transform.SetParent(root.transform, false);
        RectTransform lockRect = lockObj.GetComponent<RectTransform>();
        lockRect.anchorMin = new Vector2(0.5f, 0.5f);
        lockRect.anchorMax = new Vector2(0.5f, 0.5f);
        lockRect.pivot = new Vector2(0.5f, 0.5f);
        lockRect.sizeDelta = new Vector2(64f, 64f);
        lockRect.anchoredPosition = new Vector2(0f, 10f);
        refs.lockOverlay = lockObj.GetComponent<Image>();
        refs.lockOverlay.preserveAspect = true;
        refs.lockOverlay.raycastTarget = false;
        if (theme != null) refs.lockOverlay.sprite = theme.boostLockOverlay;
        lockObj.SetActive(false);

        // Button setup
        refs.button = root.GetComponent<Button>();
        refs.button.targetGraphic = refs.background;
        refs.button.transition = Selectable.Transition.None;

        return refs;
    }

    private void SetBoostButtonState(
        ref BoostButtonRefs refs,
        Sprite iconSprite,
        bool isUnlimited,
        string badgeText,
        bool showSelectedGlow,
        bool showDisabledVisual,
        bool buttonInteractable,
        bool isLocked = false,
        bool showAddBadge = false)
    {
        if (refs.button == null) return;

        // Interactable
        refs.button.interactable = buttonInteractable && !isLocked;

        // Background sprite
        if (refs.background != null && theme != null)
        {
            refs.background.sprite = (showDisabledVisual || isLocked) ? theme.boostButtonDisabledBg : theme.boostButtonBg;
        }

        // Icon
        if (refs.icon != null)
        {
            if (iconSprite != null) refs.icon.sprite = iconSprite;
            refs.icon.color = (showDisabledVisual || isLocked) ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
        }

        // Glow
        if (refs.selectedGlow != null)
        {
            refs.selectedGlow.gameObject.SetActive(showSelectedGlow && !isLocked);
        }

        // Lock overlay
        if (refs.lockOverlay != null)
        {
            refs.lockOverlay.gameObject.SetActive(isLocked);
        }

        // Badge
        if (refs.countBadge != null)
        {
            if (isLocked)
            {
                refs.countBadge.gameObject.SetActive(false);
            }
            else if (showAddBadge)
            {
                refs.countBadge.gameObject.SetActive(true);
                if (theme != null && theme.iconPlus != null)
                {
                    refs.countBadge.sprite = theme.iconPlus;
                    refs.countBadge.color = Color.white;
                    refs.countBadge.rectTransform.sizeDelta = new Vector2(54f, 54f);
                    refs.countBadge.rectTransform.anchoredPosition = new Vector2(-6f, -6f);
                    if (refs.countText != null) refs.countText.text = string.Empty;
                }
                else
                {
                    if (theme != null) refs.countBadge.sprite = theme.boostCountBadgeBg;
                    refs.countBadge.color = new Color(0.24f, 0.78f, 0.34f, 1f);
                    refs.countBadge.rectTransform.sizeDelta = new Vector2(52f, 52f);
                    refs.countBadge.rectTransform.anchoredPosition = new Vector2(-6f, -6f);
                    if (refs.countText != null)
                    {
                        refs.countText.fontSize = 36f;
                        refs.countText.fontSizeMin = 24f;
                        refs.countText.fontSizeMax = 38f;
                        refs.countText.text = "+";
                    }
                }
            }
            else if (isUnlimited)
            {
                refs.countBadge.gameObject.SetActive(false);
            }
            else
            {
                refs.countBadge.gameObject.SetActive(true);
                if (theme != null) refs.countBadge.sprite = theme.boostCountBadgeBg;
                refs.countBadge.color = Color.white;
                refs.countBadge.rectTransform.sizeDelta = new Vector2(48f, 52f);
                refs.countBadge.rectTransform.anchoredPosition = new Vector2(-8f, -8f);
                if (refs.countText != null)
                {
                    refs.countText.fontSize = 24f;
                    refs.countText.fontSizeMin = 16f;
                    refs.countText.fontSizeMax = 26f;
                    refs.countText.text = badgeText;
                }
            }
        }
    }

    private static void SetButtonPalette(Button button, Graphic graphic, Color accent)
    {
        // Deprecated, no longer colors the button backgrounds
    }

    private TextMeshProUGUI CreateButtonLabel(Transform parent, string text, int fontSize)
    {
        GameObject textObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(8f, 8f);
        rect.offsetMax = new Vector2(-8f, -8f);

        TextMeshProUGUI label = textObject.GetComponent<TextMeshProUGUI>();
        label.font = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.fontSize = fontSize * 2;
        label.enableAutoSizing = true;
        label.fontSizeMin = 16;
        label.fontSizeMax = fontSize * 2;
        label.color = Color.white;
        label.raycastTarget = false;
        label.text = text;

        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.5f);
        shadow.effectDistance = new Vector2(2, -2);

        return label;
    }

    private void OnBoomerangPressed()
    {
        GameplayTutorialUI.DismissBoostUnlock();
        if (boomerangController != null) boomerangController.ActivateOrCancel();
    }

    private void OnUndoPressed()
    {
        GameplayTutorialUI.DismissBoostUnlock();
        if (undoController != null) undoController.ActivateOrCancel();
    }

    private void OnUndoConfirmPressed()
    {
        if (undoConfirmationController != null) undoConfirmationController.ConfirmUndo();
    }

    private void OnUndoCancelPressed()
    {
        if (undoConfirmationController != null) undoConfirmationController.CancelConfirmation();
    }

    private void OnMagnetPressed()
    {
        GameplayTutorialUI.DismissBoostUnlock();
        if (magnetController != null) magnetController.Activate();
    }

}
