using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BuyBoostPopupUI : MonoBehaviour
{
    private static BuyBoostPopupUI instance;

    private GameplayUITheme theme;
    private PlayerDataService.BoostKind boostKind;
    private Action onPurchased;
    private RectTransform panelRect;
    private float previousTimeScale = 1f;
    private bool restored;

    public static bool IsVisible => instance != null;

    public static BuyBoostPopupUI Show(PlayerDataService.BoostKind kind, GameplayUITheme theme = null, Action onPurchased = null)
    {
        if (instance != null) Hide();
        Canvas canvas = UIPopupChrome.FindActiveCanvas();
        if (canvas == null) return null;

        GameObject go = new GameObject("BuyBoostPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(BuyBoostPopupUI));
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();
        UIPopupChrome.Stretch(go.GetComponent<RectTransform>());
        AudioManager.PlaySfx(SfxId.PopupOpen);

        instance = go.GetComponent<BuyBoostPopupUI>();
        instance.theme = UIPopupChrome.ResolveTheme(theme);
        instance.boostKind = kind;
        instance.onPurchased = onPurchased;
        instance.previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        instance.Build();
        return instance;
    }

    public static void Hide()
    {
        if (instance == null) return;
        BuyBoostPopupUI p = instance;
        instance = null;
        p.RestoreTimeScale();
        if (Application.isPlaying) Destroy(p.gameObject);
        else DestroyImmediate(p.gameObject);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        RestoreTimeScale();
    }

    private void RestoreTimeScale()
    {
        if (restored) return;
        Time.timeScale = previousTimeScale;
        restored = true;
    }

    private void Build()
    {
        Image overlay = UIPopupChrome.CreateOverlay(transform, UIPopupChrome.OverlayColor);
        panelRect = UIPopupChrome.CreatePanel(transform, theme, new Vector2(780f, 760f), purple: true);
        UIPopupChrome.CreateHeader(panelRect, theme, new Vector2(700f, 126f), new Vector2(0f, -18f), LocalizationService.Get("boost.buy_title"), yellow: true, out _);
        UIPopupChrome.CreateCloseButton(panelRect, theme, new Vector2(328f, -56f), Hide);

        TMP_FontAsset displayFont = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        TMP_FontAsset uiFont = theme != null ? theme.uiFont : displayFont;

        Sprite icon = GetBoostSprite(boostKind, theme);
        UIPopupChrome.CreateIcon("BoostIcon", panelRect, icon, new Vector2(180f, 180f), new Vector2(0f, 125f));

        TextMeshProUGUI nameTxt = UIPopupChrome.CreateText("Name", panelRect, GetBoostName(boostKind), 40, UIPopupChrome.DeepPlum, displayFont);
        nameTxt.rectTransform.sizeDelta = new Vector2(640f, 58f);
        nameTxt.rectTransform.anchoredPosition = new Vector2(0f, -2f);

        TextMeshProUGUI descTxt = UIPopupChrome.CreateText("Desc", panelRect, GetBoostDescription(boostKind), 28, UIPopupChrome.DeepPlum, uiFont);
        descTxt.rectTransform.sizeDelta = new Vector2(640f, 96f);
        descTxt.rectTransform.anchoredPosition = new Vector2(0f, -86f);
        descTxt.fontStyle = FontStyles.Normal;
        descTxt.textWrappingMode = TextWrappingModes.Normal;

        Button buyBtn = UIPopupChrome.CreateSlicedButton(
            "BuyButton",
            panelRect,
            theme != null ? theme.buttonGreen : null,
            new Vector2(460f, 122f),
            new Vector2(0f, -230f),
            string.Empty,
            36,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));

        TextMeshProUGUI amtTxt = UIPopupChrome.CreateText("Amount", buyBtn.transform, "+" + EconomyConfig.BoostPackAmount, 42, Color.white, displayFont, TextAlignmentOptions.Center, true);
        amtTxt.rectTransform.sizeDelta = new Vector2(130f, 80f);
        amtTxt.rectTransform.anchoredPosition = new Vector2(-110f, 4f);

        UIPopupChrome.CreateIcon("Coin", buyBtn.transform, theme != null ? theme.iconCoin : null, new Vector2(56f, 56f), new Vector2(18f, 4f), new Color(1f, 0.82f, 0.16f, 1f));

        TextMeshProUGUI priceTxt = UIPopupChrome.CreateText("Price", buyBtn.transform, EconomyConfig.BoostPackPrice.ToString(), 38, Color.white, displayFont, TextAlignmentOptions.Left, true);
        priceTxt.rectTransform.sizeDelta = new Vector2(120f, 70f);
        priceTxt.rectTransform.anchoredPosition = new Vector2(118f, 4f);

        buyBtn.onClick.AddListener(OnBuyClicked);
        UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
        UIPopupChrome.PlayIntroScale(this, overlay, UIPopupChrome.OverlayColor.a, panelRect);
    }

    private void OnBuyClicked()
    {
        if (PlayerDataService.TrySpendCoins(EconomyConfig.BoostPackPrice))
        {
            PlayerDataService.AddBoost(boostKind, EconomyConfig.BoostPackAmount);
            AudioManager.PlaySfx(SfxId.CoinGain);
            Haptics.Vibrate();
            Action cb = onPurchased;
            Hide();
            cb?.Invoke();
        }
        else
        {
            UIToast.Show(LocalizationService.Get("boost.not_enough_coins"), theme);
            ShopPopupUI.Show(theme);
        }
    }

    public static Sprite GetBoostSprite(PlayerDataService.BoostKind kind, GameplayUITheme theme)
    {
        if (theme == null) return null;
        return kind switch
        {
            PlayerDataService.BoostKind.Shovel => theme.shovelBoostIcon,
            PlayerDataService.BoostKind.Boomerang => theme.boomerangBoostIcon,
            PlayerDataService.BoostKind.Undo => theme.undoBoostIcon,
            PlayerDataService.BoostKind.Magnet => theme.magnetBoostIcon,
            _ => null
        };
    }

    public static string GetBoostName(PlayerDataService.BoostKind kind) => kind switch
    {
        PlayerDataService.BoostKind.Shovel => LocalizationService.Get("boost.shovel_name"),
        PlayerDataService.BoostKind.Boomerang => LocalizationService.Get("boost.boomerang_name"),
        PlayerDataService.BoostKind.Undo => LocalizationService.Get("boost.undo_name"),
        PlayerDataService.BoostKind.Magnet => LocalizationService.Get("boost.magnet_name"),
        _ => kind.ToString()
    };

    public static string GetBoostDescription(PlayerDataService.BoostKind kind) => kind switch
    {
        PlayerDataService.BoostKind.Shovel => LocalizationService.Get("boost.shovel_desc"),
        PlayerDataService.BoostKind.Boomerang => LocalizationService.Get("boost.boomerang_desc"),
        PlayerDataService.BoostKind.Undo => LocalizationService.Get("boost.undo_desc"),
        PlayerDataService.BoostKind.Magnet => LocalizationService.Get("boost.magnet_desc"),
        _ => string.Empty
    };

    private void OnRectTransformDimensionsChange() => UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect);
}
