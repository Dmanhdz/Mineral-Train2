using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public enum PureGridDirection
{
    North,
    East,
    South,
    West
}

public readonly struct PureGridCell : IEquatable<PureGridCell>, IComparable<PureGridCell>
{
    public readonly int x;
    public readonly int z;

    public PureGridCell(int x, int z)
    {
        this.x = x;
        this.z = z;
    }

    public static PureGridCell operator +(PureGridCell cell, PureGridDirection direction)
    {
        return new PureGridCell(cell.x + direction.DeltaX(), cell.z + direction.DeltaZ());
    }

    public bool Equals(PureGridCell other) => x == other.x && z == other.z;
    public override bool Equals(object obj) => obj is PureGridCell other && Equals(other);
    public override int GetHashCode() => (x * 397) ^ z;
    public int CompareTo(PureGridCell other)
    {
        int zCompare = z.CompareTo(other.z);
        return zCompare != 0 ? zCompare : x.CompareTo(other.x);
    }

    public override string ToString() => $"({x},{z})";
}

public static class PureGridDirectionExtensions
{
    public static int DeltaX(this PureGridDirection direction)
    {
        switch (direction)
        {
            case PureGridDirection.East: return 1;
            case PureGridDirection.West: return -1;
            default: return 0;
        }
    }

    public static int DeltaZ(this PureGridDirection direction)
    {
        switch (direction)
        {
            case PureGridDirection.North: return -1;
            case PureGridDirection.South: return 1;
            default: return 0;
        }
    }

    public static PureGridDirection Opposite(this PureGridDirection direction)
    {
        return (PureGridDirection)(((int)direction + 2) % 4);
    }

        public static PureGridDirection FromRotation(int rotationY)
    {
        return (PureGridDirection)LevelGridDirectionRules.RotationToDirectionIndex(rotationY);
    }
}

public enum PureSimulationStopReason
{
    None,
    Junction,
    Station,
    Completed,
    DeadEnd,
    Loop,
    InvalidRequest,
    GameOver
}

public sealed class PureMoveResult
{
    public bool accepted;
    public PureSimulationStopReason stopReason;
    public string message;
    public PureGridCell startCell;
    public PureGridCell endCell;
    public readonly List<PureGridCell> traversedCells = new List<PureGridCell>();
    public readonly List<MineralType> collectedMinerals = new List<MineralType>();
    public int deliveredCount;
}

public sealed class PureGameplayDefinition
{
    private readonly string[] rows;
    private readonly Dictionary<PureGridCell, PureGridDirection> bridgeAxes;
    private readonly Dictionary<PureGridCell, PureGateDefinition> gates;
    private readonly Dictionary<PureGridCell, PureStationDefinition> stations;
    private readonly Dictionary<PureGridCell, PureTunnelLink> tunnelLinks;
    private readonly List<PureGridCell> portalEndpoints;
    private readonly int[,] portalDist;
    private readonly List<PureGridCell> reversibleGateCells;

    public int Width { get; }
    public int Length { get; }
    public PureGridCell StartCell { get; }
    public PureGridDirection StartDirection { get; }
    public IReadOnlyList<IReadOnlyList<PureMineralDefinition>> Waves { get; }
    public IReadOnlyDictionary<PureGridCell, PureGateDefinition> Gates => gates;
    public IReadOnlyDictionary<PureGridCell, PureStationDefinition> Stations => stations;
    public IReadOnlyDictionary<PureGridCell, PureTunnelLink> TunnelLinks => tunnelLinks;
    public IReadOnlyList<PureGridCell> ReversibleGateCells => reversibleGateCells;
    public bool HasReversibleGates => reversibleGateCells.Count > 0;
    public bool HasTunnels => tunnelLinks.Count > 0;

    private PureGameplayDefinition(
        LevelData data,
        string[] normalizedRows,
        PureGridCell startCell,
        Dictionary<PureGridCell, PureGridDirection> bridgeAxes,
        Dictionary<PureGridCell, PureGateDefinition> gates,
        Dictionary<PureGridCell, PureStationDefinition> stations,
        Dictionary<PureGridCell, PureTunnelLink> tunnelLinks,
        List<PureGridCell> portalEndpoints,
        int[,] portalDist,
        List<PureGridCell> reversibleGateCells,
        List<IReadOnlyList<PureMineralDefinition>> waves)
    {
        Width = data.gridWidth;
        Length = data.gridLength;
        StartCell = startCell;
        StartDirection = PureGridDirectionExtensions.FromRotation(data.trainStartYRotation);
        rows = normalizedRows;
        this.bridgeAxes = bridgeAxes;
        this.gates = gates;
        this.stations = stations;
        this.tunnelLinks = tunnelLinks;
        this.portalEndpoints = portalEndpoints;
        this.portalDist = portalDist;
        this.reversibleGateCells = reversibleGateCells;
        Waves = waves;
    }

