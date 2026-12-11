using System;
using System.Collections.Generic;
using System.Diagnostics;

public enum PureSolverStatus
{
    InvalidData,
    Solvable,
    Unsolvable,
    SearchLimit
}

public enum PureSearchAlgorithm
{
    GreedyDfs = 0,
    Bfs = 1,
    AStar = 2,
    WeightedAStar = 3
}

public sealed class PureSolverResult
{
    public PureSolverStatus status;
    public PureSearchAlgorithm algorithm;
    public string message;
    public int expandedNodes;
    public int visitedStates;
    public int maxCargo;
    public int deadEndBranches;
    public int traversedSteps;
    public long elapsedMs;
    public readonly List<PureGridDirection> solution = new List<PureGridDirection>();
    public readonly List<PureGridCell> fullCellPath = new List<PureGridCell>();
    public readonly List<string> validationErrors = new List<string>();
}

public sealed class PureFalseLeadMetrics
{
    public PureSolverStatus status;
    public string message;
    public int expandedNodes;
    public int visitedStates;
    public int solutionCount;
    public int minimumDecisionCount = -1;
    public int maximumDecisionCount = -1;
    public int maxCargo;
    public int deadEndBranches;
    public int decisionBranches;
    public int branchingStates;
    public int forcedChoiceStates;
    public int deadEndStates;
    public int repeatedStateBranches;
    public int failedBranchCount;
    public int maxFailureCargo;
    public int immediateFailureBranches;
    public bool searchLimitReached;
    public bool solutionLimitReached;
    public string requiredStationOrder;
    public readonly List<string> stationOrders = new List<string>();
    public readonly List<string> validationErrors = new List<string>();
}

public static class PureGameplaySolver
{
    private sealed class SearchNode
    {
        public readonly PureGameplaySimulator simulator;
        public readonly List<PureGridDirection> decisions;
        public readonly List<PureGridCell> cellPath;
        public readonly int depth;
        public readonly int traversedSteps;

        public SearchNode(
            PureGameplaySimulator simulator,
            List<PureGridDirection> decisions,
            List<PureGridCell> cellPath,
            int depth,
            int traversedSteps)
        {
            this.simulator = simulator;
            this.decisions = decisions;
            this.cellPath = cellPath;
            this.depth = depth;
            this.traversedSteps = traversedSteps;
        }
    }

    private sealed class SearchCandidate
    {
        public readonly SearchNode node;
        public readonly long priority;

        public SearchCandidate(SearchNode node, long priority)
        {
            this.node = node;
            this.priority = priority;
        }
    }

    private sealed class MetricsSearchNode
    {
        public readonly PureGameplaySimulator simulator;
        public readonly List<PureGridDirection> decisions;
        public readonly List<PureGridCell> stationOrder;

        public MetricsSearchNode(
            PureGameplaySimulator simulator,
            List<PureGridDirection> decisions,
            List<PureGridCell> stationOrder)
        {
            this.simulator = simulator;
            this.decisions = decisions;
            this.stationOrder = stationOrder;
        }
    }

    private sealed class MetricsCandidate
    {
        public readonly MetricsSearchNode node;
        public readonly long priority;

        public MetricsCandidate(MetricsSearchNode node, long priority)
        {
            this.node = node;
            this.priority = priority;
        }
    }

    public static PureSolverResult Validate(LevelData data, int maxStates = 100000)
    {
        return Solve(data, PureSearchAlgorithm.GreedyDfs, maxStates);
    }

    public static PureSolverResult Solve(
        LevelData data,
        PureSearchAlgorithm algorithm,
        int maxStates = 100000,
        int maxTimeMs = 0)
    {
        if (!PureGameplaySimulator.TryCreate(
                data,
                out PureGameplaySimulator initial,
                out List<string> errors))
        {
            PureSolverResult invalid = new PureSolverResult
            {
                status = PureSolverStatus.InvalidData,
                algorithm = algorithm,
                message = "Level data cannot be simulated."
            };
            invalid.validationErrors.AddRange(errors);
            return invalid;
        }

        return SolveFromSimulator(initial, algorithm, maxStates, maxTimeMs);
    }

