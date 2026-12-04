using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public sealed class VictoryPopupUI : MonoBehaviour
{
    private static VictoryPopupUI instance;

    public static bool IsVisible => instance != null;

    public static bool HasNextReadyLevel(LevelCatalog catalog, int currentLevel)
    {
        LevelData next = catalog != null ? catalog.GetLevel(currentLevel + 1) : null;
        return next != null && next.IsCertifiedReady;
    }

    public static void Show()
    {
        if (instance != null) return;

        Canvas canvas = GameUI.Instance != null
            ? GameUI.Instance.GetComponent<Canvas>()
            : FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("VictoryPopupUI requires an active Canvas.");
            return;
        }

        GameObject popupObject = new GameObject(
            "VictoryPopup",
            typeof(RectTransform),
            typeof(CanvasGroup),
            typeof(VictoryPopupUI));
        popupObject.layer = canvas.gameObject.layer;
        popupObject.transform.SetParent(canvas.transform, false);
        popupObject.transform.SetAsLastSibling();
        AudioManager.PlaySfx(SfxId.Win);
        Haptics.Vibrate();
        if (Application.isPlaying)
            GameVfxManager.SpawnVictoryConfetti(Camera.main);
        
        RectTransform rt = popupObject.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
        
        instance = popupObject.GetComponent<VictoryPopupUI>();
        instance.Build();
    }

    public static void Hide()
    {
        if (instance == null) return;
        VictoryPopupUI popup = instance;
        instance = null;
        
        popup.StopAllCoroutines();
        
        if (Application.isPlaying) Destroy(popup.gameObject);
        else DestroyImmediate(popup.gameObject);
    }

    private void OnDestroy()
    {
        StopAllCoroutines();
        if (instance == this) instance = null;
    }

    private Coroutine animCoroutine;
    private TextMeshProUGUI coinValueText;
    private int targetRewardCoins;

    private void Build()
    {
        int currentLvl = LevelLoader.Instance != null ? LevelLoader.Instance.currentLevelId : 1;
        int baseCoins = EconomyConfig.WinBaseCoin(currentLvl);
        bool wasDoubled = PlayerDataService.StreakActive;
        targetRewardCoins = wasDoubled ? baseCoins * 2 : baseCoins;
        if (Application.isPlaying)
        {
            PlayerDataService.AddCoins(targetRewardCoins);
            PlayerDataService.RegisterWin();
        }
        int newStreak = PlayerDataService.WinStreak;

        CanvasGroup group = GetComponent<CanvasGroup>();
        group.blocksRaycasts = true;
        group.interactable = true;

        // Overlay
        GameObject overlayObject = new GameObject("Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        overlayObject.layer = gameObject.layer;
        overlayObject.transform.SetParent(transform, false);
        RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.sizeDelta = Vector2.zero;
        overlayRect.anchoredPosition = Vector2.zero;
        Image overlay = overlayObject.GetComponent<Image>();
        overlay.raycastTarget = true;
        overlay.color = new Color(0.12f, 0.08f, 0.2f, 0f); // Dark blue/purple

        GameplayUITheme theme = GameUI.Instance != null ? GameUI.Instance.theme : null;
        if (theme == null) {
            Debug.LogError("VictoryPopupUI: theme is null");
            return;
        }

        // CelebrationRoot
        GameObject rootObject = new GameObject("CelebrationRoot", typeof(RectTransform));
        rootObject.layer = gameObject.layer;
        rootObject.transform.SetParent(transform, false);
        RectTransform rootRect = rootObject.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.sizeDelta = Vector2.zero;
        rootRect.anchoredPosition = Vector2.zero;

        // Panel
        GameObject panelObj = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObj.layer = gameObject.layer;
        panelObj.transform.SetParent(rootObject.transform, false);
        RectTransform panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.sizeDelta = new Vector2(800f, 920f);
        panelRect.anchoredPosition = Vector2.zero;
        Image panelImage = panelObj.GetComponent<Image>();
        panelImage.type = Image.Type.Sliced;
        panelImage.sprite = theme.panelYellow;
        panelImage.raycastTarget = false;
        panelObj.transform.localScale = new Vector3(0.82f, 0.82f, 1f);

        // HeaderArt
        GameObject headerObj = new GameObject("HeaderArt", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        headerObj.layer = gameObject.layer;
        headerObj.transform.SetParent(panelObj.transform, false);
        RectTransform headerRect = headerObj.GetComponent<RectTransform>();
        Image headerImage = headerObj.GetComponent<Image>();
        headerImage.raycastTarget = false;
        
        bool hasVictoryHeader = theme.victoryHeader != null;
        if (!hasVictoryHeader)
        {
            Debug.LogWarning("VictoryPopupUI: victoryHeader is missing, falling back to headerYellow.");
            headerRect.sizeDelta = new Vector2(860f, 180f);
            headerRect.anchoredPosition = new Vector2(0f, 430f);
            headerImage.type = Image.Type.Sliced;
            headerImage.sprite = theme.headerYellow;
        }
        else
        {
            headerRect.sizeDelta = new Vector2(900f, 340f);
            headerRect.anchoredPosition = new Vector2(0f, 430f);
            headerImage.type = Image.Type.Simple;
            headerImage.preserveAspect = true;
            headerImage.sprite = theme.victoryHeader;
        }
        headerObj.transform.localScale = new Vector3(0.75f, 0.75f, 1f);

        // Title
        GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.layer = gameObject.layer;
        titleObj.transform.SetParent(headerObj.transform, false);
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.sizeDelta = hasVictoryHeader ? new Vector2(500f, 68f) : new Vector2(800f, 100f);
        titleRect.anchoredPosition = hasVictoryHeader ? new Vector2(0f, -88f) : Vector2.zero;
        
        TextMeshProUGUI titleText = titleObj.GetComponent<TextMeshProUGUI>();
        titleText.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        titleText.text = LocalizationService.Get("victory.title");
        titleText.fontSize = 38;
        titleText.enableAutoSizing = true;
        titleText.fontSizeMin = 26;
        titleText.fontSizeMax = 40;
        titleText.textWrappingMode = TextWrappingModes.NoWrap;
        titleText.fontStyle = FontStyles.Bold;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = new Color(0.98f, 0.96f, 0.92f, 1f); // Cream white
        titleText.raycastTarget = false;

        // Use instance material
        Material mat = new Material((theme.displayFont != null ? theme.displayFont : theme.uiFont).material);
        mat.EnableKeyword("OUTLINE_ON");
        mat.SetFloat("_OutlineWidth", 0.15f);
        mat.SetColor("_OutlineColor", new Color(0.28f, 0.18f, 0.15f, 1f)); // Dark brown
        mat.EnableKeyword("UNDERLAY_ON");
        mat.SetFloat("_UnderlayOffsetX", 0f);
        mat.SetFloat("_UnderlayOffsetY", -0.5f);
        mat.SetColor("_UnderlayColor", new Color(0.1f, 0.05f, 0.05f, 0.4f)); // Light shadow
        titleText.fontSharedMaterial = mat; // Must set sharedMaterial to our cloned instance to avoid leaking across all UI objects using the font

        // Content
        GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        contentObj.layer = gameObject.layer;
        contentObj.transform.SetParent(panelObj.transform, false);
        RectTransform contentRect = contentObj.GetComponent<RectTransform>();
        contentRect.sizeDelta = new Vector2(700f, 170f);
        contentRect.anchoredPosition = new Vector2(0f, 195f);
        Image contentImage = contentObj.GetComponent<Image>();
        contentImage.type = Image.Type.Sliced;
        contentImage.pixelsPerUnitMultiplier = 2f;
        contentImage.sprite = theme.insideYellow;
        contentImage.raycastTarget = false;

        Color darkBrown = new Color(0.28f, 0.18f, 0.22f, 1f);

        GameObject successObj = new GameObject("SuccessText", typeof(RectTransform), typeof(TextMeshProUGUI));
        successObj.layer = gameObject.layer;
        successObj.transform.SetParent(contentObj.transform, false);
        RectTransform successRect = successObj.GetComponent<RectTransform>();
        successRect.sizeDelta = new Vector2(660f, 64f);
        successRect.anchoredPosition = new Vector2(0f, 34f);
        TextMeshProUGUI successText = successObj.GetComponent<TextMeshProUGUI>();
        successText.font = theme.uiFont;
        successText.text = LocalizationService.Get("victory.subtitle");
        successText.fontSize = 36;
        successText.fontStyle = FontStyles.Bold;
        successText.alignment = TextAlignmentOptions.Center;
        successText.color = darkBrown;
        successText.raycastTarget = false;

        GameObject levelObj = new GameObject("LevelText", typeof(RectTransform), typeof(TextMeshProUGUI));
        levelObj.layer = gameObject.layer;
        levelObj.transform.SetParent(contentObj.transform, false);
        RectTransform lvlRect = levelObj.GetComponent<RectTransform>();
        lvlRect.sizeDelta = new Vector2(660f, 52f);
        lvlRect.anchoredPosition = new Vector2(0f, -34f);
        TextMeshProUGUI lvlText = levelObj.GetComponent<TextMeshProUGUI>();
        lvlText.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        lvlText.text = LocalizationService.Format("common.level_n", currentLvl);
        lvlText.fontSize = 30;
        lvlText.alignment = TextAlignmentOptions.Center;
        lvlText.color = darkBrown;
        lvlText.raycastTarget = false;

        BuildCoinRewardRow(panelObj.transform, theme, wasDoubled);
        BuildStreakRow(panelObj.transform, theme, newStreak);

        bool hasNext = HasNextReadyLevel(LevelLoader.Instance != null ? LevelLoader.Instance.catalog : null, currentLvl);

        // NextButton
        GameObject nextBtnObj = new GameObject("NextButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(UIButtonPressScale));
        nextBtnObj.layer = gameObject.layer;
        nextBtnObj.transform.SetParent(panelObj.transform, false);
        RectTransform nextRect = nextBtnObj.GetComponent<RectTransform>();
        nextRect.sizeDelta = new Vector2(520f, 118f);
        nextRect.anchoredPosition = new Vector2(0f, -185f);
        Image nextImage = nextBtnObj.GetComponent<Image>();
        nextImage.type = Image.Type.Sliced;
        nextImage.sprite = hasNext ? theme.buttonGreen : theme.buttonGrey;
        nextImage.raycastTarget = true;
        Button nextBtn = nextBtnObj.GetComponent<Button>();
        nextBtn.targetGraphic = nextImage;
        nextBtn.interactable = hasNext;
        nextBtn.onClick.AddListener(OnNextLevelPressed);

        GameObject nextTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        nextTextObj.layer = gameObject.layer;
        nextTextObj.transform.SetParent(nextBtnObj.transform, false);
        RectTransform nxtTxtRect = nextTextObj.GetComponent<RectTransform>();
        nxtTxtRect.anchorMin = Vector2.zero; nxtTxtRect.anchorMax = Vector2.one;
        nxtTxtRect.sizeDelta = Vector2.zero; nxtTxtRect.anchoredPosition = Vector2.zero;
        TextMeshProUGUI nxtTxt = nextTextObj.GetComponent<TextMeshProUGUI>();
        nxtTxt.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        nxtTxt.text = LocalizationService.Get(hasNext ? "victory.next_level" : "victory.more_soon");
        nxtTxt.fontSize = 36;
        nxtTxt.fontStyle = FontStyles.Bold;
        nxtTxt.alignment = TextAlignmentOptions.Center;
        nxtTxt.color = hasNext ? Color.white : new Color(0.9f, 0.9f, 0.9f, 1f);
        nxtTxt.raycastTarget = false;

        // LevelSelectButton
        GameObject menuBtnObj = new GameObject("LevelSelectButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(UIButtonPressScale));
        menuBtnObj.layer = gameObject.layer;
        menuBtnObj.transform.SetParent(panelObj.transform, false);
        RectTransform menuRect = menuBtnObj.GetComponent<RectTransform>();
        menuRect.sizeDelta = new Vector2(360f, 96f);
        menuRect.anchoredPosition = new Vector2(0f, -330f);
        Image menuImage = menuBtnObj.GetComponent<Image>();
        menuImage.type = Image.Type.Sliced;
        menuImage.sprite = theme.buttonBlue;
        menuImage.raycastTarget = true;
        Button menuBtn = menuBtnObj.GetComponent<Button>();
        menuBtn.targetGraphic = menuImage;
        menuBtn.onClick.AddListener(OnMenuPressed);

        GameObject menuTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        menuTextObj.layer = gameObject.layer;
        menuTextObj.transform.SetParent(menuBtnObj.transform, false);
        RectTransform menuTxtRect = menuTextObj.GetComponent<RectTransform>();
        menuTxtRect.anchorMin = Vector2.zero; menuTxtRect.anchorMax = Vector2.one;
        menuTxtRect.sizeDelta = Vector2.zero; menuTxtRect.anchoredPosition = Vector2.zero;
        TextMeshProUGUI menuTxt = menuTextObj.GetComponent<TextMeshProUGUI>();
        menuTxt.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        menuTxt.text = LocalizationService.Get("victory.level_select");
        menuTxt.fontSize = 30;
        menuTxt.fontStyle = FontStyles.Bold;
        menuTxt.alignment = TextAlignmentOptions.Center;
        menuTxt.color = Color.white;
        menuTxt.raycastTarget = false;

        // Ensure HeaderArt renders on top of Content
        headerObj.transform.SetAsLastSibling();

        if (Application.isPlaying) {
            animCoroutine = StartCoroutine(AnimateIntro(overlay, panelObj.transform, headerObj.transform));
        } else {
            overlay.color = new Color(0.12f, 0.08f, 0.2f, 0.78f);
            panelObj.transform.localScale = Vector3.one;
            headerObj.transform.localScale = Vector3.one;
            if (coinValueText != null) coinValueText.text = "+" + targetRewardCoins;
        }
    }

    private void BuildCoinRewardRow(Transform panel, GameplayUITheme theme, bool wasDoubled)
    {
        GameObject row = new GameObject("CoinRewardRow", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        row.layer = gameObject.layer;
        row.transform.SetParent(panel, false);
        RectTransform rt = row.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(460f, 84f);
        rt.anchoredPosition = new Vector2(0f, 38f);
        row.GetComponent<UIRoundedRectGraphic>().color = new Color(1f, 0.94f, 0.78f, 1f);

        GameObject iconObj = new GameObject("CoinIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconObj.layer = gameObject.layer;
        iconObj.transform.SetParent(row.transform, false);
        RectTransform irt = iconObj.GetComponent<RectTransform>();
        irt.sizeDelta = new Vector2(54f, 54f);
        irt.anchoredPosition = new Vector2(-120f, 0f);
        Image img = iconObj.GetComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        if (theme.iconCoin != null) img.sprite = theme.iconCoin;

        coinValueText = UIPopupChrome.CreateText("Value", row.transform, Application.isPlaying ? "+0" : "+" + targetRewardCoins, 38, new Color(0.28f, 0.16f, 0.06f, 1f), theme.displayFont != null ? theme.displayFont : theme.uiFont, TextAlignmentOptions.Left, false);
        coinValueText.rectTransform.sizeDelta = new Vector2(160f, 64f);
        coinValueText.rectTransform.anchoredPosition = new Vector2(0f, 0f);

        if (wasDoubled)
        {
            GameObject badge = new GameObject("DoubleBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
            badge.layer = gameObject.layer;
            badge.transform.SetParent(row.transform, false);
            RectTransform brt = badge.GetComponent<RectTransform>();
            brt.sizeDelta = new Vector2(150f, 48f);
            brt.anchoredPosition = new Vector2(138f, 0f);
            badge.GetComponent<UIRoundedRectGraphic>().color = new Color(0.95f, 0.36f, 0.14f, 1f);

            TextMeshProUGUI bt = UIPopupChrome.CreateText("Text", badge.transform, LocalizationService.Get("victory.double_streak"), 20, Color.white, theme.displayFont != null ? theme.displayFont : theme.uiFont, TextAlignmentOptions.Center, true);
            UIPopupChrome.Stretch(bt.rectTransform, 6f, 4f);
        }
    }

    private void BuildStreakRow(Transform panel, GameplayUITheme theme, int streak)
    {
        GameObject row = new GameObject("StreakRow", typeof(RectTransform));
        row.layer = gameObject.layer;
        row.transform.SetParent(panel, false);
        RectTransform rt = row.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(620f, 68f);
        rt.anchoredPosition = new Vector2(0f, -55f);

        float spacing = 94f;
        float startX = -((EconomyConfig.StreakMax - 1) * spacing) * 0.5f;
        for (int i = 0; i < EconomyConfig.StreakMax; i++)
        {
            bool filled = i < streak;
            GameObject dot = new GameObject("Step_" + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(UICircleGraphic));
            dot.layer = gameObject.layer;
            dot.transform.SetParent(row.transform, false);
            RectTransform drt = dot.GetComponent<RectTransform>();
            drt.sizeDelta = new Vector2(46f, 46f);
            drt.anchoredPosition = new Vector2(startX + i * spacing, 0f);
            dot.GetComponent<UICircleGraphic>().color = filled ? new Color(1f, 0.62f, 0.14f, 1f) : new Color(0.76f, 0.68f, 0.60f, 0.5f);

            TextMeshProUGUI num = UIPopupChrome.CreateText("Num", dot.transform, (i + 1).ToString(), 22, filled ? Color.white : new Color(0.32f, 0.22f, 0.18f, 0.8f), theme.displayFont != null ? theme.displayFont : theme.uiFont, TextAlignmentOptions.Center, false);
            UIPopupChrome.Stretch(num.rectTransform);
        }
    }

    private IEnumerator AnimateIntro(Image overlay, Transform panel, Transform header)
    {
        float duration = 0.35f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            
            // Overlay fades in 0.2s
            float overlayP = Mathf.Clamp01(elapsed / 0.2f);
            overlay.color = new Color(0.12f, 0.08f, 0.2f, Mathf.Lerp(0f, 0.78f, overlayP));

            // Panel scale 0.82 -> 1.04 -> 1.0
            float panelP = Mathf.Clamp01(elapsed / 0.3f);
            float panelScale = 1f;
            if (panelP < 0.7f) panelScale = Mathf.Lerp(0.82f, 1.04f, panelP / 0.7f);
            else panelScale = Mathf.Lerp(1.04f, 1f, (panelP - 0.7f) / 0.3f);
            panel.localScale = new Vector3(panelScale, panelScale, 1f);

            // Header scale 0.75 -> 1.08 -> 1.0 (delayed slightly)
            float headerDelay = 0.05f;
            if (elapsed > headerDelay)
            {
                float headerP = Mathf.Clamp01((elapsed - headerDelay) / 0.3f);
                float headerScale = 1f;
                if (headerP < 0.7f) headerScale = Mathf.Lerp(0.75f, 1.08f, headerP / 0.7f);
                else headerScale = Mathf.Lerp(1.08f, 1f, (headerP - 0.7f) / 0.3f);
                header.localScale = new Vector3(headerScale, headerScale, 1f);
            }

            if (coinValueText != null)
            {
                int roll = Mathf.RoundToInt(Mathf.Lerp(0f, targetRewardCoins, Mathf.Clamp01(elapsed / duration)));
                coinValueText.text = "+" + roll;
            }

            yield return null;
        }
        if (coinValueText != null) coinValueText.text = "+" + targetRewardCoins;
        overlay.color = new Color(0.12f, 0.08f, 0.2f, 0.78f);
        panel.localScale = Vector3.one;
        header.localScale = Vector3.one;
        animCoroutine = null;
    }

    private void OnNextLevelPressed()
    {
        LevelLoader loader = LevelLoader.Instance;
        if (loader == null) return;
        int nextLevel = loader.currentLevelId + 1;
        SceneLoadingScreen.BuildLevel(
            nextLevel,
            () =>
            {
                if (loader == null) return false;
                loader.NextLevel(); // Preserve its certified-level and PlayerPrefs progression rules.
                return loader.currentLevelId == nextLevel;
            });
    }

    private void OnMenuPressed()
    {
        SceneLoadingScreen.LoadScene("LevelSelect", LocalizationService.Get("common.level_map"));
    }
}