    public static bool TryCreate(
        LevelData data,
        out PureGameplayDefinition definition,
        out List<string> errors)
    {
        definition = null;
        errors = new List<string>();
        if (data == null)
        {
            errors.Add("SIMULATOR_DATA_NULL: LevelData is null.");
            return false;
        }
        if (data.gridWidth <= 0 || data.gridLength <= 0)
        {
            errors.Add($"SIMULATOR_GRID_INVALID: Got {data.gridWidth}x{data.gridLength}.");
            return false;
        }

        string[] normalizedRows = SplitRows(data.mazeDataString);
        if (normalizedRows.Length != data.gridLength)
            errors.Add($"SIMULATOR_ROW_COUNT: Expected {data.gridLength}, got {normalizedRows.Length}.");

        for (int z = 0; z < normalizedRows.Length; z++)
        {
            if (normalizedRows[z].Length != data.gridWidth)
                errors.Add($"SIMULATOR_ROW_WIDTH: Row {z} expected {data.gridWidth}, got {normalizedRows[z].Length}.");
        }
        if (errors.Count > 0) return false;

        PureGridCell start = new PureGridCell(-1, -1);
        int starts = 0;
        for (int z = 0; z < data.gridLength; z++)
        {
            for (int x = 0; x < data.gridWidth; x++)
            {
                char cell = normalizedRows[z][x];
                if (!IsKnownCell(cell))
                    errors.Add($"SIMULATOR_CELL_INVALID: '{cell}' at ({x},{z}).");
                if (cell == '8')
                {
                    start = new PureGridCell(x, z);
                    starts++;
                }
            }
        }
        if (starts != 1)
            errors.Add($"SIMULATOR_START_COUNT: Expected 1 start cell, got {starts}.");

        if (data.fixedWaves == null || data.fixedWaves.Length == 0)
            errors.Add("SIMULATOR_REQUIRES_FIXED_WAVES: Random mineral placement cannot be simulated deterministically.");

        Dictionary<PureGridCell, PureTunnelLink> tunnelLinks = new Dictionary<PureGridCell, PureTunnelLink>();
        List<PureGridCell> portalEndpoints = new List<PureGridCell>();
        Dictionary<PureGridCell, int> endpointIndex = new Dictionary<PureGridCell, int>();
        List<(int fromIdx, int toIdx)> portalEdges = new List<(int, int)>();

        foreach (TeleportConfig tp in data.teleports ?? Array.Empty<TeleportConfig>())
        {
            if (tp == null)
            {
                errors.Add("SIMULATOR_TELEPORT_NULL: Teleport config cannot be null.");
                continue;
            }

            PureGridCell entryCell = new PureGridCell(tp.entryX, tp.entryZ);
            PureGridCell exitCell = new PureGridCell(tp.exitX, tp.exitZ);
            if (GetCell(normalizedRows, data.gridWidth, data.gridLength, entryCell) != '0')
                errors.Add($"SIMULATOR_TELEPORT_INVALID: Entry {entryCell} must be '0' track.");
            if (GetCell(normalizedRows, data.gridWidth, data.gridLength, exitCell) != '0')
                errors.Add($"SIMULATOR_TELEPORT_INVALID: Exit {exitCell} must be '0' track.");
            if (entryCell.Equals(exitCell))
                errors.Add($"SIMULATOR_TELEPORT_SAME_CELL: Entry and exit cannot be {entryCell}.");
            if (tunnelLinks.ContainsKey(entryCell) || tunnelLinks.ContainsKey(exitCell))
                errors.Add($"SIMULATOR_TELEPORT_DUPLICATE: Duplicate portal endpoint at {entryCell} or {exitCell}.");

            PureGridDirection? exitOpening = ResolveTunnelOpeningDirection(normalizedRows, data.gridWidth, data.gridLength, exitCell, tp.exitExitRotationY);
            PureGridDirection? entryOpening = ResolveTunnelOpeningDirection(normalizedRows, data.gridWidth, data.gridLength, entryCell, tp.entryExitRotationY);

            tunnelLinks[entryCell] = new PureTunnelLink(exitCell, exitOpening, tp.pairColorIndex, entryOpening);
            if (tp.bidirectional)
                tunnelLinks[exitCell] = new PureTunnelLink(entryCell, entryOpening, tp.pairColorIndex, exitOpening);

            if (!endpointIndex.TryGetValue(entryCell, out int u))
            {
                u = portalEndpoints.Count;
                endpointIndex[entryCell] = u;
                portalEndpoints.Add(entryCell);
            }
            if (!endpointIndex.TryGetValue(exitCell, out int v))
            {
                v = portalEndpoints.Count;
                endpointIndex[exitCell] = v;
                portalEndpoints.Add(exitCell);
            }
            portalEdges.Add((u, v));
            if (tp.bidirectional)
                portalEdges.Add((v, u));
        }

        int m = portalEndpoints.Count;
        int[,] portalDist = new int[m, m];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < m; j++)
            {
                portalDist[i, j] = Math.Abs(portalEndpoints[i].x - portalEndpoints[j].x) +
                                   Math.Abs(portalEndpoints[i].z - portalEndpoints[j].z);
            }
        }
        foreach (var edge in portalEdges)
            portalDist[edge.fromIdx, edge.toIdx] = 0; // Zero cost across portal so A* stays strictly admissible

        for (int k = 0; k < m; k++)
        {
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < m; j++)
                {
                    int via = portalDist[i, k] + portalDist[k, j];
                    if (via < portalDist[i, j])
                        portalDist[i, j] = via;
                }
            }
        }

        Dictionary<PureGridCell, PureGridDirection> bridgeAxes = new Dictionary<PureGridCell, PureGridDirection>();
        foreach (BridgeConfig bridge in data.bridges ?? Array.Empty<BridgeConfig>())
        {
            if (bridge == null) continue;
            PureGridCell cell = new PureGridCell(bridge.x, bridge.z);
            if (GetCell(normalizedRows, data.gridWidth, data.gridLength, cell) != '3')
                errors.Add($"SIMULATOR_BRIDGE_CELL_INVALID: Bridge at {cell} must point to cell '3'.");
            bridgeAxes[cell] = PureGridDirectionExtensions.FromRotation(bridge.rotationY);
        }

        Dictionary<PureGridCell, PureGateDefinition> gates = new Dictionary<PureGridCell, PureGateDefinition>();
        List<PureGridCell> reversibleGateCells = new List<PureGridCell>();
        foreach (GateConfig gate in data.gates ?? Array.Empty<GateConfig>())
        {
            if (gate == null) continue;
            PureGridCell cell = new PureGridCell(gate.x, gate.z);
            if (GetCell(normalizedRows, data.gridWidth, data.gridLength, cell) != '5')
                errors.Add($"SIMULATOR_GATE_CELL_INVALID: Gate at {cell} must point to cell '5'.");
            int flipsAfter = gate.isReversible ? Math.Max(1, gate.flipsAfterPasses) : 0;
            gates[cell] = new PureGateDefinition(
                cell,
                PureGridDirectionExtensions.FromRotation(gate.rotationY),
                gate.isReversible,
                gate.groupId,
                flipsAfter);
            if (gate.isReversible)
                reversibleGateCells.Add(cell);
        }
        reversibleGateCells.Sort();

        Dictionary<PureGridCell, PureStationDefinition> stations = new Dictionary<PureGridCell, PureStationDefinition>();
        foreach (BoatQueueConfig queue in data.boatQueues ?? Array.Empty<BoatQueueConfig>())
        {
            if (queue == null) continue;
            PureGridCell cell = new PureGridCell(queue.x, queue.z);
            if (GetCell(normalizedRows, data.gridWidth, data.gridLength, cell) != '4')
                errors.Add($"SIMULATOR_STATION_CELL_INVALID: Station at {cell} must point to cell '4'.");

            List<PureBoatDefinition> boats = new List<PureBoatDefinition>();
            foreach (MineralType type in queue.boatSequence ?? new List<MineralType>())
                boats.Add(new PureBoatDefinition(type, GameConstants.BoatCapacity));
            stations[cell] = new PureStationDefinition(cell, boats);
        }

        List<IReadOnlyList<PureMineralDefinition>> waves = new List<IReadOnlyList<PureMineralDefinition>>();
        if (data.fixedWaves != null)
        {
            foreach (MineralWavePlacement wave in data.fixedWaves)
            {
                List<PureMineralDefinition> placements = new List<PureMineralDefinition>();
                HashSet<PureGridCell> waveCells = new HashSet<PureGridCell>();
                if (wave?.placements != null)
                {
                    foreach (FixedMineralPlacement placement in wave.placements)
                    {
                        if (placement == null) continue;
                        PureGridCell cell = new PureGridCell(placement.x, placement.z);
                        char cellType = GetCell(normalizedRows, data.gridWidth, data.gridLength, cell);
                        if (cellType != '0' && cellType != '8')
                            errors.Add($"SIMULATOR_MINERAL_CELL_INVALID: Mineral at {cell} must be on cell '0' or '8'.");
                        if (!waveCells.Add(cell))
                            errors.Add($"SIMULATOR_MINERAL_DUPLICATE: Duplicate mineral cell {cell} in one wave.");
                        placements.Add(new PureMineralDefinition(cell, placement.type));
                    }
                }
                waves.Add(placements);
            }
        }

        if (errors.Count > 0) return false;
        definition = new PureGameplayDefinition(
            data,
            normalizedRows,
            start,
            bridgeAxes,
            gates,
            stations,
            tunnelLinks,
            portalEndpoints,
            portalDist,
            reversibleGateCells,
            waves);
        return true;
    }

    public char GetCell(PureGridCell cell)
    {
        return IsInside(cell) ? rows[cell.z][cell.x] : '\0';
    }

    public bool IsInside(PureGridCell cell)
    {
        return cell.x >= 0 && cell.x < Width && cell.z >= 0 && cell.z < Length;
    }

    public bool IsTrack(PureGridCell cell)
    {
        return IsTrack(rows, Width, Length, cell);
    }

    public bool IsBridge(PureGridCell cell) => bridgeAxes.ContainsKey(cell);

    public bool IsOverpassDirection(PureGridCell cell, PureGridDirection direction)
    {
        return bridgeAxes.TryGetValue(cell, out PureGridDirection axis) &&
               (axis == direction || axis == direction.Opposite());
    }

    private static PureGridDirection? ResolveTunnelOpeningDirection(
        string[] rows,
        int width,
        int length,
        PureGridCell cell,
        int configuredRotationY)
    {
        if (configuredRotationY >= 0)
            return PureGridDirectionExtensions.FromRotation(configuredRotationY);

        PureGridDirection? singleNeighborDir = null;
        int neighborCount = 0;
        foreach (PureGridDirection dir in Enum.GetValues(typeof(PureGridDirection)))
        {
            PureGridCell neighbor = cell + dir;
            if (IsTrack(rows, width, length, neighbor))
            {
                neighborCount++;
                singleNeighborDir = dir;
            }
        }
        return neighborCount == 1 ? singleNeighborDir : (PureGridDirection?)null;
    }

    public bool TryGetTunnelLink(PureGridCell cell, out PureTunnelLink link)
    {
        return tunnelLinks.TryGetValue(cell, out link);
    }

    public int PortalAwareDistance(PureGridCell a, PureGridCell b)
    {
        int best = Math.Abs(a.x - b.x) + Math.Abs(a.z - b.z);
        int count = portalEndpoints.Count;
        if (count == 0) return best;

        for (int i = 0; i < count; i++)
        {
            PureGridCell pi = portalEndpoints[i];
            int distA = Math.Abs(a.x - pi.x) + Math.Abs(a.z - pi.z);
            if (distA >= best) continue;

            for (int j = 0; j < count; j++)
            {
                PureGridCell pj = portalEndpoints[j];
                int distB = Math.Abs(pj.x - b.x) + Math.Abs(pj.z - b.z);
                int total = distA + portalDist[i, j] + distB;
                if (total < best)
                    best = total;
            }
        }
        return best;
    }

    private static bool IsTrack(string[] rows, int width, int length, PureGridCell cell)
    {
        if (cell.x < 0 || cell.x >= width || cell.z < 0 || cell.z >= length || cell.z >= rows.Length)
            return false;
                return LevelGridCellRules.IsTrack(rows[cell.z][cell.x]);
    }

    private static char GetCell(string[] rows, int width, int length, PureGridCell cell)
    {
        if (cell.x < 0 || cell.x >= width || cell.z < 0 || cell.z >= length || cell.z >= rows.Length)
            return '\0';
        return rows[cell.z][cell.x];
    }

    private static bool IsKnownCell(char value)
    {
        return value == '0' || value == '1' || value == '2' || value == '3' ||
               value == '4' || value == '5' || value == '8';
    }

    private static string[] SplitRows(string maze)
    {
        if (string.IsNullOrEmpty(maze)) return Array.Empty<string>();
        string[] raw = maze.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < raw.Length; i++) raw[i] = raw[i].Trim();
        return raw;
    }
}

