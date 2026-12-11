using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public sealed class SettingsPopupUI : MonoBehaviour
{
    private sealed class HeaderHoldListener : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action<bool> onHoldChanged;
        public void OnPointerDown(PointerEventData eventData) => onHoldChanged?.Invoke(true);
        public void OnPointerUp(PointerEventData eventData) => onHoldChanged?.Invoke(false);
        public void OnPointerExit(PointerEventData eventData) => onHoldChanged?.Invoke(false);
    }

    private static readonly Color DarkBrown = new Color(0.24f, 0.15f, 0.13f, 1f);
    private static readonly Color ToggleOnColor = new Color(0.20f, 0.82f, 0.35f, 1f);
    private static readonly Color ToggleOffColor = new Color(0.32f, 0.34f, 0.40f, 1f);
    private const float PanelWidth = 840f;
    private const float BodyTopInset = 174f;
    private const float BodyBottomInset = 42f;
    private const float DevHoldDuration = 2.0f;

    private RectTransform settingsPanel;

    private static SettingsPopupUI instance;

    private GameplayUITheme theme;
    private float previousTimeScale;
    private bool timeScaleRestored;
    private bool loadingLevelSelect;

    private Button musicButton;
    private Button soundButton;
    private Button hapticsButton;
    private UICircleGraphic musicGraphic;
    private UICircleGraphic soundGraphic;
    private UICircleGraphic hapticsGraphic;
    private TextMeshProUGUI musicLabelText;
    private TextMeshProUGUI soundLabelText;
    private TextMeshProUGUI hapticsLabelText;
    private TextMeshProUGUI musicStateText;
    private TextMeshProUGUI soundStateText;
    private TextMeshProUGUI hapticsStateText;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI languageLabelText;
    private TextMeshProUGUI languageValueText;
    private TextMeshProUGUI backButtonLabelText;
    private TextMeshProUGUI helpButtonLabelText;
    private TextMeshProUGUI termsText;
    private GameObject quitConfirmOverlay;
    private TextMeshProUGUI quitTitleText;
    private TextMeshProUGUI quitBodyText;
    private TextMeshProUGUI quitConfirmBtnText;
    private TextMeshProUGUI quitCancelBtnText;
    private bool isHoldingHeader;
    private float headerHoldElapsed;
    private bool headerHoldTriggered;

    public static SettingsPopupUI Instance => instance;
    public static bool IsVisible => instance != null;

    public static SettingsPopupUI Show(GameplayUITheme popupTheme)
    {
        if (instance != null) return instance;

        Canvas canvas = null;
        if (GameUI.Instance != null) canvas = GameUI.Instance.GetComponent<Canvas>();
        else
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c.GetComponent<SceneLoadingScreen>() == null && c.name != "SceneLoadingScreen")
                {
                    canvas = c;
                    break;
                }
            }
        }
        if (canvas == null)
        {
            Debug.LogError("SettingsPopupUI requires an active Canvas.");
            return null;
        }

        Transform parent = GameUI.Instance != null
            ? GameUI.Instance.UiRoot
            : canvas.transform;
        GameObject popupObject = new GameObject(
            "SettingsPopup",
            typeof(RectTransform),
            typeof(CanvasGroup),
            typeof(SettingsPopupUI));
        popupObject.layer = canvas.gameObject.layer;
        popupObject.transform.SetParent(parent, false);
        popupObject.transform.SetAsLastSibling();
        AudioManager.PlaySfx(SfxId.PopupOpen);

        RectTransform popupRect = popupObject.GetComponent<RectTransform>();
        Stretch(popupRect);

        instance = popupObject.GetComponent<SettingsPopupUI>();
        instance.theme = popupTheme;
        instance.previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        instance.Build();
        return instance;
    }

    public static void Hide()
    {
        if (instance == null) return;
        SettingsPopupUI popup = instance;
        instance = null;
        popup.RestoreTimeScale();
        if (Application.isPlaying) Destroy(popup.gameObject);
        else DestroyImmediate(popup.gameObject);
    }

    public void Close()
    {
        Hide();
    }

    public void BackToLevels()
    {
        if (PlayerDataService.LevelInProgressWithMoves)
        {
            ShowQuitConfirmation();
            return;
        }
        ExecuteBackToLevels();
    }

    private void ExecuteBackToLevels()
    {
        loadingLevelSelect = true;
        timeScaleRestored = true;
        Time.timeScale = 1f;
        instance = null;
        VictoryPopupUI.Hide();
        GameOverPopupUI.Hide();
        SceneLoadingScreen.LoadScene("LevelSelect", LocalizationService.Get("common.level_map"));
    }

    private void OnEnable()
    {
        LocalizationService.OnLanguageChanged += RefreshLocalizedTexts;
    }

    private void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= RefreshLocalizedTexts;
    }

    private void Update()
    {
        if (!isHoldingHeader || headerHoldTriggered) return;
        headerHoldElapsed += Time.unscaledDeltaTime;
        if (headerHoldElapsed >= DevHoldDuration)
        {
            headerHoldTriggered = true;
            isHoldingHeader = false;
            LevelSelectMapUI mapUi = FindFirstObjectByType<LevelSelectMapUI>();
            int maxLevel = mapUi != null ? mapUi.GetMaxReadyLevelNumber() : 15;
            PlayerDataService.DevRefill();
            PlayerDataService.UnlockAllLevels(maxLevel);
            if (mapUi != null) mapUi.RefreshUnlockedLevels();
            HomeUI homeUi = FindFirstObjectByType<HomeUI>();
            if (homeUi != null) homeUi.RefreshProgressDisplay();
            UIToast.Show(LocalizationService.Get("settings.dev_refill"), theme);
        }
    }

    private void OnHeaderHoldChanged(bool holding)
    {
        if (holding)
        {
            isHoldingHeader = true;
            headerHoldElapsed = 0f;
            headerHoldTriggered = false;
        }
        else
        {
            isHoldingHeader = false;
            headerHoldElapsed = 0f;
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (!loadingLevelSelect) RestoreTimeScale();
    }

    private void RestoreTimeScale()
    {
        if (timeScaleRestored) return;
        Time.timeScale = previousTimeScale;
        timeScaleRestored = true;
    }

    private void Build()
    {
        CanvasGroup group = GetComponent<CanvasGroup>();
        group.alpha = 1f;
        group.blocksRaycasts = true;
        group.interactable = true;

        GameObject overlayObject = CreateImageObject("Overlay", transform, null);
        Stretch(overlayObject.GetComponent<RectTransform>());
        Image overlay = overlayObject.GetComponent<Image>();
        overlay.color = new Color(0.035f, 0.025f, 0.12f, 0.65f);
        overlay.raycastTarget = true;

        GameObject panelObject = CreateImageObject(
            "SettingsPanel",
            transform,
            theme != null ? theme.settingsBackground : null);
        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        settingsPanel = panelRect;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(PanelWidth, 1200f);
        panelRect.anchoredPosition = Vector2.zero;
        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.type = Image.Type.Sliced;
        // The shared artwork has large 200x160px corners. Give this compact
        // popup smaller, uniformly scaled caps without changing other consumers.
        panelImage.pixelsPerUnitMultiplier = 2f;
        panelImage.color = theme != null && theme.settingsBackground != null
            ? Color.white
            : new Color(0.19f, 0.17f, 0.48f, 1f);
        panelImage.raycastTarget = true;

        float bottomPadding = BodyBottomInset;
        if (panelImage.sprite != null)
            bottomPadding += panelImage.sprite.border.y / (panelImage.pixelsPerUnit * panelImage.pixelsPerUnitMultiplier);
        RectTransform content = CreateStaticBody(panelObject.transform, bottomPadding);

#if UNITY_WEBGL && !UNITY_EDITOR
        CreateToggle(content, "MusicToggle", LocalizationService.Get("settings.music"), -140f, out musicButton, out musicGraphic, out musicLabelText, out musicStateText);
        CreateToggle(content, "SoundToggle", LocalizationService.Get("settings.sound"), 140f, out soundButton, out soundGraphic, out soundLabelText, out soundStateText);
        musicButton.onClick.AddListener(ToggleMusic);
        soundButton.onClick.AddListener(ToggleSound);
#else
        CreateToggle(content, "MusicToggle", LocalizationService.Get("settings.music"), -230f, out musicButton, out musicGraphic, out musicLabelText, out musicStateText);
        CreateToggle(content, "HapticsToggle", LocalizationService.Get("settings.haptics"), 0f, out hapticsButton, out hapticsGraphic, out hapticsLabelText, out hapticsStateText);
        CreateToggle(content, "SoundToggle", LocalizationService.Get("settings.sound"), 230f, out soundButton, out soundGraphic, out soundLabelText, out soundStateText);

        musicButton.onClick.AddListener(ToggleMusic);
        hapticsButton.onClick.AddListener(ToggleHaptics);
        soundButton.onClick.AddListener(ToggleSound);
#endif

        languageLabelText = CreateTopFixedText("LanguageLabel", content, LocalizationService.Get("settings.language"), 30, theme != null ? theme.settingsPrimaryTextColor : DarkBrown, new Vector2(0f, -350f), new Vector2(500f, 52f), false);
        CreateLanguageSelector(content);

        Button backButton = CreateSpriteButton(
            "BackToLevelsButton",
            content,
            theme != null ? theme.settingsBackToLevels : null,
            new Vector2(560f, 112f),
            new Vector2(0f, -610f),
            LocalizationService.Get("settings.level_select"),
            33,
            DarkBrown,
            false,
            false);
        backButtonLabelText = backButton.GetComponentInChildren<TextMeshProUGUI>(true);
        backButton.onClick.AddListener(BackToLevels);

        Button helpButton = CreateSpriteButton(
            "HelpButton",
            content,
            theme != null ? theme.buttonGreen : null,
            new Vector2(560f, 104f),
            new Vector2(0f, -760f),
            LocalizationService.Get("settings.help"),
            28,
            theme != null ? theme.settingsPrimaryTextColor : DarkBrown,
            false,
            false);
        helpButtonLabelText = helpButton.GetComponentInChildren<TextMeshProUGUI>(true);
        helpButton.interactable = true;
        helpButton.onClick.AddListener(() => HowToPlayPopupUI.Show(theme));

        termsText = CreateTopFixedText(
            "TermsAndPrivacy",
            content,
            LocalizationService.Get("settings.terms"),
            25,
            theme != null ? theme.settingsMutedTextColor : new Color(0.30f, 0.24f, 0.36f, 0.85f),
            new Vector2(0f, -900f),
            new Vector2(520f, 64f),
            false);
        termsText.raycastTarget = true;
        Button termsButton = termsText.gameObject.AddComponent<Button>();
        termsButton.targetGraphic = termsText;
        termsButton.transition = Selectable.Transition.ColorTint;
        termsButton.onClick.AddListener(() => TermsPopupUI.Show(theme));

        // The last row defines the panel bottom. Do not stretch a fixed set of
        // top-anchored controls over almost the entire screen height.
        float contentHeight = -termsText.rectTransform.anchoredPosition.y + termsText.rectTransform.sizeDelta.y * 0.5f;
        panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, BodyTopInset + contentHeight + bottomPadding);

        GameObject headerObject = CreateImageObject(
            "Header",
            panelObject.transform,
            theme != null ? theme.settingsHeader : null);
        RectTransform headerRect = headerObject.GetComponent<RectTransform>();
        headerRect.anchorMin = headerRect.anchorMax = new Vector2(0.5f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.sizeDelta = new Vector2(760f, 142f);
        headerRect.anchoredPosition = new Vector2(0f, -20f);
        Image headerImage = headerObject.GetComponent<Image>();
        headerImage.type = Image.Type.Sliced;
        headerImage.color = theme != null && theme.settingsHeader != null
            ? Color.white
            : new Color(1f, 0.72f, 0.12f, 1f);
        headerImage.raycastTarget = true;
        HeaderHoldListener holdListener = headerObject.AddComponent<HeaderHoldListener>();
        holdListener.onHoldChanged = OnHeaderHoldChanged;
        titleText = CreateFixedText("Title", headerObject.transform, LocalizationService.Get("settings.title"), 46, DarkBrown, Vector2.zero, new Vector2(620f, 100f), true);
        titleText.raycastTarget = false;

        Button closeButton = CreateSpriteButton(
            "CloseButton",
            panelObject.transform,
            theme != null ? theme.closeButton : null,
            new Vector2(94f, 94f),
            new Vector2(352f, -72f),
            theme != null && theme.closeButton != null ? string.Empty : "X",
            36,
            Color.white,
            true,
            true);
        RectTransform closeRect = closeButton.GetComponent<RectTransform>();
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(0.5f, 1f);
        closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeButton.onClick.AddListener(Close);

        RefreshToggleVisuals();
        FitPanelToViewport();
    }

    private void OnRectTransformDimensionsChange()
    {
        FitPanelToViewport();
    }

    private void FitPanelToViewport()
    {
        if (settingsPanel == null) return;
        Rect viewport = ((RectTransform)transform).rect;
        if (viewport.width <= 0f || viewport.height <= 0f) return;
        // Uniform scaling preserves round buttons, text and sliced sprite borders
        // on short viewports, rather than clipping rows or stretching the art.
        float fit = Mathf.Min(1f, Mathf.Min(viewport.width * 0.93f / settingsPanel.rect.width,
            viewport.height * 0.93f / settingsPanel.rect.height));
        settingsPanel.localScale = Vector3.one * fit;
    }

    private RectTransform CreateStaticBody(Transform panel, float bottomPadding)
    {
        GameObject contentObject = new GameObject("SettingsBody", typeof(RectTransform));
        contentObject.layer = gameObject.layer;
        contentObject.transform.SetParent(panel, false);
        RectTransform content = contentObject.GetComponent<RectTransform>();
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.offsetMin = new Vector2(42f, bottomPadding);
        content.offsetMax = new Vector2(-42f, -BodyTopInset);
        return content;
    }

    private void CreateToggle(
        Transform parent,
        string objectName,
        string label,
        float x,
        out Button button,
        out UICircleGraphic graphic,
        out TextMeshProUGUI labelText,
        out TextMeshProUGUI stateText)
    {
        GameObject container = new GameObject(objectName + "Group", typeof(RectTransform));
        container.layer = gameObject.layer;
        container.transform.SetParent(parent, false);
        RectTransform containerRect = container.GetComponent<RectTransform>();
        containerRect.anchorMin = containerRect.anchorMax = new Vector2(0.5f, 1f);
        containerRect.pivot = new Vector2(0.5f, 1f);
        containerRect.anchoredPosition = new Vector2(x, -42f);
        containerRect.sizeDelta = new Vector2(210f, 250f);

        labelText = CreateFixedText("Label", container.transform, label, 30, theme != null ? theme.settingsPrimaryTextColor : DarkBrown, new Vector2(0f, 78f), new Vector2(200f, 54f), false);

        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(UICircleGraphic), typeof(Button), typeof(Shadow));
        buttonObject.layer = gameObject.layer;
        buttonObject.transform.SetParent(container.transform, false);
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 1f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(0f, -135f);
        buttonRect.sizeDelta = new Vector2(122f, 122f);

        graphic = buttonObject.GetComponent<UICircleGraphic>();
        graphic.color = ToggleOnColor;
        graphic.raycastTarget = true;
        Shadow shadow = buttonObject.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.32f);
        shadow.effectDistance = new Vector2(0f, -5f);

        button = buttonObject.GetComponent<Button>();
        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.ColorTint;
        stateText = CreateFixedText("State", buttonObject.transform, "ON", 28, Color.white, Vector2.zero, new Vector2(96f, 62f), true);
    }

    private void CreateLanguageSelector(Transform parent)
    {
        Button selector = CreateSpriteButton(
            "LanguageSelector",
            parent,
            theme != null ? theme.settingsLanguageBg : null,
            new Vector2(560f, 104f),
            new Vector2(0f, -455f),
            LocalizationService.Get("lang.name"),
            31,
            theme != null ? theme.settingsSelectorTextColor : DarkBrown,
            false,
            false);
        languageValueText = selector.GetComponentInChildren<TextMeshProUGUI>(true);
        selector.interactable = true;
        selector.onClick.AddListener(() => LocalizationService.CycleLanguage(1));

        CreateLanguageArrow(selector.transform, "PreviousLanguage", new Vector2(-226f, 0f), -90f, -1);
        CreateLanguageArrow(selector.transform, "NextLanguage", new Vector2(226f, 0f), 90f, 1);
    }

    private void CreateLanguageArrow(Transform parent, string name, Vector2 position, float rotation, int delta)
    {
        GameObject arrowObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UITriangleGraphic), typeof(Button));
        arrowObject.layer = gameObject.layer;
        arrowObject.transform.SetParent(parent, false);
        RectTransform arrowRect = arrowObject.GetComponent<RectTransform>();
        arrowRect.anchorMin = arrowRect.anchorMax = new Vector2(0.5f, 0.5f);
        arrowRect.pivot = new Vector2(0.5f, 0.5f);
        arrowRect.anchoredPosition = position;
        arrowRect.sizeDelta = new Vector2(34.5f, 39.1f); // Increased by ~15% from 30x34
        arrowRect.localRotation = Quaternion.Euler(0f, 0f, rotation);
        UITriangleGraphic arrow = arrowObject.GetComponent<UITriangleGraphic>();
        arrow.color = theme != null ? new Color(theme.settingsSelectorTextColor.r, theme.settingsSelectorTextColor.g, theme.settingsSelectorTextColor.b, 0.95f) : new Color(0.10f, 0.23f, 0.38f, 0.95f);
        arrow.raycastTarget = false;
        Button arrowButton = arrowObject.GetComponent<Button>();
        arrowButton.targetGraphic = arrow;
        arrowButton.interactable = true;
        arrowButton.onClick.AddListener(() => LocalizationService.CycleLanguage(delta));

        GameObject hitArea = new GameObject("HitArea", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        hitArea.layer = gameObject.layer;
        hitArea.transform.SetParent(arrowObject.transform, false);
        RectTransform hitRect = hitArea.GetComponent<RectTransform>();
        hitRect.anchorMin = hitRect.anchorMax = new Vector2(0.5f, 0.5f);
        hitRect.sizeDelta = new Vector2(84f, 84f);
        Image hitImg = hitArea.GetComponent<Image>();
        hitImg.color = Color.clear;
        hitImg.raycastTarget = true;
        Button hitBtn = hitArea.GetComponent<Button>();
        hitBtn.targetGraphic = hitImg;
        hitBtn.transition = Selectable.Transition.None;
        hitBtn.onClick.AddListener(() => LocalizationService.CycleLanguage(delta));
    }

    private void ToggleMusic()
    {
        GameSettingsService.SetMusicEnabled(!GameSettingsService.MusicEnabled);
        RefreshToggleVisuals();
    }

    private void ToggleSound()
    {
        GameSettingsService.SetSoundEnabled(!GameSettingsService.SoundEnabled);
        RefreshToggleVisuals();
    }

    private void ToggleHaptics()
    {
        GameSettingsService.SetHapticsEnabled(!GameSettingsService.HapticsEnabled);
        RefreshToggleVisuals();
    }

    private void RefreshToggleVisuals()
    {
        SetToggleVisual(musicGraphic, musicStateText, GameSettingsService.MusicEnabled);
        SetToggleVisual(soundGraphic, soundStateText, GameSettingsService.SoundEnabled);
        SetToggleVisual(hapticsGraphic, hapticsStateText, GameSettingsService.HapticsEnabled);
    }

    private static void SetToggleVisual(UICircleGraphic graphic, TextMeshProUGUI stateText, bool enabled)
    {
        if (graphic != null) graphic.color = enabled ? ToggleOnColor : ToggleOffColor;
        if (stateText != null) stateText.text = enabled ? LocalizationService.Get("common.on") : LocalizationService.Get("common.off");
    }

    private void RefreshLocalizedTexts()
    {
        if (titleText != null) titleText.text = LocalizationService.Get("settings.title");
        if (musicLabelText != null) musicLabelText.text = LocalizationService.Get("settings.music");
        if (hapticsLabelText != null) hapticsLabelText.text = LocalizationService.Get("settings.haptics");
        if (soundLabelText != null) soundLabelText.text = LocalizationService.Get("settings.sound");
        if (languageLabelText != null) languageLabelText.text = LocalizationService.Get("settings.language");
        if (languageValueText != null) languageValueText.text = LocalizationService.Get("lang.name");
        if (backButtonLabelText != null) backButtonLabelText.text = LocalizationService.Get("settings.level_select");
        if (helpButtonLabelText != null) helpButtonLabelText.text = LocalizationService.Get("settings.help");
        if (termsText != null) termsText.text = LocalizationService.Get("settings.terms");
        if (quitTitleText != null) quitTitleText.text = LocalizationService.Get("settings.quit_title");
        if (quitBodyText != null) quitBodyText.text = LocalizationService.Get("settings.quit_body");
        if (quitConfirmBtnText != null) quitConfirmBtnText.text = LocalizationService.Get("settings.quit_btn");
        if (quitCancelBtnText != null) quitCancelBtnText.text = LocalizationService.Get("common.cancel");
        RefreshToggleVisuals();
    }

    private void ShowQuitConfirmation()
    {
        if (quitConfirmOverlay != null)
        {
            quitConfirmOverlay.SetActive(true);
            quitConfirmOverlay.transform.SetAsLastSibling();
            return;
        }

        quitConfirmOverlay = CreateImageObject("QuitConfirmOverlay", transform, null);
        Stretch(quitConfirmOverlay.GetComponent<RectTransform>());
        Image bg = quitConfirmOverlay.GetComponent<Image>();
        bg.color = new Color(0.05f, 0.03f, 0.14f, 0.72f);
        bg.raycastTarget = true;

        GameObject card = CreateImageObject("Card", quitConfirmOverlay.transform, theme != null ? theme.settingsBackground : null);
        RectTransform crt = card.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(720f, 440f);
        Image cImg = card.GetComponent<Image>();
        cImg.type = Image.Type.Sliced;
        cImg.pixelsPerUnitMultiplier = 2f;
        cImg.color = cImg.sprite != null ? Color.white : new Color(0.95f, 0.91f, 0.99f, 1f);

        quitTitleText = CreateTopFixedText("Title", card.transform, LocalizationService.Get("settings.quit_title"), 38, DarkBrown, new Vector2(0f, -66f), new Vector2(620f, 70f), false);
        quitBodyText = CreateTopFixedText("Body", card.transform, LocalizationService.Get("settings.quit_body"), 27, theme != null ? theme.settingsPrimaryTextColor : DarkBrown, new Vector2(0f, -180f), new Vector2(620f, 130f), false);

        Button confirmBtn = CreateSpriteButton("ConfirmLeaveButton", card.transform, theme != null ? theme.buttonRed : null, new Vector2(260f, 96f), new Vector2(-150f, -310f), LocalizationService.Get("settings.quit_btn"), 28, Color.white, false, true);
        quitConfirmBtnText = confirmBtn.GetComponentInChildren<TextMeshProUGUI>(true);
        confirmBtn.onClick.AddListener(() =>
        {
            PlayerDataService.TryConsumeHeart();
            PlayerDataService.ResetStreak();
            PlayerDataService.ClearLevelInProgress();
            ExecuteBackToLevels();
        });

        Button cancelBtn = CreateSpriteButton("CancelLeaveButton", card.transform, theme != null ? theme.buttonBlue : null, new Vector2(260f, 96f), new Vector2(150f, -310f), LocalizationService.Get("common.cancel"), 28, Color.white, false, true);
        quitCancelBtnText = cancelBtn.GetComponentInChildren<TextMeshProUGUI>(true);
        cancelBtn.onClick.AddListener(() => quitConfirmOverlay.SetActive(false));
    }

    private Button CreateSpriteButton(
        string objectName,
        Transform parent,
        Sprite sprite,
        Vector2 size,
        Vector2 position,
        string label,
        int fontSize,
        Color textColor,
        bool preserveAspect = false,
        bool addTextShadow = false)
    {
        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(Shadow));
        buttonObject.layer = gameObject.layer;
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = sprite;
        image.type = preserveAspect ? Image.Type.Simple : Image.Type.Sliced;
        image.preserveAspect = preserveAspect;
        image.color = sprite != null ? Color.white : new Color(1f, 0.72f, 0.12f, 1f);
        image.raycastTarget = true;

        Shadow shadow = buttonObject.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.30f);
        shadow.effectDistance = new Vector2(0f, -5f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        if (!string.IsNullOrEmpty(label))
            CreateFixedText("Label", buttonObject.transform, label, fontSize, textColor, Vector2.zero, size - new Vector2(36f, 24f), addTextShadow);
        return button;
    }

    private TextMeshProUGUI CreateTopFixedText(
        string objectName,
        Transform parent,
        string value,
        int fontSize,
        Color color,
        Vector2 position,
        Vector2 size,
        bool addShadow = false)
    {
        TextMeshProUGUI text = CreateFixedText(objectName, parent, value, fontSize, color, Vector2.zero, size, addShadow);
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        return text;
    }

    private TextMeshProUGUI CreateFixedText(
        string objectName,
        Transform parent,
        string value,
        int fontSize,
        Color color,
        Vector2 position,
        Vector2 size,
        bool addShadow = false)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = theme != null ? theme.uiFont : null;
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = Mathf.Max(14, fontSize / 2);
        text.fontSizeMax = fontSize;
        text.color = color;
        text.raycastTarget = false;

        if (addShadow)
        {
            Shadow shadow = textObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.25f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }
        return text;
    }

    private GameObject CreateImageObject(string objectName, Transform parent, Sprite sprite)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = gameObject.layer;
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        return imageObject;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}