    public static PureSolverResult SolveFromSimulator(
        PureGameplaySimulator initial,
        PureSearchAlgorithm algorithm,
        int maxStates = 50000,
        int maxTimeMs = 0)
    {
        PureSolverResult result = new PureSolverResult { algorithm = algorithm };
        if (initial == null)
        {
            result.status = PureSolverStatus.InvalidData;
            result.message = "Simulator is null.";
            return result;
        }

        if (maxStates < 1) maxStates = 1;
        Stopwatch sw = Stopwatch.StartNew();

        List<PureGridCell> initialCells = new List<PureGridCell> { initial.HeadCell };
        SearchNode root = new SearchNode(initial, new List<PureGridDirection>(), initialCells, 0, 0);
        result.maxCargo = initial.CargoCount;

        if (algorithm == PureSearchAlgorithm.AStar || algorithm == PureSearchAlgorithm.WeightedAStar)
            RunAStar(root, maxStates, maxTimeMs, sw, algorithm == PureSearchAlgorithm.WeightedAStar, result);
        else if (algorithm == PureSearchAlgorithm.Bfs)
            RunBfs(root, maxStates, maxTimeMs, sw, result);
        else
            RunGreedyDfs(root, maxStates, maxTimeMs, sw, result);

        sw.Stop();
        result.elapsedMs = sw.ElapsedMilliseconds;
        return result;
    }

    private static bool HitBudget(int expandedNodes, int maxStates, int maxTimeMs, Stopwatch sw)
    {
        if (expandedNodes >= maxStates) return true;
        return maxTimeMs > 0 && (expandedNodes & 63) == 0 && sw.ElapsedMilliseconds >= maxTimeMs;
    }

    private static void CompleteResult(PureSolverResult result, SearchNode node, int visitedCount)
    {
        result.status = PureSolverStatus.Solvable;
        result.message = "A valid solution was found.";
        result.solution.AddRange(node.decisions);
        result.fullCellPath.AddRange(node.cellPath);
        result.traversedSteps = node.traversedSteps;
        result.visitedStates = visitedCount;
    }

    private static List<PureGridCell> AppendCells(List<PureGridCell> parentPath, List<PureGridCell> traversed)
    {
        List<PureGridCell> next = new List<PureGridCell>(parentPath.Count + traversed.Count);
        next.AddRange(parentPath);
        next.AddRange(traversed);
        return next;
    }

    private static void RunGreedyDfs(SearchNode root, int maxStates, int maxTimeMs, Stopwatch sw, PureSolverResult result)
    {
        Stack<SearchNode> pending = new Stack<SearchNode>();
        HashSet<string> visited = new HashSet<string>();
        pending.Push(root);
        visited.Add(root.simulator.GetStateKey());

        while (pending.Count > 0)
        {
            if (HitBudget(result.expandedNodes, maxStates, maxTimeMs, sw))
            {
                result.status = PureSolverStatus.SearchLimit;
                result.message = $"Search limit reached at {result.expandedNodes} states.";
                result.visitedStates = visited.Count;
                return;
            }

            SearchNode node = pending.Pop();
            result.expandedNodes++;
            result.maxCargo = Math.Max(result.maxCargo, node.simulator.CargoCount);

            if (node.simulator.IsComplete)
            {
                CompleteResult(result, node, visited.Count);
                return;
            }

            List<PureGridDirection> directions = node.simulator.GetAvailableDirections();
            if (directions.Count == 0)
            {
                result.deadEndBranches++;
                continue;
            }

            List<SearchCandidate> candidates = new List<SearchCandidate>(directions.Count);
            foreach (PureGridDirection direction in directions)
            {
                PureGameplaySimulator branch = node.simulator.Clone();
                PureMoveResult move = branch.TryAdvance(direction);
                if (!move.accepted)
                {
                    result.deadEndBranches++;
                    continue;
                }

                List<PureGridDirection> branchPath = new List<PureGridDirection>(node.decisions) { direction };
                List<PureGridCell> branchCells = AppendCells(node.cellPath, move.traversedCells);
                int branchSteps = node.traversedSteps + move.traversedCells.Count;
                result.maxCargo = Math.Max(result.maxCargo, branch.CargoCount);

                if (branch.IsComplete)
                {
                    SearchNode winNode = new SearchNode(branch, branchPath, branchCells, node.depth + 1, branchSteps);
                    CompleteResult(result, winNode, visited.Count);
                    return;
                }

                if (branch.IsGameOver)
                {
                    result.deadEndBranches++;
                    continue;
                }

                string stateKey = branch.GetStateKey();
                if (visited.Add(stateKey))
                {
                    SearchNode branchNode = new SearchNode(branch, branchPath, branchCells, node.depth + 1, branchSteps);
                    candidates.Add(new SearchCandidate(
                        branchNode,
                        CalculatePriority(node.simulator, branch, move, direction)));
                }
            }

            // Stack pops the last item, so push the least promising branch first.
            candidates.Sort((left, right) => left.priority.CompareTo(right.priority));
            foreach (SearchCandidate candidate in candidates)
                pending.Push(candidate.node);
        }

        result.status = PureSolverStatus.Unsolvable;
        result.message = "No winning state is reachable from the initial state.";
        result.visitedStates = visited.Count;
    }

