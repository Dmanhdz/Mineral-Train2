using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class LevelSelectMapUI : MonoBehaviour
{
    public GameplayUITheme theme;
    public LevelSelectMapConfig mapConfig;
    public LevelCatalog catalog;
    
    [HideInInspector] public RectTransform content;
    [HideInInspector] public RectTransform viewport;
    
    private RectTransform currentNode;
    private float currentNodeY;
    private bool isReturning = false;
    private bool settingsOpening;
    
    private const float TopPadding = 300f;
    private const float BottomPadding = 300f;
    private const float NodeSpacing = 240f;

    private static readonly Color NodePlatformYellow = new Color(1f, 0.75f, 0.10f, 1f);
    
    
    private static readonly Color NodePlatformPurple = new Color(0.45f, 0.38f, 0.50f, 1f);
    private static readonly Color CurrentTextColor = new Color(0.24f, 0.15f, 0.13f, 1f);

    private void Awake()
    {
        ConfigureCanvas();
        BuildScrollView();
        BuildMap();
        BuildHeader();
    }

private void ConfigureCanvas()
	{

		Canvas val = this.GetComponent<Canvas>();
		if (val == null)
		{
			val = this.gameObject.AddComponent<Canvas>();
		}
		val.renderMode = RenderMode.ScreenSpaceOverlay;
		val.pixelPerfect = true;
		CanvasScaler canvasScaler = this.GetComponent<CanvasScaler>();
		if (canvasScaler == null)
		{
			canvasScaler = this.gameObject.AddComponent<CanvasScaler>();
		}
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1080f, 1920f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		canvasScaler.matchWidthOrHeight = 0.5f;
		if (this.GetComponent<GraphicRaycaster>() == null)
		{
			this.gameObject.AddComponent<GraphicRaycaster>();
		}
	}

    private void BuildScrollView()
    {
        Transform safeAreaObj = transform.Find("SafeArea");
        if (safeAreaObj == null)
        {
            GameObject sa = new GameObject("SafeArea", typeof(RectTransform), typeof(MobileSafeArea));
            sa.transform.SetParent(transform, false);
            safeAreaObj = sa.transform;
            RectTransform saRt = sa.GetComponent<RectTransform>();
            saRt.anchorMin = Vector2.zero;
            saRt.anchorMax = Vector2.one;
            saRt.sizeDelta = Vector2.zero;
        }

        GameObject scrollObj = new GameObject("ScrollView", typeof(RectTransform), typeof(ScrollRect));
        scrollObj.transform.SetParent(safeAreaObj, false);
        scrollObj.transform.SetAsFirstSibling(); // Behind header
        RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.offsetMin = new Vector2(0f, 0f);
        scrollRt.offsetMax = new Vector2(0f, -286f);

        GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(UnityEngine.UI.RectMask2D));
        viewportObj.transform.SetParent(scrollObj.transform, false);
        viewport = viewportObj.GetComponent<RectTransform>();
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.sizeDelta = Vector2.zero;
        viewport.pivot = new Vector2(0.5f, 1f);

        GameObject contentObj = new GameObject("Content", typeof(RectTransform));
        contentObj.transform.SetParent(viewportObj.transform, false);
        content = contentObj.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(1f, 0f);
        content.pivot = new Vector2(0.5f, 0f); // Bottom pivot for vertical map

        ScrollRect scrollRect = scrollObj.GetComponent<ScrollRect>();
        scrollRect.viewport = viewport;
        scrollRect.content = content;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Elastic;
        scrollRect.inertia = true;
        scrollRect.decelerationRate = 0.135f;
    }

                                private void BuildHeader()
    {
        Transform safeArea = transform.Find("SafeArea");
        if (safeArea != null) safeArea.SetAsLastSibling();

        GameObject headerBaseObj = new GameObject("HeaderBase", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        headerBaseObj.transform.SetParent(transform, false);
        headerBaseObj.transform.SetAsLastSibling(); 

        RectTransform baseRt = headerBaseObj.GetComponent<RectTransform>();
        baseRt.anchorMin = new Vector2(0f, 1f);
        baseRt.anchorMax = new Vector2(1f, 1f);
        baseRt.pivot = new Vector2(0.5f, 1f);
        baseRt.anchoredPosition = Vector2.zero;
        baseRt.sizeDelta = new Vector2(0f, 286f); 

        // Solid backdrop to hide any grey camera clear color showing through
        UnityEngine.UI.Image baseBg = headerBaseObj.GetComponent<UnityEngine.UI.Image>();
        baseBg.color = new Color(0.85f, 0.78f, 0.88f, 1f); // Soft peach-purple matching map
        baseBg.raycastTarget = false;
        
        // Purple Header Graphic (Stretched to hide top/left/right rounded corners)
        GameObject headerGraphic = new GameObject("HeaderGraphic", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        headerGraphic.transform.SetParent(headerBaseObj.transform, false);
        RectTransform hgRt = headerGraphic.GetComponent<RectTransform>();
        hgRt.anchorMin = Vector2.zero; hgRt.anchorMax = Vector2.one;
        hgRt.offsetMin = new Vector2(-20f, -10f); // Stretch left and bottom slightly
        hgRt.offsetMax = new Vector2(20f, 20f);   // Stretch right and top
        
        UnityEngine.UI.Image hgImg = headerGraphic.GetComponent<UnityEngine.UI.Image>();
        if (theme != null && theme.headerPurple != null) hgImg.sprite = theme.headerPurple;
        hgImg.type = UnityEngine.UI.Image.Type.Sliced;
        hgImg.raycastTarget = false;

        GameObject headerSafeArea = new GameObject("HeaderSafeArea", typeof(RectTransform), typeof(MobileSafeArea));
        headerSafeArea.transform.SetParent(headerBaseObj.transform, false);
        RectTransform hsaRt = headerSafeArea.GetComponent<RectTransform>();
        hsaRt.anchorMin = Vector2.zero; hsaRt.anchorMax = Vector2.one; hsaRt.sizeDelta = Vector2.zero;

        GameObject headerContent = new GameObject("Content", typeof(RectTransform));
        headerContent.transform.SetParent(headerSafeArea.transform, false);
        RectTransform hcRt = headerContent.GetComponent<RectTransform>();
        hcRt.anchorMin = Vector2.zero; hcRt.anchorMax = Vector2.one; hcRt.sizeDelta = Vector2.zero;

        Sprite backSprite = theme != null ? theme.iconBackButton : null;
        bool hasCustomBack = backSprite != null;

        GameObject backBtnObj = new GameObject("BackButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        backBtnObj.transform.SetParent(headerContent.transform, false);
        RectTransform backRt = backBtnObj.GetComponent<RectTransform>();
        backRt.anchorMin = new Vector2(0f, 0.5f);
        backRt.anchorMax = new Vector2(0f, 0.5f);
        backRt.pivot = new Vector2(0f, 0.5f);
        backRt.anchoredPosition = new Vector2(40f, 0f);
        backRt.sizeDelta = hasCustomBack ? new Vector2(114f, 114f) : new Vector2(120f, 120f);
        
        UnityEngine.UI.Image backImg = backBtnObj.GetComponent<UnityEngine.UI.Image>();
        if (hasCustomBack)
        {
            backImg.sprite = backSprite;
            backImg.type = UnityEngine.UI.Image.Type.Simple;
            backImg.preserveAspect = true;
            backImg.color = Color.white;

            Shadow backShadow = backBtnObj.AddComponent<Shadow>();
            backShadow.effectColor = new Color(0f, 0f, 0f, 0.32f);
            backShadow.effectDistance = new Vector2(0f, -5f);
        }
        else
        {
            if (theme != null && theme.buttonWhite != null) backImg.sprite = theme.buttonWhite;
            backImg.type = UnityEngine.UI.Image.Type.Sliced;

            GameObject arrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(UITriangleGraphic));
            arrowObj.transform.SetParent(backBtnObj.transform, false);
            RectTransform arrRt = arrowObj.GetComponent<RectTransform>();
            arrRt.anchorMin = arrRt.anchorMax = arrRt.pivot = new Vector2(0.5f, 0.5f);
            arrRt.anchoredPosition = new Vector2(-5f, 0f);
            arrRt.sizeDelta = new Vector2(40f, 50f);
            arrRt.localRotation = Quaternion.Euler(0f, 0f, -90f);
            arrowObj.GetComponent<UITriangleGraphic>().color = new Color(0.4f, 0.3f, 0.4f, 1f);
        }
        backImg.raycastTarget = true;
        
        UnityEngine.UI.Button backBtn = backBtnObj.AddComponent<UnityEngine.UI.Button>();
        backBtn.targetGraphic = backImg;
        backBtn.transition = UnityEngine.UI.Selectable.Transition.None;
        
        UIButtonPressScale bPress = backBtnObj.AddComponent<UIButtonPressScale>();
        bPress.tintChildren = true;
        bPress.pressedTint = new Color(0.75f, 0.75f, 0.75f, 1f);
        
        backBtn.onClick.AddListener(() =>
        {
            if (SceneLoadingScreen.IsActive || isReturning) return;
            isReturning = true;
            StartCoroutine(LoadSceneWithDelay("Home", LocalizationService.Get("common.home"), null));
        });

        GameObject txtObj = new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
        txtObj.transform.SetParent(headerContent.transform, false);
        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = txtRt.anchorMax = txtRt.pivot = new Vector2(0.5f, 0.5f);
        txtRt.anchoredPosition = new Vector2(0f, 52f);
        txtRt.sizeDelta = new Vector2(600f, 86f);
        
        TMPro.TextMeshProUGUI txt = txtObj.GetComponent<TMPro.TextMeshProUGUI>();
        txt.text = LocalizationService.Get("levelselect.title");
        txt.fontSize = 56;
        txt.alignment = TMPro.TextAlignmentOptions.Center;
        txt.color = Color.white;
        txt.fontStyle = TMPro.FontStyles.Bold;
        if (mapConfig != null && mapConfig.nodeFont != null) txt.font = mapConfig.nodeFont;
        else if (theme != null && theme.displayFont != null) txt.font = theme.displayFont;
        LocalizationService.OnLanguageChanged += () => { if (txt != null) txt.text = LocalizationService.Get("levelselect.title"); };

        backRt.anchoredPosition = new Vector2(40f, 52f);

        // TopBar Economy Row (Coins + Hearts) below Title
        CurrencyBarUI coinBar = CurrencyBarUI.Create(headerContent.transform, theme, new Vector2(0f, 0f));
        RectTransform cRt = coinBar.GetComponent<RectTransform>();
        cRt.anchorMin = cRt.anchorMax = cRt.pivot = new Vector2(0.5f, 0.5f);
        cRt.anchoredPosition = new Vector2(-175f, -58f);
        cRt.localScale = Vector3.one * 0.92f;

        HeartBarUI heartBar = HeartBarUI.Create(headerContent.transform, theme, new Vector2(175f, -58f));
        RectTransform hRt = heartBar.GetComponent<RectTransform>();
        hRt.anchorMin = hRt.anchorMax = hRt.pivot = new Vector2(0.5f, 0.5f);
        hRt.anchoredPosition = new Vector2(175f, -58f);
        hRt.localScale = Vector3.one * 0.92f;

        GameObject setBtnObj = new GameObject("SettingsButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        setBtnObj.transform.SetParent(headerContent.transform, false);
        RectTransform setRt = setBtnObj.GetComponent<RectTransform>();
        setRt.anchorMin = new Vector2(1f, 0.5f);
        setRt.anchorMax = new Vector2(1f, 0.5f);
        setRt.pivot = new Vector2(1f, 0.5f);
        Sprite settingsSprite = theme != null ? (theme.homeSettingsButton != null ? theme.homeSettingsButton : theme.menuButton) : null;
        bool hasCustomSettings = theme != null && theme.homeSettingsButton != null && settingsSprite == theme.homeSettingsButton;

        setRt.anchoredPosition = new Vector2(-40f, 52f);
        setRt.sizeDelta = hasCustomSettings ? new Vector2(114f, 114f) : new Vector2(120f, 120f);
        
        UnityEngine.UI.Image setImg = setBtnObj.GetComponent<UnityEngine.UI.Image>();
        if (settingsSprite != null) setImg.sprite = settingsSprite;
        setImg.type = UnityEngine.UI.Image.Type.Simple;
        setImg.preserveAspect = true;
        setImg.color = Color.white;
        setImg.raycastTarget = true;

        if (hasCustomSettings)
        {
            Shadow setShadow = setBtnObj.AddComponent<Shadow>();
            setShadow.effectColor = new Color(0f, 0f, 0f, 0.32f);
            setShadow.effectDistance = new Vector2(0f, -5f);
        }
        
        UnityEngine.UI.Button setBtn = setBtnObj.AddComponent<UnityEngine.UI.Button>();
        setBtn.targetGraphic = setImg;
        setBtn.transition = UnityEngine.UI.Selectable.Transition.None;
        
        UIButtonPressScale sPress = setBtnObj.AddComponent<UIButtonPressScale>();
        sPress.tintChildren = true;
        sPress.pressedTint = new Color(0.75f, 0.75f, 0.75f, 1f);

        setBtn.onClick.AddListener(() =>
        {
            if (SceneLoadingScreen.IsActive || isReturning) return;
            SettingsPopupUI.Show(theme);
        });

        if (safeArea != null)
        {
            Transform scrollObj = safeArea.Find("ScrollView");
            if (scrollObj != null)
            {
                RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
                scrollRt.offsetMax = new Vector2(0f, -286f);
            }
        }
        AudioManager.PlayMusic(MusicId.Menu);
    }

    
    private System.Collections.IEnumerator LoadSceneWithDelay(string sceneName, string param, System.Action onStart = null)
    {
        yield return new UnityEngine.WaitForSecondsRealtime(0.15f);
        if (onStart != null) onStart();
        SceneLoadingScreen.LoadScene(sceneName, param, null);
    }

    public void RefreshUnlockedLevels()
    {
        BuildMap();
    }

    public int GetMaxReadyLevelNumber()
    {
        List<LevelData> readyLevels = GetReadyLevels(catalog);
        return readyLevels != null && readyLevels.Count > 0
            ? readyLevels[readyLevels.Count - 1].levelNumber
            : 15;
    }

    private void BuildMap()

	{

		if (content == null || viewport == null)
		{
			BuildScrollView();
		}
		foreach (Transform item in (Transform)content)
		{
			Object.Destroy(item.gameObject);
		}
		List<LevelData> readyLevels = GetReadyLevels(catalog);
		if (readyLevels != null && readyLevels.Count != 0)
		{
			if (IsConfigValidForLevels(readyLevels))
			{
				PopulateLevelsFromConfig(readyLevels);
			}
			else
			{
				Debug.LogError((object)"MapConfig validation failed. Falling back to legacy procedural map.");
				CreateLegacyBackground();
				PopulateLevelsLegacy(readyLevels);
			}
			CenterHighestUnlockedLevel();
		}
	}

	public static List<LevelData> GetReadyLevels(LevelCatalog catalog)
	{
		if (catalog == null || catalog.levels == null)
		{
			return new List<LevelData>();
		}
		List<LevelData> list = new List<LevelData>();
		foreach (LevelData level in catalog.levels)
		{
			if (level != null && level.status == LevelStatus.Ready)
			{
				list.Add(level);
			}
		}
		list.Sort((LevelData a, LevelData b) => a.levelNumber.CompareTo(b.levelNumber));
		return list;
	}

	private bool IsConfigValidForLevels(List<LevelData> readyLevels)
	{
		if (mapConfig == null || mapConfig.segmentsBottomToTop == null)
		{
			Debug.LogError((object)"MapConfig or segments list is null.");
			return false;
		}
		int count = mapConfig.segmentsBottomToTop.Count;
		if (count == 0)
		{
			Debug.LogError((object)"MapConfig must contain at least one segment.");
			return false;
		}
		if (mapConfig.segmentHeight <= 0f)
		{
			Debug.LogError((object)"MapConfig invalid segmentHeight.");
			return false;
		}
		int num = count - 1;
		if (count >= 2 && mapConfig.transitions == null)
		{
			Debug.LogError((object)$"MapConfig transitions list is required for {count} segments. expected: {num}, actual: null.");
			return false;
		}
		if (mapConfig.transitions != null)
		{
			if (mapConfig.transitions.Count != 0 && mapConfig.transitions.Count != num)
			{
				Debug.LogError((object)$"MapConfig transition count mismatch. expected: 0 or {num}, actual: {mapConfig.transitions.Count}");
				return false;
			}
			for (int i = 0; i < mapConfig.transitions.Count; i++)
			{
				LevelSelectMapTransitionData levelSelectMapTransitionData = mapConfig.transitions[i];
				if (levelSelectMapTransitionData == null || levelSelectMapTransitionData.height <= 0f || levelSelectMapTransitionData.background == null)
				{
					Debug.LogError((object)"Transition invalid");
					return false;
				}
				if (levelSelectMapTransitionData.fromSegmentId != mapConfig.segmentsBottomToTop[i].segmentId)
				{
					Debug.LogError((object)"Transition fromSegmentId mismatch");
					return false;
				}
				if (levelSelectMapTransitionData.toSegmentId != mapConfig.segmentsBottomToTop[i + 1].segmentId)
				{
					Debug.LogError((object)"Transition toSegmentId mismatch");
					return false;
				}
			}
		}
		int num2 = readyLevels[0].levelNumber;
		for (int j = 0; j < mapConfig.segmentsBottomToTop.Count; j++)
		{
			LevelSelectMapSegmentData levelSelectMapSegmentData = mapConfig.segmentsBottomToTop[j];
			if (levelSelectMapSegmentData.firstLevel != num2)
			{
				Debug.LogError((object)$"Segment {j} firstLevel mismatch. Expected {num2}, got {levelSelectMapSegmentData.firstLevel}");
				return false;
			}
			if (levelSelectMapSegmentData.lastLevel < levelSelectMapSegmentData.firstLevel)
			{
				Debug.LogError((object)$"Segment {j} lastLevel invalid");
				return false;
			}
			if (levelSelectMapSegmentData.background == null)
			{
				Debug.LogError((object)$"Segment {j} background null");
				return false;
			}
			if (levelSelectMapSegmentData.normalizedNodePositions == null || levelSelectMapSegmentData.normalizedNodePositions.Length != levelSelectMapSegmentData.lastLevel - levelSelectMapSegmentData.firstLevel + 1)
			{
				Debug.LogError((object)$"Segment {j} positions null or length mismatch");
				return false;
			}
			num2 = levelSelectMapSegmentData.lastLevel + 1;
		}
		bool flag = num2 - 1 >= readyLevels[readyLevels.Count - 1].levelNumber;
		if (!flag)
		{
			Debug.LogError((object)"Not enough segments for all ready levels");
		}
		return flag;
	}

	private void PopulateLevelsFromConfig(List<LevelData> readyLevels)
	{




























		int num = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);
		int levelNumber = readyLevels[readyLevels.Count - 1].levelNumber;
		int num2 = Mathf.Min(num, levelNumber);
		float segmentHeight = mapConfig.segmentHeight;
		int count = mapConfig.segmentsBottomToTop.Count;
		float num3 = (float)count * segmentHeight;
		if (mapConfig.transitions != null)
		{
			foreach (LevelSelectMapTransitionData transition in mapConfig.transitions)
			{
				num3 += transition.height;
			}
		}
		content.sizeDelta = new Vector2(0f, num3);
		float num4 = 0f;
		int num5 = 0;
		float[] array = new float[count];
		for (int i = 0; i < count; i++)
		{
			LevelSelectMapSegmentData levelSelectMapSegmentData = mapConfig.segmentsBottomToTop[i];
			array[i] = num4;
			GameObject val = new GameObject("BG_" + levelSelectMapSegmentData.segmentId, typeof(RectTransform),
				typeof(CanvasRenderer),
				typeof(Image));
			val.transform.SetParent((Transform)(object)content, false);
			val.transform.SetSiblingIndex(num5++);
			RectTransform component = val.GetComponent<RectTransform>();
			component.anchorMin = new Vector2(0f, 0f);
			component.anchorMax = new Vector2(1f, 0f);
			component.pivot = new Vector2(0.5f, 0f);
			component.sizeDelta = new Vector2(0f, segmentHeight);
			component.anchoredPosition = new Vector2(0f, num4);
			Image component2 = val.GetComponent<Image>();
			component2.sprite = levelSelectMapSegmentData.background;
			component2.type = Image.Type.Simple;
			component2.raycastTarget = false;
			num4 += segmentHeight;
			if (mapConfig.transitions != null && i < mapConfig.transitions.Count)
			{
				LevelSelectMapTransitionData levelSelectMapTransitionData = mapConfig.transitions[i];
				GameObject val2 = new GameObject("Transition_" + levelSelectMapTransitionData.transitionId, typeof(RectTransform),
					typeof(CanvasRenderer),
					typeof(Image));
				val2.transform.SetParent((Transform)(object)content, false);
				val2.transform.SetSiblingIndex(num5++);
				RectTransform component3 = val2.GetComponent<RectTransform>();
				component3.anchorMin = new Vector2(0f, 0f);
				component3.anchorMax = new Vector2(1f, 0f);
				component3.pivot = new Vector2(0.5f, 0f);
				component3.sizeDelta = new Vector2(0f, levelSelectMapTransitionData.height);
				component3.anchoredPosition = new Vector2(0f, num4);
				Image component4 = val2.GetComponent<Image>();
				component4.sprite = levelSelectMapTransitionData.background;
				component4.type = Image.Type.Simple;
				component4.raycastTarget = false;
				num4 += levelSelectMapTransitionData.height;
			}
		}
		
        GameObject mapObjectsLayer = new GameObject("MapObjects", typeof(RectTransform));
        mapObjectsLayer.transform.SetParent((Transform)(object)content, false);
        RectTransform mapObjectsRt = mapObjectsLayer.GetComponent<RectTransform>();
        mapObjectsRt.anchorMin = Vector2.zero; mapObjectsRt.anchorMax = Vector2.one;
        mapObjectsRt.sizeDelta = Vector2.zero;
        mapObjectsLayer.transform.SetAsLastSibling();

        for (int m = 0; m < count; m++)
        {
            LevelSelectMapSegmentData seg = mapConfig.segmentsBottomToTop[m];
            if (seg.mapObjects != null)
            {
                foreach(var objData in seg.mapObjects)
                {
                    if (objData.sprite == null) continue;

                    GameObject obj = new GameObject(objData.objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
                    obj.transform.SetParent(mapObjectsLayer.transform, false);
                    RectTransform rt = obj.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 0f);
                    rt.anchorMax = new Vector2(0.5f, 0f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    
                    float yPos = array[m] + objData.normalizedPosition.y * segmentHeight;
                    float xPos = (objData.normalizedPosition.x - 0.5f) * 1080f;
                    rt.anchoredPosition = new Vector2(xPos, yPos);
                    rt.sizeDelta = new Vector2(objData.sprite.rect.width * objData.scale, objData.sprite.rect.height * objData.scale);
                    
                    UnityEngine.UI.Image img = obj.GetComponent<UnityEngine.UI.Image>();
                    img.sprite = objData.sprite;
                    img.type = UnityEngine.UI.Image.Type.Simple;
                    img.raycastTarget = false;
                }
            }
        }
        
        for (int j = 0; j < readyLevels.Count; j++)
		{
			int levelNumber2 = readyLevels[j].levelNumber;
			bool isUnlocked = levelNumber2 <= num;
			bool flag = levelNumber2 == num2;
			bool isCompleted = levelNumber2 < num;
			Vector2 val3 = Vector2.zero;
			for (int k = 0; k < count; k++)
			{
				LevelSelectMapSegmentData levelSelectMapSegmentData2 = mapConfig.segmentsBottomToTop[k];
				if (levelNumber2 >= levelSelectMapSegmentData2.firstLevel && levelNumber2 <= levelSelectMapSegmentData2.lastLevel)
				{
					int num6 = levelNumber2 - levelSelectMapSegmentData2.firstLevel;
					if (num6 >= 0 && num6 < levelSelectMapSegmentData2.normalizedNodePositions.Length)
					{
						Vector2 val4 = levelSelectMapSegmentData2.normalizedNodePositions[num6];
						float num7 = array[k] + val4.y * segmentHeight;
						float num8 = (val4.x - 0.5f) * 1080f;
						val3 = new Vector2(num8, num7);
					}
					break;
				}
			}
			GameObject val5 = CreateLevelNode(levelNumber2, val3, isUnlocked, flag, isCompleted, isMapConfigMode: true);
			val5.transform.SetAsLastSibling();
			if (flag)
			{
				currentNode = val5.GetComponent<RectTransform>();
				currentNodeY = Mathf.Abs(val3.y);
			}
		}
	}

	private void CreateLegacyBackground()
	{








		GameObject val = new GameObject("Background", typeof(RectTransform),
			typeof(CanvasRenderer),
			typeof(Image));
		val.transform.SetParent((Transform)(object)content, false);
		val.transform.SetAsFirstSibling();
		RectTransform component = val.GetComponent<RectTransform>();
		component.anchorMin = Vector2.zero;
		component.anchorMax = Vector2.one;
		component.sizeDelta = Vector2.zero;
		val.GetComponent<Image>().color = new Color(0.13f, 0.55f, 0.42f, 1f);
	}

	private void PopulateLevelsLegacy(List<LevelData> readyLevels)
	{








		int num = PlayerPrefs.GetInt("HighestUnlockedLevel", 1);
		int levelNumber = readyLevels[readyLevels.Count - 1].levelNumber;
		int num2 = Mathf.Min(num, levelNumber);
		float num3 = (float)readyLevels.Count * 300f;
		content.sizeDelta = new Vector2(0f, num3);
		for (int i = 0; i < readyLevels.Count; i++)
		{
			int levelNumber2 = readyLevels[i].levelNumber;
			bool isUnlocked = levelNumber2 <= num;
			bool flag = levelNumber2 == num2;
			bool isCompleted = levelNumber2 < num;
			Vector2 nodePosition = GetNodePosition(i);
			Vector2 val = new Vector2(nodePosition.x, nodePosition.y);
			GameObject val2 = CreateLevelNode(levelNumber2, val, isUnlocked, flag, isCompleted, isMapConfigMode: false);
			val2.transform.SetAsLastSibling();
			if (flag)
			{
				currentNode = val2.GetComponent<RectTransform>();
				currentNodeY = Mathf.Abs(val.y);
			}
		}
	}

	public static Vector2 GetNodePosition(int index)
	{


		if (index == 0)
		{
			return new Vector2(0f, 220f);
		}
		float num = 220f + (float)index * 300f;
		return new Vector2((index % 2 == 1) ? 200f : (-200f), num);
	}

	

    private void BuildBackButton()
    {
        Transform safeArea = transform.Find("SafeArea");
        if (safeArea == null) return;
        
        GameObject btnObj = new GameObject("BackButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(UICircleGraphic), typeof(UnityEngine.UI.Button), typeof(UIButtonPressScale));
        btnObj.transform.SetParent(safeArea, false);
        
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(40f, -40f);
        rt.sizeDelta = new Vector2(130f, 130f);
        
        Color faceColor = new Color(0.48f, 0.38f, 0.65f, 1f);
        Color shadowColor = Color.Lerp(faceColor, Color.black, 0.4f);

        UICircleGraphic baseShadow = btnObj.GetComponent<UICircleGraphic>();
        baseShadow.color = shadowColor;
        baseShadow.raycastTarget = true;
        
        CreateCircleGraphic(btnObj.transform, "Face", 130f, new Vector2(0f, 10f), faceColor);
        CreateCircleGraphic(btnObj.transform, "Highlight", 110f, new Vector2(0f, 12f), new Color(1f, 1f, 1f, 0.15f));
        
        GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
        textObj.transform.SetParent(btnObj.transform, false);
        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(0f, 10f);
        textRt.offsetMax = new Vector2(0f, 10f);
        
        TMPro.TextMeshProUGUI txt = textObj.GetComponent<TMPro.TextMeshProUGUI>();
        txt.text = "<";
        txt.fontSize = 72;
        txt.alignment = TMPro.TextAlignmentOptions.Center;
        txt.color = new Color(1f, 0.98f, 0.90f, 1f);
        txt.raycastTarget = false;
        
        if (mapConfig != null && mapConfig.nodeFont != null) 
            txt.font = mapConfig.nodeFont;
        else if (theme != null && theme.uiFont != null) 
            txt.font = theme.displayFont != null ? theme.displayFont : theme.uiFont;
        
        UnityEngine.UI.Shadow textShadow = textObj.AddComponent<UnityEngine.UI.Shadow>();
        textShadow.effectColor = new Color(0f, 0f, 0f, 0.15f);
        textShadow.effectDistance = new Vector2(0f, -2f);
        
        UnityEngine.UI.Button btn = btnObj.GetComponent<UnityEngine.UI.Button>();
        btn.targetGraphic = baseShadow;
        btn.onClick.AddListener(() =>
        {
            if (isReturning) return;
            isReturning = true;
            SceneLoadingScreen.LoadScene("Home", "HOME", null);
        });
    


    }
    private UICircleGraphic CreateCircleGraphic(
        Transform parent,
        string objectName,
        float diameter,
        Vector2 position,
        Color color)
    {
        GameObject circleObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UICircleGraphic));
        circleObject.layer = parent.gameObject.layer;
        circleObject.transform.SetParent(parent, false);

        RectTransform circleRect = circleObject.GetComponent<RectTransform>();
        circleRect.anchorMin = circleRect.anchorMax = new Vector2(0.5f, 0.5f);
        circleRect.pivot = new Vector2(0.5f, 0.5f);
        circleRect.anchoredPosition = position;
        circleRect.sizeDelta = Vector2.one * diameter;

        UICircleGraphic circle = circleObject.GetComponent<UICircleGraphic>();
        circle.color = color;
        circle.raycastTarget = false;
        return circle;
    }

            private void CreateLevelText(Transform parent, int levelId, bool isCurrent)
    {
        GameObject textObject = new GameObject(
            "LevelText",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TMPro.TextMeshProUGUI));
        textObject.layer = parent.gameObject.layer;
        textObject.transform.SetParent(parent, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(0f, 10f);
        textRect.offsetMax = new Vector2(0f, 10f);

        TMPro.TextMeshProUGUI text = textObject.GetComponent<TMPro.TextMeshProUGUI>();
        text.text = levelId.ToString();
        text.font = (mapConfig != null && mapConfig.nodeFont != null) ? mapConfig.nodeFont : (theme != null ? theme.uiFont : null);
        text.fontStyle = TMPro.FontStyles.Bold;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 26f;
        text.fontSizeMax = 50f;
        text.color = isCurrent ? CurrentTextColor : Color.white;
        text.raycastTarget = false;

        Shadow textShadow = textObject.AddComponent<Shadow>();
        textShadow.effectColor = new Color(0f, 0f, 0f, 0.15f);
        textShadow.effectDistance = new Vector2(0f, -2f);
    }

    private void CreateLockIcon(Transform parent, Color cutoutColor)
    {
        GameObject lockObject = new GameObject("LockIcon", typeof(RectTransform));
        lockObject.layer = parent.gameObject.layer;
        lockObject.transform.SetParent(parent, false);

        RectTransform lockRect = lockObject.GetComponent<RectTransform>();
        lockRect.anchorMin = lockRect.anchorMax = new Vector2(0.5f, 0.5f);
        lockRect.pivot = new Vector2(0.5f, 0.5f);
        lockRect.anchoredPosition = new Vector2(0f, 8f);
        lockRect.sizeDelta = new Vector2(78f, 88f);

        Color metalColor = new Color(0.78f, 0.81f, 0.84f, 1f);
        Color keyholeColor = Color.Lerp(NodePlatformPurple, Color.black, 0.34f);
        CreateCircleGraphic(lockObject.transform, "ShackleOuter", 58f, new Vector2(0f, 18f), metalColor);
        CreateCircleGraphic(lockObject.transform, "ShackleInner", 36f, new Vector2(0f, 18f), cutoutColor);
        CreateRoundedRectGraphic(
            lockObject.transform,
            "LockBody",
            new Vector2(68f, 52f),
            new Vector2(0f, -13f),
            0f,
            metalColor);
        CreateCircleGraphic(lockObject.transform, "KeyholeHead", 13f, new Vector2(0f, -8f), keyholeColor);
        CreateRoundedRectGraphic(
            lockObject.transform,
            "KeyholeStem",
            new Vector2(8f, 18f),
            new Vector2(0f, -19f),
            0f,
            keyholeColor);
    }

    private void CreateCheckmark(Transform parent, float nodeSize)
    {
        GameObject checkmarkObject = new GameObject("Checkmark", typeof(RectTransform));
        checkmarkObject.layer = parent.gameObject.layer;
        checkmarkObject.transform.SetParent(parent, false);

        RectTransform checkmarkRect = checkmarkObject.GetComponent<RectTransform>();
        checkmarkRect.anchorMin = checkmarkRect.anchorMax = new Vector2(0.5f, 0.5f);
        checkmarkRect.pivot = new Vector2(0.5f, 0.5f);
        checkmarkRect.anchoredPosition = new Vector2(nodeSize * 0.31f, (nodeSize * 0.31f) + 10f);
        checkmarkRect.sizeDelta = new Vector2(44f, 44f);

        Color checkColor = new Color(0.96f, 1f, 0.72f, 1f);
        CreateRoundedRectGraphic(
            checkmarkObject.transform,
            "CheckShort",
            new Vector2(9f, 23f),
            new Vector2(-8f, -3f),
            45f,
            checkColor);
        CreateRoundedRectGraphic(
            checkmarkObject.transform,
            "CheckLong",
            new Vector2(9f, 39f),
            new Vector2(8f, 2f),
            -45f,
            checkColor);
    }

    private UIRoundedRectGraphic CreateRoundedRectGraphic(
        Transform parent,
        string objectName,
        Vector2 size,
        Vector2 position,
        float rotation,
        Color color)
    {
        GameObject roundedObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UIRoundedRectGraphic));
        roundedObject.layer = parent.gameObject.layer;
        roundedObject.transform.SetParent(parent, false);

        RectTransform roundedRect = roundedObject.GetComponent<RectTransform>();
        roundedRect.anchorMin = roundedRect.anchorMax = new Vector2(0.5f, 0.5f);
        roundedRect.pivot = new Vector2(0.5f, 0.5f);
        roundedRect.anchoredPosition = position;
        roundedRect.sizeDelta = size;
        roundedRect.localRotation = Quaternion.Euler(0f, 0f, rotation);

        UIRoundedRectGraphic graphic = roundedObject.GetComponent<UIRoundedRectGraphic>();
        graphic.color = color;
        graphic.raycastTarget = false;
        return graphic;
    }

    private void CreateCurrentIndicator(Transform parent)
    {
        GameObject indicatorObject = new GameObject(
            "Indicator",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UITriangleGraphic));
        indicatorObject.layer = parent.gameObject.layer;
        indicatorObject.transform.SetParent(parent, false);

        RectTransform indicatorRect = indicatorObject.GetComponent<RectTransform>();
        indicatorRect.anchorMin = indicatorRect.anchorMax = new Vector2(0.5f, 1f);
        indicatorRect.pivot = new Vector2(0.5f, 0f);
        indicatorRect.anchoredPosition = new Vector2(0f, 12f);
        indicatorRect.sizeDelta = new Vector2(40f, 30f);

        UITriangleGraphic indicator = indicatorObject.GetComponent<UITriangleGraphic>();
        indicator.color = new Color(1f, 0.88f, 0.12f, 1f);
        indicator.raycastTarget = false;
    }

    private GameObject CreateLevelNode(int levelId, Vector2 pos, bool isUnlocked, bool isCurrent, bool isCompleted, bool isMapConfigMode)
    {
        float size = isMapConfigMode
            ? (isCurrent ? 154f : 134f)
            : (isCurrent ? 184f : 154f);

        Color currentColor = new Color(1f, 0.62f, 0.10f, 1f);
        Color completedColor = new Color(0.18f, 0.72f, 0.30f, 1f);
        Color lockedColor = new Color(0.28f, 0.30f, 0.30f, 1f);
        Color stateColor = isCurrent ? currentColor : (isCompleted ? completedColor :
            (isUnlocked ? new Color(0.16f, 0.55f, 0.90f, 1f) : lockedColor));
        Color outerColor = Color.Lerp(stateColor, Color.black, 0.20f);

        GameObject nodeObj = new GameObject(
            "Node_" + levelId,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UICircleGraphic),
            typeof(Button),
            typeof(Shadow));
        nodeObj.layer = content.gameObject.layer;
        nodeObj.transform.SetParent(content, false);

        RectTransform rect = nodeObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = Vector2.one * size;

        UICircleGraphic outer = nodeObj.GetComponent<UICircleGraphic>();
        outer.color = outerColor;
        outer.raycastTarget = true;

        Shadow shadow = nodeObj.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
        shadow.effectDistance = new Vector2(0f, -6f);

        UICircleGraphic face = CreateCircleGraphic(nodeObj.transform, "Face", size - 18f,
            new Vector2(0f, 10f), Color.Lerp(stateColor, Color.white, 0.14f));
        CreateCircleGraphic(
            nodeObj.transform,
            "Highlight",
            size - 36f,
            new Vector2(0f, 10f),
            new Color(1f, 1f, 1f, 0.18f));

        if (isCurrent)
        {
            UICircleGraphic glow = CreateCircleGraphic(
                nodeObj.transform,
                "HighlightGlow",
                size - 12f,
                new Vector2(0f, 10f),
                new Color(1f, 1f, 1f, 0.4f));
            CreateCurrentIndicator(nodeObj.transform);
            LevelNodePulse pulse = nodeObj.AddComponent<LevelNodePulse>();
            pulse.target = glow.transform;
        }

        Button button = nodeObj.GetComponent<Button>();
        button.targetGraphic = outer;
        button.interactable = isUnlocked;
        button.transition = Selectable.Transition.None;

        if (isUnlocked) button.onClick.AddListener(() => {
            if (SceneLoadingScreen.IsActive || isReturning) return;
            if (!PlayerDataService.IsInfinite && PlayerDataService.Hearts <= 0)
            {
                RefillHeartsPopupUI.Show(theme);
                return;
            }
            isReturning = true;
            System.Action action = () => {
                PlayerPrefs.SetInt("SelectedLevel", levelId);
                PlayerPrefs.Save();
            };
            StartCoroutine(LoadSceneWithDelay("Gameplay", LocalizationService.Format("common.level_n", levelId), action));
        });

        if (isUnlocked)
            CreateLevelText(nodeObj.transform, levelId, isCurrent);
        else
            CreateLockIcon(nodeObj.transform, face.color);

        if (isCompleted) CreateCheckmark(nodeObj.transform, size);

        UIButtonPressScale pressScale = nodeObj.AddComponent<UIButtonPressScale>();
        pressScale.tintChildren = true;
        pressScale.pressedTint = new Color(0.75f, 0.75f, 0.75f, 1f);

        return nodeObj;
    }
    private void CenterHighestUnlockedLevel()
    {
        if (currentNode != null)
        {
            float targetY = currentNodeY - (viewport.rect.height * 0.5f);
            targetY = Mathf.Clamp(targetY, 0f, Mathf.Max(0f, content.rect.height - viewport.rect.height));
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, targetY);
        }
    }
}






























