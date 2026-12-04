using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>
/// Compares GreedyDFS, BFS, A*, and Weighted A* across a list of LevelData assets
/// and exports Markdown + CSV benchmark tables for graduation thesis analysis.
/// </summary>
public static class SolverBenchmarkRunner
{
    public sealed class BenchmarkRow
    {
        public string levelName;
        public int levelNumber;
        public PureSolverResult greedyDfs;
        public PureSolverResult bfs;
        public PureSolverResult aStar;
        public PureSolverResult weightedAStar;
    }

    public static List<BenchmarkRow> RunAll(IEnumerable<LevelData> levels, int maxStates = 40000, int maxTimeMs = 2000)
    {
        var rows = new List<BenchmarkRow>();
        if (levels == null) return rows;

        foreach (LevelData level in levels)
        {
            if (level == null || !level.UsesFixedPuzzleData) continue;

            rows.Add(new BenchmarkRow
            {
                levelName = string.IsNullOrEmpty(level.levelName) ? level.name : level.levelName,
                levelNumber = level.levelNumber,
                greedyDfs = PureGameplaySolver.Solve(level, PureSearchAlgorithm.GreedyDfs, maxStates, maxTimeMs),
                bfs = PureGameplaySolver.Solve(level, PureSearchAlgorithm.Bfs, maxStates, maxTimeMs),
                aStar = PureGameplaySolver.Solve(level, PureSearchAlgorithm.AStar, maxStates, maxTimeMs),
                weightedAStar = PureGameplaySolver.Solve(level, PureSearchAlgorithm.WeightedAStar, maxStates, maxTimeMs)
            });
        }

        return rows;
    }

    public static void WriteReports(IReadOnlyList<BenchmarkRow> rows, string markdownPath, string csvPath)
    {
        var md = new StringBuilder();
        md.AppendLine("# Thesis Solver Benchmark: Greedy DFS vs BFS vs A* vs Weighted A*");
        md.AppendLine();
        md.AppendLine("| Level | DFS Status | DFS Turns | DFS Cells | DFS Exp | DFS ms | BFS Status | BFS Turns | BFS Cells | BFS Exp | BFS ms | A* Status | A* Turns | A* Cells | A* Exp | A* ms | WA* Status | WA* Turns | WA* Cells | WA* Exp | WA* ms |");
        md.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");

        var csv = new StringBuilder();
        csv.AppendLine("Level,DFS_Status,DFS_Turns,DFS_Cells,DFS_Expanded,DFS_Visited,DFS_Ms,BFS_Status,BFS_Turns,BFS_Cells,BFS_Expanded,BFS_Visited,BFS_Ms,AStar_Status,AStar_Turns,AStar_Cells,AStar_Expanded,AStar_Visited,AStar_Ms,WAStar_Status,WAStar_Turns,WAStar_Cells,WAStar_Expanded,WAStar_Visited,WAStar_Ms");

        foreach (BenchmarkRow r in rows)
        {
            string label = $"L{r.levelNumber:D2}";
            md.AppendLine(
                $"| {label} | {r.greedyDfs.status} | {r.greedyDfs.solution.Count} | {r.greedyDfs.traversedSteps} | {r.greedyDfs.expandedNodes} | {r.greedyDfs.elapsedMs} " +
                $"| {r.bfs.status} | {r.bfs.solution.Count} | {r.bfs.traversedSteps} | {r.bfs.expandedNodes} | {r.bfs.elapsedMs} " +
                $"| {r.aStar.status} | {r.aStar.solution.Count} | {r.aStar.traversedSteps} | {r.aStar.expandedNodes} | {r.aStar.elapsedMs} " +
                $"| {r.weightedAStar.status} | {r.weightedAStar.solution.Count} | {r.weightedAStar.traversedSteps} | {r.weightedAStar.expandedNodes} | {r.weightedAStar.elapsedMs} |");

            csv.AppendLine(
                $"{label},{r.greedyDfs.status},{r.greedyDfs.solution.Count},{r.greedyDfs.traversedSteps},{r.greedyDfs.expandedNodes},{r.greedyDfs.visitedStates},{r.greedyDfs.elapsedMs}," +
                $"{r.bfs.status},{r.bfs.solution.Count},{r.bfs.traversedSteps},{r.bfs.expandedNodes},{r.bfs.visitedStates},{r.bfs.elapsedMs}," +
                $"{r.aStar.status},{r.aStar.solution.Count},{r.aStar.traversedSteps},{r.aStar.expandedNodes},{r.aStar.visitedStates},{r.aStar.elapsedMs}," +
                $"{r.weightedAStar.status},{r.weightedAStar.solution.Count},{r.weightedAStar.traversedSteps},{r.weightedAStar.expandedNodes},{r.weightedAStar.visitedStates},{r.weightedAStar.elapsedMs}");
        }

        string mdDir = Path.GetDirectoryName(markdownPath);
        if (!string.IsNullOrEmpty(mdDir)) Directory.CreateDirectory(mdDir);
        string csvDir = Path.GetDirectoryName(csvPath);
        if (!string.IsNullOrEmpty(csvDir)) Directory.CreateDirectory(csvDir);

        File.WriteAllText(markdownPath, md.ToString(), Encoding.UTF8);
        File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8);
    }
}
