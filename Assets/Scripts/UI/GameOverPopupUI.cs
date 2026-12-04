using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;

public class GameOverPopupUI : MonoBehaviour
{
    private static GameOverPopupUI instance;

    [Header("Hierarchy")]
    public Image overlay;
    public Transform panel;
    public Transform header;
    public Transform brokenHeart;

    private GameplayUITheme theme;
    private Coroutine animCoroutine;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI mainMessageText;
    private TextMeshProUGUI reasonText;
    private GameObject reviveButtonObj;
    private TextMeshProUGUI reviveLabelText;
    private TextMeshProUGUI revivePriceText;
    private GameObject retryButtonObj;
    private TextMeshProUGUI retryLabelText;
    private TextMeshProUGUI levelSelectLabelText;
    private GameObject infiniteBannerObj;
    private TextMeshProUGUI infiniteBannerText;
    private GameObject livesBadgeObj;
    private TextMeshProUGUI livesBadgeText;
    private Image heartImage;
    private bool showingInfiniteState;
    private string lastRawReason;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (animCoroutine != null) StopCoroutine(animCoroutine);
    }

    public static bool IsVisible => instance != null && instance.gameObject.activeInHierarchy;

    public static void Show(string reason)
    {
        if (instance == null)
        {
            CreatePopup(reason);
        }
        else
        {
            instance.gameObject.SetActive(true);
            instance.UpdateReason(reason);
            instance.RefreshModeState();
            instance.PlayIntro();
        }
        AudioManager.PlaySfx(SfxId.Lose);
        Haptics.Vibrate();
    }

    public static void Hide()
    {
        if (instance != null)
        {
            instance.gameObject.SetActive(false);
            if (instance.animCoroutine != null)
            {
                instance.StopCoroutine(instance.animCoroutine);
                instance.animCoroutine = null;
            }
        }
    }

    private static void CreatePopup(string reason)
    {
        Canvas canvas = GameUI.Instance != null
            ? GameUI.Instance.GetComponent<Canvas>()
            : FindFirstObjectByType<Canvas>();

        if (canvas == null)
        {
            Debug.LogError("GameOverPopupUI requires an active Canvas.");
            return;
        }

        GameplayUITheme theme = GameUI.Instance != null ? GameUI.Instance.theme : null;
        if (theme == null)
        {
            Debug.LogError("GameOverPopupUI: theme is null");
            return;
        }

        GameObject root = new GameObject("GameOverPopup", typeof(RectTransform), typeof(GameOverPopupUI));
        root.transform.SetParent(canvas.transform, false);
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero; rootRect.anchorMax = Vector2.one;
        rootRect.sizeDelta = Vector2.zero; rootRect.anchoredPosition = Vector2.zero;
        root.layer = canvas.gameObject.layer;

        GameOverPopupUI popup = root.GetComponent<GameOverPopupUI>();
        instance = popup;
        popup.theme = theme;
        popup.lastRawReason = reason;
        
        // Overlay
        GameObject overlayObj = new GameObject("Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        overlayObj.layer = root.layer;
        overlayObj.transform.SetParent(root.transform, false);
        RectTransform overlayRect = overlayObj.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one;
        overlayRect.sizeDelta = Vector2.zero; overlayRect.anchoredPosition = Vector2.zero;
        Image overlayImg = overlayObj.GetComponent<Image>();
        overlayImg.color = new Color(0.12f, 0.08f, 0.18f, 0f);
        popup.overlay = overlayImg;

        // PopupRoot
        GameObject popupRootObj = new GameObject("PopupRoot", typeof(RectTransform));
        popupRootObj.layer = root.layer;
        popupRootObj.transform.SetParent(root.transform, false);
        RectTransform popupRootRect = popupRootObj.GetComponent<RectTransform>();
        popupRootRect.anchorMin = new Vector2(0.5f, 0.5f); popupRootRect.anchorMax = new Vector2(0.5f, 0.5f);
        popupRootRect.sizeDelta = Vector2.zero; popupRootRect.anchoredPosition = Vector2.zero;

        // Panel
        GameObject panelObj = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObj.layer = root.layer;
        panelObj.transform.SetParent(popupRootObj.transform, false);
        RectTransform panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.sizeDelta = new Vector2(800f, 880f);
        panelRect.anchoredPosition = Vector2.zero;
        Image panelImg = panelObj.GetComponent<Image>();
        panelImg.type = Image.Type.Sliced;
        panelImg.sprite = theme.panelPurple;
        popup.panel = panelObj.transform;

        // Content
        GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        contentObj.layer = root.layer;
        contentObj.transform.SetParent(panelObj.transform, false);
        RectTransform contentRect = contentObj.GetComponent<RectTransform>();
        contentRect.sizeDelta = new Vector2(700f, 180f);
        contentRect.anchoredPosition = new Vector2(0f, 25f);
        Image contentImg = contentObj.GetComponent<Image>();
        contentImg.type = Image.Type.Sliced;
        contentImg.pixelsPerUnitMultiplier = 2f;
        contentImg.sprite = theme.insidePurple;
        contentImg.raycastTarget = false;

        GameObject mainMsgObj = new GameObject("MainMessage", typeof(RectTransform), typeof(TextMeshProUGUI));
        mainMsgObj.layer = root.layer;
        mainMsgObj.transform.SetParent(contentObj.transform, false);
        RectTransform mainMsgRect = mainMsgObj.GetComponent<RectTransform>();
        mainMsgRect.sizeDelta = new Vector2(650f, 56f);
        mainMsgRect.anchoredPosition = new Vector2(0f, 34f);
        TextMeshProUGUI mainMsgTxt = mainMsgObj.GetComponent<TextMeshProUGUI>();
        mainMsgTxt.font = theme.uiFont;
        mainMsgTxt.text = LocalizationService.Get("gameover.main_msg");
        mainMsgTxt.fontSize = 36;
        mainMsgTxt.enableAutoSizing = true;
        mainMsgTxt.fontSizeMin = 24;
        mainMsgTxt.fontSizeMax = 36;
        mainMsgTxt.textWrappingMode = TextWrappingModes.NoWrap;
        mainMsgTxt.fontStyle = FontStyles.Bold;
        mainMsgTxt.alignment = TextAlignmentOptions.Center;
        mainMsgTxt.color = theme.settingsPrimaryTextColor;
        mainMsgTxt.raycastTarget = false;
        popup.mainMessageText = mainMsgTxt;

        GameObject reasonObj = new GameObject("ReasonText", typeof(RectTransform), typeof(TextMeshProUGUI));
        reasonObj.layer = root.layer;
        reasonObj.transform.SetParent(contentObj.transform, false);
        RectTransform reasonRect = reasonObj.GetComponent<RectTransform>();
        reasonRect.sizeDelta = new Vector2(650f, 76f);
        reasonRect.anchoredPosition = new Vector2(0f, -30f);
        TextMeshProUGUI reasonTxt = reasonObj.GetComponent<TextMeshProUGUI>();
        reasonTxt.font = theme.uiFont;
        reasonTxt.text = FormatReason(reason);
        reasonTxt.fontSize = 28;
        reasonTxt.enableAutoSizing = true;
        reasonTxt.fontSizeMin = 22;
        reasonTxt.fontSizeMax = 28;
        reasonTxt.textWrappingMode = TextWrappingModes.Normal;
        reasonTxt.maxVisibleLines = 2;
        reasonTxt.overflowMode = TextOverflowModes.Ellipsis;
        reasonTxt.alignment = TextAlignmentOptions.Center;
        reasonTxt.color = new Color(0.32f, 0.20f, 0.40f, 1f);
        reasonTxt.raycastTarget = false;
        popup.reasonText = reasonTxt;

        // LivesBadge (Normal state)
        GameObject livesBadge = new GameObject("LivesBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        livesBadge.layer = root.layer;
        livesBadge.transform.SetParent(panelObj.transform, false);
        RectTransform lbRt = livesBadge.GetComponent<RectTransform>();
        lbRt.sizeDelta = new Vector2(360f, 46f);
        lbRt.anchoredPosition = new Vector2(0f, -104f);
        livesBadge.GetComponent<UIRoundedRectGraphic>().color = new Color(0.95f, 0.88f, 0.99f, 1f);
        popup.livesBadgeObj = livesBadge;
        popup.livesBadgeText = UIPopupChrome.CreateText("Text", livesBadge.transform, string.Empty, 24, theme.settingsPrimaryTextColor, theme.uiFont, TextAlignmentOptions.Center, false);
        UIPopupChrome.Stretch(popup.livesBadgeText.rectTransform, 12f, 4f);

        // InfiniteBanner (Infinite state)
        GameObject infBanner = new GameObject("InfiniteBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        infBanner.layer = root.layer;
        infBanner.transform.SetParent(panelObj.transform, false);
        RectTransform ibRt = infBanner.GetComponent<RectTransform>();
        ibRt.sizeDelta = new Vector2(600f, 86f);
        ibRt.anchoredPosition = new Vector2(0f, -180f);
        infBanner.GetComponent<UIRoundedRectGraphic>().color = new Color(0.24f, 0.68f, 0.96f, 1f);
        popup.infiniteBannerObj = infBanner;
        popup.infiniteBannerText = UIPopupChrome.CreateText("Text", infBanner.transform, string.Empty, 28, Color.white, theme.displayFont != null ? theme.displayFont : theme.uiFont, TextAlignmentOptions.Center, true);
        UIPopupChrome.Stretch(popup.infiniteBannerText.rectTransform, 18f, 8f);

        // ReviveButton (PLAY ON + Coin icon + 250)
        GameObject reviveBtnObj = new GameObject("ReviveButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(UIButtonPressScale));
        reviveBtnObj.layer = root.layer;
        reviveBtnObj.transform.SetParent(panelObj.transform, false);
        RectTransform reviveRect = reviveBtnObj.GetComponent<RectTransform>();
        reviveRect.sizeDelta = new Vector2(540f, 114f);
        reviveRect.anchoredPosition = new Vector2(0f, -200f);
        Image reviveImg = reviveBtnObj.GetComponent<Image>();
        reviveImg.type = Image.Type.Sliced;
        reviveImg.sprite = theme.buttonGreen;
        Button reviveBtn = reviveBtnObj.GetComponent<Button>();
        reviveBtn.targetGraphic = reviveImg;
        reviveBtn.onClick.AddListener(popup.OnRevivePressed);
        popup.reviveButtonObj = reviveBtnObj;

        GameObject reviveTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        reviveTxtObj.layer = root.layer;
        reviveTxtObj.transform.SetParent(reviveBtnObj.transform, false);
        RectTransform rTxtRect = reviveTxtObj.GetComponent<RectTransform>();
        rTxtRect.sizeDelta = new Vector2(280f, 86f);
        rTxtRect.anchoredPosition = new Vector2(-88f, 0f);
        TextMeshProUGUI rTxt = reviveTxtObj.GetComponent<TextMeshProUGUI>();
        rTxt.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        rTxt.text = LocalizationService.Get("gameover.play_on");
        rTxt.fontSize = 36;
        rTxt.enableAutoSizing = true;
        rTxt.fontSizeMin = 24;
        rTxt.fontSizeMax = 38;
        rTxt.fontStyle = FontStyles.Bold;
        rTxt.alignment = TextAlignmentOptions.Center;
        rTxt.color = Color.white;
        rTxt.raycastTarget = false;
        popup.reviveLabelText = rTxt;

        GameObject reviveCoinObj = new GameObject("CoinIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        reviveCoinObj.layer = root.layer;
        reviveCoinObj.transform.SetParent(reviveBtnObj.transform, false);
        RectTransform rcRt = reviveCoinObj.GetComponent<RectTransform>();
        rcRt.sizeDelta = new Vector2(46f, 46f);
        rcRt.anchoredPosition = new Vector2(90f, 0f);
        Image rcImg = reviveCoinObj.GetComponent<Image>();
        rcImg.preserveAspect = true;
        rcImg.raycastTarget = false;
        if (theme.iconCoin != null) rcImg.sprite = theme.iconCoin;

        popup.revivePriceText = UIPopupChrome.CreateText("Price", reviveBtnObj.transform, EconomyConfig.RevivePrice.ToString(), 34, new Color(1f, 0.94f, 0.62f, 1f), theme.displayFont != null ? theme.displayFont : theme.uiFont, TextAlignmentOptions.Left, true);
        popup.revivePriceText.rectTransform.sizeDelta = new Vector2(110f, 60f);
        popup.revivePriceText.rectTransform.anchoredPosition = new Vector2(174f, 0f);

        // RetryButton
        GameObject retryBtnObj = new GameObject("RetryButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(UIButtonPressScale));
        retryBtnObj.layer = root.layer;
        retryBtnObj.transform.SetParent(panelObj.transform, false);
        RectTransform retryRect = retryBtnObj.GetComponent<RectTransform>();
        retryRect.sizeDelta = new Vector2(326f, 100f);
        retryRect.anchoredPosition = new Vector2(-175f, -332f);
        Image retryImg = retryBtnObj.GetComponent<Image>();
        retryImg.type = Image.Type.Sliced;
        retryImg.sprite = theme.buttonYellow;
        Button retryBtn = retryBtnObj.GetComponent<Button>();
        retryBtn.targetGraphic = retryImg;
        retryBtn.onClick.AddListener(popup.OnRetryPressed);
        popup.retryButtonObj = retryBtnObj;

        GameObject retryTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        retryTxtObj.layer = root.layer;
        retryTxtObj.transform.SetParent(retryBtnObj.transform, false);
        RectTransform rtTxtRect = retryTxtObj.GetComponent<RectTransform>();
        rtTxtRect.anchorMin = Vector2.zero; rtTxtRect.anchorMax = Vector2.one;
        rtTxtRect.offsetMin = new Vector2(28f, 10f); rtTxtRect.offsetMax = new Vector2(-28f, -10f);
        TextMeshProUGUI rtTxt = retryTxtObj.GetComponent<TextMeshProUGUI>();
        rtTxt.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        rtTxt.text = LocalizationService.Get("gameover.retry");
        rtTxt.fontSize = 30;
        rtTxt.enableAutoSizing = true;
        rtTxt.fontSizeMin = 20;
        rtTxt.fontSizeMax = 30;
        rtTxt.textWrappingMode = TextWrappingModes.NoWrap;
        rtTxt.fontStyle = FontStyles.Bold;
        rtTxt.alignment = TextAlignmentOptions.Center;
        rtTxt.color = Color.white;
        rtTxt.raycastTarget = false;
        popup.retryLabelText = rtTxt;

        // LevelSelectButton
        GameObject menuBtnObj = new GameObject("LevelSelectButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(UIButtonPressScale));
        menuBtnObj.layer = root.layer;
        menuBtnObj.transform.SetParent(panelObj.transform, false);
        RectTransform menuRect = menuBtnObj.GetComponent<RectTransform>();
        menuRect.sizeDelta = new Vector2(326f, 100f);
        menuRect.anchoredPosition = new Vector2(175f, -332f);
        Image menuImg = menuBtnObj.GetComponent<Image>();
        menuImg.type = Image.Type.Sliced;
        menuImg.sprite = theme.buttonBlue;
        Button menuBtn = menuBtnObj.GetComponent<Button>();
        menuBtn.targetGraphic = menuImg;
        menuBtn.onClick.AddListener(OnMenuPressed);

        GameObject menuTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        menuTxtObj.layer = root.layer;
        menuTxtObj.transform.SetParent(menuBtnObj.transform, false);
        RectTransform mTxtRect = menuTxtObj.GetComponent<RectTransform>();
        mTxtRect.anchorMin = Vector2.zero; mTxtRect.anchorMax = Vector2.one;
        mTxtRect.offsetMin = new Vector2(28f, 10f); mTxtRect.offsetMax = new Vector2(-28f, -10f);
        TextMeshProUGUI mTxt = menuTxtObj.GetComponent<TextMeshProUGUI>();
        mTxt.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        mTxt.text = LocalizationService.Get("gameover.level_select");
        mTxt.fontSize = 30;
        mTxt.enableAutoSizing = true;
        mTxt.fontSizeMin = 20;
        mTxt.fontSizeMax = 30;
        mTxt.textWrappingMode = TextWrappingModes.NoWrap;
        mTxt.fontStyle = FontStyles.Bold;
        mTxt.alignment = TextAlignmentOptions.Center;
        mTxt.color = Color.white;
        mTxt.raycastTarget = false;
        popup.levelSelectLabelText = mTxt;

        // BrokenHeart
        bool hasIcon = theme.gameOverIcon != null;
        if (!hasIcon)
        {
            Debug.LogWarning("GameOverPopupUI: gameOverIcon is not assigned in GameplayUITheme!");
        }
        else
        {
            GameObject heartObj = new GameObject("BrokenHeart", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            heartObj.layer = root.layer;
            heartObj.transform.SetParent(panelObj.transform, false);
            RectTransform heartRect = heartObj.GetComponent<RectTransform>();
            heartRect.sizeDelta = new Vector2(168f, 154f);
            heartRect.anchoredPosition = new Vector2(0f, 305f);
            Image heartImg = heartObj.GetComponent<Image>();
            heartImg.type = Image.Type.Simple;
            heartImg.sprite = theme.gameOverIcon;
            heartImg.preserveAspect = true;
            heartImg.raycastTarget = false;
            popup.brokenHeart = heartObj.transform;
            popup.heartImage = heartImg;
        }

        // Header (integrated cleanly inside the panel above Content)
        GameObject headerObj = new GameObject("Header", typeof(RectTransform));
        headerObj.layer = root.layer;
        headerObj.transform.SetParent(panelObj.transform, false);
        RectTransform headerRect = headerObj.GetComponent<RectTransform>();
        headerRect.sizeDelta = new Vector2(680f, 76f);
        headerRect.anchoredPosition = new Vector2(0f, 178f);
        popup.header = headerObj.transform;

        GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.layer = root.layer;
        titleObj.transform.SetParent(headerObj.transform, false);
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.sizeDelta = new Vector2(680f, 76f);
        titleRect.anchoredPosition = Vector2.zero;
        TextMeshProUGUI titleTxt = titleObj.GetComponent<TextMeshProUGUI>();
        titleTxt.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        titleTxt.text = LocalizationService.Get("gameover.title");
        titleTxt.fontSize = 54;
        titleTxt.enableAutoSizing = true;
        titleTxt.fontSizeMin = 38;
        titleTxt.fontSizeMax = 56;
        titleTxt.fontStyle = FontStyles.Bold;
        titleTxt.alignment = TextAlignmentOptions.Center;
        titleTxt.color = new Color(0.86f, 0.18f, 0.30f, 1f);
        titleTxt.raycastTarget = false;
        popup.titleText = titleTxt;
        
        Material outlineMat = new Material((theme.displayFont != null ? theme.displayFont : theme.uiFont).material);
        outlineMat.EnableKeyword("OUTLINE_ON");
        outlineMat.SetFloat("_OutlineWidth", 0.18f);
        outlineMat.SetColor("_OutlineColor", new Color(1f, 0.98f, 0.96f, 1f));
        outlineMat.EnableKeyword("UNDERLAY_ON");
        outlineMat.SetFloat("_UnderlayOffsetX", 0f);
        outlineMat.SetFloat("_UnderlayOffsetY", -0.45f);
        outlineMat.SetColor("_UnderlayColor", new Color(0.24f, 0.08f, 0.22f, 0.35f));
        titleTxt.fontSharedMaterial = outlineMat; // Share material

        popup.RefreshModeState();
        popup.PlayIntro();
    }

    private void Update()
    {
        if (!IsVisible) return;
        bool inf = PlayerDataService.IsInfinite;
        if (inf != showingInfiniteState)
        {
            RefreshModeState();
            return;
        }
        if (inf && infiniteBannerText != null)
        {
            infiniteBannerText.text = LocalizationService.Format("gameover.inf_for", FormatRemaining(PlayerDataService.InfiniteRemaining));
        }
    }

    private void RefreshModeState()
    {
        bool inf = PlayerDataService.IsInfinite;
        showingInfiniteState = inf;

        if (titleText != null) titleText.text = LocalizationService.Get("gameover.title");
        if (mainMessageText != null) mainMessageText.text = LocalizationService.Get("gameover.main_msg");
        if (reasonText != null) reasonText.text = FormatReason(lastRawReason);
        if (levelSelectLabelText != null) levelSelectLabelText.text = LocalizationService.Get("gameover.level_select");

        if (reviveButtonObj != null) reviveButtonObj.SetActive(!inf);
        if (livesBadgeObj != null) livesBadgeObj.SetActive(!inf);
        if (infiniteBannerObj != null) infiniteBannerObj.SetActive(inf);

        if (heartImage != null && theme != null)
            heartImage.sprite = inf && theme.iconHeartInfinite != null ? theme.iconHeartInfinite : theme.gameOverIcon;

        if (inf)
        {
            if (retryLabelText != null) retryLabelText.text = LocalizationService.Get("gameover.try_again");
            if (infiniteBannerText != null)
                infiniteBannerText.text = LocalizationService.Format("gameover.inf_for", FormatRemaining(PlayerDataService.InfiniteRemaining));
        }
        else
        {
            if (retryLabelText != null) retryLabelText.text = LocalizationService.Get("gameover.retry");
            if (reviveLabelText != null) reviveLabelText.text = LocalizationService.Get("gameover.play_on");
            if (revivePriceText != null) revivePriceText.text = EconomyConfig.RevivePrice.ToString();
            if (livesBadgeText != null) livesBadgeText.text = LocalizationService.Format("gameover.lives_left", PlayerDataService.Hearts);
        }
    }

    private static string FormatRemaining(System.TimeSpan span)
    {
        int totalMinutes = Mathf.Max(0, (int)span.TotalMinutes);
        int secs = Mathf.Max(0, span.Seconds);
        return $"{totalMinutes:00}M {secs:00}S";
    }

    private void UpdateReason(string reason)
    {
        lastRawReason = reason;
        if (reasonText != null) reasonText.text = FormatReason(reason);
    }

    public static string FormatReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return LocalizationService.Get("gameover.reason_default");

        string trimmed = reason.Trim();
        const string selfCollisionWithDa =
            "T\u00E0u \u0111\u00E3 \u0111\u00E2m v\u00E0o toa c\u1EE7a ch\u00EDnh n\u00F3!";
        const string selfCollision =
            "T\u00E0u \u0111\u00E2m v\u00E0o toa c\u1EE7a ch\u00EDnh n\u00F3!";
        const string deadEnd =
            "T\u00E0u lao v\u00E0o ng\u00F5 c\u1EE5t!";

        if (string.Equals(trimmed, selfCollisionWithDa, System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, selfCollision, System.StringComparison.OrdinalIgnoreCase))
            return LocalizationService.Get("gameover.reason_self");

        if (string.Equals(trimmed, deadEnd, System.StringComparison.OrdinalIgnoreCase))
            return LocalizationService.Get("gameover.reason_deadend");

        return trimmed;
    }

    private void OnRevivePressed()
    {
        if (!PlayerDataService.TrySpendCoins(EconomyConfig.RevivePrice))
        {
            ShopPopupUI.Show(theme);
            return;
        }
        if (GameManager.Instance != null) GameManager.Instance.RequestRevive();
    }

    private void OnRetryPressed()
    {
        PlayerDataService.ResetStreak();
        PlayerDataService.ClearLevelInProgress();
        if (!PlayerDataService.IsInfinite && !PlayerDataService.TryConsumeHeart())
        {
            RefillHeartsPopupUI.Show(theme, () =>
            {
                if (PlayerDataService.TryConsumeHeart()) ReloadCurrentLevel();
            });
            return;
        }
        ReloadCurrentLevel();
    }

    private static void ReloadCurrentLevel()
    {
        LevelLoader loader = LevelLoader.Instance;
        if (loader == null) return;
        int levelId = loader.currentLevelId;
        SceneLoadingScreen.BuildLevel(
            levelId,
            () => loader != null && loader.TryLoadLevel(levelId));
    }

    private static void OnMenuPressed()
    {
        PlayerDataService.TryConsumeHeart();
        PlayerDataService.ResetStreak();
        PlayerDataService.ClearLevelInProgress();
        SceneLoadingScreen.LoadScene("LevelSelect", LocalizationService.Get("common.level_map"));
    }

    private void PlayIntro()
    {
        if (animCoroutine != null) StopCoroutine(animCoroutine);
        animCoroutine = StartCoroutine(AnimateIntro());
    }

    private IEnumerator AnimateIntro()
    {
        overlay.color = new Color(0.12f, 0.08f, 0.18f, 0f);
        panel.localScale = new Vector3(0.88f, 0.88f, 1f);
        if (brokenHeart != null)
        {
            brokenHeart.localScale = new Vector3(0.65f, 0.65f, 1f);
            brokenHeart.localRotation = Quaternion.Euler(0, 0, -4f);
        }

        float time = 0f;
        while (time < 0.28f)
        {
            time += Time.unscaledDeltaTime;
            
            float overlayAlpha = Mathf.Lerp(0f, 0.80f, Mathf.Clamp01(time / 0.20f));
            overlay.color = new Color(0.12f, 0.08f, 0.18f, overlayAlpha);

            float panelT = Mathf.Clamp01(time / 0.28f);
            float pScale = panelT < 0.7f ? Mathf.Lerp(0.88f, 1.02f, panelT / 0.7f) : Mathf.Lerp(1.02f, 1.0f, (panelT - 0.7f) / 0.3f);
            panel.localScale = new Vector3(pScale, pScale, 1f);

            if (brokenHeart != null && time > 0.06f)
            {
                float ht = Mathf.Clamp01((time - 0.06f) / 0.22f);
                float hScale = ht < 0.7f ? Mathf.Lerp(0.65f, 1.08f, ht / 0.7f) : Mathf.Lerp(1.08f, 1.0f, (ht - 0.7f) / 0.3f);
                brokenHeart.localScale = new Vector3(hScale, hScale, 1f);
                
                float rot = ht < 0.7f ? Mathf.Lerp(-4f, 4f, ht / 0.7f) : Mathf.Lerp(4f, 0f, (ht - 0.7f) / 0.3f);
                brokenHeart.localRotation = Quaternion.Euler(0, 0, rot);
            }

            yield return null;
        }

        overlay.color = new Color(0.12f, 0.08f, 0.18f, 0.80f);
        panel.localScale = Vector3.one;
        if (brokenHeart != null)
        {
            brokenHeart.localScale = Vector3.one;
            brokenHeart.localRotation = Quaternion.identity;
        }
    }
}
