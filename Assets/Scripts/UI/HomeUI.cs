using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HomeUI : MonoBehaviour
{
    public static bool SuppressAutoDailyPopupInTests;

    private const string DailyAutoShownDateKey = "DailyAutoShownDate";

    [Header("References")]
    public Button playButton;
    public TextMeshProUGUI playText;
    public Button settingsButton;
    public GameplayUITheme theme;
    public LevelCatalog catalog;
    public GameObject locomotiveModelPrefab;

    private RectTransform safeAreaRoot;
    private GameObject dailyDot;
    private TextMeshProUGUI streakBadgeText;
    private TextMeshProUGUI dailyLabel;
    private TextMeshProUGUI helpLabel;
    private TextMeshProUGUI streakLabel;
    private TextMeshProUGUI subtitleText;
    private RectTransform streakBarHolder;
    private BottomNavBarUI bottomNav;
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private int currentPlayLevel = 1;

    private void Start()
    {
        theme = UIPopupChrome.ResolveTheme(theme);
        if (catalog == null)
            catalog = Resources.Load<LevelCatalog>("LevelCatalog");

        AudioManager.PlayMusic(MusicId.Menu);
        BuildFiveZoneHome();

        LocalizationService.OnLanguageChanged += RefreshLocalizedTexts;
        PlayerDataService.OnWinStreakChanged += HandleStreakChanged;
        PlayerDataService.OnDailyRewardChanged += RefreshDailyBadge;

        RefreshLocalizedTexts();
        RefreshDailyBadge();
        TryAutoShowDailyReward();
    }

    private void OnDestroy()
    {
        LocalizationService.OnLanguageChanged -= RefreshLocalizedTexts;
        PlayerDataService.OnWinStreakChanged -= HandleStreakChanged;
        PlayerDataService.OnDailyRewardChanged -= RefreshDailyBadge;
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();
    }

    private void BuildFiveZoneHome()
    {
        safeAreaRoot = FindOrCreateSafeArea();
        Transform legacySettings = safeAreaRoot.Find("SettingsButton");
        if (legacySettings != null) legacySettings.gameObject.SetActive(false);

        TMP_FontAsset displayFont = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        TMP_FontAsset uiFont = theme != null ? theme.uiFont : displayFont;

        // Zone 1: TopBar (Coins, Hearts, Settings)
        TopBarUI.Create(safeAreaRoot, theme, showSettings: true, height: 118f, topOffset: -18f, settingsIconOverride: theme != null ? theme.homeSettingsButton : null);

        // Zone 2: Floating left (Daily + Streak) & right (How To Play) buttons
        BuildFloatingSideButtons(displayFont, uiFont);

        // Zone 3: Title / Logo over static 2D background artwork (no 3D locomotive overlay)
        bool hasLogo = theme != null && theme.homeLogo != null;
        if (hasLogo)
        {
            GameObject logoGo = new GameObject("GameLogo", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow));
            logoGo.layer = gameObject.layer;
            logoGo.transform.SetParent(safeAreaRoot, false);
            RectTransform lrt = logoGo.GetComponent<RectTransform>();
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.sizeDelta = new Vector2(640f, 300f);
            lrt.anchoredPosition = new Vector2(20f, -166f);

            Image logoImg = logoGo.GetComponent<Image>();
            logoImg.sprite = theme.homeLogo;
            logoImg.type = Image.Type.Simple;
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;

            Shadow lsh = logoGo.GetComponent<Shadow>();
            lsh.effectColor = new Color(0f, 0f, 0f, 0.36f);
            lsh.effectDistance = new Vector2(0f, -6f);
            UIShineDecorator.Attach(logoGo, interval: 4.2f, duration: 0.85f, width: 0.22f, brightness: 0.72f);
        }
        else
        {
            TextMeshProUGUI titleTxt = UIPopupChrome.CreateText("GameTitle", safeAreaRoot, "MINERAL TRAIN", 64, new Color(1f, 0.96f, 0.80f, 1f), displayFont, TextAlignmentOptions.Center, true);
            RectTransform trt = titleTxt.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.sizeDelta = new Vector2(600f, 84f);
            trt.anchoredPosition = new Vector2(0f, -148f);
            ApplyTitleOutline(titleTxt, displayFont, 0.18f);
        }

        GameObject subPill = new GameObject("SubtitleRibbon", typeof(RectTransform));
        subPill.layer = gameObject.layer;
        subPill.transform.SetParent(safeAreaRoot, false);
        RectTransform sprt = subPill.GetComponent<RectTransform>();
        sprt.anchorMin = sprt.anchorMax = new Vector2(0.5f, 1f);
        sprt.pivot = new Vector2(0.5f, 1f);
        sprt.sizeDelta = new Vector2(460f, 40f);
        sprt.anchoredPosition = new Vector2(hasLogo ? 20f : 0f, hasLogo ? -470f : -234f);

        subtitleText = UIPopupChrome.CreateText("Subtitle", subPill.transform, LocalizationService.Get("home.subtitle"), 24, new Color(1f, 0.96f, 0.80f, 1f), displayFont, TextAlignmentOptions.Center, false);
        UIPopupChrome.Stretch(subtitleText.rectTransform, 8f, 0f);
        subtitleText.characterSpacing = 6f;
        subtitleText.textWrappingMode = TextWrappingModes.NoWrap;
        ApplyTitleOutline(subtitleText, displayFont, 0.30f, new Color(0.24f, 0.09f, 0.05f, 1f), new Color(0.10f, 0.03f, 0.02f, 0.72f));

        // Zone 4: Play Button ("LEVEL X") + Win Streak 5-bar right above it
        currentPlayLevel = ResolveTargetLevel();
        ConfigurePlayButton(displayFont);
        RebuildStreakBar();

        // Zone 5: Bottom Nav Bar (SHOP | HOME | LEVELS)
        bottomNav = BottomNavBarUI.Create(safeAreaRoot, theme, BottomNavTab.Home, OnNavTabSelected);
    }

    private RectTransform FindOrCreateSafeArea()
    {
        Transform existing = transform.Find("SafeArea");
        if (existing != null)
        {
            if (existing.GetComponent<MobileSafeArea>() == null)
                existing.gameObject.AddComponent<MobileSafeArea>();
            return existing as RectTransform;
        }
        GameObject go = new GameObject("SafeArea", typeof(RectTransform), typeof(MobileSafeArea));
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        UIPopupChrome.Stretch(rt);
        return rt;
    }

    private void ApplyTitleOutline(TextMeshProUGUI tmp, TMP_FontAsset font, float outlineWidth, Color? outlineColor = null, Color? underlayColor = null)
    {
        if (tmp == null) return;
        TMP_FontAsset targetFont = font != null ? font : tmp.font;
        if (targetFont == null || targetFont.material == null) return;

        Material mat = new Material(targetFont.material);
        mat.EnableKeyword("OUTLINE_ON");
        mat.SetFloat("_OutlineWidth", outlineWidth);
        mat.SetColor("_OutlineColor", outlineColor ?? new Color(0.24f, 0.14f, 0.12f, 1f));
        mat.EnableKeyword("UNDERLAY_ON");
        mat.SetFloat("_UnderlayOffsetX", 0f);
        mat.SetFloat("_UnderlayOffsetY", -0.55f);
        mat.SetColor("_UnderlayColor", underlayColor ?? new Color(0.10f, 0.05f, 0.05f, 0.55f));
        tmp.fontSharedMaterial = mat;
        runtimeMaterials.Add(mat);
    }

    private void BuildFloatingSideButtons(TMP_FontAsset displayFont, TMP_FontAsset uiFont)
    {
        // Top-right open sky: Daily Reward & Win Streak (leaving left crane/bucket 100% unobstructed)
        Button dailyBtn = CreateSideBadgeButton(
            "DailyButton",
            new Vector2(-26f, -156f),
            false,
            true,
            theme != null ? theme.iconDailyChest : null,
            new Color(1f, 0.72f, 0.16f, 1f),
            displayFont,
            false,
            out dailyLabel,
            out _);
        dailyBtn.onClick.AddListener(() => DailyRewardPopupUI.Show(theme, RefreshDailyBadge));

        dailyDot = new GameObject("NotificationDot", typeof(RectTransform), typeof(CanvasRenderer), typeof(UICircleGraphic));
        dailyDot.layer = gameObject.layer;
        dailyDot.transform.SetParent(dailyBtn.transform, false);
        RectTransform dotRt = dailyDot.GetComponent<RectTransform>();
        dotRt.anchorMin = dotRt.anchorMax = new Vector2(1f, 1f);
        dotRt.pivot = new Vector2(1f, 1f);
        dotRt.sizeDelta = new Vector2(22f, 22f);
        dotRt.anchoredPosition = new Vector2(3f, 3f);
        dailyDot.GetComponent<UICircleGraphic>().color = new Color(0.95f, 0.18f, 0.24f, 1f);

        Button streakBtn = CreateSideBadgeButton(
            "StreakButton",
            new Vector2(-26f, -318f),
            false,
            true,
            theme != null ? theme.iconStreakFlame : null,
            new Color(0.96f, 0.44f, 0.14f, 1f),
            displayFont,
            true,
            out streakLabel,
            out streakBadgeText);
        streakBtn.onClick.AddListener(() => WinStreakPopupUI.Show(theme));

        // Bottom-right beside PlayButton: How To Play
        Button helpBtn = CreateSideBadgeButton(
            "HelpButton",
            new Vector2(-26f, 224f),
            false,
            false,
            theme != null ? theme.iconHelp : null,
            new Color(0.18f, 0.58f, 0.94f, 1f),
            displayFont,
            false,
            out helpLabel,
            out _);
        helpBtn.onClick.AddListener(() => HowToPlayPopupUI.Show(theme));
    }

    private Button CreateSideBadgeButton(
        string name,
        Vector2 anchoredPos,
        bool alignLeft,
        bool anchorTop,
        Sprite iconSprite,
        Color pillColor,
        TMP_FontAsset font,
        bool hasCountPill,
        out TextMeshProUGUI captionTmp,
        out TextMeshProUGUI badgeTmp)
    {
        Sprite frameSprite = theme != null ? theme.homeSideFrame : null;
        bool hasFrame = frameSprite != null;

        GameObject go = hasFrame
            ? new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(Shadow), typeof(UIButtonPressScale))
            : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic), typeof(Outline), typeof(Button), typeof(Shadow), typeof(UIButtonPressScale));
        go.layer = gameObject.layer;
        go.transform.SetParent(safeAreaRoot, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        float ax = alignLeft ? 0f : 1f;
        float ay = anchorTop ? 1f : 0f;
        rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
        rt.pivot = new Vector2(ax, ay);
        rt.sizeDelta = new Vector2(116f, 116f);
        rt.anchoredPosition = anchoredPos;

        Graphic targetBg;
        if (hasFrame)
        {
            Image frameImg = go.GetComponent<Image>();
            frameImg.sprite = frameSprite;
            frameImg.type = Image.Type.Simple;
            frameImg.preserveAspect = true;
            frameImg.color = Color.white;
            frameImg.raycastTarget = true;
            targetBg = frameImg;
        }
        else
        {
            UIRoundedRectGraphic bg = go.GetComponent<UIRoundedRectGraphic>();
            bg.color = new Color(0.20f, 0.12f, 0.30f, 0.96f);
            bg.raycastTarget = true;

            Outline rim = go.GetComponent<Outline>();
            rim.effectColor = new Color(0.92f, 0.70f, 0.24f, 0.90f);
            rim.effectDistance = new Vector2(2f, -2f);
            targetBg = bg;
        }

        Shadow sh = go.GetComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.34f);
        sh.effectDistance = new Vector2(0f, -5f);

        // Center icon squarely inside the deep plum inner window of the copper-gold socket
        UIPopupChrome.CreateIcon("Icon", go.transform, iconSprite, hasFrame ? new Vector2(68f, 68f) : new Vector2(66f, 66f), hasFrame ? Vector2.zero : new Vector2(0f, 10f), pillColor);

        Sprite badgePillSprite = theme != null ? theme.homeBadgePill : null;
        Transform captionParent = CreateBadgePill(
            "CaptionRibbon",
            go.transform,
            badgePillSprite,
            new Vector2(116f, 32f),
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -3f));

        captionTmp = UIPopupChrome.CreateText("Caption", captionParent, string.Empty, 15, Color.white, font, TextAlignmentOptions.Center, false);
        UIPopupChrome.Stretch(captionTmp.rectTransform, 10f, 2f);
        captionTmp.enableAutoSizing = true;
        captionTmp.fontSizeMin = 11f;
        captionTmp.fontSizeMax = 16f;
        captionTmp.textWrappingMode = TextWrappingModes.NoWrap;

        if (hasCountPill)
        {
            Transform countParent = CreateBadgePill(
                "CountPill",
                go.transform,
                badgePillSprite,
                new Vector2(62f, 30f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(4f, 6f));

            badgeTmp = UIPopupChrome.CreateText("CountBadge", countParent, string.Empty, 16, new Color(1f, 0.90f, 0.28f, 1f), font, TextAlignmentOptions.Center, false);
            UIPopupChrome.Stretch(badgeTmp.rectTransform, 8f, 2f);
            badgeTmp.textWrappingMode = TextWrappingModes.NoWrap;
        }
        else
        {
            badgeTmp = null;
        }

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = targetBg;
        btn.transition = Selectable.Transition.None;
        return btn;
    }

    private Transform CreateBadgePill(
        string name,
        Transform parent,
        Sprite pillSprite,
        Vector2 size,
        Vector2 anchor,
        Vector2 pivot,
        Vector2 anchoredPos)
    {
        bool hasSprite = pillSprite != null;
        GameObject pillGo = hasSprite
            ? new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow))
            : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic), typeof(Outline));
        pillGo.layer = gameObject.layer;
        pillGo.transform.SetParent(parent, false);

        RectTransform prt = pillGo.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = anchor;
        prt.pivot = pivot;
        prt.sizeDelta = size;
        prt.anchoredPosition = anchoredPos;

        if (hasSprite)
        {
            Image img = pillGo.GetComponent<Image>();
            img.sprite = pillSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.6f;
            img.color = Color.white;
            img.raycastTarget = false;

            Shadow psh = pillGo.GetComponent<Shadow>();
            psh.effectColor = new Color(0f, 0f, 0f, 0.35f);
            psh.effectDistance = new Vector2(0f, -2f);
        }
        else
        {
            UIRoundedRectGraphic rect = pillGo.GetComponent<UIRoundedRectGraphic>();
            rect.color = new Color(0.18f, 0.10f, 0.28f, 0.96f);
            rect.raycastTarget = false;

            Outline rim = pillGo.GetComponent<Outline>();
            rim.effectColor = new Color(0.92f, 0.70f, 0.24f, 0.92f);
            rim.effectDistance = new Vector2(1.5f, -1.5f);
        }

        return pillGo.transform;
    }

    private void ConfigurePlayButton(TMP_FontAsset displayFont)
    {
        Sprite frameSprite = theme != null && theme.playButtonFrame != null ? theme.playButtonFrame : null;
        if (frameSprite == null && playButton != null)
        {
            Image existingImg = playButton.GetComponent<Image>();
            if (existingImg != null && existingImg.sprite != null && existingImg.sprite.name.IndexOf("play_frame", StringComparison.OrdinalIgnoreCase) >= 0)
                frameSprite = existingImg.sprite;
        }

        bool usingCustomFrame = frameSprite != null;
        Vector2 targetSize = usingCustomFrame ? new Vector2(640f, 195f) : new Vector2(560f, 170f);
        Vector2 targetPos = new Vector2(0f, 204f);

        if (playButton == null)
        {
            playButton = UIPopupChrome.CreateSlicedButton(
                "PlayButton",
                safeAreaRoot,
                usingCustomFrame ? frameSprite : (theme != null ? theme.buttonGreen : null),
                targetSize,
                targetPos,
                string.Empty,
                72,
                Color.white,
                displayFont,
                preserveAspect: usingCustomFrame,
                fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));
            RectTransform prt = playButton.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f);
            prt.pivot = new Vector2(0.5f, 0f);
            playText = UIPopupChrome.CreateText("Text", playButton.transform, string.Empty, 72, Color.white, displayFont, TextAlignmentOptions.Center, true);
            UIShineDecorator.Attach(playButton.gameObject, interval: 3.4f, duration: 0.75f, width: 0.25f, brightness: 0.85f);
        }
        else
        {
            RectTransform prt = playButton.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f);
            prt.pivot = new Vector2(0.5f, 0f);
            prt.anchoredPosition = targetPos;
            prt.sizeDelta = targetSize;
            Image img = playButton.GetComponent<Image>();
            if (img != null)
            {
                if (usingCustomFrame)
                {
                    img.sprite = frameSprite;
                    img.type = Image.Type.Simple;
                    img.preserveAspect = true;
                    img.color = Color.white;
                }
                else if (theme != null && theme.buttonGreen != null)
                {
                    img.sprite = theme.buttonGreen;
                    img.type = Image.Type.Sliced;
                    img.preserveAspect = false;
                }
            }
            if (playText != null && displayFont != null)
                playText.font = displayFont;
            UIShineDecorator.Attach(playButton.gameObject, interval: 3.4f, duration: 0.75f, width: 0.25f, brightness: 0.85f);
        }

        if (playText != null)
        {
            RectTransform ptrt = playText.rectTransform;
            ptrt.anchorMin = Vector2.zero;
            ptrt.anchorMax = Vector2.one;
            ptrt.anchoredPosition = Vector2.zero;
            if (usingCustomFrame)
            {
                ptrt.offsetMin = new Vector2(82f, 30f);
                ptrt.offsetMax = new Vector2(-82f, -34f);
                playText.fontSize = 72f;
                playText.fontSizeMin = 30f;
                playText.fontSizeMax = 72f;
            }
            else
            {
                UIPopupChrome.Stretch(ptrt, 24f, 12f);
                playText.fontSize = 68f;
                playText.fontSizeMin = 28f;
                playText.fontSizeMax = 68f;
            }
            playText.enableAutoSizing = true;
            playText.textWrappingMode = TextWrappingModes.NoWrap;
            playText.fontStyle = FontStyles.Bold;
            playText.color = Color.white;
            ApplyTitleOutline(playText, displayFont, 0.15f, new Color(0.06f, 0.30f, 0.12f, 1f), new Color(0.03f, 0.16f, 0.06f, 0.65f));
        }

        playButton.onClick.RemoveAllListeners();
        playButton.onClick.AddListener(OnPlayClicked);
    }

    private void RebuildStreakBar()
    {
        if (streakBarHolder != null) Destroy(streakBarHolder.gameObject);
        streakBarHolder = WinStreakPopupUI.CreateStreakBar(safeAreaRoot, PlayerDataService.WinStreak, new Vector2(0f, 414f), 420f, 30f);
        streakBarHolder.anchorMin = streakBarHolder.anchorMax = new Vector2(0.5f, 0f);
        streakBarHolder.pivot = new Vector2(0.5f, 0f);
        streakBarHolder.anchoredPosition = new Vector2(0f, 414f);
    }

    private int ResolveTargetLevel()
    {
        int highest = Mathf.Max(1, PlayerPrefs.GetInt("HighestUnlockedLevel", 1));
        int maxReady = 1;
        if (catalog != null)
        {
            for (int i = 1; i <= 100; i++)
            {
                if (!catalog.HasLevel(i)) break;
                LevelData d = catalog.GetLevel(i);
                if (d != null && d.IsCertifiedReady) maxReady = i;
            }
        }
        return Mathf.Clamp(highest, 1, Mathf.Max(1, maxReady));
    }

    public void RefreshProgressDisplay()
    {
        currentPlayLevel = ResolveTargetLevel();
        if (playText != null)
            playText.text = LocalizationService.Format("common.level_n", currentPlayLevel);
    }

    private void OnPlayClicked()
    {
        if (SceneLoadingScreen.IsActive) return;
        if (!PlayerDataService.IsInfinite && PlayerDataService.Hearts <= 0)
        {
            RefillHeartsPopupUI.Show(theme);
            return;
        }
        PlayerPrefs.SetInt("SelectedLevel", currentPlayLevel);
        PlayerPrefs.Save();
        SceneLoadingScreen.LoadScene("Gameplay", LocalizationService.Format("common.level_n", currentPlayLevel));
    }

    private void OnNavTabSelected(BottomNavTab tab)
    {
        if (SceneLoadingScreen.IsActive) return;
        switch (tab)
        {
            case BottomNavTab.Shop:
                ShopPopupUI.Show(theme);
                break;
            case BottomNavTab.Home:
                bottomNav?.SetActiveTab(BottomNavTab.Home);
                break;
            case BottomNavTab.Levels:
                SceneLoadingScreen.LoadScene("LevelSelect", LocalizationService.Get("common.level_map"));
                break;
        }
    }

    private void HandleStreakChanged(int _)
    {
        RebuildStreakBar();
        RefreshLocalizedTexts();
    }

    private void RefreshDailyBadge()
    {
        if (dailyDot != null)
            dailyDot.SetActive(PlayerDataService.CanClaimDaily);
    }

    private void RefreshLocalizedTexts()
    {
        if (playText != null)
            playText.text = LocalizationService.Format("common.level_n", currentPlayLevel);
        if (dailyLabel != null)
            dailyLabel.text = LocalizationService.Get("home.daily");
        if (streakLabel != null)
            streakLabel.text = LocalizationService.Get("home.streak");
        if (helpLabel != null)
            helpLabel.text = LocalizationService.Get("home.help");
        if (subtitleText != null)
            subtitleText.text = LocalizationService.Get("home.subtitle");
        if (streakBadgeText != null)
            streakBadgeText.text = $"{PlayerDataService.WinStreak}/{EconomyConfig.StreakMax}";
    }

    private void TryAutoShowDailyReward()
    {
        if (SuppressAutoDailyPopupInTests) return;
        if (!PlayerDataService.CanClaimDaily) return;

        string today = PlayerDataService.LocalNowProvider().Date.ToString("yyyy-MM-dd");
        if (PlayerPrefs.GetString(DailyAutoShownDateKey, string.Empty) == today) return;

        PlayerPrefs.SetString(DailyAutoShownDateKey, today);
        PlayerPrefs.Save();
        DailyRewardPopupUI.Show(theme, RefreshDailyBadge);
    }
}
