using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// In-game "AI LAB" overlay for Thesis defense & WebGL demo:
/// switches A* / BFS / DFS, visualizes solver-generated 3D grid trajectories,
/// runs autonomous AI Auto-Play, generates live procedural mazes, and displays live grid state.
/// </summary>
public sealed class GridAlgorithmHudUI : MonoBehaviour
{
    private GameplayUITheme theme;
    private GameObject panelRoot;
    private Button toggleBtn;
    private TextMeshProUGUI toggleBtnLabel;
    private TextMeshProUGUI algoBtnLabel;
    private TextMeshProUGUI autoPlayBtnLabel;
    private TextMeshProUGUI metricsText;
    private TextMeshProUGUI liveGridText;

    private PureSearchAlgorithm selectedAlgorithm = PureSearchAlgorithm.AStar;
    private bool autoPlayEnabled;
    private float nextAutoStepTime;
    private GridPathOverlay3D pathOverlay;

    public bool IsPanelOpen => panelRoot != null && panelRoot.activeSelf;

    public static GridAlgorithmHudUI Attach(GameUI owner, RectTransform safeAreaRoot, GameplayUITheme theme)
    {
        if (owner == null || safeAreaRoot == null) return null;
        Transform existing = safeAreaRoot.Find("GridAlgorithmHud");
        if (existing != null)
            return existing.GetComponent<GridAlgorithmHudUI>();

        GameObject go = new GameObject("GridAlgorithmHud", typeof(RectTransform), typeof(GridAlgorithmHudUI));
        go.layer = safeAreaRoot.gameObject.layer;
        go.transform.SetParent(safeAreaRoot, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        UIPopupChrome.Stretch(rt);

        GridAlgorithmHudUI hud = go.GetComponent<GridAlgorithmHudUI>();
        hud.theme = UIPopupChrome.ResolveTheme(theme);
        hud.Build(safeAreaRoot.gameObject.layer);
        return hud;
    }

    private void OnEnable()
    {
        LocalizationService.OnLanguageChanged += RefreshLocalizedLabels;
    }

    private void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= RefreshLocalizedLabels;
    }

    private void OnDestroy()
    {
        if (pathOverlay != null)
            Destroy(pathOverlay.gameObject);
    }

    private void Build(int layer)
    {
        TMP_FontAsset displayFont = theme != null ? (theme.displayFont != null ? theme.displayFont : theme.uiFont) : null;
        TMP_FontAsset uiFont = theme != null ? theme.uiFont : displayFont;

        toggleBtn = UIPopupChrome.CreateSlicedButton(
            "AiLabToggleButton",
            transform,
            theme != null ? (theme.homeBadgePill != null ? theme.homeBadgePill : theme.commonPillBar) : null,
            new Vector2(156f, 54f),
            new Vector2(24f, -164f),
            LocalizationService.Get("ailab.title"),
            20,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.22f, 0.14f, 0.38f, 0.94f));

        RectTransform trt = toggleBtn.GetComponent<RectTransform>();
        trt.anchorMin = trt.anchorMax = new Vector2(0f, 1f);
        trt.pivot = new Vector2(0f, 1f);
        trt.anchoredPosition = new Vector2(24f, -164f);
        toggleBtnLabel = toggleBtn.GetComponentInChildren<TextMeshProUGUI>(true);
        toggleBtn.onClick.AddListener(TogglePanel);

        panelRoot = new GameObject("AiLabPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow));
        panelRoot.layer = layer;
        panelRoot.transform.SetParent(transform, false);
        RectTransform prt = panelRoot.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = new Vector2(0f, 1f);
        prt.pivot = new Vector2(0f, 1f);
        prt.sizeDelta = new Vector2(360f, 410f);
        prt.anchoredPosition = new Vector2(24f, -226f);

        Image pImg = panelRoot.GetComponent<Image>();
        Sprite panelSprite = theme != null ? (theme.homeBottomNavBar != null ? theme.homeBottomNavBar : theme.panelPurple) : null;
        pImg.sprite = panelSprite;
        pImg.type = Image.Type.Sliced;
        pImg.pixelsPerUnitMultiplier = theme != null && theme.homeBottomNavBar != null ? 1.0f : 2f;
        pImg.color = panelSprite != null ? new Color(1f, 1f, 1f, 0.97f) : new Color(0.18f, 0.12f, 0.30f, 0.95f);

        Shadow sh = panelRoot.GetComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.35f);
        sh.effectDistance = new Vector2(0f, -4f);