    private static void RunBfs(SearchNode root, int maxStates, int maxTimeMs, Stopwatch sw, PureSolverResult result)
    {
        Queue<SearchNode> pending = new Queue<SearchNode>();
        HashSet<string> visited = new HashSet<string>();
        pending.Enqueue(root);
        visited.Add(root.simulator.GetStateKey());

        while (pending.Count > 0)
        {
            if (HitBudget(result.expandedNodes, maxStates, maxTimeMs, sw))
            {
                result.status = PureSolverStatus.SearchLimit;
                result.message = $"Search limit reached at {result.expandedNodes} states.";
                result.visitedStates = visited.Count;
                return;
            }

            SearchNode node = pending.Dequeue();
            result.expandedNodes++;
            result.maxCargo = Math.Max(result.maxCargo, node.simulator.CargoCount);

            if (node.simulator.IsComplete)
            {
                CompleteResult(result, node, visited.Count);
                return;
            }

            List<PureGridDirection> directions = node.simulator.GetAvailableDirections();
            if (directions.Count == 0)
            {
                result.deadEndBranches++;
                continue;
            }

            foreach (PureGridDirection direction in directions)
            {
                PureGameplaySimulator branch = node.simulator.Clone();
                PureMoveResult move = branch.TryAdvance(direction);
                if (!move.accepted || branch.IsGameOver)
                {
                    result.deadEndBranches++;
                    continue;
                }

                List<PureGridDirection> branchPath = new List<PureGridDirection>(node.decisions) { direction };
                List<PureGridCell> branchCells = AppendCells(node.cellPath, move.traversedCells);
                int branchSteps = node.traversedSteps + move.traversedCells.Count;
                result.maxCargo = Math.Max(result.maxCargo, branch.CargoCount);

                string stateKey = branch.GetStateKey();
                if (visited.Add(stateKey))
                {
                    SearchNode branchNode = new SearchNode(branch, branchPath, branchCells, node.depth + 1, branchSteps);
                    if (branch.IsComplete)
                    {
                        CompleteResult(result, branchNode, visited.Count);
                        return;
                    }
                    pending.Enqueue(branchNode);
                }
            }
        }

        result.status = PureSolverStatus.Unsolvable;
        result.message = "No winning state is reachable from the initial state.";
        result.visitedStates = visited.Count;
    }

    private static void RunAStar(SearchNode root, int maxStates, int maxTimeMs, Stopwatch sw, bool weighted, PureSolverResult result)
    {
        MinPriorityQueue<SearchNode, long> open = new MinPriorityQueue<SearchNode, long>(256);
        Dictionary<string, int> bestG = new Dictionary<string, int>();
        string rootKey = root.simulator.GetStateKey();
        bestG[rootKey] = 0;
        open.Enqueue(root, ComputeAStarPriority(root, weighted));

        while (open.TryDequeue(out SearchNode node, out _))
        {
            string currentKey = node.simulator.GetStateKey();
            if (bestG.TryGetValue(currentKey, out int knownBest) && node.traversedSteps > knownBest)
                continue;

            if (HitBudget(result.expandedNodes, maxStates, maxTimeMs, sw))
            {
                result.status = PureSolverStatus.SearchLimit;
                result.message = $"Search limit reached at {result.expandedNodes} states.";
                result.visitedStates = bestG.Count;
                return;
            }

            result.expandedNodes++;
            result.maxCargo = Math.Max(result.maxCargo, node.simulator.CargoCount);

            if (node.simulator.IsComplete)
            {
                CompleteResult(result, node, bestG.Count);
                return;
            }

            List<PureGridDirection> directions = node.simulator.GetAvailableDirections();
            if (directions.Count == 0)
            {
                result.deadEndBranches++;
                continue;
            }

            foreach (PureGridDirection direction in directions)
            {
                PureGameplaySimulator branch = node.simulator.Clone();
                PureMoveResult move = branch.TryAdvance(direction);
                if (!move.accepted || branch.IsGameOver)
                {
                    result.deadEndBranches++;
                    continue;
                }

                int branchSteps = node.traversedSteps + move.traversedCells.Count;
                string stateKey = branch.GetStateKey();
                if (bestG.TryGetValue(stateKey, out int prevG) && branchSteps >= prevG)
                    continue;

                bestG[stateKey] = branchSteps;
                List<PureGridDirection> branchPath = new List<PureGridDirection>(node.decisions) { direction };
                List<PureGridCell> branchCells = AppendCells(node.cellPath, move.traversedCells);
                result.maxCargo = Math.Max(result.maxCargo, branch.CargoCount);

                SearchNode branchNode = new SearchNode(branch, branchPath, branchCells, node.depth + 1, branchSteps);
                open.Enqueue(branchNode, ComputeAStarPriority(branchNode, weighted));
            }
        }

        result.status = PureSolverStatus.Unsolvable;
        result.message = "No winning state is reachable from the initial state.";
        result.visitedStates = bestG.Count;
    }

