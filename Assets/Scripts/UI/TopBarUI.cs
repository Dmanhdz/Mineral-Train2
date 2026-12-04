using UnityEngine;
using UnityEngine.UI;

public sealed class TopBarUI : MonoBehaviour
{
    public CurrencyBarUI currencyBar;
    public HeartBarUI heartBar;
    public Button settingsButton;
    public GameplayUITheme theme;

    public static TopBarUI Create(Transform parent, GameplayUITheme theme, bool showSettings = true, float height = 112f, float topOffset = -16f, Sprite settingsIconOverride = null)
    {
        GameObject root = new GameObject("TopBar", typeof(RectTransform), typeof(TopBarUI));
        root.layer = parent.gameObject.layer;
        root.transform.SetParent(parent, false);

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, topOffset);
        rt.sizeDelta = new Vector2(0f, height);

        TopBarUI topBar = root.GetComponent<TopBarUI>();
        topBar.theme = UIPopupChrome.ResolveTheme(theme);
        topBar.Build(showSettings, settingsIconOverride);
        return topBar;
    }

    private void Build(bool showSettings, Sprite settingsIconOverride)
    {
        currencyBar = CurrencyBarUI.Create(transform, theme, new Vector2(28f, 0f));

        heartBar = HeartBarUI.Create(transform, theme, showSettings ? new Vector2(60f, 0f) : new Vector2(96f, 0f));
        if (!showSettings)
        {
            RectTransform hrt = heartBar.GetComponent<RectTransform>();
            hrt.anchorMin = hrt.anchorMax = new Vector2(1f, 0.5f);
            hrt.pivot = new Vector2(1f, 0.5f);
            hrt.anchoredPosition = new Vector2(-28f, 0f);
        }
        else
        {
            RectTransform hrt = heartBar.GetComponent<RectTransform>();
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f);
            hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.anchoredPosition = new Vector2(60f, 0f);

            Sprite gear = settingsIconOverride != null ? settingsIconOverride : (theme != null && theme.menuButton != null ? theme.menuButton : null);
            settingsButton = UIPopupChrome.CreateSlicedButton(
                "SettingsButton",
                transform,
                gear,
                new Vector2(96f, 96f),
                new Vector2(-28f, 0f),
                gear == null ? "*" : string.Empty,
                34,
                Color.white,
                theme != null ? theme.displayFont : null,
                preserveAspect: true);
            RectTransform srt = settingsButton.GetComponent<RectTransform>();
            srt.anchorMin = srt.anchorMax = new Vector2(1f, 0.5f);
            srt.pivot = new Vector2(1f, 0.5f);
            srt.anchoredPosition = new Vector2(-28f, 0f);
            settingsButton.onClick.AddListener(() =>
            {
                if (!SceneLoadingScreen.IsActive)
                    SettingsPopupUI.Show(theme);
            });
        }
    }
}

