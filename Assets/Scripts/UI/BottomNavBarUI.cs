using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum BottomNavTab
{
    Shop = 0,
    Home = 1,
    Levels = 2
}

public sealed class BottomNavBarUI : MonoBehaviour
{
    public GameplayUITheme theme;
    private readonly Button[] tabButtons = new Button[3];
    private readonly Image[] tabBgs = new Image[3];
    private readonly RectTransform[] tabIcons = new RectTransform[3];
    private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[3];
    private readonly string[] labelKeys = { "nav.shop", "nav.home", "nav.levels" };

    private BottomNavTab activeTab = BottomNavTab.Home;
    private Action<BottomNavTab> onTabSelected;

    public static BottomNavBarUI Create(Transform parent, GameplayUITheme theme, BottomNavTab initialTab, Action<BottomNavTab> onTabSelected)
    {
        GameplayUITheme resolvedTheme = UIPopupChrome.ResolveTheme(theme);
        bool hasDockSprite = resolvedTheme != null && resolvedTheme.homeBottomNavBar != null;

        GameObject root = hasDockSprite
            ? new GameObject("BottomNavBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow), typeof(BottomNavBarUI))
            : new GameObject("BottomNavBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic), typeof(Shadow), typeof(BottomNavBarUI));
        root.layer = parent.gameObject.layer;
        root.transform.SetParent(parent, false);

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 16f);
        rt.sizeDelta = new Vector2(-44f, 152f);

        if (hasDockSprite)
        {
            Image dockImg = root.GetComponent<Image>();
            dockImg.sprite = resolvedTheme.homeBottomNavBar;
            dockImg.type = Image.Type.Sliced;
            dockImg.color = Color.white;
            dockImg.raycastTarget = true;
        }
        else
        {
            UIRoundedRectGraphic barBg = root.GetComponent<UIRoundedRectGraphic>();
            barBg.color = new Color(0.24f, 0.14f, 0.36f, 0.96f);
            barBg.raycastTarget = true;
        }

        Shadow shadow = root.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -6f);

        BottomNavBarUI nav = root.GetComponent<BottomNavBarUI>();
        nav.theme = resolvedTheme;
        nav.activeTab = initialTab;
        nav.onTabSelected = onTabSelected;
        nav.Build();
        return nav;
    }

    private void Build()
    {
        Sprite[] sprites =
        {
            theme != null ? theme.iconShop : null,
            theme != null ? theme.iconHome : null,
            theme != null ? theme.iconLevels : null
        };
        float[] xs = { -328f, 0f, 328f };
        TMP_FontAsset font = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;

        for (int i = 0; i < 3; i++)
        {
            BottomNavTab tab = (BottomNavTab)i;
            GameObject tabObj = new GameObject("Tab_" + tab, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(UIButtonPressScale));
            tabObj.layer = gameObject.layer;
            tabObj.transform.SetParent(transform, false);

            RectTransform trt = tabObj.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(296f, 122f);
            trt.anchoredPosition = new Vector2(xs[i], 0f);

            Image bg = tabObj.GetComponent<Image>();
            bg.sprite = theme != null && theme.homeNavTabActive != null ? theme.homeNavTabActive : (theme != null ? theme.buttonYellow : null);
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = true;
            tabBgs[i] = bg;

            Image icon = UIPopupChrome.CreateIcon("Icon", tabObj.transform, sprites[i], new Vector2(74f, 74f), new Vector2(0f, 14f));
            tabIcons[i] = icon.rectTransform;

            TextMeshProUGUI lbl = UIPopupChrome.CreateText("Label", tabObj.transform, LocalizationService.Get(labelKeys[i]), 23, Color.white, font, TextAlignmentOptions.Center, true);
            lbl.rectTransform.anchorMin = lbl.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            lbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            lbl.rectTransform.sizeDelta = new Vector2(260f, 32f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, 7f);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            tabLabels[i] = lbl;

            Button btn = tabObj.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => SelectTab(tab));
            tabButtons[i] = btn;
        }

        RefreshVisuals();
    }

    private void OnEnable()
    {
        LocalizationService.OnLanguageChanged += RefreshLabels;
        RefreshLabels();
    }

    private void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= RefreshLabels;
    }

    public void SetActiveTab(BottomNavTab tab)
    {
        activeTab = tab;
        RefreshVisuals();
    }

    private void SelectTab(BottomNavTab tab)
    {
        onTabSelected?.Invoke(tab);
    }

    private void RefreshLabels()
    {
        for (int i = 0; i < 3; i++)
        {
            if (tabLabels[i] != null)
                tabLabels[i].text = LocalizationService.Get(labelKeys[i]);
        }
    }

    private void RefreshVisuals()
    {
        bool hasCustomTab = theme != null && theme.homeNavTabActive != null;
        Sprite activeSprite = hasCustomTab ? theme.homeNavTabActive : (theme != null ? theme.buttonYellow : null);

        for (int i = 0; i < 3; i++)
        {
            bool selected = i == (int)activeTab;
            if (tabBgs[i] != null)
            {
                if (activeSprite != null)
                {
                    tabBgs[i].sprite = activeSprite;
                    tabBgs[i].pixelsPerUnitMultiplier = hasCustomTab ? 1.0f : 1.4f;
                    tabBgs[i].color = selected ? Color.white : new Color(0f, 0f, 0f, 0f);
                }
                else
                {
                    tabBgs[i].color = selected ? new Color(0.95f, 0.70f, 0.20f, 1f) : new Color(0f, 0f, 0f, 0f);
                }
            }
            if (tabIcons[i] != null)
            {
                tabIcons[i].anchoredPosition = new Vector2(0f, selected ? 17f : 13f);
                tabIcons[i].localScale = Vector3.one * (selected ? 1.07f : 0.96f);
            }
            if (tabLabels[i] != null)
            {
                tabLabels[i].color = selected ? UIPopupChrome.DarkBrown : new Color(1f, 0.96f, 0.88f, 1f);
            }
        }
    }
}

