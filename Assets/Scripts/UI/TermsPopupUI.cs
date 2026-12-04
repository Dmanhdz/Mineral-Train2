using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TermsPopupUI : MonoBehaviour
{
    private static TermsPopupUI instance;

    private GameplayUITheme theme;
    private RectTransform panelRect;
    private GameObject confirmGroup;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI bodyText;
    private TextMeshProUGUI resetBtnText;

    public static bool IsVisible => instance != null;

    public static TermsPopupUI Show(GameplayUITheme theme = null)
    {
        if (instance != null) return instance;
        Canvas canvas = UIPopupChrome.FindActiveCanvas();
        if (canvas == null) return null;

        GameObject go = new GameObject("TermsPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(TermsPopupUI));
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();
        UIPopupChrome.Stretch(go.GetComponent<RectTransform>());
        AudioManager.PlaySfx(SfxId.PopupOpen);

        instance = go.GetComponent<TermsPopupUI>();
        instance.theme = UIPopupChrome.ResolveTheme(theme);
        instance.Build();
        return instance;
    }

    public static void Hide()
    {
        if (instance == null) return;
        TermsPopupUI p = instance;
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
        panelRect = UIPopupChrome.CreatePanel(transform, theme, new Vector2(820f, 780f), purple: true);
        UIPopupChrome.CreateHeader(panelRect, theme, new Vector2(720f, 128f), new Vector2(0f, -18f), LocalizationService.Get("terms.title"), yellow: true, out titleText);
        UIPopupChrome.CreateCloseButton(panelRect, theme, new Vector2(346f, -56f), Hide);

        TMP_FontAsset displayFont = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        TMP_FontAsset uiFont = theme != null ? theme.uiFont : displayFont;

        bodyText = UIPopupChrome.CreateText("Body", panelRect, string.Empty, 28, UIPopupChrome.DeepPlum, uiFont);
        bodyText.rectTransform.sizeDelta = new Vector2(680f, 340f);
        bodyText.rectTransform.anchoredPosition = new Vector2(0f, 32f);
        bodyText.fontStyle = FontStyles.Normal;
        bodyText.textWrappingMode = TextWrappingModes.Normal;

        Button resetBtn = UIPopupChrome.CreateSlicedButton(
            "ResetProgressButton",
            panelRect,
            theme != null ? theme.buttonRed : null,
            new Vector2(480f, 108f),
            new Vector2(0f, -245f),
            string.Empty,
            30,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.86f, 0.22f, 0.28f, 1f));
        resetBtnText = UIPopupChrome.CreateText("Label", resetBtn.transform, string.Empty, 30, Color.white, displayFont, TextAlignmentOptions.Center, true);
        UIPopupChrome.Stretch(resetBtnText.rectTransform, 18f, 8f);
        resetBtn.onClick.AddListener(ShowConfirmReset);

        BuildConfirmDialog(displayFont, uiFont);
        Refresh();
        UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
        UIPopupChrome.PlayIntroScale(this, overlay, UIPopupChrome.OverlayColor.a, panelRect);
    }

    private void BuildConfirmDialog(TMP_FontAsset displayFont, TMP_FontAsset uiFont)
    {
        confirmGroup = new GameObject("ConfirmResetDialog", typeof(RectTransform));
        confirmGroup.layer = gameObject.layer;
        confirmGroup.transform.SetParent(transform, false);
        UIPopupChrome.Stretch(confirmGroup.GetComponent<RectTransform>());
        UIPopupChrome.CreateOverlay(confirmGroup.transform, new Color(0f, 0f, 0f, 0.65f));

        RectTransform box = UIPopupChrome.CreatePanel(confirmGroup.transform, theme, new Vector2(720f, 440f), purple: true);
        TextMeshProUGUI cTitle = UIPopupChrome.CreateText("ConfirmTitle", box, LocalizationService.Get("terms.reset_confirm_title"), 34, UIPopupChrome.DeepPlum, displayFont);
        cTitle.rectTransform.sizeDelta = new Vector2(620f, 56f);
        cTitle.rectTransform.anchoredPosition = new Vector2(0f, 130f);

        TextMeshProUGUI cBody = UIPopupChrome.CreateText("ConfirmBody", box, LocalizationService.Get("terms.reset_confirm_body"), 26, UIPopupChrome.DeepPlum, uiFont);
        cBody.rectTransform.sizeDelta = new Vector2(620f, 130f);
        cBody.rectTransform.anchoredPosition = new Vector2(0f, 20f);
        cBody.fontStyle = FontStyles.Normal;
        cBody.textWrappingMode = TextWrappingModes.Normal;

        Button yesBtn = UIPopupChrome.CreateSlicedButton("ConfirmYes", box, theme != null ? theme.buttonRed : null, new Vector2(260f, 96f), new Vector2(-150f, -125f), LocalizationService.Get("common.confirm"), 28, Color.white, displayFont, fallbackColor: new Color(0.86f, 0.22f, 0.28f, 1f));
        Button noBtn = UIPopupChrome.CreateSlicedButton("ConfirmNo", box, theme != null ? theme.buttonBlue : null, new Vector2(260f, 96f), new Vector2(150f, -125f), LocalizationService.Get("common.cancel"), 28, Color.white, displayFont, fallbackColor: new Color(0.20f, 0.56f, 0.92f, 1f));

        yesBtn.onClick.AddListener(ExecuteReset);
        noBtn.onClick.AddListener(() => confirmGroup.SetActive(false));
        confirmGroup.SetActive(false);
    }

    private void ShowConfirmReset()
    {
        if (confirmGroup != null) confirmGroup.SetActive(true);
    }

    private void ExecuteReset()
    {
        PlayerPrefs.DeleteKey("HighestUnlockedLevel");
        PlayerPrefs.DeleteKey("SelectedLevel");
        PlayerPrefs.DeleteKey("ShopStarterPurchased");
        PlayerPrefs.DeleteKey("ShopFreshPickExpiryUtcTicks");
        PlayerDataService.ResetAll();
        PlayerPrefs.Save();
        confirmGroup.SetActive(false);
        UIToast.Show(LocalizationService.Get("terms.reset_done"), theme);
        Hide();
    }

    private void Refresh()
    {
        if (titleText != null) titleText.text = LocalizationService.Get("terms.title");
        if (bodyText != null) bodyText.text = LocalizationService.Get("terms.body");
        if (resetBtnText != null) resetBtnText.text = LocalizationService.Get("terms.reset_btn");
    }

    private void OnRectTransformDimensionsChange() => UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
}