public sealed class PureMineralDefinition
{
    public readonly PureGridCell cell;
    public readonly MineralType type;

    public PureMineralDefinition(PureGridCell cell, MineralType type)
    {
        this.cell = cell;
        this.type = type;
    }
}

public sealed class PureBoatDefinition
{
    public readonly MineralType type;
    public readonly int capacity;

    public PureBoatDefinition(MineralType type, int capacity)
    {
        this.type = type;
        this.capacity = capacity;
    }
}

public sealed class PureStationDefinition
{
    public readonly PureGridCell cell;
    public readonly IReadOnlyList<PureBoatDefinition> boats;

    public PureStationDefinition(PureGridCell cell, IReadOnlyList<PureBoatDefinition> boats)
    {
        this.cell = cell;
        this.boats = boats;
    }
}

public readonly struct PureTunnelLink
{
    public readonly PureGridCell destinationCell;
    public readonly PureGridDirection? forcedExitDirection;
    public readonly int pairColorIndex;
    public readonly PureGridDirection? entryOpeningDirection;

    public PureTunnelLink(
        PureGridCell destinationCell,
        PureGridDirection? forcedExitDirection,
        int pairColorIndex,
        PureGridDirection? entryOpeningDirection = null)
    {
        this.destinationCell = destinationCell;
        this.forcedExitDirection = forcedExitDirection;
        this.pairColorIndex = pairColorIndex;
        this.entryOpeningDirection = entryOpeningDirection;
    }
}

