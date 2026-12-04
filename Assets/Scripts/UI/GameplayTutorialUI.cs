using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class GameplayTutorialUI : MonoBehaviour
{
    public enum ObstacleKind
    {
        Bridge,
        OneWayGate
    }

    public const string Level1SwipeDoneKey = "Tutorial_Level1SwipeDone";
    public const string BridgeIntroDoneKey = "Tutorial_BridgeIntroDone";
    public const string GateIntroDoneKey = "Tutorial_GateIntroDone";
    public static bool SuppressTutorialInTests;

    private static GameplayTutorialUI instance;

    private GameObject swipeHintRoot;
    private RectTransform swipeHandRect;
    private GameObject boostHintRoot;
    private RectTransform boostHandRect;
    private Coroutine hideBoostRoutine;
    private GameObject obstacleIntroRoot;
    private Coroutine showObstacleRoutine;

    public static bool IsObstacleIntroVisible => instance != null && instance.obstacleIntroRoot != null;

    public static void TryShowLevel1SwipeHint(GameplayUITheme theme)
    {
        if (SuppressTutorialInTests || !Application.isPlaying) return;
        if (PlayerPrefs.GetInt(Level1SwipeDoneKey, 0) != 0) return;

        EnsureInstance();
        if (instance == null || instance.swipeHintRoot != null) return;

        GameplayUITheme resolved = UIPopupChrome.ResolveTheme(theme);
        TMP_FontAsset displayFont = resolved != null ? (resolved.displayFont != null ? resolved.displayFont : resolved.uiFont) : null;

        GameObject root = new GameObject("Level1SwipeHint", typeof(RectTransform), typeof(CanvasGroup));
        root.layer = instance.gameObject.layer;
        root.transform.SetParent(instance.transform, false);
        RectTransform rrt = root.GetComponent<RectTransform>();
        rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.25f);
        rrt.pivot = new Vector2(0.5f, 0.5f);
        rrt.sizeDelta = new Vector2(680f, 160f);
        rrt.anchoredPosition = Vector2.zero;

        CanvasGroup cg = root.GetComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;

        GameObject bg = new GameObject("Pill", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        bg.layer = root.layer;
        bg.transform.SetParent(root.transform, false);
        RectTransform brt = bg.GetComponent<RectTransform>();
        brt.sizeDelta = new Vector2(600f, 76f);
        brt.anchoredPosition = new Vector2(0f, -40f);
        bg.GetComponent<UIRoundedRectGraphic>().color = new Color(0.16f, 0.10f, 0.28f, 0.86f);

        TextMeshProUGUI txt = UIPopupChrome.CreateText("HintText", bg.transform, LocalizationService.Get("tutorial.swipe"), 28, Color.white, displayFont, TextAlignmentOptions.Center, true);
        UIPopupChrome.Stretch(txt.rectTransform, 18f, 8f);

        // Simple arrow indicator pill
        GameObject hand = new GameObject("SwipeArrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(UITriangleGraphic));
        hand.layer = root.layer;
        hand.transform.SetParent(root.transform, false);
        RectTransform hrt = hand.GetComponent<RectTransform>();
        hrt.sizeDelta = new Vector2(54f, 44f);
        hrt.anchoredPosition = new Vector2(0f, 36f);
        hrt.localRotation = Quaternion.Euler(0f, 0f, -90f);
        hand.GetComponent<UITriangleGraphic>().color = new Color(1f, 0.84f, 0.18f, 1f);

        instance.swipeHintRoot = root;
        instance.swipeHandRect = hrt;
    }

    public static void NotifyFirstMove()
    {
        if (PlayerPrefs.GetInt(Level1SwipeDoneKey, 0) == 0)
        {
            PlayerPrefs.SetInt(Level1SwipeDoneKey, 1);
            PlayerPrefs.Save();
        }
        if (instance != null && instance.swipeHintRoot != null)
        {
            Destroy(instance.swipeHintRoot);
            instance.swipeHintRoot = null;
            instance.swipeHandRect = null;
        }
    }

    public static void ShowBoostUnlock(PlayerDataService.BoostKind kind, RectTransform targetButton, GameplayUITheme theme)
    {
        if (SuppressTutorialInTests || !Application.isPlaying) return;
        EnsureInstance();
        if (instance == null) return;

        if (instance.boostHintRoot != null)
        {
            Destroy(instance.boostHintRoot);
            instance.boostHintRoot = null;
        }
        if (instance.hideBoostRoutine != null)
        {
            instance.StopCoroutine(instance.hideBoostRoutine);
            instance.hideBoostRoutine = null;
        }

        GameplayUITheme resolved = UIPopupChrome.ResolveTheme(theme);
        TMP_FontAsset displayFont = resolved != null ? (resolved.displayFont != null ? resolved.displayFont : resolved.uiFont) : null;
        TMP_FontAsset uiFont = resolved != null ? resolved.uiFont : displayFont;

        GameObject root = new GameObject("BoostUnlockTutorial", typeof(RectTransform), typeof(CanvasGroup));
        root.layer = instance.gameObject.layer;
        root.transform.SetParent(instance.transform, false);
        RectTransform rrt = root.GetComponent<RectTransform>();
        UIPopupChrome.Stretch(rrt);
        CanvasGroup cg = root.GetComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;

        GameObject banner = new GameObject("UnlockCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        banner.layer = root.layer;
        banner.transform.SetParent(root.transform, false);
        RectTransform brt = banner.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.34f);
        brt.sizeDelta = new Vector2(720f, 196f);
        brt.anchoredPosition = Vector2.zero;
        Image bimg = banner.GetComponent<Image>();
        Sprite cardSprite = resolved != null ? (resolved.insideYellow != null ? resolved.insideYellow : resolved.panelYellow) : null;
        if (cardSprite != null)
        {
            bimg.sprite = cardSprite;
            bimg.type = Image.Type.Sliced;
            bimg.pixelsPerUnitMultiplier = 2f;
        }
        else bimg.color = new Color(1f, 0.94f, 0.72f, 0.96f);
        bimg.raycastTarget = false;

        UIPopupChrome.CreateIcon("Icon", banner.transform, BuyBoostPopupUI.GetBoostSprite(kind, resolved), new Vector2(110f, 110f), new Vector2(-245f, 0f));

        TextMeshProUGUI title = UIPopupChrome.CreateText("Title", banner.transform, LocalizationService.Get("boost.unlocked_title"), 30, UIPopupChrome.DarkBrown, displayFont, TextAlignmentOptions.Left);
        title.rectTransform.sizeDelta = new Vector2(460f, 44f);
        title.rectTransform.anchoredPosition = new Vector2(60f, 44f);

        TextMeshProUGUI name = UIPopupChrome.CreateText("BoostName", banner.transform, $"{BuyBoostPopupUI.GetBoostName(kind)}  ({LocalizationService.Get("boost.unlocked_gift")})", 26, new Color(0.14f, 0.56f, 0.22f, 1f), uiFont, TextAlignmentOptions.Left);
        name.rectTransform.sizeDelta = new Vector2(460f, 40f);
        name.rectTransform.anchoredPosition = new Vector2(60f, 0f);

        TextMeshProUGUI desc = UIPopupChrome.CreateText("Hint", banner.transform, BuyBoostPopupUI.GetBoostDescription(kind), 22, UIPopupChrome.DarkBrown, uiFont, TextAlignmentOptions.Left);
        desc.rectTransform.sizeDelta = new Vector2(460f, 52f);
        desc.rectTransform.anchoredPosition = new Vector2(60f, -44f);
        desc.fontStyle = FontStyles.Normal;
        desc.textWrappingMode = TextWrappingModes.Normal;

        if (targetButton != null)
        {
            GameObject ptr = new GameObject("PointingArrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(UITriangleGraphic));
            ptr.layer = root.layer;
            ptr.transform.SetParent(root.transform, false);
            RectTransform prt = ptr.GetComponent<RectTransform>();
            prt.anchorMin = targetButton.anchorMin;
            prt.anchorMax = targetButton.anchorMax;
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(54f, 44f);
            prt.anchoredPosition = targetButton.anchoredPosition + new Vector2(0f, 128f);
            ptr.GetComponent<UITriangleGraphic>().color = new Color(1f, 0.84f, 0.16f, 1f);
            instance.boostHandRect = prt;
        }

        instance.boostHintRoot = root;
        instance.hideBoostRoutine = instance.StartCoroutine(instance.AutoHideBoostTutorial(4.5f));
    }

    public static void DismissBoostUnlock()
    {
        if (instance == null || instance.boostHintRoot == null) return;
        Destroy(instance.boostHintRoot);
        instance.boostHintRoot = null;
        instance.boostHandRect = null;
    }

    public static bool ShouldShowObstacleIntro(LevelData data, out ObstacleKind kind)
    {
        if (data != null)
        {
            if (data.gates != null && data.gates.Length > 0 && PlayerPrefs.GetInt(GateIntroDoneKey, 0) == 0)
            {
                kind = ObstacleKind.OneWayGate;
                return true;
            }
            if (data.bridges != null && data.bridges.Length > 0 && PlayerPrefs.GetInt(BridgeIntroDoneKey, 0) == 0)
            {
                kind = ObstacleKind.Bridge;
                return true;
            }
        }
        kind = default;
        return false;
    }

    public static void TryShowObstacleIntro(LevelData data, GameplayUITheme theme)
    {
        if (SuppressTutorialInTests || !Application.isPlaying || data == null) return;
        if (!ShouldShowObstacleIntro(data, out ObstacleKind kind)) return;

        EnsureInstance();
        if (instance == null) return;

        DismissObstacleIntro();
        instance.showObstacleRoutine = instance.StartCoroutine(instance.ShowObstacleIntroWhenReady(kind, theme));
    }

    public static void DismissObstacleIntro()
    {
        if (instance == null) return;
        if (instance.showObstacleRoutine != null)
        {
            instance.StopCoroutine(instance.showObstacleRoutine);
            instance.showObstacleRoutine = null;
        }
        if (instance.obstacleIntroRoot != null)
        {
            Destroy(instance.obstacleIntroRoot);
            instance.obstacleIntroRoot = null;
        }
    }

    private IEnumerator ShowObstacleIntroWhenReady(ObstacleKind kind, GameplayUITheme theme)
    {
        while (SceneLoadingScreen.IsActive || LevelStartCardUI.IsVisible)
            yield return null;

        showObstacleRoutine = null;

        string key = kind == ObstacleKind.OneWayGate ? GateIntroDoneKey : BridgeIntroDoneKey;
        if (PlayerPrefs.GetInt(key, 0) != 0)
            yield break;

        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();

        GameplayUITheme resolved = UIPopupChrome.ResolveTheme(theme);
        TMP_FontAsset displayFont = resolved != null ? (resolved.displayFont != null ? resolved.displayFont : resolved.uiFont) : null;
        TMP_FontAsset uiFont = resolved != null ? resolved.uiFont : displayFont;

        GameObject root = new GameObject("ObstacleIntroPopup", typeof(RectTransform), typeof(CanvasGroup));
        root.layer = gameObject.layer;
        root.transform.SetParent(transform, false);
        root.transform.SetAsLastSibling();
        UIPopupChrome.Stretch(root.GetComponent<RectTransform>());
        obstacleIntroRoot = root;

        Image overlay = UIPopupChrome.CreateOverlay(root.transform, UIPopupChrome.OverlayColor);
        RectTransform panelRect = UIPopupChrome.CreatePanel(root.transform, resolved, new Vector2(820f, 740f), purple: true);
        UIPopupChrome.CreateHeader(panelRect, resolved, new Vector2(720f, 124f), new Vector2(0f, -18f), LocalizationService.Get("tutorial.new_obstacle_header"), yellow: true, out _);
        UIPopupChrome.CreateCloseButton(panelRect, resolved, new Vector2(346f, -54f), DismissObstacleIntro);

        GameObject card = new GameObject("ObstacleCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        card.layer = root.layer;
        card.transform.SetParent(panelRect, false);
        RectTransform crt = card.GetComponent<RectTransform>();
        crt.sizeDelta = new Vector2(720f, 420f);
        crt.anchoredPosition = new Vector2(0f, 10f);
        Image cardImg = card.GetComponent<Image>();
        Sprite cardSprite = resolved != null ? (resolved.commonInsideCard != null ? resolved.commonInsideCard : resolved.insidePurple) : null;
        if (cardSprite != null)
        {
            cardImg.sprite = cardSprite;
            cardImg.type = Image.Type.Sliced;
            cardImg.pixelsPerUnitMultiplier = 2f;
        }
        else
        {
            cardImg.color = new Color(0.95f, 0.90f, 1f, 1f);
        }

        BuildObstacleDiagram(card.transform, kind);

        string titleKey = kind == ObstacleKind.OneWayGate ? "tutorial.gate_title" : "tutorial.bridge_title";
        string bodyKey = kind == ObstacleKind.OneWayGate ? "tutorial.gate_body" : "tutorial.bridge_body";

        TextMeshProUGUI titleTxt = UIPopupChrome.CreateText("ObstacleTitle", card.transform, LocalizationService.Get(titleKey), 34, UIPopupChrome.DeepPlum, displayFont);
        titleTxt.rectTransform.sizeDelta = new Vector2(660f, 48f);
        titleTxt.rectTransform.anchoredPosition = new Vector2(0f, -24f);

        TextMeshProUGUI bodyTxt = UIPopupChrome.CreateText("ObstacleBody", card.transform, LocalizationService.Get(bodyKey), 26, UIPopupChrome.DeepPlum, uiFont);
        bodyTxt.rectTransform.sizeDelta = new Vector2(650f, 130f);
        bodyTxt.rectTransform.anchoredPosition = new Vector2(0f, -118f);
        bodyTxt.fontStyle = FontStyles.Normal;
        bodyTxt.textWrappingMode = TextWrappingModes.Normal;

        Button okBtn = UIPopupChrome.CreateSlicedButton("GotItButton", panelRect, resolved != null ? resolved.buttonGreen : null, new Vector2(360f, 96f), new Vector2(0f, -280f), LocalizationService.Get("tutorial.got_it"), 34, Color.white, displayFont, fallbackColor: new Color(0.18f, 0.78f, 0.34f, 1f));
        okBtn.onClick.AddListener(DismissObstacleIntro);

        AudioManager.PlaySfx(SfxId.PopupOpen);
        UIPopupChrome.FitToParentViewport(root.GetComponent<RectTransform>(), panelRect);
        UIPopupChrome.PlayIntroScale(this, overlay, UIPopupChrome.OverlayColor.a, panelRect);
    }

    private static void BuildObstacleDiagram(Transform parent, ObstacleKind kind)
    {
        GameObject container = new GameObject("Diagram", typeof(RectTransform));
        container.layer = parent.gameObject.layer;
        container.transform.SetParent(parent, false);
        RectTransform rt = container.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(360f, 150f);
        rt.anchoredPosition = new Vector2(0f, 96f);

        if (kind == ObstacleKind.Bridge)
        {
            CreateDiagramRect(container.transform, "LowerTrack", new Vector2(46f, 146f), Vector2.zero, new Color(0.84f, 0.76f, 0.62f, 1f));
            CreateDiagramRect(container.transform, "LowerRailShadow", new Vector2(36f, 146f), Vector2.zero, new Color(0.32f, 0.25f, 0.22f, 0.35f));
            CreateDiagramRect(container.transform, "BridgeDeck", new Vector2(220f, 52f), Vector2.zero, new Color(0.82f, 0.52f, 0.20f, 1f));
            CreateDiagramRect(container.transform, "BridgeTopPlank", new Vector2(210f, 36f), Vector2.zero, new Color(0.95f, 0.74f, 0.32f, 1f));
            CreateDiagramArrow(container.transform, "BridgeArrowRight", new Vector2(30f, 26f), new Vector2(68f, 0f), 0f, Color.white);
            CreateDiagramArrow(container.transform, "BridgeArrowUp", new Vector2(24f, 22f), new Vector2(0f, 54f), 90f, new Color(1f, 0.84f, 0.16f, 1f));
        }
        else
        {
            CreateDiagramRect(container.transform, "GateTrack", new Vector2(260f, 44f), Vector2.zero, new Color(0.86f, 0.78f, 0.64f, 1f));
            CreateDiagramRect(container.transform, "GatePostTop", new Vector2(26f, 32f), new Vector2(0f, 34f), new Color(0.45f, 0.24f, 0.14f, 1f));
            CreateDiagramRect(container.transform, "GatePostBottom", new Vector2(26f, 32f), new Vector2(0f, -34f), new Color(0.45f, 0.24f, 0.14f, 1f));
            CreateDiagramRect(container.transform, "GateArch", new Vector2(46f, 108f), Vector2.zero, new Color(0.68f, 0.36f, 0.16f, 0.92f));
            CreateDiagramRect(container.transform, "BlockedSideBar", new Vector2(12f, 56f), new Vector2(-58f, 0f), new Color(0.92f, 0.22f, 0.24f, 1f));
            CreateDiagramArrow(container.transform, "PassArrow", new Vector2(38f, 32f), new Vector2(62f, 0f), 0f, new Color(0.18f, 0.84f, 0.36f, 1f));
        }
    }

    private static void CreateDiagramRect(Transform parent, string name, Vector2 size, Vector2 pos, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        UIRoundedRectGraphic graphic = go.GetComponent<UIRoundedRectGraphic>();
        graphic.color = color;
        graphic.raycastTarget = false;
    }

    private static void CreateDiagramArrow(Transform parent, string name, Vector2 size, Vector2 pos, float rotationZ, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UITriangleGraphic));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        rt.localRotation = Quaternion.Euler(0f, 0f, rotationZ);
        UITriangleGraphic tri = go.GetComponent<UITriangleGraphic>();
        tri.color = color;
        tri.raycastTarget = false;
    }

    private IEnumerator AutoHideBoostTutorial(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        DismissBoostUnlock();
        hideBoostRoutine = null;
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (swipeHandRect != null)
        {
            swipeHandRect.anchoredPosition = new Vector2(Mathf.Sin(t * 4f) * 70f, 36f);
        }
        if (boostHandRect != null)
        {
            float baseY = 238f;
            boostHandRect.anchoredPosition = new Vector2(boostHandRect.anchoredPosition.x, baseY + Mathf.Sin(t * 6f) * 14f);
        }
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;
        Transform parent = GameUI.Instance != null ? GameUI.Instance.UiRoot : null;
        if (parent == null)
        {
            Canvas canvas = UIPopupChrome.FindActiveCanvas();
            if (canvas != null) parent = canvas.transform;
        }
        if (parent == null) return;

        GameObject go = new GameObject("GameplayTutorial", typeof(RectTransform), typeof(GameplayTutorialUI));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        UIPopupChrome.Stretch(go.GetComponent<RectTransform>());
        instance = go.GetComponent<GameplayTutorialUI>();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}