    private static long ComputeAStarPriority(SearchNode node, bool weighted)
    {
        int h = ComputeAdmissibleHeuristic(node.simulator);
        long delivered = CountDeliveredCargo(node.simulator);
        if (weighted)
        {
            long collected = CountCollectedMinerals(node.simulator);
            return ((node.traversedSteps + 4L * h) * 10000L) - (delivered * 25000L) - (collected * 800L) + (node.depth * 10L);
        }

        long fScore = node.traversedSteps + h;
        return (fScore * 100000L) + (node.depth * 100L) - Math.Min(99L, delivered);
    }

    public static int ComputeAdmissibleHeuristic(PureGameplaySimulator simulator)
    {
        if (simulator == null || simulator.IsComplete)
            return 0;

        int remainingRequired = 0;
        var activeTypes = new HashSet<MineralType>();
        var unfinishedStationCells = new List<PureGridCell>();

        foreach (KeyValuePair<PureGridCell, PureStationRuntimeState> pair in simulator.State.stations)
        {
            PureStationRuntimeState st = pair.Value;
            if (st.IsFinished) continue;

            unfinishedStationCells.Add(pair.Key);
            for (int i = st.currentBoatIndex; i < st.boats.Count; i++)
            {
                int needed = st.boats[i].capacity - (i == st.currentBoatIndex ? st.currentBoatLoad : 0);
                if (needed > 0)
                {
                    remainingRequired += needed;
                    activeTypes.Add(st.boats[i].type);
                }
            }
        }

        if (unfinishedStationCells.Count == 0 || remainingRequired <= 0)
            return 0;

        int usefulCargo = 0;
        foreach (MineralType cargo in simulator.State.cargo)
        {
            if (activeTypes.Contains(cargo))
                usefulCargo++;
        }

        int mineralsNeeded = Math.Max(0, remainingRequired - usefulCargo);
        PureGridCell head = simulator.HeadCell;

        if (mineralsNeeded > 0 && simulator.State.remainingMinerals.Count > 0)
        {
            int bestTrip = int.MaxValue;
            int minToMineral = int.MaxValue;
            foreach (KeyValuePair<PureGridCell, MineralType> m in simulator.State.remainingMinerals)
            {
                int toMineral = simulator.Definition.PortalAwareDistance(head, m.Key);
                if (toMineral < minToMineral) minToMineral = toMineral;
                int toStation = int.MaxValue;
                foreach (PureGridCell stationCell in unfinishedStationCells)
                {
                    int d = simulator.Definition.PortalAwareDistance(m.Key, stationCell);
                    if (d < toStation) toStation = d;
                }
                int trip = toMineral + (toStation == int.MaxValue ? 0 : toStation);
                if (trip < bestTrip) bestTrip = trip;
            }
            return bestTrip == int.MaxValue ? 0 : Math.Max(bestTrip, minToMineral + mineralsNeeded);
        }

        int nearestStation = int.MaxValue;
        foreach (PureGridCell stationCell in unfinishedStationCells)
        {
            int d = simulator.Definition.PortalAwareDistance(head, stationCell);
            if (d < nearestStation) nearestStation = d;
        }
        return nearestStation == int.MaxValue ? 0 : nearestStation;
    }