public sealed class PureGateDefinition
{
    public readonly PureGridCell cell;
    public readonly PureGridDirection initialDirection;
    public readonly bool isReversible;
    public readonly int groupId;
    public readonly int flipsAfterPasses;

    public PureGateDefinition(
        PureGridCell cell,
        PureGridDirection initialDirection,
        bool isReversible = false,
        int groupId = 0,
        int flipsAfterPasses = 2)
    {
        this.cell = cell;
        this.initialDirection = initialDirection;
        this.isReversible = isReversible;
        this.groupId = groupId;
        this.flipsAfterPasses = flipsAfterPasses;
    }
}

public sealed class PureGateRuntimeState
{
    public PureGridDirection currentDirection;
    public int passCount;
    public bool isFlipped;

    public PureGateRuntimeState(PureGateDefinition definition)
    {
        currentDirection = definition.initialDirection;
        passCount = 0;
        isFlipped = false;
    }

    public PureGateRuntimeState Clone()
    {
        return new PureGateRuntimeState(new PureGateDefinition(default, currentDirection))
        {
            currentDirection = currentDirection,
            passCount = passCount,
            isFlipped = isFlipped
        };
    }
}

public sealed class PureGameplayState
{
    public PureGridCell headCell;
    public PureGridDirection direction;
    public bool hasDirection = true;
    public bool headIsOverpass;
    public int currentWaveIndex;
    public bool isComplete;
    public bool isGameOver;
    public int moves;
    public readonly List<MineralType> cargo = new List<MineralType>();
    public readonly List<PureBodySegmentState> bodySegments = new List<PureBodySegmentState>();
    public readonly Dictionary<PureGridCell, MineralType> remainingMinerals =
        new Dictionary<PureGridCell, MineralType>();
    
