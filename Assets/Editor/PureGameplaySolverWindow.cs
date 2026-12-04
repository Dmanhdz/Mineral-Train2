using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class PureGameplaySolverWindow : EditorWindow
{
    private LevelData levelData;
    private int maxStates = 100000;
    private int maxSolutions = 128;
    private Vector2 scrollPosition;
    private PureSolverResult result;
    private PureFalseLeadMetrics falseLeadMetrics;

    [MenuItem("Tools/Mineral Train/Validation/2. Validate Level With Solver")]
    public static void ShowWindow()
    {
        GetWindow<PureGameplaySolverWindow>("Level Solver");
    }

    private void OnSelectionChange()
    {
        if (Selection.activeObject is LevelData selected)
        {
            levelData = selected;
            result = null;
            falseLeadMetrics = null;
            Repaint();
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("PURE LEVEL SOLVER", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Core Solvable mode: boosts are excluded. The solver requires fixed mineral waves.",
            MessageType.Info);

        LevelData selected = (LevelData)EditorGUILayout.ObjectField(
            "Level Data",
            levelData,
            typeof(LevelData),
            false);
        if (selected != levelData)
        {
            levelData = selected;
            result = null;
            falseLeadMetrics = null;
        }
        maxStates = EditorGUILayout.IntField("Max states", maxStates);
        maxStates = Mathf.Clamp(maxStates, 1, 1000000);

        if (GUILayout.Button("Validate Level", GUILayout.Height(34f)))
        {
            result = PureGameplaySolver.Validate(levelData, maxStates);
            falseLeadMetrics = null;
        }

        maxSolutions = EditorGUILayout.IntField("False-lead solutions", maxSolutions);
        maxSolutions = Mathf.Clamp(maxSolutions, 1, 512);
        if (GUILayout.Button("Measure False Leads", GUILayout.Height(28f)))
            falseLeadMetrics = PureGameplaySolver.MeasureFalseLeads(levelData, maxStates, maxSolutions);

        if (result == null && falseLeadMetrics == null) return;

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        if (result != null) DrawSolverResult(result);
        if (falseLeadMetrics != null) DrawFalseLeadMetrics(falseLeadMetrics);
        EditorGUILayout.EndScrollView();
    }

    private static void DrawSolverResult(PureSolverResult solverResult)
    {
        Color oldColor = GUI.color;
        GUI.color = GetStatusColor(solverResult.status);
        EditorGUILayout.LabelField(solverResult.status.ToString(), EditorStyles.boldLabel);
        GUI.color = oldColor;
        EditorGUILayout.HelpBox(solverResult.message, GetMessageType(solverResult.status));
        EditorGUILayout.LabelField("Expanded states", solverResult.expandedNodes.ToString());
        EditorGUILayout.LabelField("Visited states", solverResult.visitedStates.ToString());
        EditorGUILayout.LabelField("Max cargo/body", solverResult.maxCargo.ToString());
        EditorGUILayout.LabelField("Dead-end branches", solverResult.deadEndBranches.ToString());

        if (solverResult.solution.Count > 0)
            EditorGUILayout.LabelField("Solution", string.Join(" -> ", solverResult.solution));

        if (solverResult.validationErrors.Count > 0)
        {
            EditorGUILayout.LabelField("Validation errors", EditorStyles.boldLabel);
            foreach (string error in solverResult.validationErrors)
                EditorGUILayout.HelpBox(error, MessageType.Error);
        }
    }

    private static void DrawFalseLeadMetrics(PureFalseLeadMetrics metrics)
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("FALSE-LEAD METRICS", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(metrics.message, GetMessageType(metrics.status));
        EditorGUILayout.LabelField("Winning branches found", metrics.solutionCount.ToString());
        EditorGUILayout.LabelField("Minimum decisions found", metrics.minimumDecisionCount.ToString());
        EditorGUILayout.LabelField("Maximum decisions found", metrics.maximumDecisionCount.ToString());
        EditorGUILayout.LabelField("Branching states", metrics.branchingStates.ToString());
        EditorGUILayout.LabelField("Forced-choice states", metrics.forcedChoiceStates.ToString());
        EditorGUILayout.LabelField("Decision branches checked", metrics.decisionBranches.ToString());
        EditorGUILayout.LabelField("Immediate failure branches", metrics.immediateFailureBranches.ToString());
        EditorGUILayout.LabelField("Dead-end states", metrics.deadEndStates.ToString());
        EditorGUILayout.LabelField("Cycle/rejoin branches", metrics.repeatedStateBranches.ToString());
        EditorGUILayout.LabelField("Max cargo/body", metrics.maxCargo.ToString());
        EditorGUILayout.LabelField("Observed delivery order", metrics.requiredStationOrder ?? "None");
        if (metrics.stationOrders.Count > 1)
        {
            int visibleOrders = Mathf.Min(metrics.stationOrders.Count, 8);
            for (int i = 0; i < visibleOrders; i++)
                EditorGUILayout.LabelField($"  Order {i + 1}", metrics.stationOrders[i]);
            if (metrics.stationOrders.Count > visibleOrders)
                EditorGUILayout.LabelField($"  ... {metrics.stationOrders.Count - visibleOrders} more order(s)");
        }
        EditorGUILayout.LabelField("Expanded states", metrics.expandedNodes.ToString());
        EditorGUILayout.LabelField("Visited states", metrics.visitedStates.ToString());
        if (metrics.searchLimitReached)
            EditorGUILayout.HelpBox("Metric search reached Max states; counts are a bounded sample.", MessageType.Warning);
        if (metrics.solutionLimitReached)
            EditorGUILayout.HelpBox("Metric search reached False-lead solutions; more winning branches may exist.", MessageType.Warning);

        if (metrics.validationErrors.Count > 0)
        {
            foreach (string error in metrics.validationErrors)
                EditorGUILayout.HelpBox(error, MessageType.Error);
        }
    }

    private static Color GetStatusColor(PureSolverStatus status)
    {
        switch (status)
        {
            case PureSolverStatus.Solvable: return new Color(0.20f, 0.75f, 0.28f);
            case PureSolverStatus.Unsolvable: return new Color(0.92f, 0.28f, 0.18f);
            case PureSolverStatus.SearchLimit: return new Color(0.95f, 0.65f, 0.12f);
            default: return Color.white;
        }
    }

    private static MessageType GetMessageType(PureSolverStatus status)
    {
        switch (status)
        {
            case PureSolverStatus.Solvable: return MessageType.Info;
            case PureSolverStatus.Unsolvable: return MessageType.Error;
            case PureSolverStatus.SearchLimit: return MessageType.Warning;
            default: return MessageType.Error;
        }
    }
}
