using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class GameplayTutorialUI : MonoBehaviour
{
    public enum ObstacleKind
    {
        Bridge,
        OneWayGate,
        Tunnel,
        ReversibleGate
    }

    public const string Level1SwipeDoneKey = "Tutorial_Level1SwipeDone";
    public const string BridgeIntroDoneKey = "Tutorial_BridgeIntroDone";
    public const string GateIntroDoneKey = "Tutorial_GateIntroDone";
    public const string TunnelIntroDoneKey = "Tutorial_TunnelIntroDone";
    public const string ReversibleGateIntroDoneKey = "Tutorial_ReversibleGateIntroDone";
    public static bool SuppressTutorialInTests;

    private static GameplayTutorialUI instance;

    private GameObject swipeHintRoot;
    private RectTransform swipeHandRect;
    private GameObject boostHintRoot;
    private RectTransform boostHandRect;
    private Coroutine hideBoostRoutine;
    private GameObject obstacleIntroRoot;
    private Coroutine showObstacleRoutine;
    private GameObject previewStageRoot;
    private RenderTexture previewRenderTex;
    private Transform previewSpinTarget;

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
            bool hasReversibleGate = false;
            bool hasStandardGate = false;
            if (data.gates != null)
            {
                for (int i = 0; i < data.gates.Length; i++)
                {
                    if (data.gates[i] == null) continue;
                    if (data.gates[i].isReversible) hasReversibleGate = true;
                    else hasStandardGate = true;
                }
            }

            if (PlayerDataService.IsDemoMode)
            {
                if (hasStandardGate)
                {
                    kind = ObstacleKind.OneWayGate;
                    return true;
                }
                if (hasReversibleGate)
                {
                    kind = ObstacleKind.ReversibleGate;
                    return true;
                }
                if (data.teleports != null && data.teleports.Length > 0)
                {
                    kind = ObstacleKind.Tunnel;
                    return true;
                }
                if (data.bridges != null && data.bridges.Length > 0)
                {
                    kind = ObstacleKind.Bridge;
                    return true;
                }
            }
            else
            {
                if (hasReversibleGate && PlayerPrefs.GetInt(ReversibleGateIntroDoneKey, 0) == 0)
                {
                    kind = ObstacleKind.ReversibleGate;
                    return true;
                }
                if (data.teleports != null && data.teleports.Length > 0 && PlayerPrefs.GetInt(TunnelIntroDoneKey, 0) == 0)
                {
                    kind = ObstacleKind.Tunnel;
                    return true;
                }
                if (hasStandardGate && PlayerPrefs.GetInt(GateIntroDoneKey, 0) == 0)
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
        instance.CleanupObstaclePreview();
    }

    private IEnumerator ShowObstacleIntroWhenReady(ObstacleKind kind, GameplayUITheme theme)
    {
        while (SceneLoadingScreen.IsActive || LevelStartCardUI.IsVisible)
            yield return null;

        showObstacleRoutine = null;

        if (!PlayerDataService.IsDemoMode)
        {
            string key = kind switch
            {
                ObstacleKind.ReversibleGate => ReversibleGateIntroDoneKey,
                ObstacleKind.Tunnel => TunnelIntroDoneKey,
                ObstacleKind.OneWayGate => GateIntroDoneKey,
                _ => BridgeIntroDoneKey
            };
            if (PlayerPrefs.GetInt(key, 0) != 0)
                yield break;

            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }

        GameplayUITheme resolved = UIPopupChrome.ResolveTheme(theme);
        TMP_FontAsset displayFont = resolved != null ? (resolved.displayFont != null ? resolved.displayFont : resolved.uiFont) : null;
        TMP_FontAsset uiFont = resolved != null ? resolved.uiFont : displayFont;

        GameObject root = new GameObject("ObstacleIntroPopup", typeof(RectTransform), typeof(CanvasGroup));
        root.layer = gameObject.layer;
        root.transform.SetParent(transform, false);
        root.transform.SetAsLastSibling();
        UIPopupChrome.Stretch(root.GetComponent<RectTransform>());
        obstacleIntroRoot = root;

        Image overlay = UIPopupChrome.CreateOverlay(root.transform, new Color(0.06f, 0.04f, 0.14f, 0.72f));
        Button overlayBtn = overlay.gameObject.AddComponent<Button>();
        overlayBtn.transition = Selectable.Transition.None;
        overlayBtn.onClick.AddListener(DismissObstacleIntro);

        RectTransform panelRt = UIPopupChrome.CreatePanel(root.transform, resolved, new Vector2(720f, 890f), purple: true);

        UIPopupChrome.CreateHeader(
            panelRt,
            resolved,
            new Vector2(540f, 118f),
            new Vector2(0f, 10f),
            LocalizationService.Get("tutorial.new_obstacle_header"),
            yellow: true,
            out _);

        UIPopupChrome.CreateCloseButton(panelRt, resolved, new Vector2(316f, -34f), DismissObstacleIntro);

        CreateDiagramRect(panelRt, "PreviewOuterFrame", new Vector2(578f, 388f), new Vector2(0f, 145f), new Color(1f, 0.965f, 0.875f, 1f));

        GameObject maskGo = new GameObject("PreviewRoundedMask", typeof(RectTransform), typeof(CanvasRenderer), typeof(UIRoundedRectGraphic), typeof(Mask));
        maskGo.layer = root.layer;
        maskGo.transform.SetParent(panelRt, false);
        RectTransform maskRt = maskGo.GetComponent<RectTransform>();
        maskRt.sizeDelta = new Vector2(560f, 370f);
        maskRt.anchoredPosition = new Vector2(0f, 145f);
        UIRoundedRectGraphic maskGraphic = maskGo.GetComponent<UIRoundedRectGraphic>();
        maskGraphic.color = new Color(0.84f, 0.94f, 1.00f, 1f);
        maskGraphic.raycastTarget = false;
        Mask previewMask = maskGo.GetComponent<Mask>();
        previewMask.showMaskGraphic = true;

        if (!TryBuild3DObstaclePreview(maskGo.transform, kind))
            BuildObstacleDiagram(maskGo.transform, kind);

        string titleKey = kind switch
        {
            ObstacleKind.ReversibleGate => "tutorial.reversible_gate_title",
            ObstacleKind.Tunnel => "tutorial.tunnel_title",
            ObstacleKind.OneWayGate => "tutorial.gate_title",
            _ => "tutorial.bridge_title"
        };
        string bodyKey = kind switch
        {
            ObstacleKind.ReversibleGate => "tutorial.reversible_gate_body",
            ObstacleKind.Tunnel => "tutorial.tunnel_body",
            ObstacleKind.OneWayGate => "tutorial.gate_body",
            _ => "tutorial.bridge_body"
        };

        GameObject namePillGo = new GameObject("ObstacleNamePill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        namePillGo.layer = root.layer;
        namePillGo.transform.SetParent(panelRt, false);
        RectTransform pillRt = namePillGo.GetComponent<RectTransform>();
        pillRt.sizeDelta = new Vector2(430f, 72f);
        pillRt.anchoredPosition = new Vector2(0f, -82f);
        Image pillImg = namePillGo.GetComponent<Image>();
        Sprite pillSprite = resolved != null ? resolved.buttonGreen : null;
        if (pillSprite != null)
        {
            pillImg.sprite = pillSprite;
            pillImg.type = Image.Type.Sliced;
            pillImg.pixelsPerUnitMultiplier = 1.4f;
            pillImg.color = Color.white;
        }
        else
        {
            pillImg.color = new Color(0.14f, 0.70f, 0.29f, 1f);
        }
        pillImg.raycastTarget = false;

        TextMeshProUGUI titleTxt = UIPopupChrome.CreateText("ObstacleTitle", namePillGo.transform, LocalizationService.Get(titleKey), 36, Color.white, displayFont, TextAlignmentOptions.Center, true);
        UIPopupChrome.Stretch(titleTxt.rectTransform, 22f, 8f);

        GameObject descCardGo = new GameObject("DescCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        descCardGo.layer = root.layer;
        descCardGo.transform.SetParent(panelRt, false);
        RectTransform descRt = descCardGo.GetComponent<RectTransform>();
        descRt.sizeDelta = new Vector2(610f, 146f);
        descRt.anchoredPosition = new Vector2(0f, -214f);
        Image descImg = descCardGo.GetComponent<Image>();
        Sprite descSprite = resolved != null ? resolved.commonInsideCard : null;
        if (descSprite != null)
        {
            descImg.sprite = descSprite;
            descImg.type = Image.Type.Sliced;
            descImg.pixelsPerUnitMultiplier = 1.6f;
            descImg.color = Color.white;
        }
        else
        {
            descImg.color = new Color(0.985f, 0.970f, 1.000f, 1f);
        }
        descImg.raycastTarget = false;

        TextMeshProUGUI bodyTxt = UIPopupChrome.CreateText("ObstacleBody", descCardGo.transform, LocalizationService.Get(bodyKey), 27, UIPopupChrome.DeepPlum, uiFont, TextAlignmentOptions.Center, false);
        UIPopupChrome.Stretch(bodyTxt.rectTransform, 28f, 14f);
        bodyTxt.fontStyle = FontStyles.Bold;
        bodyTxt.textWrappingMode = TextWrappingModes.Normal;

        Button okBtn = UIPopupChrome.CreateSlicedButton(
            "GotItButton",
            panelRt,
            resolved != null ? resolved.buttonGreen : null,
            new Vector2(380f, 96f),
            new Vector2(0f, -358f),
            LocalizationService.Get("tutorial.got_it"),
            36,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.24f, 0.78f, 0.20f, 1f));
        okBtn.onClick.AddListener(DismissObstacleIntro);

        AudioManager.PlaySfx(SfxId.PopupOpen);
        UIPopupChrome.FitToParentViewport(root.GetComponent<RectTransform>(), panelRt);
        UIPopupChrome.PlayIntroScale(this, overlay, 0.72f, panelRt);
    }

    private bool TryBuild3DObstaclePreview(Transform uiParent, ObstacleKind kind)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            return false;

        CleanupObstaclePreview();

        previewRenderTex = new RenderTexture(640, 424, 16, RenderTextureFormat.ARGB32);
        previewRenderTex.Create();

        previewStageRoot = new GameObject("Obstacle3DPreviewStage");
        previewStageRoot.transform.position = new Vector3(0f, -400f, 0f);

        Vector3 camOffset;
        Vector3 lookOffset;
        switch (kind)
        {
            case ObstacleKind.Bridge:
                camOffset = new Vector3(2.30f, 2.15f, 2.65f);
                lookOffset = new Vector3(0f, 0.32f, 0f);
                break;
            case ObstacleKind.Tunnel:
                camOffset = new Vector3(1.40f, 1.45f, 1.75f);
                lookOffset = new Vector3(0f, 0.24f, 0f);
                break;
            case ObstacleKind.ReversibleGate:
                camOffset = new Vector3(1.55f, 1.65f, 1.95f);
                lookOffset = new Vector3(0f, 0.44f, 0f);
                break;
            default:
                camOffset = new Vector3(1.35f, 1.45f, 1.60f);
                lookOffset = new Vector3(0f, 0.16f, 0f);
                break;
        }

        GameObject camGo = new GameObject("PreviewCamera", typeof(Camera));
        camGo.transform.SetParent(previewStageRoot.transform, false);
        camGo.transform.localPosition = camOffset;
        camGo.transform.LookAt(previewStageRoot.transform.position + lookOffset);
        Camera cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.84f, 0.94f, 1.00f, 1f);
        cam.fieldOfView = 34f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 20f;
        cam.targetTexture = previewRenderTex;

        GameObject keyLightGo = new GameObject("PreviewKeyLight", typeof(Light));
        keyLightGo.transform.SetParent(previewStageRoot.transform, false);
        keyLightGo.transform.localRotation = Quaternion.Euler(52f, -35f, 0f);
        Light keyLight = keyLightGo.GetComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.intensity = 1.30f;

        GameObject fillLightGo = new GameObject("PreviewFillLight", typeof(Light));
        fillLightGo.transform.SetParent(previewStageRoot.transform, false);
        fillLightGo.transform.localRotation = Quaternion.Euler(22f, 145f, 0f);
        Light fillLight = fillLightGo.GetComponent<Light>();
        fillLight.type = LightType.Directional;
        fillLight.intensity = 0.55f;
        fillLight.color = new Color(0.82f, 0.92f, 1.00f, 1f);

        GameObject modelHolder = new GameObject("PreviewModel");
        modelHolder.transform.SetParent(previewStageRoot.transform, false);
        previewSpinTarget = modelHolder.transform;

        // Mini diorama plinth (grass base + sand road)
        Material grassMat = TrackStructurePalette.GetMaterial(new Color(0.45f, 0.78f, 0.22f, 1f), 0f, 0.20f);
        Material sandMat = TrackStructurePalette.GetMaterial(TrackStructurePalette.RoadSand, 0f, 0.15f);

        GameObject grassGo = new GameObject("DioramaGrass", typeof(MeshFilter), typeof(MeshRenderer));
        grassGo.transform.SetParent(modelHolder.transform, false);
        grassGo.transform.localPosition = new Vector3(0f, -0.065f, 0f);
        grassGo.GetComponent<MeshFilter>().sharedMesh = TrackStructureMeshLibrary.GetCylinderDiscMesh(kind == ObstacleKind.Bridge ? 1.35f : 0.95f, 0.12f, 28);
        grassGo.GetComponent<MeshRenderer>().sharedMaterial = grassMat;

        GameObject roadGo = new GameObject("DioramaRoadMain", typeof(MeshFilter), typeof(MeshRenderer));
        roadGo.transform.SetParent(modelHolder.transform, false);
        roadGo.transform.localPosition = new Vector3(0f, 0.001f, 0f);
        roadGo.GetComponent<MeshFilter>().sharedMesh = DockVisualMeshLibrary.GetRoundedBeveledBox(kind == ObstacleKind.Bridge ? 2.2f : 1.05f, 0.02f, 0.86f, 0.08f, 0.005f);
        roadGo.GetComponent<MeshRenderer>().sharedMaterial = sandMat;

        if (kind == ObstacleKind.Bridge)
        {
            GameObject crossRoadGo = new GameObject("DioramaRoadUnder", typeof(MeshFilter), typeof(MeshRenderer));
            crossRoadGo.transform.SetParent(modelHolder.transform, false);
            crossRoadGo.transform.localPosition = new Vector3(0f, 0.001f, 0f);
            crossRoadGo.GetComponent<MeshFilter>().sharedMesh = DockVisualMeshLibrary.GetRoundedBeveledBox(0.86f, 0.02f, 2.0f, 0.08f, 0.005f);
            crossRoadGo.GetComponent<MeshRenderer>().sharedMaterial = sandMat;
        }

        if (kind == ObstacleKind.Tunnel)
        {
            TunnelPortalObstacleVisual3D tunnel = modelHolder.AddComponent<TunnelPortalObstacleVisual3D>();
            tunnel.Configure(0, 0);
        }
        else if (kind == ObstacleKind.ReversibleGate)
        {
            MineGateVisual3D gate = modelHolder.AddComponent<MineGateVisual3D>();
            gate.SetReversibleState(true, 0, 1, false, false);
            gate.EnsureStructure(true);
        }
        else if (kind == ObstacleKind.OneWayGate)
        {
            MineGateVisual3D gate = modelHolder.AddComponent<MineGateVisual3D>();
            gate.SetReversibleState(false, 0, 0, false, false);
            gate.EnsureStructure(true);
        }
        else
        {
            BridgeVisual3D bridge = modelHolder.AddComponent<BridgeVisual3D>();
            bridge.EnsureStructure(true);
        }

        GameObject rawGo = new GameObject("Preview3DRawImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        rawGo.layer = uiParent.gameObject.layer;
        rawGo.transform.SetParent(uiParent, false);
        RectTransform rt = rawGo.GetComponent<RectTransform>();
        UIPopupChrome.Stretch(rt);
        RawImage raw = rawGo.GetComponent<RawImage>();
        raw.texture = previewRenderTex;
        raw.raycastTarget = false;
        return true;
    }

    private void CleanupObstaclePreview()
    {
        previewSpinTarget = null;
        if (previewStageRoot != null)
        {
            if (Application.isPlaying) Destroy(previewStageRoot);
            else DestroyImmediate(previewStageRoot);
            previewStageRoot = null;
        }
        if (previewRenderTex != null)
        {
            previewRenderTex.Release();
            if (Application.isPlaying) Destroy(previewRenderTex);
            else DestroyImmediate(previewRenderTex);
            previewRenderTex = null;
        }
    }

    private static void BuildObstacleDiagram(Transform parent, ObstacleKind kind)
    {
        GameObject container = new GameObject("Diagram", typeof(RectTransform));
        container.layer = parent.gameObject.layer;
        container.transform.SetParent(parent, false);
        RectTransform rt = container.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(360f, 150f);
        rt.anchoredPosition = Vector2.zero;

        if (kind == ObstacleKind.Bridge)
        {
            CreateDiagramRect(container.transform, "LowerTrack", new Vector2(46f, 146f), Vector2.zero, new Color(0.84f, 0.76f, 0.62f, 1f));
            CreateDiagramRect(container.transform, "LowerRailShadow", new Vector2(36f, 146f), Vector2.zero, new Color(0.32f, 0.25f, 0.22f, 0.35f));
            CreateDiagramRect(container.transform, "BridgeDeck", new Vector2(220f, 52f), Vector2.zero, new Color(0.82f, 0.52f, 0.20f, 1f));
            CreateDiagramRect(container.transform, "BridgeTopPlank", new Vector2(210f, 36f), Vector2.zero, new Color(0.95f, 0.74f, 0.32f, 1f));
            CreateDiagramArrow(container.transform, "BridgeArrowRight", new Vector2(30f, 26f), new Vector2(68f, 0f), 0f, Color.white);
            CreateDiagramArrow(container.transform, "BridgeArrowUp", new Vector2(24f, 22f), new Vector2(0f, 54f), 90f, new Color(1f, 0.84f, 0.16f, 1f));
        }
        else if (kind == ObstacleKind.Tunnel)
        {
            CreateDiagramRect(container.transform, "TunnelTrackL", new Vector2(110f, 42f), new Vector2(-95f, 0f), new Color(0.86f, 0.78f, 0.64f, 1f));
            CreateDiagramRect(container.transform, "TunnelTrackR", new Vector2(110f, 42f), new Vector2(95f, 0f), new Color(0.86f, 0.78f, 0.64f, 1f));
            CreateDiagramRect(container.transform, "PortalRingL", new Vector2(66f, 66f), new Vector2(-95f, 0f), new Color(0.14f, 0.85f, 0.96f, 1f));
            CreateDiagramRect(container.transform, "PortalPitL", new Vector2(38f, 38f), new Vector2(-95f, 0f), new Color(0.08f, 0.10f, 0.16f, 1f));
            CreateDiagramRect(container.transform, "PortalRingR", new Vector2(66f, 66f), new Vector2(95f, 0f), new Color(0.14f, 0.85f, 0.96f, 1f));
            CreateDiagramRect(container.transform, "PortalPitR", new Vector2(38f, 38f), new Vector2(95f, 0f), new Color(0.08f, 0.10f, 0.16f, 1f));
            CreateDiagramArrow(container.transform, "WarpArrow", new Vector2(36f, 30f), Vector2.zero, 0f, new Color(0.14f, 0.85f, 0.96f, 1f));
        }
        else if (kind == ObstacleKind.ReversibleGate)
        {
            CreateDiagramRect(container.transform, "RevGateTrack", new Vector2(260f, 44f), Vector2.zero, new Color(0.86f, 0.78f, 0.64f, 1f));
            CreateDiagramRect(container.transform, "RevGateArch", new Vector2(46f, 108f), Vector2.zero, new Color(0.88f, 0.64f, 0.14f, 0.96f));
            CreateDiagramRect(container.transform, "Pip1", new Vector2(18f, 18f), new Vector2(-12f, 42f), new Color(1f, 0.84f, 0.16f, 1f));
            CreateDiagramRect(container.transform, "Pip2", new Vector2(18f, 18f), new Vector2(12f, 42f), new Color(1f, 0.84f, 0.16f, 1f));
            CreateDiagramArrow(container.transform, "ForwardArrow", new Vector2(36f, 30f), new Vector2(68f, 0f), 0f, new Color(1f, 0.82f, 0.20f, 1f));
            CreateDiagramArrow(container.transform, "FlipBackArrow", new Vector2(36f, 30f), new Vector2(-68f, 0f), 180f, new Color(1f, 0.82f, 0.20f, 0.65f));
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
        if (previewSpinTarget != null)
        {
            previewSpinTarget.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 1.4f) * 28f, 0f);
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
        CleanupObstaclePreview();
        if (instance == this) instance = null;
    }
}

