using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class LevelStartCardUI : MonoBehaviour
{
    public static bool IsVisible { get; private set; }
    private static LevelStartCardUI instance;

    private CanvasGroup canvasGroup;
    private RectTransform cardRect;
    private Coroutine animCoroutine;
    private float showTime;

    public static void Show(LevelData data, int levelId)
    {
        if (data == null || GameUI.Instance == null || GameUI.Instance.theme == null)
        {
            Debug.LogWarning("LevelStartCardUI: Missing data, GameUI.Instance, or theme. Aborting Show.");
            return;
        }

        var canvas = GameUI.Instance.GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogWarning("LevelStartCardUI: GameUI has no Canvas. Aborting Show.");
            return;
        }

        Hide();

        GameObject go = new GameObject("LevelStartCard", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsLastSibling();

        instance = go.AddComponent<LevelStartCardUI>();
        instance.Setup(data, levelId);
        IsVisible = true;
    }

    public static void Hide()
    {
        var current = instance;
        if (current != null)
        {
            instance = null;
            IsVisible = false;

            if (current.canvasGroup != null)
            {
                current.canvasGroup.blocksRaycasts = false;
            }
            
            current.gameObject.SetActive(false);
            
            if (current.animCoroutine != null)
            {
                current.StopCoroutine(current.animCoroutine);
                current.animCoroutine = null;
            }
            
            if (Application.isPlaying) Destroy(current.gameObject);
            else DestroyImmediate(current.gameObject);
        }
    }

    private void Setup(LevelData data, int levelId)
    {
        var theme = GameUI.Instance.theme;

        RectTransform rootRt = GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.sizeDelta = Vector2.zero;

        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;

        GameObject overlayGo = new GameObject("Overlay");
        overlayGo.transform.SetParent(rootRt, false);
        Image overlayImg = overlayGo.AddComponent<Image>();
        overlayImg.color = new Color(0.1f, 0f, 0.15f, 0.3f);
        overlayImg.raycastTarget = true;
        RectTransform overlayRt = overlayImg.rectTransform;
        overlayRt.anchorMin = Vector2.zero;
        overlayRt.anchorMax = Vector2.one;
        overlayRt.sizeDelta = Vector2.zero;

        var btn = overlayGo.AddComponent<Button>();
        btn.onClick.AddListener(OnTap);

        GameObject safeGo = new GameObject("SafeAreaContent");
        safeGo.transform.SetParent(rootRt, false);
        safeGo.AddComponent<MobileSafeArea>();
        RectTransform safeRt = safeGo.GetComponent<RectTransform>();
        safeRt.anchorMin = Vector2.zero;
        safeRt.anchorMax = Vector2.one;
        safeRt.sizeDelta = Vector2.zero;

        GameObject cardGo = new GameObject("Card");
        cardGo.transform.SetParent(safeRt, false);
        Image cardImg = cardGo.AddComponent<Image>();
        cardImg.sprite = theme.panelYellow;
        cardImg.type = Image.Type.Sliced;
        cardImg.raycastTarget = false;
        cardRect = cardImg.rectTransform;
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        bool hasReversibleGate = false;
        bool hasGate = false;
        if (data.gates != null)
        {
            for (int i = 0; i < data.gates.Length; i++)
            {
                if (data.gates[i] == null) continue;
                if (data.gates[i].isReversible) hasReversibleGate = true;
                else hasGate = true;
            }
        }
        bool hasTunnel = data.teleports != null && data.teleports.Length > 0;
        bool hasBridge = data.bridges != null && data.bridges.Length > 0;
        bool hasHint = hasReversibleGate || hasTunnel || hasGate || hasBridge;
        cardRect.sizeDelta = new Vector2(720f, hasHint ? 520f : 420f);
        cardRect.anchoredPosition = Vector2.zero;

        GameObject headerGo = new GameObject("Header", typeof(RectTransform));
        headerGo.transform.SetParent(cardRect, false);
        RectTransform headerRt = headerGo.GetComponent<RectTransform>();
        headerRt.anchorMin = new Vector2(0.5f, 1f);
        headerRt.anchorMax = new Vector2(0.5f, 1f);
        headerRt.pivot = new Vector2(0.5f, 1f);
        headerRt.sizeDelta = new Vector2(650f, 115f);
        headerRt.anchoredPosition = new Vector2(0f, -20f);

        GameObject lvlGo = new GameObject("LevelText");
        lvlGo.transform.SetParent(headerRt, false);
        TextMeshProUGUI lvlTxt = lvlGo.AddComponent<TextMeshProUGUI>();
        lvlTxt.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        lvlTxt.fontStyle = FontStyles.Bold;
        lvlTxt.color = new Color(1f, 0.98f, 0.9f);
        lvlTxt.text = $"LEVEL {levelId}";
        lvlTxt.alignment = TextAlignmentOptions.Center;
        lvlTxt.raycastTarget = false;
        lvlTxt.textWrappingMode = TextWrappingModes.NoWrap;
        lvlTxt.enableAutoSizing = true;
        lvlTxt.fontSizeMin = 20f;
        lvlTxt.fontSizeMax = 60f;
        RectTransform lvlRt = lvlTxt.rectTransform;
        lvlRt.anchorMin = Vector2.zero;
        lvlRt.anchorMax = Vector2.one;
        lvlRt.sizeDelta = Vector2.zero;

        GameObject objGo = new GameObject("ObjectiveText");
        objGo.transform.SetParent(cardRect, false);
        TextMeshProUGUI objTxt = objGo.AddComponent<TextMeshProUGUI>();
        objTxt.font = theme.uiFont;
        objTxt.fontStyle = FontStyles.Bold;
        objTxt.color = new Color(0.3f, 0.1f, 0.3f);
        objTxt.text = "DELIVER ALL MINERALS";
        objTxt.alignment = TextAlignmentOptions.Center;
        objTxt.raycastTarget = false;
        objTxt.textWrappingMode = TextWrappingModes.NoWrap;
        objTxt.enableAutoSizing = true;
        objTxt.fontSizeMin = 20f;
        objTxt.fontSizeMax = 40f;
        RectTransform objRt = objTxt.rectTransform;
        objRt.anchorMin = new Vector2(0.5f, 1f);
        objRt.anchorMax = new Vector2(0.5f, 1f);
        objRt.pivot = new Vector2(0.5f, 1f);
        objRt.sizeDelta = new Vector2(600f, 60f);
        objRt.anchoredPosition = new Vector2(0f, -160f);

        int boatCount = 0;
        int cargoCount = 0;
        if (data.boatQueues != null)
        {
            foreach (var q in data.boatQueues)
            {
                if (q != null && q.boatSequence != null)
                {
                    boatCount += q.boatSequence.Count;
                    cargoCount += q.boatSequence.Count * GameConstants.BoatCapacity;
                }
            }
        }

        GameObject progGo = new GameObject("ProgressHint");
        progGo.transform.SetParent(cardRect, false);
        TextMeshProUGUI progTxt = progGo.AddComponent<TextMeshProUGUI>();
        progTxt.font = theme.uiFont;
        progTxt.color = new Color(0.4f, 0.2f, 0.4f);
        progTxt.text = $"{cargoCount} CARGO \u2022 {boatCount} BOATS";
        progTxt.alignment = TextAlignmentOptions.Center;
        progTxt.raycastTarget = false;
        progTxt.textWrappingMode = TextWrappingModes.NoWrap;
        progTxt.enableAutoSizing = true;
        progTxt.fontSizeMin = 20f;
        progTxt.fontSizeMax = 36f;
        RectTransform progRt = progTxt.rectTransform;
        progRt.anchorMin = new Vector2(0.5f, 1f);
        progRt.anchorMax = new Vector2(0.5f, 1f);
        progRt.pivot = new Vector2(0.5f, 1f);
        progRt.sizeDelta = new Vector2(600f, 60f);
        progRt.anchoredPosition = new Vector2(0f, -220f);

        if (hasHint)
        {
            GameObject mechGo = new GameObject("MechanicHint");
            mechGo.transform.SetParent(cardRect, false);
            TextMeshProUGUI mechTxt = mechGo.AddComponent<TextMeshProUGUI>();
            mechTxt.font = theme.uiFont;
            mechTxt.color = new Color(0.8f, 0.2f, 0.2f);
            string hintKey = hasReversibleGate
                ? "levelstart.hint_reversible_gate"
                : (hasTunnel ? "levelstart.hint_tunnel" : (hasGate ? "levelstart.hint_gate" : "levelstart.hint_bridge"));
            mechTxt.text = LocalizationService.Get(hintKey);
            mechTxt.alignment = TextAlignmentOptions.Center;
            mechTxt.raycastTarget = false;
            mechTxt.textWrappingMode = TextWrappingModes.NoWrap;
            mechTxt.enableAutoSizing = true;
            mechTxt.fontSizeMin = 16f;
            mechTxt.fontSizeMax = 32f;
            RectTransform mechRt = mechTxt.rectTransform;
            mechRt.anchorMin = new Vector2(0.5f, 1f);
            mechRt.anchorMax = new Vector2(0.5f, 1f);
            mechRt.pivot = new Vector2(0.5f, 1f);
            mechRt.sizeDelta = new Vector2(600f, 60f);
            mechRt.anchoredPosition = new Vector2(0f, -280f);
        }

        GameObject tapGo = new GameObject("TapText");
        tapGo.transform.SetParent(cardRect, false);
        TextMeshProUGUI tapTxt = tapGo.AddComponent<TextMeshProUGUI>();
        tapTxt.font = theme.uiFont;
        tapTxt.fontStyle = FontStyles.Bold;
        tapTxt.color = new Color(0.3f, 0.2f, 0.1f, 0.7f);
        tapTxt.text = "TAP TO START";
        tapTxt.alignment = TextAlignmentOptions.Center;
        tapTxt.raycastTarget = false;
        tapTxt.fontSize = 28f;
        RectTransform tapRt = tapTxt.rectTransform;
        tapRt.anchorMin = new Vector2(0.5f, 0f);
        tapRt.anchorMax = new Vector2(0.5f, 0f);
        tapRt.pivot = new Vector2(0.5f, 0f);
        tapRt.sizeDelta = new Vector2(600f, 60f);
        tapRt.anchoredPosition = new Vector2(0f, 20f);

        showTime = Time.unscaledTime;
        isWaitingForTap = true;
        animCoroutine = StartCoroutine(AnimRoutine());
    }

    private bool isWaitingForTap;

    private IEnumerator AnimRoutine()
    {
        while (SceneLoadingScreen.IsActive)
            yield return null;
        showTime = Time.unscaledTime;
        isWaitingForTap = true;

        float durIn = 0.22f;
        float elapsed = 0f;
        while (elapsed < durIn)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / durIn);
            canvasGroup.alpha = t;

            float scale = 1f;
            if (t < 0.7f) scale = Mathf.Lerp(0.86f, 1.05f, t / 0.7f);
            else scale = Mathf.Lerp(1.05f, 1f, (t - 0.7f) / 0.3f);

            cardRect.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }
        canvasGroup.alpha = 1f;
        cardRect.localScale = Vector3.one;
    }

    private IEnumerator FadeOutRoutine()
    {
        float durOut = 0.20f;
        float elapsed = 0f;
        while (elapsed < durOut)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / durOut);
            canvasGroup.alpha = 1f - t;
            float scale = Mathf.Lerp(1f, 0.96f, t);
            cardRect.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }
        Hide();
    }

    private void OnTap()
    {
        if (isWaitingForTap && Time.unscaledTime - showTime >= 0.15f)
        {
            isWaitingForTap = false;
            IsVisible = false;
            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
            if (animCoroutine != null) StopCoroutine(animCoroutine);
            animCoroutine = StartCoroutine(FadeOutRoutine());
        }
    }

    private void OnDestroy()
    {
        if (animCoroutine != null)
        {
            StopCoroutine(animCoroutine);
            animCoroutine = null;
        }
        if (instance == this)
        {
            IsVisible = false;
            instance = null;
        }
    }
}



