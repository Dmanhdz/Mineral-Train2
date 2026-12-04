using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class WinStreakPopupUI : MonoBehaviour
{
    private static WinStreakPopupUI instance;

    private GameplayUITheme theme;
    private RectTransform panelRect;

    public static bool IsVisible => instance != null;

    public static WinStreakPopupUI Show(GameplayUITheme theme = null)
    {
        if (instance != null) return instance;
        Canvas canvas = UIPopupChrome.FindActiveCanvas();
        if (canvas == null) return null;

        GameObject go = new GameObject("WinStreakPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(WinStreakPopupUI));
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();
        UIPopupChrome.Stretch(go.GetComponent<RectTransform>());
        AudioManager.PlaySfx(SfxId.PopupOpen);

        instance = go.GetComponent<WinStreakPopupUI>();
        instance.theme = UIPopupChrome.ResolveTheme(theme);
        instance.Build();
        return instance;
    }

    public static void Hide()
    {
        if (instance == null) return;
        WinStreakPopupUI p = instance;
        instance = null;
        if (Application.isPlaying) Destroy(p.gameObject);
        else DestroyImmediate(p.gameObject);
    }

    private void OnDestroy() { if (instance == this) instance = null; }

    private void Build()
    {
        Image overlay = UIPopupChrome.CreateOverlay(transform, UIPopupChrome.OverlayColor);
        panelRect = UIPopupChrome.CreatePanel(transform, theme, new Vector2(800f, 760f), purple: true);
        UIPopupChrome.CreateHeader(panelRect, theme, new Vector2(720f, 128f), new Vector2(0f, -18f), LocalizationService.Get("streak.title"), yellow: true, out _);
        UIPopupChrome.CreateCloseButton(panelRect, theme, new Vector2(338f, -56f), Hide);

        TMP_FontAsset displayFont = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        TMP_FontAsset uiFont = theme != null ? theme.uiFont : displayFont;

        UIPopupChrome.CreateIcon("Flame", panelRect, theme != null ? theme.iconStreakFlame : null, new Vector2(180f, 180f), new Vector2(0f, 125f), new Color(1f, 0.55f, 0.14f, 1f));

        int streak = PlayerDataService.WinStreak;
        CreateStreakBar(panelRect, streak, new Vector2(0f, -8f), 580f, 44f);

        string msg = PlayerDataService.StreakActive
            ? LocalizationService.Get("streak.active_badge")
            : LocalizationService.Format("streak.progress", streak);
        TextMeshProUGUI progTxt = UIPopupChrome.CreateText("ProgressText", panelRect, msg, 32, UIPopupChrome.DeepPlum, displayFont);
        progTxt.rectTransform.sizeDelta = new Vector2(640f, 52f);
        progTxt.rectTransform.anchoredPosition = new Vector2(0f, -68f);

        TextMeshProUGUI subTxt = UIPopupChrome.CreateText("Subtitle", panelRect, LocalizationService.Get("streak.subtitle"), 28, UIPopupChrome.DeepPlum, uiFont);
        subTxt.rectTransform.sizeDelta = new Vector2(660f, 82f);
        subTxt.rectTransform.anchoredPosition = new Vector2(0f, -135f);
        subTxt.fontStyle = FontStyles.Normal;
        subTxt.textWrappingMode = TextWrappingModes.Normal;

        Button contBtn = UIPopupChrome.CreateSlicedButton(
            "ContinueButton",
            panelRect,
            theme != null ? theme.buttonGreen : null,
            new Vector2(440f, 112f),
            new Vector2(0f, -245f),
            LocalizationService.Get("common.continue"),
            36,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));
        contBtn.onClick.AddListener(Hide);

        UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
        UIPopupChrome.PlayIntroScale(this, overlay, UIPopupChrome.OverlayColor.a, panelRect);
    }

    public static RectTransform CreateStreakBar(Transform parent, int streak, Vector2 pos, float width, float height)
    {
        GameObject bar = new GameObject("StreakBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        bar.layer = parent.gameObject.layer;
        bar.transform.SetParent(parent, false);
        RectTransform rt = bar.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(width, height);
        rt.anchoredPosition = pos;
        bar.GetComponent<UIRoundedRectGraphic>().color = new Color(0.24f, 0.14f, 0.34f, 0.92f);

        float gap = 10f;
        float segW = (width - gap * 6f) / 5f;
        for (int i = 0; i < EconomyConfig.StreakMax; i++)
        {
            GameObject seg = new GameObject($"Seg_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
            seg.layer = bar.layer;
            seg.transform.SetParent(bar.transform, false);
            RectTransform srt = seg.GetComponent<RectTransform>();
            srt.sizeDelta = new Vector2(segW, height - 12f);
            float sx = -width * 0.5f + gap + segW * 0.5f + i * (segW + gap);
            srt.anchoredPosition = new Vector2(sx, 0f);
            bool filled = i < streak;
            seg.GetComponent<UIRoundedRectGraphic>().color = filled
                ? new Color(1f, 0.64f, 0.14f, 1f)
                : new Color(0.38f, 0.28f, 0.50f, 0.7f);
        }
        return rt;
    }

    private void OnRectTransformDimensionsChange() => UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
}

