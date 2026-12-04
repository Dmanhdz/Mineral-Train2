using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class DailyRewardPopupUI : MonoBehaviour
{
    private static DailyRewardPopupUI instance;

    private GameplayUITheme theme;
    private RectTransform panelRect;
    private readonly Image[] cardBgs = new Image[7];
    private readonly TextMeshProUGUI[] statusTexts = new TextMeshProUGUI[7];
    private Button claimButton;
    private TextMeshProUGUI claimText;
    private TextMeshProUGUI subtitleText;
    private Action onClaimedCallback;

    public static bool IsVisible => instance != null;

    public static DailyRewardPopupUI Show(GameplayUITheme theme = null, Action onClaimed = null)
    {
        if (instance != null) return instance;
        Canvas canvas = UIPopupChrome.FindActiveCanvas();
        if (canvas == null) return null;

        GameObject go = new GameObject("DailyRewardPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(DailyRewardPopupUI));
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();
        UIPopupChrome.Stretch(go.GetComponent<RectTransform>());
        AudioManager.PlaySfx(SfxId.PopupOpen);

        instance = go.GetComponent<DailyRewardPopupUI>();
        instance.theme = UIPopupChrome.ResolveTheme(theme);
        instance.onClaimedCallback = onClaimed;
        instance.Build();
        return instance;
    }

    public static void Hide()
    {
        if (instance == null) return;
        DailyRewardPopupUI p = instance;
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
        panelRect = UIPopupChrome.CreatePanel(transform, theme, new Vector2(880f, 1080f), purple: true);
        UIPopupChrome.CreateHeader(panelRect, theme, new Vector2(780f, 130f), new Vector2(0f, -18f), LocalizationService.Get("daily.title"), yellow: true, out _);
        UIPopupChrome.CreateCloseButton(panelRect, theme, new Vector2(376f, -58f), Hide);

        TMP_FontAsset displayFont = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        TMP_FontAsset uiFont = theme != null ? theme.uiFont : displayFont;

        subtitleText = UIPopupChrome.CreateText("Subtitle", panelRect, LocalizationService.Get("daily.subtitle"), 28, UIPopupChrome.DeepPlum, uiFont);
        subtitleText.rectTransform.sizeDelta = new Vector2(760f, 52f);
        subtitleText.rectTransform.anchoredPosition = new Vector2(0f, 355f);

        for (int i = 0; i < 6; i++)
        {
            int col = i % 3;
            int row = i / 3;
            float x = (col - 1) * 246f;
            float y = 205f - row * 238f;
            BuildDayCard(i, new Vector2(224f, 214f), new Vector2(x, y), displayFont, uiFont);
        }
        // Day 7 wide grand prize card
        BuildDayCard(6, new Vector2(716f, 178f), new Vector2(0f, -248f), displayFont, uiFont);

        claimButton = UIPopupChrome.CreateSlicedButton(
            "ClaimButton",
            panelRect,
            theme != null ? theme.buttonGreen : null,
            new Vector2(480f, 114f),
            new Vector2(0f, -430f),
            LocalizationService.Get("common.claim"),
            36,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));
        claimText = claimButton.GetComponentInChildren<TextMeshProUGUI>();
        claimButton.onClick.AddListener(OnClaimPressed);

        Refresh();
        UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
        UIPopupChrome.PlayIntroScale(this, overlay, UIPopupChrome.OverlayColor.a, panelRect);
    }

    private void BuildDayCard(int dayIndex, Vector2 size, Vector2 pos, TMP_FontAsset displayFont, TMP_FontAsset uiFont)
    {
        GameObject card = new GameObject($"Day_{dayIndex + 1}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        card.layer = gameObject.layer;
        card.transform.SetParent(panelRect, false);
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Image bg = card.GetComponent<Image>();
        bg.sprite = theme != null ? (theme.commonInsideCard != null ? theme.commonInsideCard : theme.insidePurple) : null;
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 2f;
        bg.raycastTarget = false;
        cardBgs[dayIndex] = bg;

        EconomyConfig.DailyRewardEntry def = EconomyConfig.DailyRewards[dayIndex];
        TextMeshProUGUI dayLabel = UIPopupChrome.CreateText("DayLabel", card.transform, LocalizationService.Format("common.day_n", dayIndex + 1), 24, UIPopupChrome.DeepPlum, displayFont);
        dayLabel.rectTransform.sizeDelta = new Vector2(size.x - 24f, 40f);
        dayLabel.rectTransform.anchoredPosition = new Vector2(0f, size.y * 0.5f - 28f);

        bool wide = dayIndex == 6;
        Sprite iconSprite = wide && theme != null && theme.shopBundleChest != null ? theme.shopBundleChest : ResolveRewardSprite(def);
        UIPopupChrome.CreateIcon("Icon", card.transform, iconSprite, wide ? new Vector2(106f, 106f) : new Vector2(88f, 88f), wide ? new Vector2(-170f, -6f) : new Vector2(0f, 4f));

        string rewardText = FormatRewardLabel(def);
        TextMeshProUGUI valTxt = UIPopupChrome.CreateText("Reward", card.transform, rewardText, wide ? 30 : 25, UIPopupChrome.DeepPlum, displayFont);
        valTxt.rectTransform.sizeDelta = wide ? new Vector2(360f, 70f) : new Vector2(size.x - 20f, 46f);
        valTxt.rectTransform.anchoredPosition = wide ? new Vector2(70f, -6f) : new Vector2(0f, -62f);

        TextMeshProUGUI st = UIPopupChrome.CreateText("Status", card.transform, string.Empty, 22, new Color(0.12f, 0.55f, 0.22f, 1f), uiFont);
        st.rectTransform.sizeDelta = new Vector2(180f, 36f);
        st.rectTransform.anchoredPosition = wide ? new Vector2(240f, size.y * 0.5f - 28f) : new Vector2(0f, -size.y * 0.5f + 22f);
        statusTexts[dayIndex] = st;
    }

    private Sprite ResolveRewardSprite(EconomyConfig.DailyRewardEntry def)
    {
        if (theme == null) return null;
        if (def.infiniteHeartMinutes > 0 && def.coins == 0) return theme.iconHeartInfinite;
        if (def.hasBoost && def.coins == 0) return BuyBoostPopupUI.GetBoostSprite(def.boostKind, theme);
        return theme.iconCoin;
    }

    private static string FormatRewardLabel(EconomyConfig.DailyRewardEntry def)
    {
        if (def.hasBoost && def.coins > 0)
            return $"+{def.coins} & +{def.boostAmount} {BuyBoostPopupUI.GetBoostName(def.boostKind)}";
        if (def.hasBoost)
            return $"+{def.boostAmount} {BuyBoostPopupUI.GetBoostName(def.boostKind)}";
        if (def.infiniteHeartMinutes > 0)
            return $"+{def.infiniteHeartMinutes}m INF";
        return $"+{def.coins}";
    }

    private void Refresh()
    {
        int activeDay = PlayerDataService.DailyDayIndex;
        bool canClaim = PlayerDataService.CanClaimDaily;
        bool justFinishedCycle = activeDay == 0 && !canClaim && !string.IsNullOrEmpty(PlayerDataService.LastDailyClaimDate);
        int claimedCount = justFinishedCycle ? 7 : activeDay;

        for (int i = 0; i < 7; i++)
        {
            bool claimed = i < claimedCount;
            bool isToday = i == activeDay && canClaim;

            if (cardBgs[i] != null)
            {
                if (theme != null)
                    cardBgs[i].sprite = isToday ? theme.insideYellow : (theme.commonInsideCard != null ? theme.commonInsideCard : theme.insidePurple);
                cardBgs[i].color = isToday ? new Color(1f, 0.98f, 0.85f, 1f) : (claimed ? new Color(0.84f, 0.96f, 0.86f, 1f) : Color.white);
            }

            if (statusTexts[i] != null)
                statusTexts[i].text = claimed ? LocalizationService.Get("common.claimed") : string.Empty;
        }

        if (claimButton != null)
        {
            claimButton.interactable = canClaim;
            Image btnImg = claimButton.GetComponent<Image>();
            if (btnImg != null && theme != null)
                btnImg.sprite = canClaim ? theme.buttonGreen : theme.buttonGrey;
        }
        if (claimText != null)
            claimText.text = canClaim ? LocalizationService.Get("common.claim") : LocalizationService.Get("common.claimed");
        if (subtitleText != null)
            subtitleText.text = canClaim
                ? LocalizationService.Get("daily.subtitle")
                : LocalizationService.Format("daily.comeback", (activeDay + 1));
    }

    private void OnClaimPressed()
    {
        if (!PlayerDataService.CanClaimDaily) return;
        PlayerDataService.DailyRewardGrant grant = PlayerDataService.ClaimDaily();
        if (grant.claimed)
        {
            AudioManager.PlaySfx(SfxId.CoinGain);
            Haptics.Vibrate();
            UIToast.Show(LocalizationService.Get("daily.claimed_toast"), theme);
            onClaimedCallback?.Invoke();
            Refresh();
        }
    }

    private void OnRectTransformDimensionsChange() => UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
}
