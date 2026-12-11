using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ThesisGridAlgorithmsEditModeTests
{
    [Test]
    public void MinPriorityQueue_DequeuesInAscendingOrderWithDuplicates()
    {
        var pq = new MinPriorityQueue<string, long>(4);
        pq.Enqueue("c", 30);
        pq.Enqueue("a1", 10);
        pq.Enqueue("b", 20);
        pq.Enqueue("a2", 10);
        pq.Enqueue("d", 5);

        Assert.AreEqual(5, pq.Count);
        Assert.AreEqual("d", pq.Dequeue());
        long p1 = 0, p2 = 0;
        Assert.IsTrue(pq.TryDequeue(out _, out p1));
        Assert.IsTrue(pq.TryDequeue(out _, out p2));
        Assert.AreEqual(10, p1);
        Assert.AreEqual(10, p2);
        Assert.AreEqual("b", pq.Dequeue());
        Assert.AreEqual("c", pq.Dequeue());
        Assert.AreEqual(0, pq.Count);
    }

    [Test]
    public void Solver_BfsAndAStar_ProduceOptimalReplayableSolutions()
    {
        int[] testLevels = { 1, 3, 5, 12, 14 };
        foreach (int levelNum in testLevels)
        {
            string path = $"Assets/LevelData/Level_{levelNum:D2}.asset";
            LevelData level = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            Assert.IsNotNull(level, $"Missing {path}");

            PureSolverResult dfs = PureGameplaySolver.Solve(level, PureSearchAlgorithm.GreedyDfs, 30000, 3000);
            PureSolverResult bfs = PureGameplaySolver.Solve(level, PureSearchAlgorithm.Bfs, 30000, 3000);
            PureSolverResult astar = PureGameplaySolver.Solve(level, PureSearchAlgorithm.AStar, 30000, 3000);
            PureSolverResult wastar = PureGameplaySolver.Solve(level, PureSearchAlgorithm.WeightedAStar, 30000, 3000);

            Assert.AreEqual(PureSolverStatus.Solvable, dfs.status, $"DFS failed on {path}");
            Assert.AreEqual(PureSolverStatus.Solvable, bfs.status, $"BFS failed on {path}");
            Assert.AreEqual(PureSolverStatus.Solvable, astar.status, $"A* failed on {path}");
            Assert.AreEqual(PureSolverStatus.Solvable, wastar.status, $"WeightedA* failed on {path}");

            Assert.LessOrEqual(bfs.solution.Count, dfs.solution.Count, $"BFS turns must be <= DFS turns on {path}");
            Assert.LessOrEqual(astar.traversedSteps, dfs.traversedSteps, $"A* cells must be <= DFS cells on {path}");
            Assert.Greater(astar.fullCellPath.Count, 1, $"A* fullCellPath empty on {path}");

            AssertSolutionReplaysCleanly(level, bfs.solution, $"BFS {path}");
            AssertSolutionReplaysCleanly(level, astar.solution, $"A* {path}");
            AssertSolutionReplaysCleanly(level, wastar.solution, $"WeightedA* {path}");
        }

        int[] deepLevels = { 10, 11, 15 };
        foreach (int deepNum in deepLevels)
        {
            string deepPath = $"Assets/LevelData/Level_{deepNum:D2}.asset";
            LevelData deepLevel = AssetDatabase.LoadAssetAtPath<LevelData>(deepPath);
            Assert.IsNotNull(deepLevel, $"Missing {deepPath}");
            PureSolverResult deepDfs = PureGameplaySolver.Solve(deepLevel, PureSearchAlgorithm.GreedyDfs, 30000, 2000);
            PureSolverResult deepWAStar = PureGameplaySolver.Solve(deepLevel, PureSearchAlgorithm.WeightedAStar, 30000, 2000);
            Assert.AreEqual(PureSolverStatus.Solvable, deepDfs.status, $"Deep {deepPath} DFS failed.");
            Assert.AreEqual(PureSolverStatus.Solvable, deepWAStar.status, $"Deep {deepPath} WeightedA* failed.");
            AssertSolutionReplaysCleanly(deepLevel, deepWAStar.solution, $"WeightedA* {deepPath}");
        }
    }

    [Test]
    public void LoopyTrackMazeGenerator_ProducesValidAndAStarSolvableMazes()
    {
        for (int seed = 101; seed <= 105; seed++)
        {
            bool generated = LoopyTrackMazeGenerator.TryGenerate(
                seed,
                boatCount: 2,
                colorCount: 2,
                allowBridges: true,
                allowGates: true,
                out LevelData level,
                out PureSolverResult solved);

            Assert.IsTrue(generated, $"Failed to generate maze for seed {seed}");
            Assert.IsNotNull(level);
            Assert.IsNotNull(solved);
            Assert.AreEqual(PureSolverStatus.Solvable, solved.status);

            try
            {
                List<string> errors = LevelDataValidation.ValidateReady(level);
                Assert.AreEqual(0, errors.Count, $"Seed {seed} validation errors: {string.Join(", ", errors)}");
                AssertSolutionReplaysCleanly(level, solved.solution, $"ProcSeed {seed}");
            }
            finally
            {
                Object.DestroyImmediate(level);
            }
        }
    }

    private static void AssertSolutionReplaysCleanly(LevelData level, List<PureGridDirection> directions, string label)
    {
        Assert.IsTrue(PureGameplaySimulator.TryCreate(level, out PureGameplaySimulator sim, out List<string> errors),
            $"{label} simulator create failed: {string.Join(", ", errors)}");
        for (int i = 0; i < directions.Count; i++)
        {
            PureMoveResult move = sim.TryAdvance(directions[i]);
            Assert.IsTrue(move.accepted, $"{label} rejected move {i} ({directions[i]}): {move.message}");
        }
        Assert.IsTrue(sim.IsComplete, $"{label} did not reach completion after {directions.Count} moves.");
    }
}

