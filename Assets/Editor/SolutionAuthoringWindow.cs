using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class SolutionAuthoringWindow : EditorWindow
{
    private LevelData levelData;
    private PureGameplaySimulator simulator;
    private PureSolverResult solverResult;
    private readonly List<PureGridDirection> decisions = new List<PureGridDirection>();
    private readonly HashSet<PureGridCell> routeCells = new HashSet<PureGridCell>();
    private Vector2 gridScroll;
    private Vector2 stateScroll;
    private string message = "Select a deterministic LevelData, then initialize the authoring simulator.";
    private int currentWaveIndex;
    private MineralType selectedMineralType = MineralType.Gold;

    [MenuItem("Tools/Mineral Train/Level Design/4. Solution Authoring")]
    public static void ShowWindow()
    {
        GetWindow<SolutionAuthoringWindow>("Solution Authoring");
    }

    private void OnSelectionChange()
    {
        if (Selection.activeObject is LevelData selected && selected != levelData)
        {
            levelData = selected;
            ResetAuthoring();
            Repaint();
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("CORE SOLUTION AUTHORING", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Uses the pure simulator. Boosts are excluded. Save only a route that reaches a real Core win state.",
            MessageType.Info);

        LevelData selected = (LevelData)EditorGUILayout.ObjectField(
            "Level Data",
            levelData,
            typeof(LevelData),
            false);
        if (selected != levelData)
        {
            levelData = selected;
            ResetAuthoring();
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Initialize / Reset", GUILayout.Height(28f)))
            ResetAuthoring();
        using (new EditorGUI.DisabledScope(levelData == null || levelData.authoredCoreSolution == null || levelData.authoredCoreSolution.Count == 0))
        {
            if (GUILayout.Button("Load Saved Solution", GUILayout.Height(28f)))
                LoadSavedSolution();
        }
        using (new EditorGUI.DisabledScope(decisions.Count == 0))
        {
            if (GUILayout.Button("Undo Direction", GUILayout.Height(28f)))
                UndoDirection();
        }
        using (new EditorGUI.DisabledScope(simulator == null || !simulator.IsComplete))
        {
            if (GUILayout.Button("Save Core Solution", GUILayout.Height(28f)))
                SaveCoreSolution();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6f);
        DrawDirectionControls();
        EditorGUILayout.Space(6f);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.BeginVertical(GUILayout.Width(390f));
        DrawWaveAuthoring();
        EditorGUILayout.EndVertical();

        stateScroll = EditorGUILayout.BeginScrollView(stateScroll);
        DrawStatus();
        if (simulator != null)
            DrawState(simulator.State);
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawDirectionControls()
    {
        List<PureGridDirection> available = simulator != null
            ? simulator.GetAvailableDirections()
            : new List<PureGridDirection>();

        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        DrawDirectionButton(PureGridDirection.North, "NORTH", available);
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        DrawDirectionButton(PureGridDirection.West, "WEST", available);
        DrawDirectionButton(PureGridDirection.South, "SOUTH", available);
        DrawDirectionButton(PureGridDirection.East, "EAST", available);
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawDirectionButton(
        PureGridDirection direction,
        string label,
        List<PureGridDirection> available)
    {
        using (new EditorGUI.DisabledScope(simulator == null || !available.Contains(direction)))
        {
            if (GUILayout.Button(label, GUILayout.Width(92f), GUILayout.Height(32f)))
                Advance(direction);
        }
    }

    private void DrawStatus()
    {
        EditorGUILayout.HelpBox(message, GetMessageType());
        EditorGUILayout.LabelField("Decision count", decisions.Count.ToString());
        EditorGUILayout.LabelField("Route cells", routeCells.Count.ToString());

        if (GUILayout.Button("Validate Current Level"))
        {
            solverResult = PureGameplaySolver.Validate(levelData);
            message = solverResult.message;
        }

        if (solverResult != null)
        {
            EditorGUILayout.LabelField("Solver", solverResult.status.ToString());
            EditorGUILayout.LabelField("Expanded", solverResult.expandedNodes.ToString());
            EditorGUILayout.LabelField("Visited", solverResult.visitedStates.ToString());
            EditorGUILayout.LabelField("Dead-end branches", solverResult.deadEndBranches.ToString());
        }
    }

    private void DrawWaveAuthoring()
    {
        EditorGUILayout.LabelField("MINERAL WAVES", EditorStyles.boldLabel);
        if (levelData == null)
        {
            EditorGUILayout.HelpBox("Select a LevelData asset.", MessageType.Info);
            return;
        }

        EnsureWaveArray();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Previous", GUILayout.Width(75f)))
            currentWaveIndex = Mathf.Max(0, currentWaveIndex - 1);
        EditorGUILayout.LabelField(
            $"Wave {currentWaveIndex + 1} / {levelData.fixedWaves.Length}",
            new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter });
        if (GUILayout.Button("Next", GUILayout.Width(75f)))
            currentWaveIndex = Mathf.Min(levelData.fixedWaves.Length - 1, currentWaveIndex + 1);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        selectedMineralType = (MineralType)EditorGUILayout.EnumPopup("Brush", selectedMineralType);
        if (GUILayout.Button("Add Wave", GUILayout.Width(80f)))
            AddWave();
        if (GUILayout.Button("Save Waves", GUILayout.Width(85f)))
        {
            EditorUtility.SetDirty(levelData);
            AssetDatabase.SaveAssets();
            message = "Fixed wave data saved to LevelData.";
        }
        EditorGUILayout.EndHorizontal();

        DrawWaveGrid();
        DrawWaveStats();
    }

    private void DrawWaveGrid()
    {
        string[] rows = GetRows();
        if (rows == null) return;

        Dictionary<PureGridCell, FixedMineralPlacement> placements = GetCurrentPlacements();
        gridScroll = EditorGUILayout.BeginScrollView(gridScroll, GUILayout.Height(470f));
        for (int z = 0; z < rows.Length; z++)
        {
            EditorGUILayout.BeginHorizontal();
            for (int x = 0; x < levelData.gridWidth; x++)
            {
                char cell = rows[z][x];
                PureGridCell gridCell = new PureGridCell(x, z);
                bool isTrack = cell == '0' || cell == '8';
                bool hasMineral = placements.TryGetValue(gridCell, out FixedMineralPlacement placement);

                Color oldColor = GUI.backgroundColor;
                if (hasMineral)
                    GUI.backgroundColor = MineralSpawner3D.GetMineralColor(placement.type);
                else if (routeCells.Contains(gridCell))
                    GUI.backgroundColor = new Color(0.35f, 0.75f, 1f);
                else if (isTrack)
                    GUI.backgroundColor = new Color(0.75f, 0.75f, 0.75f);
                else
                    GUI.backgroundColor = new Color(0.20f, 0.20f, 0.20f);

                string label = hasMineral
                    ? placement.type.ToString().Substring(0, 1)
                    : (cell == '8' ? "T" : "");
                using (new EditorGUI.DisabledScope(!isTrack))
                {
                    if (GUILayout.Button(label, GUILayout.Width(25f), GUILayout.Height(25f)))
                        ToggleMineral(x, z);
                }
                GUI.backgroundColor = oldColor;
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawWaveStats()
    {
        Dictionary<MineralType, int> counts = new Dictionary<MineralType, int>();
        foreach (MineralWavePlacement wave in levelData.fixedWaves)
        {
            if (wave == null || wave.placements == null) continue;
            foreach (FixedMineralPlacement placement in wave.placements)
            {
                if (!counts.ContainsKey(placement.type)) counts[placement.type] = 0;
                counts[placement.type]++;
            }
        }

        EditorGUILayout.LabelField("Total authored minerals", Sum(counts).ToString());
        foreach (KeyValuePair<MineralType, int> entry in counts)
            EditorGUILayout.LabelField(entry.Key.ToString(), entry.Value.ToString());
    }

    private void DrawState(PureGameplayState state)
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("SIMULATOR STATE", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Head", $"{state.headCell} / {state.direction}");
        EditorGUILayout.LabelField("Cargo / Body", $"{state.cargo.Count} / {state.bodySegments.Count}");
        EditorGUILayout.LabelField("Remaining minerals", state.remainingMinerals.Count.ToString());
        EditorGUILayout.LabelField("Current wave", (state.currentWaveIndex + 1).ToString());
        EditorGUILayout.LabelField("Complete", state.isComplete.ToString());
        EditorGUILayout.LabelField("Game Over", state.isGameOver.ToString());
        if (state.cargo.Count > 0)
            EditorGUILayout.LabelField("Cargo", string.Join(" -> ", state.cargo));
    }

    private void ResetAuthoring()
    {
        simulator = null;
        solverResult = null;
        decisions.Clear();
        routeCells.Clear();
        message = "Select a deterministic LevelData, then initialize the authoring simulator.";
        if (levelData != null)
            InitializeSimulator();
    }

    private void InitializeSimulator()
    {
        simulator = null;
        decisions.Clear();
        routeCells.Clear();
        solverResult = null;

        if (!PureGameplaySimulator.TryCreate(
                levelData,
                out PureGameplaySimulator created,
                out List<string> errors))
        {
            message = errors.Count > 0 ? string.Join("\n", errors) : "Simulator initialization failed.";
            return;
        }

        simulator = created;
        message = $"Initialized Level {levelData.levelNumber}. Choose a legal direction.";
    }

    private void LoadSavedSolution()
    {
        InitializeSimulator();
        if (simulator == null || levelData.authoredCoreSolution == null) return;
        foreach (PureGridDirection direction in levelData.authoredCoreSolution)
        {
            if (!Advance(direction)) break;
        }
        message = simulator.IsComplete
            ? "Saved Core solution replayed successfully."
            : "Saved solution did not reach a complete state.";
    }

    private bool Advance(PureGridDirection direction)
    {
        if (simulator == null) return false;
        PureMoveResult result = simulator.TryAdvance(direction);
        if (!result.accepted)
        {
            message = result.message;
            return false;
        }

        decisions.Add(direction);
        foreach (PureGridCell cell in result.traversedCells)
            routeCells.Add(cell);
        message =
            $"{direction}: {result.stopReason}\n" +
            $"From {result.startCell} to {result.endCell}\n" +
            $"Collected {result.collectedMinerals.Count}, delivered {result.deliveredCount}.\n" +
            result.message;
        return true;
    }

    private void UndoDirection()
    {
        if (decisions.Count == 0) return;
        decisions.RemoveAt(decisions.Count - 1);
        ReplayDecisions();
    }

    private void ReplayDecisions()
    {
        List<PureGridDirection> replay = new List<PureGridDirection>(decisions);
        InitializeSimulator();
        foreach (PureGridDirection direction in replay)
        {
            if (!Advance(direction)) break;
        }
    }

    private void SaveCoreSolution()
    {
        if (levelData == null || simulator == null || !simulator.IsComplete) return;

        // Try to replay the current decisions to ensure they are still valid
        if (LevelCertificationService.ReplaySolution(levelData, decisions, out string msg))
        {
            Undo.RecordObject(levelData, "Save Core Solution");
            levelData.authoredCoreSolution = new List<PureGridDirection>(decisions);
            
            // Re-certify immediately since we have a valid complete solution
            var certResult = LevelCertificationService.Certify(levelData);
            if (certResult.status == LevelCertificationService.CertificationStatus.Valid)
            {
                LevelCertificationService.WriteCertification(levelData, certResult);
                message = $"Core solution saved and level certified!\n{certResult.message}";
            }
            else
            {
                message = $"Saved to authoredCoreSolution, but could not certify: {certResult.message}";
                EditorUtility.SetDirty(levelData);
            }
            AssetDatabase.SaveAssets();
        }
        else
        {
            message = $"Cannot save solution: replay failed. {msg}";
            Debug.LogError(message);
        }
    }

    private void AddWave()
    {
        List<MineralWavePlacement> waves = new List<MineralWavePlacement>(levelData.fixedWaves ?? new MineralWavePlacement[0])
        {
            new MineralWavePlacement { placements = new FixedMineralPlacement[0] }
        };
        Undo.RecordObject(levelData, "Add Mineral Wave");
        levelData.fixedWaves = waves.ToArray();
        currentWaveIndex = waves.Count - 1;
        EditorUtility.SetDirty(levelData);
    }

    private void EnsureWaveArray()
    {
        if (levelData.fixedWaves == null || levelData.fixedWaves.Length == 0)
        {
            levelData.fixedWaves = new[]
            {
                new MineralWavePlacement { placements = new FixedMineralPlacement[0] }
            };
        }
        currentWaveIndex = Mathf.Clamp(currentWaveIndex, 0, levelData.fixedWaves.Length - 1);
    }

    private void ToggleMineral(int x, int z)
    {
        EnsureWaveArray();
        List<FixedMineralPlacement> placements = new List<FixedMineralPlacement>(
            levelData.fixedWaves[currentWaveIndex].placements ?? new FixedMineralPlacement[0]);
        int existing = placements.FindIndex(item => item.x == x && item.z == z);
        Undo.RecordObject(levelData, "Edit Fixed Mineral Wave");
        if (existing >= 0)
            placements.RemoveAt(existing);
        else
            placements.Add(new FixedMineralPlacement { x = x, z = z, type = selectedMineralType });
        levelData.fixedWaves[currentWaveIndex].placements = placements.ToArray();
        EditorUtility.SetDirty(levelData);
        solverResult = null;
        message = "Wave edited. Re-initialize the simulator to test the new placement.";
    }

    private Dictionary<PureGridCell, FixedMineralPlacement> GetCurrentPlacements()
    {
        Dictionary<PureGridCell, FixedMineralPlacement> lookup =
            new Dictionary<PureGridCell, FixedMineralPlacement>();
        if (levelData == null || levelData.fixedWaves == null || levelData.fixedWaves.Length == 0)
            return lookup;
        FixedMineralPlacement[] placements = levelData.fixedWaves[currentWaveIndex].placements;
        if (placements == null) return lookup;
        foreach (FixedMineralPlacement placement in placements)
            lookup[new PureGridCell(placement.x, placement.z)] = placement;
        return lookup;
    }

    private string[] GetRows()
    {
        if (levelData == null || string.IsNullOrEmpty(levelData.mazeDataString))
            return null;
        string[] rows = levelData.mazeDataString.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (rows.Length != levelData.gridLength)
        {
            EditorGUILayout.HelpBox("The maze must contain exactly 21 rows.", MessageType.Error);
            return null;
        }
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = rows[i].Trim();
            if (rows[i].Length != levelData.gridWidth)
            {
                EditorGUILayout.HelpBox($"Row {i} must contain exactly {levelData.gridWidth} cells.", MessageType.Error);
                return null;
            }
        }
        return rows;
    }

    private static int Sum(Dictionary<MineralType, int> counts)
    {
        int total = 0;
        foreach (int value in counts.Values) total += value;
        return total;
    }

    private static MessageType GetMessageType()
    {
        return MessageType.None;
    }
}