        Button algoBtn = UIPopupChrome.CreateSlicedButton(
            "AlgoCycleButton",
            panelRoot.transform,
            theme != null ? theme.buttonBlue : null,
            new Vector2(320f, 54f),
            new Vector2(0f, 160f),
            GetAlgoText(),
            20,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.18f, 0.52f, 0.88f, 1f));
        algoBtnLabel = algoBtn.GetComponentInChildren<TextMeshProUGUI>(true);
        algoBtn.onClick.AddListener(CycleAlgorithm);

        Button hintBtn = UIPopupChrome.CreateSlicedButton(
            "AiHintButton",
            panelRoot.transform,
            theme != null ? theme.buttonGreen : null,
            new Vector2(154f, 54f),
            new Vector2(-83f, 96f),
            LocalizationService.Get("ailab.hint"),
            19,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.18f, 0.76f, 0.36f, 1f));
        hintBtn.onClick.AddListener(() => RunHint());

        Button autoBtn = UIPopupChrome.CreateSlicedButton(
            "AiAutoPlayButton",
            panelRoot.transform,
            theme != null ? theme.buttonYellow : null,
            new Vector2(154f, 54f),
            new Vector2(83f, 96f),
            LocalizationService.Get("ailab.autoplay_off"),
            18,
            UIPopupChrome.DarkBrown,
            displayFont,
            fallbackColor: new Color(0.98f, 0.76f, 0.22f, 1f));
        autoPlayBtnLabel = autoBtn.GetComponentInChildren<TextMeshProUGUI>(true);
        autoBtn.onClick.AddListener(ToggleAutoPlay);

        Button mazeBtn = UIPopupChrome.CreateSlicedButton(
            "RandomMazeButton",
            panelRoot.transform,
            theme != null ? theme.buttonBlue : null,
            new Vector2(320f, 54f),
            new Vector2(0f, 32f),
            LocalizationService.Get("ailab.random_maze"),
            19,
            Color.white,
            displayFont,
            fallbackColor: new Color(0.55f, 0.30f, 0.80f, 1f));
        mazeBtn.onClick.AddListener(GenerateRuntimeMaze);

        metricsText = UIPopupChrome.CreateText(
            "SolverMetricsText",
            panelRoot.transform,
            "Ready - press AI HINT or AUTO-PLAY.",
            17,
            new Color(0.95f, 0.96f, 1f, 1f),
            uiFont,
            TextAlignmentOptions.TopLeft);
        metricsText.rectTransform.sizeDelta = new Vector2(320f, 118f);
        metricsText.rectTransform.anchoredPosition = new Vector2(0f, -66f);
        metricsText.textWrappingMode = TextWrappingModes.Normal;

        liveGridText = UIPopupChrome.CreateText(
            "LiveGridText",
            panelRoot.transform,
            "Grid: waiting...",
            16,
            new Color(0.84f, 0.94f, 1f, 1f),
            uiFont,
            TextAlignmentOptions.TopLeft);
        liveGridText.rectTransform.sizeDelta = new Vector2(320f, 70f);
        liveGridText.rectTransform.anchoredPosition = new Vector2(0f, -162f);
        liveGridText.textWrappingMode = TextWrappingModes.Normal;

        panelRoot.SetActive(false);
        RefreshLocalizedLabels();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame)
            TogglePanel();

        if (IsPanelOpen)
            UpdateLiveGridInfo();

        if (!autoPlayEnabled) return;

        if (Keyboard.current != null && (
            Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame ||
            Keyboard.current.sKey.wasPressedThisFrame || Keyboard.current.downArrowKey.wasPressedThisFrame ||
            Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame ||
            Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame))
        {
            SetAutoPlay(false);
            return;
        }

        if (VictoryPopupUI.IsVisible || GameOverPopupUI.IsVisible)
        {
            SetAutoPlay(false);
            return;
        }

        if (LevelStartCardUI.IsVisible || SceneLoadingScreen.IsActive) return;

        TrainController3D train = FindAnyObjectByType<TrainController3D>();
        if (train == null || !train.IsReadyForDecision) return;
        if (Time.unscaledTime < nextAutoStepTime) return;

        nextAutoStepTime = Time.unscaledTime + 0.14f;
        if (!TrySolveCurrent(out PureSolverResult result))
        {
            SetAutoPlay(false);
            return;
        }

        if (result.solution.Count > 0)
        {
            Vector3 dir = LiveSimulatorSnapshot.PureDirectionToWorld(result.solution[0]);
            train.SubmitProgrammaticDirection(dir);
        }
    }

    public void TogglePanel()
    {
        if (panelRoot == null) return;
        bool next = !panelRoot.activeSelf;
        panelRoot.SetActive(next);
        if (!next && pathOverlay != null && !autoPlayEnabled)
            pathOverlay.Clear();
    }

    private void CycleAlgorithm()
    {
        selectedAlgorithm = (PureSearchAlgorithm)(((int)selectedAlgorithm + 1) % 4);
        if (algoBtnLabel != null)
            algoBtnLabel.text = GetAlgoText();
    }

    private void ToggleAutoPlay()
    {
        SetAutoPlay(!autoPlayEnabled);
    }

    private void SetAutoPlay(bool enabled)
    {
        autoPlayEnabled = enabled;
        if (autoPlayBtnLabel != null)
        {
            autoPlayBtnLabel.text = LocalizationService.Get(
                autoPlayEnabled ? "ailab.autoplay_on" : "ailab.autoplay_off");
        }
        if (!autoPlayEnabled && pathOverlay != null && !IsPanelOpen)
            pathOverlay.Clear();
    }

    public bool RunHint()
    {
        return TrySolveCurrent(out _);
    }

    private bool TrySolveCurrent(out PureSolverResult result)
    {
        result = null;
        LevelData data = LevelLoader.Instance != null ? LevelLoader.Instance.CurrentLevelData : null;
        TrainController3D train = FindAnyObjectByType<TrainController3D>();
        RuntimeLevelGrid grid = train != null ? train.RuntimeGrid : FindAnyObjectByType<RuntimeLevelGrid>();

        if (!LiveSimulatorSnapshot.TryCapture(data, train, grid, out PureGameplaySimulator sim, out string error))
        {
            if (metricsText != null)
                metricsText.text = error;
            return false;
        }

        result = PureGameplaySolver.SolveFromSimulator(sim, selectedAlgorithm, maxStates: 6000, maxTimeMs: 85);
        if (result.status == PureSolverStatus.SearchLimit && selectedAlgorithm != PureSearchAlgorithm.GreedyDfs)
        {
            PureSolverResult fallback = PureGameplaySolver.SolveFromSimulator(sim, PureSearchAlgorithm.WeightedAStar, maxStates: 8000, maxTimeMs: 85);
            if (fallback.status == PureSolverStatus.SearchLimit)
                fallback = PureGameplaySolver.SolveFromSimulator(sim, PureSearchAlgorithm.GreedyDfs, maxStates: 15000, maxTimeMs: 85);
            if (fallback.status == PureSolverStatus.Solvable)
                result = fallback;
        }

        if (result.status != PureSolverStatus.Solvable || result.solution.Count == 0)
        {
            if (metricsText != null)
                metricsText.text = $"{LocalizationService.Get("ailab.no_solution")}\n({result.status}, {result.expandedNodes} nodes, {result.elapsedMs} ms)";
            if (pathOverlay != null) pathOverlay.Clear();
            return false;
        }

        EnsurePathOverlay();
        pathOverlay.ShowPath(result.fullCellPath, grid, train.pathTrainY, train.bridgeTrainY);

        if (metricsText != null)
        {
            string algoLabel = result.algorithm == selectedAlgorithm
                ? $"{selectedAlgorithm}"
                : $"{selectedAlgorithm} -> {result.algorithm}";
            metricsText.text =
                $"Algo: {algoLabel} | Next: {result.solution[0]}\n" +
                $"Turns: {result.solution.Count} | Cells: {result.traversedSteps}\n" +
                $"Expanded: {result.expandedNodes} | Visited: {result.visitedStates} | {result.elapsedMs} ms";
        }
        return true;
    }

    private void GenerateRuntimeMaze()
    {
        SetAutoPlay(false);
        if (pathOverlay != null) pathOverlay.Clear();

        int seed = Random.Range(1000, 99999);
        if (LoopyTrackMazeGenerator.TryGenerate(seed, 2, 2, true, true, out LevelData level, out PureSolverResult solved))
        {
            if (LevelLoader.Instance != null && LevelLoader.Instance.LoadRuntimeGeneratedLevel(level))
            {
                if (metricsText != null)
                    metricsText.text = $"Procedural Maze #{seed}\nA*: {solved.solution.Count} turns, {solved.traversedSteps} cells ({solved.elapsedMs} ms)";
            }
        }
    }

    private void UpdateLiveGridInfo()
    {
        if (liveGridText == null) return;
        TrainController3D train = FindAnyObjectByType<TrainController3D>();
        RuntimeLevelGrid grid = train != null ? train.RuntimeGrid : FindAnyObjectByType<RuntimeLevelGrid>();
        if (train == null || grid == null)
        {
            liveGridText.text = "Grid: N/A";
            return;
        }

        Vector2Int cell = grid.WorldToCell(train.transform.position);
        bool onBridge = grid.IsBridge(train.transform.position) &&
                        grid.IsOverpassDirection(train.transform.position, train.CurrentDirection);
        List<Vector3> dirs = grid.GetValidDirections(train.transform.position);
        if (dirs.Count > 1)
        {
            var nonBlocked = new List<Vector3>(dirs.Count);
            for (int i = 0; i < dirs.Count; i++)
            {
                if (!grid.LeadsToBlockedCorridorDeadEnd(train.transform.position, dirs[i]))
                    nonBlocked.Add(dirs[i]);
            }
            if (nonBlocked.Count > 0)
                dirs = nonBlocked;
        }
        var dirLabels = new List<string>(dirs.Count);
        for (int i = 0; i < dirs.Count; i++)
            dirLabels.Add(LiveSimulatorSnapshot.WorldDirectionToPure(dirs[i]).ToString());

        liveGridText.text =
            $"Cell: ({cell.x}, {cell.y}) | {(onBridge ? "Overpass" : "Ground")}\n" +
            $"Legal: {string.Join(", ", dirLabels)}";
    }

    private void EnsurePathOverlay()
    {
        if (pathOverlay != null) return;
        GameObject overlayObj = new GameObject("GridPathOverlay3D");
        pathOverlay = overlayObj.AddComponent<GridPathOverlay3D>();
    }

    private string GetAlgoText()
    {
        return $"ALGO: {selectedAlgorithm}";
    }

    private void RefreshLocalizedLabels()
    {
        if (toggleBtnLabel != null)
            toggleBtnLabel.text = LocalizationService.Get("ailab.title");
        if (algoBtnLabel != null)
            algoBtnLabel.text = GetAlgoText();
        if (autoPlayBtnLabel != null)
            autoPlayBtnLabel.text = LocalizationService.Get(autoPlayEnabled ? "ailab.autoplay_on" : "ailab.autoplay_off");
    }
}