    public readonly Dictionary<PureGridCell, PureStationRuntimeState> stations =
        new Dictionary<PureGridCell, PureStationRuntimeState>();
    public readonly Dictionary<PureGridCell, PureGateRuntimeState> gates =
        new Dictionary<PureGridCell, PureGateRuntimeState>();

    internal PureGameplayState Clone()
    {
        PureGameplayState clone = new PureGameplayState
        {
            headCell = headCell,
            direction = direction,
            hasDirection = hasDirection,
            headIsOverpass = headIsOverpass,
            currentWaveIndex = currentWaveIndex,
            isComplete = isComplete,
            isGameOver = isGameOver,
            moves = moves
        };
        clone.cargo.AddRange(cargo);
        clone.bodySegments.AddRange(bodySegments);
        foreach (KeyValuePair<PureGridCell, MineralType> mineral in remainingMinerals)
            clone.remainingMinerals[mineral.Key] = mineral.Value;
        
        foreach (KeyValuePair<PureGridCell, PureStationRuntimeState> station in stations)
            clone.stations[station.Key] = station.Value.Clone();
        foreach (KeyValuePair<PureGridCell, PureGateRuntimeState> gate in gates)
            clone.gates[gate.Key] = gate.Value.Clone();
        return clone;
    }
}

public readonly struct PureBodySegmentState
{
    public readonly PureGridCell cell;
    public readonly bool isOverpass;

    public PureBodySegmentState(PureGridCell cell, bool isOverpass)
    {
        this.cell = cell;
        this.isOverpass = isOverpass;
    }
}

public sealed class PureStationRuntimeState
{
    public int currentBoatIndex;
    public int currentBoatLoad;
    public readonly List<PureBoatDefinition> boats;

    public PureStationRuntimeState(PureStationDefinition definition)
    {
        boats = new List<PureBoatDefinition>(definition.boats);
    }

    public bool IsFinished => currentBoatIndex >= boats.Count;

    public PureStationRuntimeState Clone()
    {
        return new PureStationRuntimeState(
            new PureStationDefinition(new PureGridCell(), boats))
        {
            currentBoatIndex = currentBoatIndex,
            currentBoatLoad = currentBoatLoad
        };
    }
}

public sealed class PureGameplaySimulator
{
    private readonly PureGameplayDefinition definition;
    private readonly PureGameplayState state;

    public PureGameplayDefinition Definition => definition;
    public PureGameplayState State => state;
    public PureGridCell HeadCell => state.headCell;
    public PureGridDirection Direction => state.direction;
    public bool IsComplete => state.isComplete;
    public bool IsGameOver => state.isGameOver;
    public int CargoCount => state.cargo.Count;
    public int RemainingMineralCount => state.remainingMinerals.Count;

    private PureGameplaySimulator(PureGameplayDefinition definition)
    {
        this.definition = definition;
        state = CreateInitialState(definition);
    }

    private PureGameplaySimulator(PureGameplayDefinition definition, PureGameplayState state)
    {
        this.definition = definition;
        this.state = state;
    }

    public static bool TryCreate(
        LevelData data,
        out PureGameplaySimulator simulator,
        out List<string> errors)
    {
        simulator = null;
        if (!PureGameplayDefinition.TryCreate(data, out PureGameplayDefinition definition, out errors))
            return false;
        simulator = new PureGameplaySimulator(definition);
        return true;
    }

    public static PureGameplaySimulator CreateFromState(
        PureGameplayDefinition definition,
        PureGameplayState state)
    {
        if (definition == null || state == null) return null;
        return new PureGameplaySimulator(definition, state.Clone());
    }

    public PureGameplaySimulator Clone()
    {
        return new PureGameplaySimulator(definition, state.Clone());
    }

