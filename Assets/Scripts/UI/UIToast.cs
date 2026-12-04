using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UIToast : MonoBehaviour
{
    private static UIToast activeToast;

    private CanvasGroup canvasGroup;
    private RectTransform cardRect;

    public static void Show(string message, GameplayUITheme theme = null, float duration = 1.6f)
    {
        if (string.IsNullOrEmpty(message)) return;
        Canvas canvas = UIPopupChrome.FindActiveCanvas();
        if (canvas == null) return;

        if (activeToast != null)
        {
            if (Application.isPlaying) Destroy(activeToast.gameObject);
            else DestroyImmediate(activeToast.gameObject);
            activeToast = null;
        }

        GameplayUITheme resolved = UIPopupChrome.ResolveTheme(theme);
        GameObject root = new GameObject("UIToast", typeof(RectTransform), typeof(CanvasGroup), typeof(UIToast));
        root.layer = canvas.gameObject.layer;
        root.transform.SetParent(canvas.transform, false);
        root.transform.SetAsLastSibling();

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.80f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(720f, 92f);
        rt.anchoredPosition = Vector2.zero;

        GameObject bgObj = new GameObject("Pill", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic), typeof(Shadow));
        bgObj.layer = root.layer;
        bgObj.transform.SetParent(root.transform, false);
        UIPopupChrome.Stretch(bgObj.GetComponent<RectTransform>());
        UIRoundedRectGraphic pill = bgObj.GetComponent<UIRoundedRectGraphic>();
        pill.color = new Color(0.18f, 0.11f, 0.28f, 0.94f);
        pill.raycastTarget = false;
        Shadow shadow = bgObj.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -5f);

        TMP_FontAsset font = resolved != null ? resolved.uiFont : null;
        TextMeshProUGUI txt = UIPopupChrome.CreateText("Message", root.transform, message, 30, Color.white, font);
        UIPopupChrome.Stretch(txt.rectTransform, 32f, 12f);

        activeToast = root.GetComponent<UIToast>();
        activeToast.canvasGroup = root.GetComponent<CanvasGroup>();
        activeToast.canvasGroup.blocksRaycasts = false;
        activeToast.canvasGroup.interactable = false;
        activeToast.cardRect = rt;

        if (Application.isPlaying)
            activeToast.StartCoroutine(activeToast.RunToast(duration));
    }

    private IEnumerator RunToast(float holdDuration)
    {
        float t = 0f;
        while (t < 0.16f)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / 0.16f);
            canvasGroup.alpha = p;
            cardRect.localScale = Vector3.one * Mathf.Lerp(0.90f, 1f, p);
            yield return null;
        }
        canvasGroup.alpha = 1f;
        cardRect.localScale = Vector3.one;

        float elapsed = 0f;
        while (elapsed < holdDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        t = 0f;
        while (t < 0.22f)
        {
            t += Time.unscaledDeltaTime;
            canvasGroup.alpha = 1f - Mathf.Clamp01(t / 0.22f);
            yield return null;
        }

        if (activeToast == this) activeToast = null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (activeToast == this) activeToast = null;
    }
}

