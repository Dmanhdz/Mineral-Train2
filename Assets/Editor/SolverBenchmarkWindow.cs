using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class SolverBenchmarkWindow : EditorWindow
{
    private List<SolverBenchmarkRunner.BenchmarkRow> lastRows;

    [MenuItem("Tools/Mineral Train/Thesis/Export Solver Benchmark (DFS vs BFS vs A* vs WA*)")]
    public static void ShowAndExport()
    {
        ExportReports();
        GetWindow<SolverBenchmarkWindow>("Thesis Solver Benchmark");
    }

    public static void ExportFromBatchmode()
    {
        ExportReports();
        WebGLBuildScript.ConfigureWebGLSettings();
    }

    public static void ExportReportsOnlyBatch()
    {
        ExportReports();
    }

    private static List<SolverBenchmarkRunner.BenchmarkRow> ExportReports()
    {
        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
        var levels = catalog != null ? catalog.levels : new List<LevelData>();
        var rows = SolverBenchmarkRunner.RunAll(levels, 40000, 2000);
        SolverBenchmarkRunner.WriteReports(
            rows,
            "Docs/Thesis_Solver_Benchmark.md",
            "Docs/Thesis_Solver_Benchmark.csv");
        Debug.Log($"[ThesisBenchmark] Exported {rows.Count} level benchmark rows to Docs/Thesis_Solver_Benchmark.md and .csv");
        return rows;
    }

    private void OnGUI()
    {
        GUILayout.Label("Thesis Benchmark: Greedy DFS vs BFS vs A* vs Weighted A*", EditorStyles.boldLabel);
        if (GUILayout.Button("Run & Export Benchmark"))
            lastRows = ExportReports();

        if (lastRows != null)
        {
            EditorGUILayout.LabelField("Benchmark rows exported:", lastRows.Count.ToString());
            foreach (var r in lastRows)
            {
                EditorGUILayout.LabelField(
                    $"L{r.levelNumber:D2}",
                    $"DFS({r.greedyDfs.status}: {r.greedyDfs.solution.Count}t) | BFS({r.bfs.status}: {r.bfs.solution.Count}t) | A*({r.aStar.status}: {r.aStar.traversedSteps}c) | WA*({r.weightedAStar.status}: {r.weightedAStar.traversedSteps}c)");
            }
        }
    }
}