    public static PureFalseLeadMetrics MeasureFalseLeads(
        LevelData data,
        int maxStates = 100000,
        int maxSolutions = 256)
    {
        PureFalseLeadMetrics result = new PureFalseLeadMetrics();
        if (maxStates < 1) maxStates = 1;
        if (maxSolutions < 1) maxSolutions = 1;

        if (!PureGameplaySimulator.TryCreate(
                data,
                out PureGameplaySimulator initial,
                out List<string> errors))
        {
            result.status = PureSolverStatus.InvalidData;
            result.message = "Level data cannot be simulated.";
            result.validationErrors.AddRange(errors);
            return result;
        }

        Stack<MetricsSearchNode> pending = new Stack<MetricsSearchNode>();
        HashSet<string> visited = new HashSet<string>();
        pending.Push(new MetricsSearchNode(
            initial,
            new List<PureGridDirection>(),
            new List<PureGridCell>()));
        visited.Add(initial.GetStateKey());

        while (pending.Count > 0 && result.solutionCount < maxSolutions)
        {
            if (result.expandedNodes >= maxStates)
            {
                result.searchLimitReached = true;
                break;
            }

            MetricsSearchNode node = pending.Pop();
            result.expandedNodes++;
            result.maxCargo = Math.Max(result.maxCargo, node.simulator.CargoCount);

            if (node.simulator.IsComplete)
            {
                RecordMetricSolution(result, node.decisions.Count, node.stationOrder);
                continue;
            }

            List<PureGridDirection> directions = node.simulator.GetAvailableDirections();
            if (directions.Count == 0)
            {
                result.deadEndStates++;
                result.deadEndBranches++;
                continue;
            }
            if (directions.Count > 1) result.branchingStates++;
            else result.forcedChoiceStates++;

            List<MetricsCandidate> candidates = new List<MetricsCandidate>(directions.Count);
            foreach (PureGridDirection direction in directions)
            {
                result.decisionBranches++;
                PureGameplaySimulator branch = node.simulator.Clone();
                PureMoveResult move = branch.TryAdvance(direction);
                if (!move.accepted || branch.IsGameOver)
                {
                    result.immediateFailureBranches++;
                    result.deadEndBranches++;
                    continue;
                }

                List<PureGridDirection> branchPath = new List<PureGridDirection>(node.decisions)
                {
                    direction
                };
                List<PureGridCell> branchStationOrder = new List<PureGridCell>(node.stationOrder);
                if (move.deliveredCount > 0 &&
                    (branchStationOrder.Count == 0 ||
                     !branchStationOrder[branchStationOrder.Count - 1].Equals(move.endCell)))
                    branchStationOrder.Add(move.endCell);
                result.maxCargo = Math.Max(result.maxCargo, branch.CargoCount);

                if (branch.IsComplete)
                {
                    RecordMetricSolution(result, branchPath.Count, branchStationOrder);
                    if (result.solutionCount >= maxSolutions)
                    {
                        result.solutionLimitReached = true;
                        break;
                    }
                    continue;
                }

                string stateKey = branch.GetStateKey();
                if (!visited.Add(stateKey))
                {
                    result.repeatedStateBranches++;
                    continue;
                }

                MetricsSearchNode branchNode = new MetricsSearchNode(
                    branch,
                    branchPath,
                    branchStationOrder);
                candidates.Add(new MetricsCandidate(
                    branchNode,
                    CalculatePriority(node.simulator, branch, move, direction)));
            }

            candidates.Sort((left, right) => left.priority.CompareTo(right.priority));
            foreach (MetricsCandidate candidate in candidates)
                pending.Push(candidate.node);
        }

        result.visitedStates = visited.Count;
        result.status = result.solutionCount > 0
            ? PureSolverStatus.Solvable
            : (result.searchLimitReached ? PureSolverStatus.SearchLimit : PureSolverStatus.Unsolvable);
        result.message = result.solutionCount > 0
            ? $"Found {result.solutionCount} distinct winning branch(es)" +
              (result.searchLimitReached || result.solutionLimitReached
                  ? " in bounded search."
                  : ".")
            : (result.searchLimitReached
                ? "False-lead analysis reached its search limit before finding a solution."
                : "No winning state is reachable from the initial state.");
        result.requiredStationOrder = result.stationOrders.Count == 1
            ? result.stationOrders[0]
            : (result.stationOrders.Count > 1 ? "Multiple station orders" : "None");
        return result;
    }

