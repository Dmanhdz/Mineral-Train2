using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Events;

public static class CommonUIFactory
{
    public static GameObject CreatePanel(string name, Transform parent, Sprite bg, Vector2 size, Vector2 anchoredPos)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPos;

        Image img = go.GetComponent<Image>();
        img.type = Image.Type.Sliced;
        img.sprite = bg;
        img.color = Color.white;
        img.raycastTarget = true; // Panels block raycasts

        return go;
    }

    public static GameObject CreateHeader(string name, Transform parent, Sprite bg, Vector2 size, Vector2 anchoredPos, string textStr, Color textColor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPos;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);

        Image img = go.GetComponent<Image>();
        img.type = Image.Type.Sliced;
        img.sprite = bg;
        img.color = Color.white;
        img.raycastTarget = false;

        TextMeshProUGUI text = CreateText("Title", go.transform, textStr, 48, textColor, TextAlignmentOptions.Center, true);
        text.rectTransform.offsetMin = new Vector2(10, 10);
        text.rectTransform.offsetMax = new Vector2(-10, -10);

        return go;
    }

    public static TextMeshProUGUI CreateText(string name, Transform parent, string textStr, int fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool shadow = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.font = null /* will be set by caller */;
        text.text = textStr;
        text.fontSize = fontSize * 2;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = FontStyles.Bold;
        text.enableAutoSizing = true;
        text.fontSizeMin = fontSize / 2;
        text.fontSizeMax = fontSize * 2;
        text.raycastTarget = false;

        if (shadow)
        {
            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.5f);
            sh.effectDistance = new Vector2(2, -2);
        }

        return text;
    }

    public static Button CreateButton(string name, Transform parent, Sprite normalSprite, Sprite disabledSprite, Vector2 size, Vector2 anchoredPos, string labelText, int fontSize, Color textColor, bool preserveAspect = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPos;

        Image img = go.GetComponent<Image>();
        img.sprite = normalSprite;
        img.type = preserveAspect ? Image.Type.Simple : Image.Type.Sliced;
        img.preserveAspect = preserveAspect;
        img.color = Color.white;
        img.raycastTarget = true;

        Button btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.SpriteSwap;
        SpriteState state = new SpriteState();
        state.highlightedSprite = normalSprite;
        state.pressedSprite = normalSprite; 
        state.disabledSprite = disabledSprite != null ? disabledSprite : normalSprite;
        state.selectedSprite = normalSprite;
        btn.spriteState = state;
        
        ButtonVisualizer visualizer = go.AddComponent<ButtonVisualizer>();
        visualizer.btn = btn;
        visualizer.img = img;
        visualizer.normalColor = Color.white;
        visualizer.pressedColor = new Color(0.85f, 0.85f, 0.85f);
        visualizer.normalSprite = normalSprite;
        visualizer.disabledSprite = disabledSprite;
        
        if (!string.IsNullOrEmpty(labelText))
        {
            TextMeshProUGUI text = CreateText("Label", go.transform, labelText, fontSize, textColor, TextAlignmentOptions.Center, true);
            text.rectTransform.offsetMin = new Vector2(20, 20);
            text.rectTransform.offsetMax = new Vector2(-20, -20);
            visualizer.label = text;
            visualizer.normalTextColor = textColor;
            visualizer.disabledTextColor = new Color(1f, 1f, 1f, 0.8f);
        }

        return btn;
    }
}