    public List<PureGridDirection> GetAvailableDirections()
    {
        return GetAvailableDirectionsAt(state.headCell, state.direction, state.hasDirection);
    }

    public PureMoveResult TryAdvance(PureGridDirection requestedDirection)
    {
        PureMoveResult result = new PureMoveResult
        {
            startCell = state.headCell,
            endCell = state.headCell,
            stopReason = PureSimulationStopReason.None
        };

        if (state.isComplete)
            return Reject(result, PureSimulationStopReason.Completed, "Level is already complete.");
        if (state.isGameOver)
            return Reject(result, PureSimulationStopReason.GameOver, "Simulation is already in Game Over state.");

        List<PureGridDirection> available = GetAvailableDirections();
        if (!available.Contains(requestedDirection))
            return Reject(
                result,
                PureSimulationStopReason.InvalidRequest,
                $"Direction {requestedDirection} is not legal at {state.headCell}.");

        PureGridDirection direction = requestedDirection;
        HashSet<string> automaticStates = new HashSet<string> { GetStateKey() };
        while (true)
        {
            PureGridCell nextCell = state.headCell + direction;
            if (!definition.IsTrack(nextCell) || !CanEnter(nextCell, direction))
            {
                state.isGameOver = true;
                return Reject(result, PureSimulationStopReason.GameOver, $"Cannot enter {nextCell}.");
            }

            if (BodyOccupies(nextCell, definition.IsOverpassDirection(nextCell, direction)))
            {
                state.isGameOver = true;
                state.moves++;
                result.accepted = true;
                result.stopReason = PureSimulationStopReason.GameOver;
                result.message = $"Train collided with its body at {nextCell}.";
                return result;
            }

            PureGridCell previousHeadCell = state.headCell;
            bool previousHeadOverpass = state.headIsOverpass;
            PureBodySegmentState vacatedTail = state.bodySegments.Count > 0
                ? state.bodySegments[state.bodySegments.Count - 1]
                : new PureBodySegmentState(previousHeadCell, previousHeadOverpass);
            AdvanceBody(previousHeadCell, previousHeadOverpass);

            state.headCell = nextCell;
            state.direction = direction;
            state.hasDirection = true;
            state.headIsOverpass = definition.IsOverpassDirection(nextCell, direction);
            result.traversedCells.Add(nextCell);
            result.endCell = nextCell;

            NotifyGateEntered(nextCell);
            
            CollectMineral(nextCell, vacatedTail, result);

            int cargoBeforeDelivery = state.cargo.Count;
            int delivered = DeliverAtStation(nextCell);
            result.deliveredCount += delivered;
            bool stationInteraction = definition.Stations.ContainsKey(nextCell) &&
                                      (cargoBeforeDelivery > 0 || delivered > 0);

            if (AreAllStationsFinished())
            {
                state.isComplete = true;
                state.moves++;
                result.accepted = true;
                result.stopReason = PureSimulationStopReason.Completed;
                result.message = "All station queues are complete.";
                return result;
            }

            List<PureGridDirection> stationNextDirections = stationInteraction
                ? GetAvailableDirectionsAt(state.headCell, state.direction, state.hasDirection)
                : null;
            if (stationInteraction && stationNextDirections.Count != 1)
            {
                state.moves++;
                result.accepted = true;
                result.stopReason = PureSimulationStopReason.Station;
                result.message = "Train stopped for station delivery.";
                return result;
            }

            List<PureGridDirection> nextDirections;
            if (definition.TryGetTunnelLink(nextCell, out PureTunnelLink tunnelLink))
            {
                PureGridCell dest = tunnelLink.destinationCell;
                if (BodyOccupies(dest, false))
                {
                    state.isGameOver = true;
                    state.moves++;
                    result.accepted = true;
                    result.stopReason = PureSimulationStopReason.GameOver;
                    result.message = $"Train collided with its body at tunnel exit {dest}.";
                    return result;
                }

                state.headCell = dest;
                state.headIsOverpass = false;
                for (int i = 0; i < state.bodySegments.Count; i++)
                    state.bodySegments[i] = new PureBodySegmentState(dest, false);

                result.traversedCells.Add(dest);
                result.endCell = dest;

                CollectMineral(dest, new PureBodySegmentState(dest, false), result);

                nextDirections = ResolveTunnelExitDirections(dest, direction, tunnelLink.forcedExitDirection);
                if (nextDirections.Count == 0)
                {
                    state.isGameOver = true;
                    state.moves++;
                    result.accepted = true;
                    result.stopReason = PureSimulationStopReason.DeadEnd;
                    result.message = $"No legal continuation from tunnel exit {dest}.";
                    return result;
                }

                if (nextDirections.Count > 1)
                {
                    state.hasDirection = false;
                    state.moves++;
                    result.accepted = true;
                    result.stopReason = PureSimulationStopReason.Junction;
                    result.message = $"Decision point at tunnel exit {dest}.";
                    return result;
                }
            }
            else
            {
                nextDirections = GetAvailableDirectionsAt(state.headCell, state.direction, state.hasDirection);
                if (nextDirections.Count == 0)
                {
                    state.isGameOver = true;
                    state.moves++;
                    result.accepted = true;
                    result.stopReason = PureSimulationStopReason.DeadEnd;
                    result.message = $"No legal continuation from {state.headCell}.";
                    return result;
                }

                if (nextDirections.Count > 1)
                {
                    state.moves++;
                    result.accepted = true;
                    result.stopReason = PureSimulationStopReason.Junction;
                    result.message = $"Decision point at {state.headCell}.";
                    return result;
                }
            }

            string automaticStateKey = GetStateKey();
            if (!automaticStates.Add(automaticStateKey))
            {
                state.isGameOver = true;
                state.moves++;
                result.accepted = true;
                result.stopReason = PureSimulationStopReason.Loop;
                result.message = $"Automatic corridor loop detected at {state.headCell}.";
                return result;
            }

            direction = nextDirections[0];
        }
    }

