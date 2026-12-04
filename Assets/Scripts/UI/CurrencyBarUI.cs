using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CurrencyBarUI : MonoBehaviour
{
    public GameplayUITheme theme;
    private TextMeshProUGUI amountText;
    private Image coinIcon;
    private Button plusButton;
    private int displayedCoins;
    private Coroutine rollRoutine;

    public static CurrencyBarUI Create(Transform parent, GameplayUITheme theme, Vector2 anchoredPos)
    {
        GameplayUITheme resolved = UIPopupChrome.ResolveTheme(theme);
        bool hasPillSprite = resolved != null && resolved.commonPillBar != null;

        GameObject root = hasPillSprite
            ? new GameObject("CurrencyBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow), typeof(CurrencyBarUI))
            : new GameObject("CurrencyBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic), typeof(Outline), typeof(Shadow), typeof(CurrencyBarUI));
        root.layer = parent.gameObject.layer;
        root.transform.SetParent(parent, false);

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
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

        CurrencyBarUI bar = root.GetComponent<CurrencyBarUI>();
        bar.theme = resolved;
        bar.Build(root.transform, pillBtn);
        return bar;
    }

    private void Build(Transform root, Button pillButton)
    {
        coinIcon = UIPopupChrome.CreateIcon("CoinIcon", root, theme != null ? theme.iconCoin : null, new Vector2(64f, 64f), new Vector2(-102f, 0f), new Color(1f, 0.82f, 0.18f, 1f));
        TMP_FontAsset font = theme != null && theme.uiFont != null ? theme.uiFont : (theme != null ? theme.displayFont : null);
        amountText = UIPopupChrome.CreateText("AmountText", root, "0", 30, Color.white, font, TextAlignmentOptions.Center, true);
        amountText.rectTransform.anchorMin = amountText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        amountText.rectTransform.sizeDelta = new Vector2(138f, 52f);
        amountText.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        amountText.textWrappingMode = TextWrappingModes.NoWrap;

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
        plusButton.onClick.AddListener(OpenShop);
        pillButton.onClick.AddListener(OpenShop);

        displayedCoins = PlayerDataService.Coins;
        RefreshImmediate();
    }

    private void OnEnable()
    {
        PlayerDataService.OnCoinsChanged += HandleCoinsChanged;
        displayedCoins = PlayerDataService.Coins;
        RefreshImmediate();
    }

    private void OnDisable()
    {
        PlayerDataService.OnCoinsChanged -= HandleCoinsChanged;
    }

    private void HandleCoinsChanged(int newValue)
    {
        if (!gameObject.activeInHierarchy || !Application.isPlaying)
        {
            displayedCoins = newValue;
            RefreshImmediate();
            return;
        }
        if (rollRoutine != null) StopCoroutine(rollRoutine);
        rollRoutine = StartCoroutine(AnimateCoinCount(displayedCoins, newValue));
    }

    private IEnumerator AnimateCoinCount(int from, int to)
    {
        float duration = 0.35f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            displayedCoins = Mathf.RoundToInt(Mathf.Lerp(from, to, p));
            RefreshImmediate();
            float bump = 1f + Mathf.Sin(p * Mathf.PI) * 0.14f;
            if (coinIcon != null) coinIcon.rectTransform.localScale = Vector3.one * bump;
            yield return null;
        }
        displayedCoins = to;
        RefreshImmediate();
        if (coinIcon != null) coinIcon.rectTransform.localScale = Vector3.one;
        rollRoutine = null;
    }

    private void RefreshImmediate()
    {
        if (amountText != null)
            amountText.text = displayedCoins.ToString("N0");
    }

    private void OpenShop()
    {
        if (SceneLoadingScreen.IsActive) return;
        ShopPopupUI.Show(theme);
    }
}

