using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ShopPopupUI : MonoBehaviour
{
    private static ShopPopupUI instance;

    private GameplayUITheme theme;
    private ShopCatalog catalog;
    private RectTransform panelRect;
    private RectTransform listContent;
    private ScrollRect scrollRect;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI freshPickTimerText;

    private GameObject confirmOverlay;
    private TextMeshProUGUI confirmTitleText;
    private TextMeshProUGUI confirmBodyText;
    private Button confirmBuyBtn;
    private Button confirmCancelBtn;
    private GameObject loadingOverlay;
    private GameObject payosOverlay;
    private TextMeshProUGUI payosInfoText;
    private TextMeshProUGUI payosStatusText;
    private Coroutine payosPollCoroutine;
    private ShopProductDefinition activePayOSProduct;
    private PayOSPurchaseService.CreateOrderResponse activePayOSOrder;
    private ShopProductDefinition pendingProduct;
    private float nextTimerTick;

    public static bool IsVisible => instance != null;

    public static ShopPopupUI Show(GameplayUITheme theme = null, ShopCatalog catalog = null)
    {
        if (instance != null) return instance;
        Canvas canvas = UIPopupChrome.FindActiveCanvas();
        if (canvas == null) return null;

        GameObject go = new GameObject("ShopPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(ShopPopupUI));
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();
        UIPopupChrome.Stretch(go.GetComponent<RectTransform>());
        AudioManager.PlaySfx(SfxId.PopupOpen);

        instance = go.GetComponent<ShopPopupUI>();
        instance.theme = UIPopupChrome.ResolveTheme(theme);
        instance.catalog = ShopCatalog.GetOrDefault(catalog);
        instance.Build();
        return instance;
    }

    public static void Hide()
    {
        if (instance == null) return;
        ShopPopupUI p = instance;
        instance = null;
        if (Application.isPlaying) Destroy(p.gameObject);
        else DestroyImmediate(p.gameObject);
    }

    private void OnEnable() => LocalizationService.OnLanguageChanged += RebuildList;
    private void OnDisable() => LocalizationService.OnLanguageChanged -= RebuildList;
    private void OnDestroy() { if (instance == this) instance = null; }

    private void Build()
    {
        Image overlay = UIPopupChrome.CreateOverlay(transform, UIPopupChrome.OverlayColor);
        panelRect = UIPopupChrome.CreatePanel(transform, theme, new Vector2(920f, 1460f), purple: true);
        UIPopupChrome.CreateHeader(panelRect, theme, new Vector2(820f, 132f), new Vector2(0f, -18f), LocalizationService.Get("shop.title"), yellow: true, out titleText);
        UIPopupChrome.CreateCloseButton(panelRect, theme, new Vector2(396f, -58f), Hide);

        // Scroll area
        GameObject scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(RectMask2D));
        scrollGo.layer = gameObject.layer;
        scrollGo.transform.SetParent(panelRect, false);
        RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.offsetMin = new Vector2(32f, 36f);
        scrollRt.offsetMax = new Vector2(-32f, -152f);
        scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);

        GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.layer = gameObject.layer;
        contentGo.transform.SetParent(scrollGo.transform, false);
        listContent = contentGo.GetComponent<RectTransform>();
        listContent.anchorMin = new Vector2(0f, 1f);
        listContent.anchorMax = new Vector2(1f, 1f);
        listContent.pivot = new Vector2(0.5f, 1f);
        listContent.sizeDelta = Vector2.zero;

        VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 16f;
        vlg.padding = new RectOffset(8, 8, 16, 28);
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentGo.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
        sr.viewport = scrollRt;
        sr.content = listContent;
        sr.horizontal = false;
        sr.vertical = true;
        sr.scrollSensitivity = 36f;
        scrollRect = sr;

        BuildConfirmAndLoadingOverlays();
        RebuildList();

        UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect, 0.94f);
        UIPopupChrome.PlayIntroScale(this, overlay, UIPopupChrome.OverlayColor.a, panelRect);
    }

    private void BuildConfirmAndLoadingOverlays()
    {
        TMP_FontAsset displayFont = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        TMP_FontAsset uiFont = theme != null ? theme.uiFont : displayFont;

        confirmOverlay = new GameObject("ConfirmPurchaseOverlay", typeof(RectTransform));
        confirmOverlay.layer = gameObject.layer;
        confirmOverlay.transform.SetParent(transform, false);
        UIPopupChrome.Stretch(confirmOverlay.GetComponent<RectTransform>());
        UIPopupChrome.CreateOverlay(confirmOverlay.transform, new Color(0f, 0f, 0f, 0.65f));

        RectTransform box = UIPopupChrome.CreatePanel(confirmOverlay.transform, theme, new Vector2(740f, 460f), purple: true);
        confirmTitleText = UIPopupChrome.CreateText("ConfirmTitle", box, LocalizationService.Get("shop.confirm_title"), 34, UIPopupChrome.DeepPlum, displayFont);
        confirmTitleText.rectTransform.sizeDelta = new Vector2(640f, 54f);
        confirmTitleText.rectTransform.anchoredPosition = new Vector2(0f, 145f);

        confirmBodyText = UIPopupChrome.CreateText("ConfirmBody", box, string.Empty, 26, UIPopupChrome.DeepPlum, uiFont);
        confirmBodyText.rectTransform.sizeDelta = new Vector2(640f, 150f);
        confirmBodyText.rectTransform.anchoredPosition = new Vector2(0f, 22f);
        confirmBodyText.fontStyle = FontStyles.Normal;
        confirmBodyText.textWrappingMode = TextWrappingModes.Normal;

        confirmBuyBtn = UIPopupChrome.CreateSlicedButton("ConfirmBuy", box, theme != null ? theme.buttonGreen : null, new Vector2(260f, 96f), new Vector2(-150f, -135f), LocalizationService.Get("shop.confirm_buy"), 28, Color.white, displayFont, fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));
        confirmCancelBtn = UIPopupChrome.CreateSlicedButton("ConfirmCancel", box, theme != null ? theme.buttonRed : null, new Vector2(260f, 96f), new Vector2(150f, -135f), LocalizationService.Get("common.cancel"), 28, Color.white, displayFont, fallbackColor: new Color(0.86f, 0.22f, 0.28f, 1f));
        confirmBuyBtn.onClick.AddListener(OnConfirmBuyClicked);
        confirmCancelBtn.onClick.AddListener(() => confirmOverlay.SetActive(false));
        confirmOverlay.SetActive(false);

        loadingOverlay = new GameObject("LoadingOverlay", typeof(RectTransform));
        loadingOverlay.layer = gameObject.layer;
        loadingOverlay.transform.SetParent(transform, false);
        UIPopupChrome.Stretch(loadingOverlay.GetComponent<RectTransform>());
        UIPopupChrome.CreateOverlay(loadingOverlay.transform, new Color(0f, 0f, 0f, 0.55f));
        RectTransform lbox = UIPopupChrome.CreatePanel(loadingOverlay.transform, theme, new Vector2(460f, 180f), purple: true);
        TextMeshProUGUI ltxt = UIPopupChrome.CreateText("LoadingText", lbox, LocalizationService.Get("shop.processing"), 34, UIPopupChrome.DeepPlum, displayFont);
        UIPopupChrome.Stretch(ltxt.rectTransform, 20f, 20f);
        loadingOverlay.SetActive(false);

        BuildPayOSOverlay(displayFont, uiFont);
    }

    private void BuildPayOSOverlay(TMP_FontAsset displayFont, TMP_FontAsset uiFont)
    {
        payosOverlay = new GameObject("PayOSCheckoutOverlay", typeof(RectTransform));
        payosOverlay.layer = gameObject.layer;
        payosOverlay.transform.SetParent(transform, false);
        UIPopupChrome.Stretch(payosOverlay.GetComponent<RectTransform>());
        UIPopupChrome.CreateOverlay(payosOverlay.transform, new Color(0f, 0f, 0f, 0.72f));

        RectTransform box = UIPopupChrome.CreatePanel(payosOverlay.transform, theme, new Vector2(780f, 660f), purple: true);
        TextMeshProUGUI title = UIPopupChrome.CreateText("PayOSTitle", box, LocalizationService.Get("shop.payos_waiting_title"), 34, UIPopupChrome.DeepPlum, displayFont);
        title.rectTransform.sizeDelta = new Vector2(680f, 54f);
        title.rectTransform.anchoredPosition = new Vector2(0f, 245f);

        TextMeshProUGUI desc = UIPopupChrome.CreateText("PayOSBody", box, LocalizationService.Get("shop.payos_waiting_body"), 24, UIPopupChrome.DeepPlum, uiFont);
        desc.rectTransform.sizeDelta = new Vector2(680f, 96f);
        desc.rectTransform.anchoredPosition = new Vector2(0f, 155f);
        desc.fontStyle = FontStyles.Normal;
        desc.textWrappingMode = TextWrappingModes.Normal;

        payosInfoText = UIPopupChrome.CreateText("PayOSBankInfo", box, string.Empty, 24, UIPopupChrome.DarkBrown, uiFont);
        payosInfoText.rectTransform.sizeDelta = new Vector2(680f, 130f);
        payosInfoText.rectTransform.anchoredPosition = new Vector2(0f, 35f);
        payosInfoText.textWrappingMode = TextWrappingModes.Normal;

        payosStatusText = UIPopupChrome.CreateText("PayOSStatus", box, LocalizationService.Get("shop.payos_checking"), 24, new Color(0.16f, 0.44f, 0.76f, 1f), uiFont);
        payosStatusText.rectTransform.sizeDelta = new Vector2(680f, 44f);
        payosStatusText.rectTransform.anchoredPosition = new Vector2(0f, -55f);

        Button openQrBtn = UIPopupChrome.CreateSlicedButton("OpenVietQRButton", box, theme != null ? theme.buttonGreen : null, new Vector2(540f, 92f), new Vector2(0f, -135f), LocalizationService.Get("shop.payos_open_qr"), 28, Color.white, displayFont, fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));
        openQrBtn.onClick.AddListener(OnOpenPayOSLinkClicked);

        Button checkNowBtn = UIPopupChrome.CreateSlicedButton("CheckNowButton", box, theme != null ? theme.buttonBlue : null, new Vector2(260f, 88f), new Vector2(-145f, -245f), LocalizationService.Get("shop.payos_check_now"), 25, Color.white, displayFont, fallbackColor: new Color(0.20f, 0.56f, 0.92f, 1f));
        checkNowBtn.onClick.AddListener(OnCheckPayOSNowClicked);

        Button cancelBtn = UIPopupChrome.CreateSlicedButton("CancelPayOSButton", box, theme != null ? theme.buttonRed : null, new Vector2(260f, 88f), new Vector2(145f, -245f), LocalizationService.Get("common.cancel"), 25, Color.white, displayFont, fallbackColor: new Color(0.86f, 0.22f, 0.28f, 1f));
        cancelBtn.onClick.AddListener(OnCancelPayOSClicked);

        payosOverlay.SetActive(false);
    }

    private void RebuildList()
    {
        if (listContent == null || catalog == null) return;
        if (titleText != null) titleText.text = LocalizationService.Get("shop.title");

        for (int i = listContent.childCount - 1; i >= 0; i--)
        {
            GameObject child = listContent.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
        freshPickTimerText = null;

        TMP_FontAsset displayFont = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        TMP_FontAsset uiFont = theme != null ? theme.uiFont : displayFont;

        // 1. Fresh Pick
        ShopProductDefinition fresh = catalog.products.Find(p => p.section == ShopSectionKind.FreshPick);
        if (fresh != null && SimulatedPurchaseService.IsProductAvailable(fresh))
        {
            AddSectionHeader(LocalizationService.Get("shop.fresh_pick"), displayFont);
            BuildFreshPickCard(fresh, displayFont, uiFont);
        }

        // 2. Bundles
        List<ShopProductDefinition> bundles = catalog.products.FindAll(p => p.section == ShopSectionKind.Bundle && SimulatedPurchaseService.IsProductAvailable(p));
        if (bundles.Count > 0)
        {
            AddSectionHeader(LocalizationService.Get("shop.bundles"), displayFont);
            foreach (ShopProductDefinition b in bundles)
                BuildBundleCard(b, displayFont, uiFont);
        }

        // 3. Coin Packs (pairs)
        List<ShopProductDefinition> coinPacks = catalog.products.FindAll(p => p.section == ShopSectionKind.CoinPack);
        if (coinPacks.Count > 0)
        {
            AddSectionHeader(LocalizationService.Get("shop.coins"), displayFont);
            BuildCoinPackGrid(coinPacks, displayFont);
        }

        // Restore Purchases
        GameObject restoreRow = new GameObject("RestoreRow", typeof(RectTransform), typeof(LayoutElement));
        restoreRow.layer = gameObject.layer;
        restoreRow.transform.SetParent(listContent, false);
        LayoutElement restoreLe = restoreRow.GetComponent<LayoutElement>();
        restoreLe.minHeight = 108f;
        restoreLe.preferredHeight = 108f;
        Button restoreBtn = UIPopupChrome.CreateSlicedButton(
            "RestoreButton",
            restoreRow.transform,
            theme != null ? theme.buttonBlue : null,
            new Vector2(460f, 84f),
            Vector2.zero,
            LocalizationService.Get("shop.restore"),
            26,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.20f, 0.56f, 0.92f, 1f));
        restoreBtn.onClick.AddListener(() =>
        {
            if (Application.isPlaying && SimulatedPurchaseService.Current is PayOSPurchaseService payos)
            {
                loadingOverlay.SetActive(true);
                StartCoroutine(RunPayOSRestore(payos));
            }
            else
            {
                SimulatedPurchaseService.Current.RestorePurchases(msg => UIToast.Show(msg, theme));
            }
        });

        LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
        Canvas.ForceUpdateCanvases();
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    private void AddSectionHeader(string label, TMP_FontAsset font)
    {
        GameObject row = new GameObject("Section_" + label, typeof(RectTransform), typeof(LayoutElement));
        row.layer = gameObject.layer;
        row.transform.SetParent(listContent, false);
        LayoutElement le = row.GetComponent<LayoutElement>();
        le.minHeight = 48f;
        le.preferredHeight = 48f;
        TextMeshProUGUI txt = UIPopupChrome.CreateText("Label", row.transform, label, 28, UIPopupChrome.DeepPlum, font, TextAlignmentOptions.Left);
        UIPopupChrome.Stretch(txt.rectTransform, 14f, 0f);
        txt.textWrappingMode = TextWrappingModes.NoWrap;

        GameObject divider = new GameObject("Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        divider.layer = row.layer;
        divider.transform.SetParent(row.transform, false);
        RectTransform drt = divider.GetComponent<RectTransform>();
        drt.anchorMin = new Vector2(0f, 0f);
        drt.anchorMax = new Vector2(1f, 0f);
        drt.pivot = new Vector2(0.5f, 0f);
        drt.offsetMin = new Vector2(14f, 2f);
        drt.offsetMax = new Vector2(-14f, 6f);
        divider.GetComponent<UIRoundedRectGraphic>().color = new Color(0.46f, 0.30f, 0.68f, 0.22f);
    }

    private void BuildFreshPickCard(ShopProductDefinition p, TMP_FontAsset displayFont, TMP_FontAsset uiFont)
    {
        GameObject card = CreateRowCard("FreshPickCard", 242f, true);

        GameObject showcase = CreateShowcaseTile(card.transform, new Vector2(138f, 138f), new Vector2(-324f, -12f), new Color(1f, 0.89f, 0.64f, 1f));
        Sprite freshArt = theme != null && theme.shopBundleChest != null ? theme.shopBundleChest : (theme != null ? theme.iconCoin : null);
        if (theme != null && theme.shopBundleChest != null)
        {
            UIPopupChrome.CreateIcon("PackArtwork", showcase.transform, freshArt, new Vector2(114f, 114f), new Vector2(-4f, 2f));
            UIPopupChrome.CreateIcon("ShovelIcon", showcase.transform, theme.shovelBoostIcon, new Vector2(46f, 46f), new Vector2(40f, -38f));
        }
        else
        {
            UIPopupChrome.CreateIcon("CoinIcon", showcase.transform, freshArt, new Vector2(96f, 96f), new Vector2(-10f, 8f));
            UIPopupChrome.CreateIcon("ShovelIcon", showcase.transform, theme != null ? theme.shovelBoostIcon : null, new Vector2(64f, 64f), new Vector2(30f, -26f));
        }

        CreateBadgePill(card.transform, p.badgeText, new Vector2(-324f, 80f), new Color(0.92f, 0.32f, 0.20f, 1f), displayFont);

        TextMeshProUGUI title = UIPopupChrome.CreateText("Title", card.transform, LocalizationService.Get(p.titleKey), 32, UIPopupChrome.DarkBrown, displayFont, TextAlignmentOptions.Left);
        title.rectTransform.sizeDelta = new Vector2(380f, 44f);
        title.rectTransform.anchoredPosition = new Vector2(-28f, 70f);
        title.textWrappingMode = TextWrappingModes.NoWrap;

        GameObject timerPill = new GameObject("TimerPill", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        timerPill.layer = card.layer;
        timerPill.transform.SetParent(card.transform, false);
        RectTransform tprt = timerPill.GetComponent<RectTransform>();
        tprt.sizeDelta = new Vector2(216f, 36f);
        tprt.anchoredPosition = new Vector2(-110f, 24f);
        timerPill.GetComponent<UIRoundedRectGraphic>().color = new Color(0.98f, 0.82f, 0.58f, 1f);

        freshPickTimerText = UIPopupChrome.CreateText("Timer", timerPill.transform, FormatFreshTimer(), 21, new Color(0.68f, 0.20f, 0.08f, 1f), uiFont, TextAlignmentOptions.Center);
        UIPopupChrome.Stretch(freshPickTimerText.rectTransform, 10f, 2f);
        freshPickTimerText.textWrappingMode = TextWrappingModes.NoWrap;

        TextMeshProUGUI desc = UIPopupChrome.CreateText("Desc", card.transform, LocalizationService.Get("shop.fresh_desc"), 23, UIPopupChrome.DarkBrown, uiFont, TextAlignmentOptions.Left);
        desc.rectTransform.sizeDelta = new Vector2(390f, 82f);
        desc.rectTransform.anchoredPosition = new Vector2(-23f, -46f);
        desc.fontStyle = FontStyles.Normal;
        desc.fontSizeMin = 18f;
        desc.fontSizeMax = 24f;
        desc.textWrappingMode = TextWrappingModes.Normal;

        Button buyBtn = CreatePriceButton(card.transform, p.priceLabel, new Vector2(226f, 84f), new Vector2(292f, 0f), displayFont);
        buyBtn.onClick.AddListener(() => PromptPurchase(p));
    }

    private void BuildBundleCard(ShopProductDefinition p, TMP_FontAsset displayFont, TMP_FontAsset uiFont)
    {
        GameObject card = CreateRowCard("Bundle_" + p.productId, 174f, false);

        GameObject showcase = CreateShowcaseTile(card.transform, new Vector2(124f, 124f), new Vector2(-330f, 0f), new Color(0.89f, 0.84f, 0.98f, 1f));
        Sprite heroIcon = ResolveBundleArtwork(p);
        UIPopupChrome.CreateIcon("Icon", showcase.transform, heroIcon, new Vector2(96f, 96f), new Vector2(-4f, 2f));
        Sprite secondaryIcon = ResolveSecondaryBundleIcon(p);
        if (secondaryIcon != null)
            UIPopupChrome.CreateIcon("BonusIcon", showcase.transform, secondaryIcon, new Vector2(46f, 46f), new Vector2(36f, -32f));

        if (!string.IsNullOrEmpty(p.badgeText))
        {
            Color badgeCol = p.oneTimeOnly ? new Color(0.90f, 0.44f, 0.14f, 1f) : new Color(0.42f, 0.24f, 0.72f, 1f);
            CreateBadgePill(card.transform, p.badgeText, new Vector2(-330f, 64f), badgeCol, displayFont);
        }

        TextMeshProUGUI title = UIPopupChrome.CreateText("Title", card.transform, LocalizationService.Get(p.titleKey), 30, UIPopupChrome.DeepPlum, displayFont, TextAlignmentOptions.Left);
        title.rectTransform.sizeDelta = new Vector2(400f, 42f);
        title.rectTransform.anchoredPosition = new Vector2(-28f, 38f);
        title.textWrappingMode = TextWrappingModes.NoWrap;

        TextMeshProUGUI summary = UIPopupChrome.CreateText("Contents", card.transform, BuildBundleSummary(p), 22, new Color(0.32f, 0.22f, 0.44f, 1f), uiFont, TextAlignmentOptions.Left);
        summary.rectTransform.sizeDelta = new Vector2(400f, 78f);
        summary.rectTransform.anchoredPosition = new Vector2(-28f, -24f);
        summary.fontStyle = FontStyles.Normal;
        summary.fontSizeMin = 17f;
        summary.fontSizeMax = 22f;
        summary.textWrappingMode = TextWrappingModes.Normal;

        Button buyBtn = CreatePriceButton(card.transform, p.priceLabel, new Vector2(226f, 80f), new Vector2(292f, 0f), displayFont);
        buyBtn.onClick.AddListener(() => PromptPurchase(p));
    }

    private void BuildCoinPackGrid(List<ShopProductDefinition> packs, TMP_FontAsset displayFont)
    {
        for (int i = 0; i < packs.Count; i += 2)
        {
            GameObject row = new GameObject("CoinRow_" + i, typeof(RectTransform), typeof(LayoutElement));
            row.layer = gameObject.layer;
            row.transform.SetParent(listContent, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.minHeight = 204f;
            le.preferredHeight = 204f;

            BuildCoinSubCard(packs[i], row.transform, new Vector2(-208f, 0f), displayFont);
            if (i + 1 < packs.Count)
                BuildCoinSubCard(packs[i + 1], row.transform, new Vector2(208f, 0f), displayFont);
        }
    }

    private void BuildCoinSubCard(ShopProductDefinition p, Transform parent, Vector2 pos, TMP_FontAsset displayFont)
    {
        bool hasInsideCard = theme != null && theme.commonInsideCard != null;
        GameObject card = hasInsideCard
            ? new GameObject("Coin_" + p.productId, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow))
            : new GameObject("Coin_" + p.productId, typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic), typeof(Shadow));
        card.layer = gameObject.layer;
        card.transform.SetParent(parent, false);
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(400f, 194f);
        rt.anchoredPosition = pos;

        if (hasInsideCard)
        {
            Image bgImg = card.GetComponent<Image>();
            bgImg.sprite = theme.commonInsideCard;
            bgImg.type = Image.Type.Sliced;
            bgImg.pixelsPerUnitMultiplier = 2f;
            bgImg.color = Color.white;
            bgImg.raycastTarget = false;
        }
        else
        {
            UIRoundedRectGraphic bg = card.GetComponent<UIRoundedRectGraphic>();
            bg.color = new Color(0.95f, 0.92f, 0.99f, 1f);
            bg.raycastTarget = false;
        }
        Shadow sh = card.GetComponent<Shadow>();
        sh.effectColor = new Color(0.18f, 0.10f, 0.32f, 0.14f);
        sh.effectDistance = new Vector2(0f, -4f);

        UIPopupChrome.CreateIcon("Coin", card.transform, ResolveCoinPackArtwork(p), new Vector2(88f, 88f), new Vector2(-114f, 36f));
        TextMeshProUGUI amt = UIPopupChrome.CreateText("Amount", card.transform, p.coins.ToString("N0"), 34, UIPopupChrome.DeepPlum, displayFont, TextAlignmentOptions.Left);
        amt.rectTransform.sizeDelta = new Vector2(210f, 46f);
        amt.rectTransform.anchoredPosition = new Vector2(46f, 46f);
        amt.enableAutoSizing = true;
        amt.fontSizeMin = 24f;
        amt.fontSizeMax = 34f;
        amt.textWrappingMode = TextWrappingModes.NoWrap;

        TextMeshProUGUI unit = UIPopupChrome.CreateText("Unit", card.transform, "Coins", 21, new Color(0.45f, 0.34f, 0.58f, 1f), theme != null ? theme.uiFont : displayFont, TextAlignmentOptions.Left);
        unit.rectTransform.sizeDelta = new Vector2(210f, 30f);
        unit.rectTransform.anchoredPosition = new Vector2(46f, 14f);
        unit.textWrappingMode = TextWrappingModes.NoWrap;

        Button btn = CreatePriceButton(card.transform, p.priceLabel, new Vector2(336f, 68f), new Vector2(0f, -46f), displayFont);
        btn.onClick.AddListener(() => PromptPurchase(p));
    }

    private GameObject CreateRowCard(string name, float height, bool highlightYellow)
    {
        if (highlightYellow)
        {
            GameObject card = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            card.layer = gameObject.layer;
            card.transform.SetParent(listContent, false);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);
            LayoutElement le = card.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            Image img = card.GetComponent<Image>();
            if (theme != null && theme.insideYellow != null) img.sprite = theme.insideYellow;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2.2f;
            img.color = img.sprite != null ? Color.white : new Color(1f, 0.94f, 0.78f, 1f);
            return card;
        }
        else
        {
            bool hasInsideCard = theme != null && theme.commonInsideCard != null;
            GameObject card = hasInsideCard
                ? new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow), typeof(LayoutElement))
                : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic), typeof(Shadow), typeof(LayoutElement));
            card.layer = gameObject.layer;
            card.transform.SetParent(listContent, false);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);
            LayoutElement le = card.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            if (hasInsideCard)
            {
                Image img = card.GetComponent<Image>();
                img.sprite = theme.commonInsideCard;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
                img.color = Color.white;
                img.raycastTarget = false;
            }
            else
            {
                UIRoundedRectGraphic bg = card.GetComponent<UIRoundedRectGraphic>();
                bg.color = new Color(0.95f, 0.92f, 0.99f, 1f);
                bg.raycastTarget = false;
            }
            Shadow sh = card.GetComponent<Shadow>();
            sh.effectColor = new Color(0.18f, 0.10f, 0.32f, 0.14f);
            sh.effectDistance = new Vector2(0f, -4f);
            return card;
        }
    }

    private GameObject CreateShowcaseTile(Transform parent, Vector2 size, Vector2 pos, Color bgColor)
    {
        GameObject tile = new GameObject("ShowcaseTile", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        tile.layer = gameObject.layer;
        tile.transform.SetParent(parent, false);
        RectTransform rt = tile.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        UIRoundedRectGraphic bg = tile.GetComponent<UIRoundedRectGraphic>();
        bg.color = bgColor;
        bg.raycastTarget = false;
        return tile;
    }

    private void CreateBadgePill(Transform parent, string text, Vector2 pos, Color bgColor, TMP_FontAsset font)
    {
        GameObject pill = new GameObject("BadgePill", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        pill.layer = gameObject.layer;
        pill.transform.SetParent(parent, false);
        RectTransform rt = pill.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(108f, 34f);
        rt.anchoredPosition = pos;
        UIRoundedRectGraphic bg = pill.GetComponent<UIRoundedRectGraphic>();
        bg.color = bgColor;
        bg.raycastTarget = false;

        TextMeshProUGUI lbl = UIPopupChrome.CreateText("BadgeText", pill.transform, text, 20, Color.white, font, TextAlignmentOptions.Center, true);
        UIPopupChrome.Stretch(lbl.rectTransform, 8f, 2f);
        lbl.textWrappingMode = TextWrappingModes.NoWrap;
    }

    private Button CreatePriceButton(Transform parent, string priceLabel, Vector2 size, Vector2 pos, TMP_FontAsset font)
    {
        Button btn = UIPopupChrome.CreateSlicedButton(
            "PriceButton",
            parent,
            theme != null ? theme.buttonGreen : null,
            size,
            pos,
            priceLabel,
            24,
            Color.white,
            font,
            fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));
        TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
        if (lbl != null)
        {
            UIPopupChrome.Stretch(lbl.rectTransform, 14f, 8f);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 17f;
            lbl.fontSizeMax = 25f;
        }
        return btn;
    }

    private Sprite ResolveBundleArtwork(ShopProductDefinition p)
    {
        if (theme == null || p == null) return null;
        if (p.coins >= 40000) return theme.shopSuperCart ?? theme.shopBundleChest ?? theme.iconCoin;
        if (p.coins >= 7500) return theme.shopBundleChest ?? theme.shopCoinsPile ?? theme.iconCoin;
        return theme.shopCoinsBag ?? theme.iconCoin;
    }

    private Sprite ResolveCoinPackArtwork(ShopProductDefinition p)
    {
        if (theme == null || p == null) return null;
        if (p.coins >= 20000) return theme.shopSuperCart ?? theme.shopCoinsPile ?? theme.iconCoin;
        if (p.coins >= 10000) return theme.shopCoinsPile ?? theme.shopCoinsBag ?? theme.iconCoin;
        if (p.coins >= 5000) return theme.shopCoinsBag ?? theme.iconCoin;
        return theme.iconCoin;
    }

    private Sprite ResolveSecondaryBundleIcon(ShopProductDefinition p)
    {
        if (theme == null || p == null) return null;
        if (p.shovel > 0) return theme.shovelBoostIcon;
        if (p.boomerang > 0) return theme.boomerangBoostIcon;
        if (p.undo > 0) return theme.undoBoostIcon;
        if (p.magnet > 0) return theme.magnetBoostIcon;
        if (p.infiniteHeartMinutes > 0) return theme.iconHeartInfinite;
        return null;
    }

    private static string BuildBundleSummary(ShopProductDefinition p)
    {
        StringBuilder sb = new StringBuilder();
        if (p.coins > 0) sb.Append($"{p.coins:N0} Coins");
        if (p.shovel > 0) sb.Append($" • {p.shovel} Shovel");
        if (p.boomerang > 0) sb.Append($" • {p.boomerang} Boomerang");
        if (p.undo > 0) sb.Append($" • {p.undo} Undo");
        if (p.magnet > 0) sb.Append($" • {p.magnet} Magnet");
        if (p.infiniteHeartMinutes > 0)
        {
            string dur = p.infiniteHeartMinutes >= 1440 ? $"{p.infiniteHeartMinutes / 1440}d"
                : (p.infiniteHeartMinutes >= 60 ? $"{p.infiniteHeartMinutes / 60}h" : $"{p.infiniteHeartMinutes}m");
            sb.Append($" • {dur} INF Heart");
        }
        return sb.ToString();
    }

    private void PromptPurchase(ShopProductDefinition product)
    {
        pendingProduct = product;
        bool isPayOS = SimulatedPurchaseService.Current is PayOSPurchaseService;
        if (confirmTitleText != null)
            confirmTitleText.text = LocalizationService.Get(isPayOS ? "shop.payos_confirm_title" : "shop.confirm_title");

        string displayName = product.section == ShopSectionKind.CoinPack
            ? LocalizationService.Format("shop.coin_pack_fmt", product.coins.ToString("N0"))
            : LocalizationService.Get(product.titleKey);
        confirmBodyText.text = LocalizationService.Format(
            isPayOS ? "shop.payos_confirm_body" : "shop.confirm_body",
            displayName,
            product.priceLabel);
        confirmOverlay.SetActive(true);
    }

    private void OnConfirmBuyClicked()
    {
        if (pendingProduct == null) return;
        confirmOverlay.SetActive(false);
        ShopProductDefinition chosen = pendingProduct;
        pendingProduct = null;

        if (!Application.isPlaying)
        {
            SimulatedPurchaseService.Current.Purchase(chosen, (ok, msg) =>
            {
                if (ok) RebuildList();
            });
            return;
        }

        if (SimulatedPurchaseService.Current is PayOSPurchaseService payos)
        {
            loadingOverlay.SetActive(true);
            StartCoroutine(RunPayOSCheckout(payos, chosen));
        }
        else if (SimulatedPurchaseService.Current is SimulatedPurchaseService sim)
        {
            loadingOverlay.SetActive(true);
            StartCoroutine(RunSimulatedPurchase(sim, chosen));
        }
        else
        {
            SimulatedPurchaseService.Current.Purchase(chosen, (ok, msg) =>
            {
                if (ok)
                {
                    UIToast.Show(msg, theme);
                    RebuildList();
                }
            });
        }
    }

    private IEnumerator RunPayOSCheckout(PayOSPurchaseService payos, ShopProductDefinition product)
    {
        PayOSPurchaseService.CreateOrderResponse order = null;
        string error = null;
        yield return payos.CreateOrderRoutine(product, (res, err) =>
        {
            order = res;
            error = err;
        });

        loadingOverlay.SetActive(false);

        if (order == null)
        {
            UIToast.Show(!string.IsNullOrEmpty(error) ? error : LocalizationService.Get("shop.payos_error"), theme);
            yield break;
        }

        activePayOSProduct = product;
        activePayOSOrder = order;

        if (payosInfoText != null)
        {
            payosInfoText.text = LocalizationService.Format(
                "shop.payos_bank_info_fmt",
                order.orderCode,
                order.amount,
                string.IsNullOrEmpty(order.accountName) ? "VietQR" : order.accountName,
                order.accountNumber ?? string.Empty,
                order.description ?? string.Empty);
        }
        if (payosStatusText != null)
            payosStatusText.text = LocalizationService.Get("shop.payos_checking");

        payosOverlay.SetActive(true);
        if (!string.IsNullOrEmpty(order.checkoutUrl))
            Application.OpenURL(order.checkoutUrl);

        if (payosPollCoroutine != null) StopCoroutine(payosPollCoroutine);
        payosPollCoroutine = StartCoroutine(AutoPollPayOSStatus(payos));
    }

    private IEnumerator AutoPollPayOSStatus(PayOSPurchaseService payos)
    {
        while (payosOverlay != null && payosOverlay.activeSelf && activePayOSOrder != null)
        {
            yield return new WaitForSecondsRealtime(payos.PollIntervalSeconds);
            if (activePayOSOrder == null) yield break;

            bool finished = false;
            yield return CheckPayOSOnce(payos, done => finished = done);
            if (finished) yield break;
        }
    }

    private IEnumerator CheckPayOSOnce(PayOSPurchaseService payos, Action<bool> onFinished = null)
    {
        if (activePayOSOrder == null || activePayOSProduct == null)
        {
            onFinished?.Invoke(true);
            yield break;
        }

        PayOSPurchaseService.OrderStatusResponse statusRes = null;
        yield return payos.PollStatusRoutine(activePayOSOrder.orderCode, (res, _) => statusRes = res);

        if (statusRes == null)
        {
            onFinished?.Invoke(false);
            yield break;
        }

        if (statusRes.status == "PAID")
        {
            bool claimed = false;
            string claimMsg = null;
            yield return payos.ClaimOrderRoutine(activePayOSOrder.orderCode, activePayOSProduct, (ok, msg) =>
            {
                claimed = ok;
                claimMsg = msg;
            });

            ClosePayOSOverlay();
            if (claimed)
            {
                UIToast.Show(claimMsg, theme);
                RebuildList();
            }
            else
            {
                UIToast.Show(!string.IsNullOrEmpty(claimMsg) ? claimMsg : LocalizationService.Get("shop.payos_error"), theme);
            }
            onFinished?.Invoke(true);
            yield break;
        }

        if (statusRes.status == "CANCELLED" || statusRes.status == "EXPIRED")
        {
            ClosePayOSOverlay();
            UIToast.Show(LocalizationService.Get("shop.payos_cancelled"), theme);
            onFinished?.Invoke(true);
            yield break;
        }

        onFinished?.Invoke(false);
    }

    private void OnOpenPayOSLinkClicked()
    {
        if (activePayOSOrder != null && !string.IsNullOrEmpty(activePayOSOrder.checkoutUrl))
            Application.OpenURL(activePayOSOrder.checkoutUrl);
    }

    private void OnCheckPayOSNowClicked()
    {
        if (SimulatedPurchaseService.Current is PayOSPurchaseService payos)
            StartCoroutine(CheckPayOSOnce(payos));
    }

    private void OnCancelPayOSClicked()
    {
        long orderCode = activePayOSOrder != null ? activePayOSOrder.orderCode : 0;
        ClosePayOSOverlay();
        if (orderCode > 0 && SimulatedPurchaseService.Current is PayOSPurchaseService payos)
            StartCoroutine(payos.CancelOrderRoutine(orderCode));
        UIToast.Show(LocalizationService.Get("shop.payos_cancelled"), theme);
    }

    private void ClosePayOSOverlay()
    {
        if (payosPollCoroutine != null)
        {
            StopCoroutine(payosPollCoroutine);
            payosPollCoroutine = null;
        }
        activePayOSOrder = null;
        activePayOSProduct = null;
        if (payosOverlay != null)
            payosOverlay.SetActive(false);
    }

    private IEnumerator RunPayOSRestore(PayOSPurchaseService payos)
    {
        int restored = 0;
        string msg = null;
        yield return payos.RestorePurchasesRoutine(catalog, (count, resultMsg) =>
        {
            restored = count;
            msg = resultMsg;
        });
        loadingOverlay.SetActive(false);
        UIToast.Show(msg, theme);
        if (restored > 0) RebuildList();
    }

    private IEnumerator RunSimulatedPurchase(SimulatedPurchaseService sim, ShopProductDefinition product)
    {
        yield return sim.PurchaseWithDelay(product, 0.85f, (ok, msg) =>
        {
            loadingOverlay.SetActive(false);
            if (ok)
            {
                UIToast.Show(msg, theme);
                RebuildList();
            }
        });
    }

    private void Update()
    {
        if (freshPickTimerText != null && Time.unscaledTime >= nextTimerTick)
        {
            nextTimerTick = Time.unscaledTime + 1f;
            freshPickTimerText.text = FormatFreshTimer();
        }
    }

    private static string FormatFreshTimer()
    {
        TimeSpan rem = SimulatedPurchaseService.GetFreshPickRemainingTime();
        return $"{Mathf.FloorToInt((float)rem.TotalHours):00}h {rem.Minutes:00}m {rem.Seconds:00}s";
    }

    private void OnRectTransformDimensionsChange() => UIPopupChrome.FitToParentViewport((RectTransform)transform, panelRect, 0.94f);
}

