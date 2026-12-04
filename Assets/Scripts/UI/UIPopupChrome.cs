using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class UIPopupChrome
{
    public static readonly Color DarkBrown = new Color(0.24f, 0.15f, 0.13f, 1f);
    public static readonly Color DeepPlum = new Color(0.23f, 0.14f, 0.31f, 1f);
    public static readonly Color OverlayColor = new Color(0.06f, 0.04f, 0.14f, 0.68f);

    public static Canvas FindActiveCanvas()
    {
        if (GameUI.Instance != null)
        {
            Canvas gameCanvas = GameUI.Instance.GetComponent<Canvas>();
            if (gameCanvas != null) return gameCanvas;
        }

        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c != null && c.gameObject.activeInHierarchy &&
                c.GetComponent<SceneLoadingScreen>() == null &&
                c.name != "SceneLoadingScreen")
            {
                return c;
            }
        }
        return null;
    }

    public static GameplayUITheme ResolveTheme(GameplayUITheme provided = null)
    {
        if (provided != null) return provided;
        if (GameUI.Instance != null && GameUI.Instance.theme != null)
            return GameUI.Instance.theme;

        HomeUI home = Object.FindFirstObjectByType<HomeUI>();
        if (home != null && home.theme != null)
            return home.theme;

        LevelSelectMapUI map = Object.FindFirstObjectByType<LevelSelectMapUI>();
        if (map != null && map.theme != null)
            return map.theme;

        return null;
    }

    public static Image CreateOverlay(Transform parent, Color color)
    {
        GameObject go = new GameObject("Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        Stretch(rt);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = true;
        return img;
    }

    public static RectTransform CreatePanel(Transform parent, GameplayUITheme theme, Vector2 size, bool purple = true)
    {
        GameObject go = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;

        Image img = go.GetComponent<Image>();
        Sprite sprite = theme != null ? (purple ? theme.panelPurple : theme.panelYellow) : null;
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 2f;
        img.color = sprite != null ? Color.white : (purple ? new Color(0.95f, 0.91f, 0.98f, 1f) : new Color(0.99f, 0.95f, 0.84f, 1f));
        img.raycastTarget = true;
        return rt;
    }

    public static RectTransform CreateHeader(Transform panel, GameplayUITheme theme, Vector2 size, Vector2 pos, string titleText, bool yellow = true)
    {
        return CreateHeader(panel, theme, size, pos, titleText, yellow, out _);
    }

    public static RectTransform CreateHeader(Transform panel, GameplayUITheme theme, Vector2 size, Vector2 pos, string titleText, bool yellow, out TextMeshProUGUI titleTmp)
    {
        GameObject go = new GameObject("Header", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = panel.gameObject.layer;
        go.transform.SetParent(panel, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Image img = go.GetComponent<Image>();
        Sprite sprite = theme != null ? (yellow ? theme.headerYellow : theme.headerPurple) : null;
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        if (size.y < 145f)
            img.pixelsPerUnitMultiplier = 1.25f;
        img.color = sprite != null ? Color.white : (yellow ? new Color(1f, 0.74f, 0.16f, 1f) : new Color(0.45f, 0.22f, 0.62f, 1f));
        img.raycastTarget = false;

        TMP_FontAsset font = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        Color textColor = yellow ? DarkBrown : Color.white;
        titleTmp = CreateText("Title", go.transform, titleText, 40, textColor, font, TextAlignmentOptions.Center, !yellow);
        Stretch(titleTmp.rectTransform, 28f, 12f);
        titleTmp.fontSizeMin = 22f;
        titleTmp.fontSizeMax = 44f;
        return rt;
    }

    public static Button CreateCloseButton(Transform panel, GameplayUITheme theme, Vector2 anchoredPos, UnityEngine.Events.UnityAction onClick)
    {
        Button btn = CreateSlicedButton(
            "CloseButton",
            panel,
            theme != null ? theme.closeButton : null,
            new Vector2(88f, 88f),
            anchoredPos,
            theme != null && theme.closeButton != null ? string.Empty : "X",
            34,
            Color.white,
            theme != null ? theme.displayFont : null,
            preserveAspect: true);
        RectTransform rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        if (onClick != null) btn.onClick.AddListener(onClick);
        return btn;
    }

    public static Button CreateSlicedButton(
        string name,
        Transform parent,
        Sprite sprite,
        Vector2 size,
        Vector2 anchoredPos,
        string label,
        int fontSize,
        Color textColor,
        TMP_FontAsset font,
        bool preserveAspect = false,
        Color? fallbackColor = null)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(UIButtonPressScale));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPos;

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = preserveAspect ? Image.Type.Simple : Image.Type.Sliced;
        img.preserveAspect = preserveAspect;
        if (!preserveAspect && (size.x < 240f || size.y < 105f))
            img.pixelsPerUnitMultiplier = 1.4f;
        img.color = sprite != null ? Color.white : (fallbackColor ?? new Color(0.20f, 0.72f, 0.34f, 1f));
        img.raycastTarget = true;

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.ColorTint;

        if (!string.IsNullOrEmpty(label))
        {
            TextMeshProUGUI tmp = CreateText("Label", go.transform, label, fontSize, textColor, font, TextAlignmentOptions.Center, true);
            Stretch(tmp.rectTransform, 18f, 8f);
        }
        return btn;
    }

    public static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        string content,
        int fontSize,
        Color color,
        TMP_FontAsset font,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center,
        bool addShadow = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = Mathf.Max(14f, fontSize * 0.5f);
        tmp.fontSizeMax = fontSize;
        tmp.raycastTarget = false;

        if (addShadow)
        {
            Shadow shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -2f);
        }
        return tmp;
    }

    public static Image CreateIcon(string name, Transform parent, Sprite sprite, Vector2 size, Vector2 pos, Color? fallbackColor = null)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.color = sprite != null ? Color.white : (fallbackColor ?? Color.white);
        img.raycastTarget = false;
        return img;
    }

    public static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    public static void FitToParentViewport(RectTransform viewport, RectTransform panel, float maxScale = 0.93f)
    {
        if (viewport == null || panel == null) return;
        Rect rect = viewport.rect;
        if (rect.width <= 0f || rect.height <= 0f) return;
        float fit = Mathf.Min(1f, Mathf.Min(rect.width * maxScale / panel.rect.width, rect.height * maxScale / panel.rect.height));
        if (fit > 0f && !float.IsNaN(fit))
            panel.localScale = Vector3.one * fit;
    }

    public static Coroutine PlayIntroScale(MonoBehaviour host, Image overlay, float targetAlpha, Transform panel)
    {
        if (host == null || !Application.isPlaying)
        {
            if (overlay != null)
            {
                Color c = overlay.color;
                overlay.color = new Color(c.r, c.g, c.b, targetAlpha);
            }
            if (panel != null) panel.localScale = Vector3.one;
            return null;
        }
        return host.StartCoroutine(AnimateIntroRoutine(overlay, targetAlpha, panel));
    }

    private static IEnumerator AnimateIntroRoutine(Image overlay, float targetAlpha, Transform panel)
    {
        const float duration = 0.24f;
        float elapsed = 0f;
        Color baseColor = overlay != null ? overlay.color : OverlayColor;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            if (overlay != null)
                overlay.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Lerp(0f, targetAlpha, p));
            if (panel != null)
            {
                float s = p < 0.72f ? Mathf.Lerp(0.84f, 1.04f, p / 0.72f) : Mathf.Lerp(1.04f, 1f, (p - 0.72f) / 0.28f);
                panel.localScale = new Vector3(s, s, 1f);
            }
            yield return null;
        }
        if (overlay != null) overlay.color = new Color(baseColor.r, baseColor.g, baseColor.b, targetAlpha);
        if (panel != null) panel.localScale = Vector3.one;
    }
}
