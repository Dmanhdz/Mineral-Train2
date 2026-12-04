using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class PureGameplaySimulatorWindow : EditorWindow
{
    private LevelData levelData;
    private PureGameplaySimulator simulator;
    private Vector2 scrollPosition;
    private string lastResult = "Select a deterministic LevelData and initialize the simulator.";

    [MenuItem("Tools/Mineral Train/Validation/1. Pure Gameplay Simulator")]
    public static void ShowWindow()
    {
        GetWindow<PureGameplaySimulatorWindow>("Pure Simulator");
    }

    private void OnSelectionChange()
    {
        if (Selection.activeObject is LevelData selected && selected != levelData)
        {
            levelData = selected;
            simulator = null;
            lastResult = "Selection changed. Initialize the simulator.";
            Repaint();
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("PURE GAMEPLAY SIMULATOR", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "No scene, GameObject, animation or Physics is used. Boosts are intentionally excluded (Core Solvable mode).",
            MessageType.Info);

        LevelData selected = (LevelData)EditorGUILayout.ObjectField(
            "Level Data",
            levelData,
            typeof(LevelData),
            false);
        if (selected != levelData)
        {
            levelData = selected;
            simulator = null;
            lastResult = "Level changed. Initialize the simulator.";
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Initialize / Reset", GUILayout.Height(32f))) InitializeSimulator();
        using (new EditorGUI.DisabledScope(simulator == null))
        {
            if (GUILayout.Button("Copy State Key", GUILayout.Height(32f)))
                EditorGUIUtility.systemCopyBuffer = simulator.GetStateKey();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8f);
        DrawDirectionControls();
        EditorGUILayout.Space(8f);

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        EditorGUILayout.HelpBox(lastResult, MessageType.None);
        if (simulator != null) DrawState(simulator.State);
        EditorGUILayout.EndScrollView();
    }

    private void InitializeSimulator()
    {
        simulator = null;
        if (!PureGameplaySimulator.TryCreate(
                levelData,
                out PureGameplaySimulator created,
                out List<string> errors))
        {
            lastResult = errors.Count > 0
                ? string.Join("\n", errors)
                : "Simulator initialization failed without an error message.";
            return;
        }

        simulator = created;
        lastResult = $"Initialized Level {levelData.levelNumber}. Choose a legal direction.";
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
            if (GUILayout.Button(label, GUILayout.Width(100f), GUILayout.Height(42f)))
                Advance(direction);
        }
    }

    private void Advance(PureGridDirection direction)
    {
        PureMoveResult result = simulator.TryAdvance(direction);
        lastResult =
            $"{direction}: {result.stopReason}\n" +
            $"From {result.startCell} to {result.endCell}\n" +
            $"Cells: {string.Join(" -> ", result.traversedCells)}\n" +
            $"Collected: {result.collectedMinerals.Count}, Delivered: {result.deliveredCount}\n" +
            result.message;
    }

    private static void DrawState(PureGameplayState state)
    {
        EditorGUILayout.LabelField("STATE", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Head", $"{state.headCell} / {state.direction}");
        EditorGUILayout.LabelField("Layer", state.headIsOverpass ? "Overpass" : "Path / Underpass");
        EditorGUILayout.LabelField("Decision Moves", state.moves.ToString());
        EditorGUILayout.LabelField("Cargo / Body", $"{state.cargo.Count} / {state.bodySegments.Count}");
        EditorGUILayout.LabelField("Remaining Minerals", state.remainingMinerals.Count.ToString());
        EditorGUILayout.LabelField("Current Wave", (state.currentWaveIndex + 1).ToString());
        EditorGUILayout.LabelField("Stations", state.stations.Count.ToString());
        
        EditorGUILayout.LabelField("Complete", state.isComplete.ToString());
        EditorGUILayout.LabelField("Game Over", state.isGameOver.ToString());

        if (state.cargo.Count > 0)
            EditorGUILayout.LabelField("Cargo Order", string.Join(" -> ", state.cargo));

        foreach (KeyValuePair<PureGridCell, PureStationRuntimeState> entry in state.stations)
        {
            PureStationRuntimeState station = entry.Value;
            string boat = station.IsFinished
                ? "Finished"
                : $"Boat {station.currentBoatIndex + 1}/{station.boats.Count}, " +
                  $"{station.boats[station.currentBoatIndex].type} {station.currentBoatLoad}/" +
                  station.boats[station.currentBoatIndex].capacity;
            EditorGUILayout.LabelField($"Station {entry.Key}", boat);
        }
    }
}

