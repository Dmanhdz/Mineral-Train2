using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HeartBarUI : MonoBehaviour
{
    public GameplayUITheme theme;
    private Image heartIcon;
    private TextMeshProUGUI countText;
    private TextMeshProUGUI statusText;
    private Button plusButton;
    private float nextTickTime;

    public static HeartBarUI Create(Transform parent, GameplayUITheme theme, Vector2 anchoredPos)
    {
        GameplayUITheme resolved = UIPopupChrome.ResolveTheme(theme);
        bool hasPillSprite = resolved != null && resolved.commonPillBar != null;

        GameObject root = hasPillSprite
            ? new GameObject("HeartBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow), typeof(HeartBarUI))
            : new GameObject("HeartBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic), typeof(Outline), typeof(Shadow), typeof(HeartBarUI));
        root.layer = parent.gameObject.layer;
        root.transform.SetParent(parent, false);

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(290f, 78f);

        Graphic bgGraphic;
        if (hasPillSprite)
        {
            Image img = root.GetComponent<Image>();
            img.sprite = resolved.commonPillBar;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2f;
            img.color = Color.white;
            img.raycastTarget = true;
            bgGraphic = img;
        }
        else
        {
            UIRoundedRectGraphic pill = root.GetComponent<UIRoundedRectGraphic>();
            pill.color = new Color(0.20f, 0.12f, 0.30f, 0.96f);
            pill.raycastTarget = true;

            Outline rim = root.GetComponent<Outline>();
            rim.effectColor = new Color(0.92f, 0.70f, 0.24f, 0.85f);
            rim.effectDistance = new Vector2(2f, -2f);
            bgGraphic = pill;
        }

        Shadow sh = root.GetComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.32f);
        sh.effectDistance = new Vector2(0f, -4f);

        Button pillBtn = root.AddComponent<Button>();
        pillBtn.targetGraphic = bgGraphic;
        pillBtn.transition = Selectable.Transition.ColorTint;

        HeartBarUI bar = root.GetComponent<HeartBarUI>();
        bar.theme = resolved;
        bar.Build(root.transform, pillBtn);
        return bar;
    }

    private void Build(Transform root, Button pillButton)
    {
        heartIcon = UIPopupChrome.CreateIcon("HeartIcon", root, theme != null ? theme.iconHeart : null, new Vector2(68f, 68f), new Vector2(-101f, 0f), new Color(0.94f, 0.22f, 0.30f, 1f));
        TMP_FontAsset font = theme != null && theme.uiFont != null ? theme.uiFont : (theme != null ? theme.displayFont : null);

        countText = UIPopupChrome.CreateText("HeartCount", heartIcon.transform, "5", 25, Color.white, font, TextAlignmentOptions.Center, true);
        UIPopupChrome.Stretch(countText.rectTransform, 6f, 6f);

        statusText = UIPopupChrome.CreateText("StatusText", root, "FULL", 26, Color.white, font, TextAlignmentOptions.Center, true);
        statusText.rectTransform.anchorMin = statusText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        statusText.rectTransform.sizeDelta = new Vector2(136f, 52f);
        statusText.rectTransform.anchoredPosition = new Vector2(2f, 0f);
        statusText.textWrappingMode = TextWrappingModes.NoWrap;

        plusButton = UIPopupChrome.CreateSlicedButton(
            "PlusButton",
            root,
            theme != null ? theme.iconPlus : null,
            new Vector2(54f, 54f),
            new Vector2(103f, 0f),
            theme != null && theme.iconPlus != null ? string.Empty : "+",
            34,
            Color.white,
            font,
            preserveAspect: true,
            fallbackColor: new Color(0.22f, 0.78f, 0.32f, 1f));
        plusButton.onClick.AddListener(OnPlusClicked);
        pillButton.onClick.AddListener(OnPlusClicked);

        Refresh();
    }

    private void OnEnable()
    {
        PlayerDataService.OnHeartsChanged += Refresh;
        LocalizationService.OnLanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        PlayerDataService.OnHeartsChanged -= Refresh;
        LocalizationService.OnLanguageChanged -= Refresh;
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextTickTime)
        {
            nextTickTime = Time.unscaledTime + 1f;
            PlayerDataService.RegenTick();
            Refresh();
        }
    }

    public void Refresh()
    {
        bool isInf = PlayerDataService.IsInfinite;
        bool isFull = PlayerDataService.IsFull;

        if (heartIcon != null && theme != null)
        {
            heartIcon.sprite = (isInf && theme.iconHeartInfinite != null) ? theme.iconHeartInfinite : theme.iconHeart;
        }

        if (countText != null)
        {
            countText.gameObject.SetActive(!isInf || theme == null || theme.iconHeartInfinite == null);
            countText.text = isInf ? "INF" : PlayerDataService.Hearts.ToString();
        }

        if (statusText != null)
        {
            if (isInf)
            {
                statusText.text = FormatCountdown(PlayerDataService.InfiniteRemaining);
            }
            else if (isFull)
            {
                statusText.text = LocalizationService.Get("common.full");
            }
            else
            {
                statusText.text = FormatMMSS(PlayerDataService.TimeToNextHeart);
            }
        }
    }

    public static string FormatMMSS(TimeSpan span)
    {
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        int totalMins = Mathf.FloorToInt((float)span.TotalMinutes);
        return $"{totalMins:00}:{span.Seconds:00}";
    }

    public static string FormatCountdown(TimeSpan span)
    {
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        if (span.TotalDays >= 1d)
            return $"{Mathf.FloorToInt((float)span.TotalDays)}d {span.Hours:00}h";
        if (span.TotalHours >= 1d)
            return $"{Mathf.FloorToInt((float)span.TotalHours)}h {span.Minutes:00}m";
        return $"{Mathf.FloorToInt((float)span.TotalMinutes):00}m {span.Seconds:00}s";
    }

    private void OnPlusClicked()
    {
        if (SceneLoadingScreen.IsActive) return;
        if (PlayerDataService.IsInfinite || PlayerDataService.IsFull)
        {
            UIToast.Show(LocalizationService.Get("home.lives_full_toast"), theme);
            return;
        }
        RefillHeartsPopupUI.Show(theme);
    }
}