    private static void RecordMetricSolution(
        PureFalseLeadMetrics result,
        int decisionCount,
        List<PureGridCell> stationOrder)
    {
        result.solutionCount++;
        if (result.minimumDecisionCount < 0 || decisionCount < result.minimumDecisionCount)
            result.minimumDecisionCount = decisionCount;
        if (decisionCount > result.maximumDecisionCount)
            result.maximumDecisionCount = decisionCount;

        string order = stationOrder.Count == 0
            ? "None"
            : string.Join(" -> ", stationOrder);
        if (!result.stationOrders.Contains(order))
            result.stationOrders.Add(order);
    }

    private static long CalculatePriority(
        PureGameplaySimulator previous,
        PureGameplaySimulator current,
        PureMoveResult move,
        PureGridDirection direction)
    {
        int delivered = CountDeliveredCargo(current);
        int collected = CountCollectedMinerals(current);
        int targetDistance = FindNextObjectiveDistance(current);

        long priority = delivered * 100000000L;
        priority += collected * 100000L;
        priority += move.deliveredCount * 10000000L;
        priority += move.collectedMinerals.Count * 10000L;
        priority -= targetDistance * 100L;
        priority -= current.CargoCount * 5L;
        priority -= current.State.bodySegments.Count;
        priority -= current.State.moves;

        if (direction == previous.Direction)
            priority += 25L;
        return priority;
    }

    private static int CountCollectedMinerals(PureGameplaySimulator simulator)
    {
        int collected = 0;
        int currentWave = simulator.State.currentWaveIndex;
        for (int i = 0; i < currentWave && i < simulator.Definition.Waves.Count; i++)
            collected += simulator.Definition.Waves[i].Count;

        if (currentWave >= 0 && currentWave < simulator.Definition.Waves.Count)
        {
            collected += simulator.Definition.Waves[currentWave].Count;
            collected -= simulator.RemainingMineralCount;
        }
        return collected;
    }

    private static int CountDeliveredCargo(PureGameplaySimulator simulator)
    {
        int delivered = 0;
        foreach (KeyValuePair<PureGridCell, PureStationRuntimeState> pair in simulator.State.stations)
        {
            PureStationRuntimeState station = pair.Value;
            for (int i = 0; i < station.currentBoatIndex && i < station.boats.Count; i++)
                delivered += station.boats[i].capacity;
            delivered += station.currentBoatLoad;
        }
        return delivered;
    }

    private static int FindNextObjectiveDistance(PureGameplaySimulator simulator)
    {
        PureGridCell head = simulator.HeadCell;
        int nearestStation = int.MaxValue;
        int nearestCompletableStation = int.MaxValue;

        foreach (KeyValuePair<PureGridCell, PureStationRuntimeState> pair in simulator.State.stations)
        {
            PureStationRuntimeState station = pair.Value;
            if (station.IsFinished) continue;

            int distance = ManhattanDistance(head, pair.Key);
            nearestStation = Math.Min(nearestStation, distance);

            PureBoatDefinition boat = station.boats[station.currentBoatIndex];
            int matchingCargo = 0;
            foreach (MineralType type in simulator.State.cargo)
            {
                if (type == boat.type) matchingCargo++;
            }

            int remainingCapacity = boat.capacity - station.currentBoatLoad;
            if (matchingCargo >= remainingCapacity)
                nearestCompletableStation = Math.Min(nearestCompletableStation, distance);
        }

        if (nearestCompletableStation != int.MaxValue)
            return nearestCompletableStation;

        int nearestUsefulMineral = int.MaxValue;
        int nearestMineral = int.MaxValue;
        foreach (KeyValuePair<PureGridCell, MineralType> mineral in simulator.State.remainingMinerals)
        {
            int distance = ManhattanDistance(head, mineral.Key);
            nearestMineral = Math.Min(nearestMineral, distance);
            if (IsCurrentBoatType(simulator, mineral.Value))
                nearestUsefulMineral = Math.Min(nearestUsefulMineral, distance);
        }

        if (nearestUsefulMineral != int.MaxValue)
            return nearestUsefulMineral;
        if (nearestMineral != int.MaxValue)
            return nearestMineral;
        return nearestStation != int.MaxValue ? nearestStation : 0;
    }

    private static bool IsCurrentBoatType(PureGameplaySimulator simulator, MineralType type)
    {
        foreach (PureStationRuntimeState station in simulator.State.stations.Values)
        {
            if (!station.IsFinished && station.boats[station.currentBoatIndex].type == type)
                return true;
        }
        return false;
    }

    private static int ManhattanDistance(PureGridCell left, PureGridCell right)
    {
        return Math.Abs(left.x - right.x) + Math.Abs(left.z - right.z);
    }
}
