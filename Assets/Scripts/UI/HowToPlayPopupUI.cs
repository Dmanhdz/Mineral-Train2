using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HowToPlayPopupUI : MonoBehaviour
{
    private static HowToPlayPopupUI instance;

    private GameplayUITheme theme;
    private RectTransform panelRect;
    private int currentPage;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI pageTitleText;
    private TextMeshProUGUI pageBodyText;
    private TextMeshProUGUI pageCounterText;
    private Image heroIcon;
    private readonly UICircleGraphic[] dots = new UICircleGraphic[4];

    private static readonly string[] TitleKeys = { "howto.p1_title", "howto.p2_title", "howto.p3_title", "howto.p4_title" };
    private static readonly string[] BodyKeys = { "howto.p1_body", "howto.p2_body", "howto.p3_body", "howto.p4_body" };

    public static bool IsVisible => instance != null;

    public static HowToPlayPopupUI Show(GameplayUITheme theme = null)
    {
        if (instance != null) return instance;
        Canvas canvas = UIPopupChrome.FindActiveCanvas();
        if (canvas == null) return null;

        GameObject go = new GameObject("HowToPlayPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(HowToPlayPopupUI));
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();
        UIPopupChrome.Stretch(go.GetComponent<RectTransform>());
        AudioManager.PlaySfx(SfxId.PopupOpen);

        instance = go.GetComponent<HowToPlayPopupUI>();
        instance.theme = UIPopupChrome.ResolveTheme(theme);
        instance.Build();
        return instance;
    }

    public static void Hide()
    {
        if (instance == null) return;
        HowToPlayPopupUI p = instance;
        instance = null;
        if (Application.isPlaying) Destroy(p.gameObject);
        else DestroyImmediate(p.gameObject);
    }

    private void OnEnable() => LocalizationService.OnLanguageChanged += Refresh;
    private void OnDisable() => LocalizationService.OnLanguageChanged -= Refresh;
    private void OnDestroy() { if (instance == this) instance = null; }

    private void Build()
    {
        Image overlay = UIPopupChrome.CreateOverlay(transform, UIPopupChrome.OverlayColor);
        panelRect = UIPopupChrome.CreatePanel(transform, theme, new Vector2(840f, 880f), purple: true);
        UIPopupChrome.CreateHeader(panelRect, theme, new Vector2(740f, 128f), new Vector2(0f, -18f), LocalizationService.Get("howto.title"), yellow: true, out titleText);
        UIPopupChrome.CreateCloseButton(panelRect, theme, new Vector2(356f, -56f), Hide);

        TMP_FontAsset displayFont = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        TMP_FontAsset uiFont = theme != null ? theme.uiFont : displayFont;

        GameObject card = new GameObject("PageCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        card.layer = gameObject.layer;
        card.transform.SetParent(panelRect, false);
        RectTransform crt = card.GetComponent<RectTransform>();
        crt.sizeDelta = new Vector2(740f, 470f);
        crt.anchoredPosition = new Vector2(0f, 35f);
        Image cardImg = card.GetComponent<Image>();
        cardImg.sprite = theme != null ? (theme.commonInsideCard != null ? theme.commonInsideCard : theme.insidePurple) : null;
        cardImg.type = Image.Type.Sliced;
        cardImg.pixelsPerUnitMultiplier = 2f;

        heroIcon = UIPopupChrome.CreateIcon("HeroIcon", card.transform, theme != null ? theme.iconLevels : null, new Vector2(160f, 160f), new Vector2(0f, 120f));
        pageTitleText = UIPopupChrome.CreateText("PageTitle", card.transform, string.Empty, 34, UIPopupChrome.DeepPlum, displayFont);
        pageTitleText.rectTransform.sizeDelta = new Vector2(680f, 54f);
        pageTitleText.rectTransform.anchoredPosition = new Vector2(0f, -2f);

        pageBodyText = UIPopupChrome.CreateText("PageBody", card.transform, string.Empty, 27, UIPopupChrome.DeepPlum, uiFont);
        pageBodyText.rectTransform.sizeDelta = new Vector2(660f, 175f);
        pageBodyText.rectTransform.anchoredPosition = new Vector2(0f, -120f);
        pageBodyText.fontStyle = FontStyles.Normal;
        pageBodyText.textWrappingMode = TextWrappingModes.Normal;

        Button prevBtn = UIPopupChrome.CreateSlicedButton("PrevButton", panelRect, theme != null ? theme.buttonBlue : null, new Vector2(140f, 88f), new Vector2(-240f, -270f), "<", 38, Color.white, displayFont, fallbackColor: new Color(0.20f, 0.56f, 0.92f, 1f));
        Button nextBtn = UIPopupChrome.CreateSlicedButton("NextButton", panelRect, theme != null ? theme.buttonBlue : null, new Vector2(140f, 88f), new Vector2(240f, -270f), ">", 38, Color.white, displayFont, fallbackColor: new Color(0.20f, 0.56f, 0.92f, 1f));
        prevBtn.onClick.AddListener(() => SetPage((currentPage + 3) % 4));
        nextBtn.onClick.AddListener(() => SetPage((currentPage + 1) % 4));

        pageCounterText = UIPopupChrome.CreateText("Counter", panelRect, string.Empty, 24, UIPopupChrome.DeepPlum, uiFont);
        pageCounterText.rectTransform.sizeDelta = new Vector2(220f, 40f);
        pageCounterText.rectTransform.anchoredPosition = new Vector2(0f, -242f);

        for (int i = 0; i < 4; i++)
        {
            GameObject dot = new GameObject($"Dot_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(UICircleGraphic));
            dot.layer = gameObject.layer;
            dot.transform.SetParent(panelRect, false);
            RectTransform drt = dot.GetComponent<RectTransform>();
            drt.sizeDelta = new Vector2(22f, 22f);
            drt.anchoredPosition = new Vector2((i - 1.5f) * 38f, -286f);
            dots[i] = dot.GetComponent<UICircleGraphic>();
        }

        Button okBtn = UIPopupChrome.CreateSlicedButton("OkButton", panelRect, theme != null ? theme.buttonGreen : null, new Vector2(360f, 96f), new Vector2(0f, -365f), LocalizationService.Get("common.ok"), 34, Color.white, displayFont, fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));
        okBtn.onClick.AddListener(Hide);

        Refresh();
        UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
        UIPopupChrome.PlayIntroScale(this, overlay, UIPopupChrome.OverlayColor.a, panelRect);
    }

    private void SetPage(int page)
    {
        currentPage = Mathf.Clamp(page, 0, 3);
        Refresh();
    }

    private void Refresh()
    {
        if (titleText != null) titleText.text = LocalizationService.Get("howto.title");
        if (pageTitleText != null) pageTitleText.text = LocalizationService.Get(TitleKeys[currentPage]);
        if (pageBodyText != null) pageBodyText.text = LocalizationService.Get(BodyKeys[currentPage]);
        if (pageCounterText != null) pageCounterText.text = LocalizationService.Format("howto.page_fmt", currentPage + 1);

        if (heroIcon != null && theme != null)
        {
            heroIcon.sprite = currentPage switch
            {
                0 => theme.iconLevels != null ? theme.iconLevels : theme.iconHome,
                1 => theme.iconCoin,
                2 => theme.levelBadgeBg != null ? theme.levelBadgeBg : theme.boostLockOverlay,
                3 => theme.magnetBoostIcon != null ? theme.magnetBoostIcon : theme.shovelBoostIcon,
                _ => theme.iconHelp
            };
        }

        for (int i = 0; i < dots.Length; i++)
        {
            if (dots[i] != null)
                dots[i].color = i == currentPage ? new Color(1f, 0.72f, 0.14f, 1f) : new Color(0.58f, 0.50f, 0.68f, 0.65f);
        }
    }

    private void OnRectTransformDimensionsChange() => UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
}