    public string GetStateKey()
    {
        StringBuilder key = new StringBuilder();
        key.Append(state.headCell.x).Append(',').Append(state.headCell.z).Append('|');
        key.Append(state.hasDirection ? (int)state.direction : -1).Append('|').Append(state.currentWaveIndex).Append('|');
        key.Append(state.isComplete ? '1' : '0').Append(state.isGameOver ? '1' : '0').Append('|');
        foreach (MineralType type in state.cargo) key.Append((int)type).Append(',');
        key.Append('|');
        key.Append(state.headIsOverpass ? '1' : '0').Append(':');
        foreach (PureBodySegmentState segment in state.bodySegments)
        {
            key.Append(segment.cell.x).Append(',').Append(segment.cell.z).Append(',')
                .Append(segment.isOverpass ? '1' : '0').Append(';');
        }
        key.Append('|');
        foreach (PureGridCell cell in state.remainingMinerals.Keys.OrderBy(cell => cell))
            key.Append(cell.x).Append(',').Append(cell.z).Append(':').Append((int)state.remainingMinerals[cell]).Append(';');
        key.Append('|');
        key.Append('|');
        foreach (PureGridCell cell in state.stations.Keys.OrderBy(cell => cell))
        {
            PureStationRuntimeState station = state.stations[cell];
            key.Append(cell.x).Append(',').Append(cell.z).Append(':')
                .Append(station.currentBoatIndex).Append(',').Append(station.currentBoatLoad).Append(';');
        }
        if (definition.HasReversibleGates)
        {
            key.Append("|G:");
            foreach (PureGridCell cell in definition.ReversibleGateCells)
            {
                if (state.gates.TryGetValue(cell, out PureGateRuntimeState gs))
                    key.Append(gs.isFlipped ? '1' : '0').Append(gs.passCount).Append(';');
            }
        }
        return key.ToString();
    }

    private List<PureGridDirection> GetAvailableDirectionsAt(
        PureGridCell cell,
        PureGridDirection currentDirection,
        bool stripReverse = true)
    {
        List<PureGridDirection> valid = new List<PureGridDirection>(4);
        PureGridDirection reverse = currentDirection.Opposite();
        foreach (PureGridDirection direction in Enum.GetValues(typeof(PureGridDirection)))
        {
            if (stripReverse && direction == reverse) continue;
            PureGridCell target = cell + direction;
            if (!definition.IsTrack(target) || !CanEnter(target, direction)) continue;
            valid.Add(direction);
        }

        if (stripReverse && definition.IsBridge(cell) && valid.Contains(currentDirection))
            return new List<PureGridDirection> { currentDirection };
        return valid;
    }

    private List<PureGridDirection> ResolveTunnelExitDirections(
        PureGridCell dest,
        PureGridDirection incomingDir,
        PureGridDirection? forcedExit)
    {
        List<PureGridDirection> exits = GetAvailableDirectionsAt(dest, incomingDir, stripReverse: false);
        if (forcedExit.HasValue && exits.Contains(forcedExit.Value))
            return new List<PureGridDirection> { forcedExit.Value };
        if (exits.Contains(incomingDir))
            return new List<PureGridDirection> { incomingDir };
        return exits;
    }

    private bool CanEnter(PureGridCell target, PureGridDirection direction)
    {
        if (definition.TryGetTunnelLink(target, out PureTunnelLink tunnelLink) &&
            tunnelLink.entryOpeningDirection.HasValue &&
            direction != tunnelLink.entryOpeningDirection.Value.Opposite())
        {
            return false;
        }

        if (!definition.Gates.TryGetValue(target, out PureGateDefinition gate)) return true;
        if (state.gates.TryGetValue(target, out PureGateRuntimeState gateState))
            return direction == gateState.currentDirection;
        return direction == gate.initialDirection;
    }

