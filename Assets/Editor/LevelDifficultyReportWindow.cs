using UnityEditor;
using UnityEngine;
using System.Text;

/// <summary>
/// Evaluates and displays difficulty metrics (False Leads, branching factor, state space)
/// to help the designer tune "Order Traps" manually.
/// </summary>
public class LevelDifficultyReportWindow : EditorWindow
{
    private LevelData targetLevel;
    private PureFalseLeadMetrics lastMetrics;

    [MenuItem("Tools/Mineral Train/Level Design/5. Difficulty Report (Order Traps)")]
    public static void ShowWindow()
    {
        GetWindow<LevelDifficultyReportWindow>("Difficulty Report");
    }

    private void OnGUI()
    {
        GUILayout.Label("Difficulty & False Lead Analyzer", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Use this tool to evaluate the complexity of your Order Traps. Note: A high state count doesn't guarantee a hard level if most paths are trivial.", MessageType.Info);

        targetLevel = (LevelData)EditorGUILayout.ObjectField("Target Level", targetLevel, typeof(LevelData), false);

        if (GUILayout.Button("Analyze Difficulty"))
        {
            if (targetLevel != null)
            {
                Analyze(targetLevel);
            }
        }

        if (GUILayout.Button("Analyze ALL Levels (1-15)"))
        {
            AnalyzeAll();
        }

        if (lastMetrics != null)
        {
            EditorGUILayout.Space();
            GUILayout.Label("=== METRICS ===", EditorStyles.boldLabel);
            var m = lastMetrics;
            
            EditorGUILayout.LabelField("Total Solutions Found:", m.solutionCount.ToString() + (m.solutionLimitReached ? " (LIMIT REACHED)" : ""));
            EditorGUILayout.LabelField("Visited States (Complexity):", m.visitedStates.ToString() + (m.searchLimitReached ? " (LIMIT REACHED)" : ""));
            EditorGUILayout.LabelField("Dead End States (Traps):", m.deadEndStates.ToString());
            EditorGUILayout.LabelField("Immediate Failure Branches:", m.immediateFailureBranches.ToString());
            
            float midpointDecisions = m.solutionCount > 0 ? (m.minimumDecisionCount + m.maximumDecisionCount) / 2f : 0;
            EditorGUILayout.LabelField("Midpoint Decisions to Solve:", midpointDecisions.ToString("F1"));
            
            EditorGUILayout.LabelField("Status:", m.status.ToString());
        }
    }

    private void Analyze(LevelData data)
    {
        EditorUtility.DisplayProgressBar("Analyzing", $"Measuring False Leads for {data.levelName}...", 0.5f);
        try
        {
            // Use PureGameplaySolver to measure metrics without modifying the level
            lastMetrics = PureGameplaySolver.MeasureFalseLeads(data, maxStates: 100000, maxSolutions: 256);
            Debug.Log($"[Difficulty] {data.name}: States={lastMetrics.visitedStates}, DeadEnds={lastMetrics.deadEndStates}, Solutions={lastMetrics.solutionCount}");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private void AnalyzeAll()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== DIFFICULTY REPORT ===");
        sb.AppendLine("Level | States | DeadEnds | Solutions | Midpoint Decisions");
        sb.AppendLine("-----------------------------------------------------");
        
        for (int i = 1; i <= 15; i++)
        {
            string path = $"Assets/LevelData/Level_{i:D2}.asset";
            LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            if (data != null && data.UsesFixedPuzzleData)
            {
                var m = PureGameplaySolver.MeasureFalseLeads(data, 100000, 256);
                float midpointDecisions = m.solutionCount > 0 ? (m.minimumDecisionCount + m.maximumDecisionCount) / 2f : 0;
                sb.AppendLine($"Level_{i:D2} | {m.visitedStates,-6}{(m.searchLimitReached ? "*" : " ")} | {m.deadEndStates,-8} | {m.solutionCount,-9}{(m.solutionLimitReached ? "*" : " ")} | {midpointDecisions:F1}");
            }
        }
        
        Debug.Log(sb.ToString());
    }
}
