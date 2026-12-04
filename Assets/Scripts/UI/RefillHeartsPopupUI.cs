using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class RefillHeartsPopupUI : MonoBehaviour
{
    private static RefillHeartsPopupUI instance;

    private GameplayUITheme theme;
    private System.Action onRefilled;
    private RectTransform panelRect;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI countText;
    private TextMeshProUGUI timerText;
    private TextMeshProUGUI refillLabelText;
    private Button refillButton;
    private float nextTick;

    public static bool IsVisible => instance != null;

    public static RefillHeartsPopupUI Show(GameplayUITheme theme = null, System.Action onRefilled = null)
    {
        if (instance != null) return instance;
        Canvas canvas = UIPopupChrome.FindActiveCanvas();
        if (canvas == null) return null;

        GameObject go = new GameObject("RefillHeartsPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(RefillHeartsPopupUI));
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();
        UIPopupChrome.Stretch(go.GetComponent<RectTransform>());
        AudioManager.PlaySfx(SfxId.PopupOpen);

        instance = go.GetComponent<RefillHeartsPopupUI>();
        instance.theme = UIPopupChrome.ResolveTheme(theme);
        instance.onRefilled = onRefilled;
        instance.Build();
        return instance;
    }

    public static void Hide()
    {
        if (instance == null) return;
        RefillHeartsPopupUI p = instance;
        instance = null;
        if (Application.isPlaying) Destroy(p.gameObject);
        else DestroyImmediate(p.gameObject);
    }

    private void OnEnable()
    {
        LocalizationService.OnLanguageChanged += Refresh;
        PlayerDataService.OnHeartsChanged += Refresh;
    }

    private void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= Refresh;
        PlayerDataService.OnHeartsChanged -= Refresh;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Build()
    {
        Image overlay = UIPopupChrome.CreateOverlay(transform, UIPopupChrome.OverlayColor);
        panelRect = UIPopupChrome.CreatePanel(transform, theme, new Vector2(800f, 760f), purple: true);
        UIPopupChrome.CreateHeader(panelRect, theme, new Vector2(720f, 128f), new Vector2(0f, -18f), LocalizationService.Get("hearts.refill_title"), yellow: true, out titleText);
        UIPopupChrome.CreateCloseButton(panelRect, theme, new Vector2(338f, -56f), Hide);

        TMP_FontAsset font = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;

        Image heart = UIPopupChrome.CreateIcon("BigHeart", panelRect, theme != null ? theme.iconHeart : null, new Vector2(210f, 210f), new Vector2(0f, 95f), new Color(0.95f, 0.22f, 0.30f, 1f));
        countText = UIPopupChrome.CreateText("HeartCount", heart.transform, "0", 64, Color.white, font, TextAlignmentOptions.Center, true);
        UIPopupChrome.Stretch(countText.rectTransform, 12f, 12f);

        timerText = UIPopupChrome.CreateText("TimerText", panelRect, string.Empty, 32, UIPopupChrome.DeepPlum, theme != null ? theme.uiFont : font);
        timerText.rectTransform.sizeDelta = new Vector2(680f, 64f);
        timerText.rectTransform.anchoredPosition = new Vector2(0f, -60f);

        refillButton = UIPopupChrome.CreateSlicedButton(
            "RefillButton",
            panelRect,
            theme != null ? theme.buttonGreen : null,
            new Vector2(540f, 122f),
            new Vector2(0f, -210f),
            string.Empty,
            34,
            Color.white,
            font,
            fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));

        refillLabelText = UIPopupChrome.CreateText("Label", refillButton.transform, string.Empty, 34, Color.white, font, TextAlignmentOptions.Left, true);
        refillLabelText.rectTransform.sizeDelta = new Vector2(300f, 80f);
        refillLabelText.rectTransform.anchoredPosition = new Vector2(-65f, 4f);

        UIPopupChrome.CreateIcon("CoinIcon", refillButton.transform, theme != null ? theme.iconCoin : null, new Vector2(58f, 58f), new Vector2(126f, 4f), new Color(1f, 0.82f, 0.16f, 1f));
        TextMeshProUGUI costTxt = UIPopupChrome.CreateText("Cost", refillButton.transform, EconomyConfig.RefillHeartsPrice.ToString(), 34, Color.white, font, TextAlignmentOptions.Left, true);
        costTxt.rectTransform.sizeDelta = new Vector2(110f, 70f);
        costTxt.rectTransform.anchoredPosition = new Vector2(215f, 4f);

        refillButton.onClick.AddListener(OnRefillClicked);

        Refresh();
        UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
        UIPopupChrome.PlayIntroScale(this, overlay, UIPopupChrome.OverlayColor.a, panelRect);
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextTick)
        {
            nextTick = Time.unscaledTime + 0.5f;
            PlayerDataService.RegenTick();
            Refresh();
        }
    }

    private void Refresh()
    {
        if (titleText != null) titleText.text = LocalizationService.Get("hearts.refill_title");
        if (countText != null) countText.text = PlayerDataService.IsInfinite ? "INF" : PlayerDataService.Hearts.ToString();
        if (refillLabelText != null) refillLabelText.text = LocalizationService.Get("hearts.refill_all");

        if (timerText != null)
        {
            if (PlayerDataService.IsFull || PlayerDataService.IsInfinite)
                timerText.text = LocalizationService.Get("hearts.full_desc");
            else
                timerText.text = LocalizationService.Format("hearts.next_life", HeartBarUI.FormatMMSS(PlayerDataService.TimeToNextHeart));
        }

        if (refillButton != null)
            refillButton.interactable = !PlayerDataService.IsFull && !PlayerDataService.IsInfinite;
    }

    private void OnRefillClicked()
    {
        if (PlayerDataService.IsFull || PlayerDataService.IsInfinite)
        {
            Hide();
            return;
        }

        if (PlayerDataService.TrySpendCoins(EconomyConfig.RefillHeartsPrice))
        {
            PlayerDataService.RefillHearts();
            AudioManager.PlaySfx(SfxId.CoinGain);
            Haptics.Vibrate();
            System.Action cb = onRefilled;
            Hide();
            cb?.Invoke();
        }
        else
        {
            if (Application.isPlaying) StartCoroutine(ShakeAndOpenShop());
        }
    }

    private IEnumerator ShakeAndOpenShop()
    {
        if (refillButton != null)
        {
            RectTransform rt = refillButton.GetComponent<RectTransform>();
            Vector2 orig = rt.anchoredPosition;
            float elapsed = 0f;
            while (elapsed < 0.25f)
            {
                elapsed += Time.unscaledDeltaTime;
                rt.anchoredPosition = orig + new Vector2(Mathf.Sin(elapsed * 50f) * 14f, 0f);
                yield return null;
            }
            rt.anchoredPosition = orig;
        }
        UIToast.Show(LocalizationService.Get("boost.not_enough_coins"), theme);
        ShopPopupUI.Show(theme);
    }

    private void OnRectTransformDimensionsChange() => UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
}