    private void NotifyGateEntered(PureGridCell cell)
    {
        if (!definition.Gates.TryGetValue(cell, out PureGateDefinition gate) || !gate.isReversible)
            return;
        if (!state.gates.TryGetValue(cell, out PureGateRuntimeState gateState))
            return;

        int quota = Math.Max(1, gate.flipsAfterPasses);
        gateState.passCount = Math.Min(gateState.passCount + 1, quota);

        // Kiểu B: only flip when ALL reversible gates in this groupId have reached quota
        bool allReached = true;
        foreach (PureGridCell gCell in definition.ReversibleGateCells)
        {
            PureGateDefinition otherDef = definition.Gates[gCell];
            if (otherDef.groupId != gate.groupId) continue;
            int otherQuota = Math.Max(1, otherDef.flipsAfterPasses);
            if (!state.gates.TryGetValue(gCell, out PureGateRuntimeState otherState) || otherState.passCount < otherQuota)
            {
                allReached = false;
                break;
            }
        }

        if (!allReached) return;

        foreach (PureGridCell gCell in definition.ReversibleGateCells)
        {
            PureGateDefinition otherDef = definition.Gates[gCell];
            if (otherDef.groupId != gate.groupId) continue;
            if (state.gates.TryGetValue(gCell, out PureGateRuntimeState otherState))
            {
                otherState.isFlipped = !otherState.isFlipped;
                otherState.currentDirection = otherState.currentDirection.Opposite();
                otherState.passCount = 0;
            }
        }
    }

        private void CollectMineral(
        PureGridCell cell,
        PureBodySegmentState vacatedTail,
        PureMoveResult result)
    {
        if (!state.remainingMinerals.TryGetValue(cell, out MineralType type)) return;
        state.remainingMinerals.Remove(cell);
        state.cargo.Add(type);
        state.bodySegments.Add(vacatedTail);
        result.collectedMinerals.Add(type);
        LoadNextWaveIfNeeded();
    }

    private int DeliverAtStation(PureGridCell cell)
    {
        if (!state.stations.TryGetValue(cell, out PureStationRuntimeState station)) return 0;
        int delivered = 0;
        while (!station.IsFinished)
        {
            PureBoatDefinition boat = station.boats[station.currentBoatIndex];
            int cargoIndex = -1;
            for (int i = state.cargo.Count - 1; i >= 0; i--)
            {
                if (state.cargo[i] == boat.type)
                {
                    cargoIndex = i;
                    break;
                }
            }
            if (cargoIndex < 0) break;

            state.cargo.RemoveAt(cargoIndex);
            state.bodySegments.RemoveAt(cargoIndex);
            station.currentBoatLoad++;
            delivered++;
            if (station.currentBoatLoad >= boat.capacity)
            {
                station.currentBoatIndex++;
                station.currentBoatLoad = 0;
            }
        }
        return delivered;
    }

    private void LoadNextWaveIfNeeded()
    {
        while (state.remainingMinerals.Count == 0 && state.currentWaveIndex + 1 < definition.Waves.Count)
        {
            state.currentWaveIndex++;
            foreach (PureMineralDefinition mineral in definition.Waves[state.currentWaveIndex])
                state.remainingMinerals[mineral.cell] = mineral.type;
        }
    }

    private bool AreAllStationsFinished()
    {
        return state.stations.Count > 0 && state.stations.Values.All(station => station.IsFinished);
    }

    private void AdvanceBody(PureGridCell previousHeadCell, bool previousHeadOverpass)
    {
        if (state.bodySegments.Count == 0) return;

        for (int i = state.bodySegments.Count - 1; i > 0; i--)
            state.bodySegments[i] = state.bodySegments[i - 1];
        state.bodySegments[0] = new PureBodySegmentState(previousHeadCell, previousHeadOverpass);
    }

    private bool BodyOccupies(PureGridCell cell, bool isOverpass)
    {
        foreach (PureBodySegmentState segment in state.bodySegments)
        {
            if (segment.cell.Equals(cell) && segment.isOverpass == isOverpass)
                return true;
        }
        return false;
    }

    private static PureGameplayState CreateInitialState(PureGameplayDefinition definition)
    {
        PureGameplayState initial = new PureGameplayState
        {
            headCell = definition.StartCell,
            direction = definition.StartDirection,
            hasDirection = true,
            headIsOverpass = definition.IsOverpassDirection(
                definition.StartCell,
                definition.StartDirection)
        };
        
        foreach (PureGridCell cell in definition.Stations.Keys)
            initial.stations[cell] = new PureStationRuntimeState(definition.Stations[cell]);
        foreach (KeyValuePair<PureGridCell, PureGateDefinition> gate in definition.Gates)
            initial.gates[gate.Key] = new PureGateRuntimeState(gate.Value);

        initial.currentWaveIndex = 0;
        if (definition.Waves.Count > 0)
        {
            foreach (PureMineralDefinition mineral in definition.Waves[0])
                initial.remainingMinerals[mineral.cell] = mineral.type;
        }
        return initial;
    }

    private static PureMoveResult Reject(
        PureMoveResult result,
        PureSimulationStopReason reason,
        string message)
    {
        result.accepted = false;
        result.stopReason = reason;
        result.message = message;
        return result;
    }
}
