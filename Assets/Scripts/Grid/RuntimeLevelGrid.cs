using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class RuntimeLevelGrid : MonoBehaviour
{
    public readonly struct GateRuntimeState
    {
        public readonly Vector2Int cell;
        public readonly Vector3 allowedDirection;
        public readonly Quaternion rotation;
        public readonly bool isReversible;
        public readonly int passCount;
        public readonly int flipsAfterPasses;
        public readonly bool isFlipped;

        public GateRuntimeState(
            Vector2Int cell,
            Vector3 allowedDirection,
            Quaternion rotation,
            bool isReversible = false,
            int passCount = 0,
            int flipsAfterPasses = 2,
            bool isFlipped = false)
        {
            this.cell = cell;
            this.allowedDirection = allowedDirection;
            this.rotation = rotation;
            this.isReversible = isReversible;
            this.passCount = passCount;
            this.flipsAfterPasses = flipsAfterPasses;
            this.isFlipped = isFlipped;
        }
    }

    private sealed class GateRuntime
    {
        public Vector2Int cell;
        public Vector3 allowedDirection;
        public Quaternion rotation;
        public bool isReversible;
        public int groupId;
        public int flipsAfterPasses;
        public int passCount;
        public bool isFlipped;
        public MineGate presentation;
    }

    private sealed class TunnelRuntime
    {
        public Vector2Int destCell;
        public int forcedExitRotationY;
        public int openingRotationY;
        public bool hasOpeningDirection;
        public Vector3 openingDirection;
        public int pairColorIndex;
        public TunnelPortalObstacleVisual3D visual;
    }

    private static readonly Vector3[] WorldDirections = {
        Vector3.forward,
        Vector3.back,
        Vector3.left,
        Vector3.right
    };

    private string[] rows = Array.Empty<string>();
    private readonly Dictionary<Vector2Int, Vector3> bridgeAxes = new Dictionary<Vector2Int, Vector3>();
    private readonly Dictionary<Vector2Int, GateRuntime> gates = new Dictionary<Vector2Int, GateRuntime>();
    private readonly Dictionary<Vector2Int, UnloadStation3D> stations = new Dictionary<Vector2Int, UnloadStation3D>();
    private readonly Dictionary<Vector2Int, TunnelRuntime> tunnels = new Dictionary<Vector2Int, TunnelRuntime>();

    public int Width { get; private set; }
    public int Length { get; private set; }
    public float TileSize { get; private set; } = 1f;
    private float offsetX;
    private float offsetZ;

    public void Initialize(LevelData data, float tileSize)
    {
        TileSize = tileSize;
        rows = TrimMaze(data.mazeDataString);
        Width = rows.Length > 0 ? rows[0].Length : 0;
        Length = rows.Length;
        offsetX = (Width - 1) * tileSize * 0.5f;
        offsetZ = (Length - 1) * tileSize * 0.5f;

        bridgeAxes.Clear();
        foreach (BridgeConfig bridge in data.bridges ?? Array.Empty<BridgeConfig>())
        {
            bridgeAxes[new Vector2Int(bridge.x, bridge.z)] = CardinalDirection(bridge.rotationY);
        }

        gates.Clear();
        foreach (GateConfig gate in data.gates ?? Array.Empty<GateConfig>())
        {
            if (gate == null) continue;
            Vector2Int cell = new Vector2Int(gate.x, gate.z);
            Quaternion rotation = Quaternion.Euler(0f, gate.rotationY, 0f);
            gates[cell] = new GateRuntime
            {
                cell = cell,
                allowedDirection = CardinalDirection(gate.rotationY),
                rotation = rotation,
                isReversible = gate.isReversible,
                groupId = gate.groupId,
                flipsAfterPasses = gate.isReversible ? Mathf.Max(1, gate.flipsAfterPasses) : 0,
                passCount = 0,
                isFlipped = false
            };
        }

        tunnels.Clear();
        foreach (TeleportConfig tp in data.teleports ?? Array.Empty<TeleportConfig>())
        {
            if (tp == null) continue;
            Vector2Int entryCell = new Vector2Int(tp.entryX, tp.entryZ);
            Vector2Int exitCell = new Vector2Int(tp.exitX, tp.exitZ);
            int entryOpenRot = tp.entryExitRotationY >= 0 ? tp.entryExitRotationY : ResolveDeadEndOpeningRotationY(entryCell);
            int exitOpenRot = tp.exitExitRotationY >= 0 ? tp.exitExitRotationY : ResolveDeadEndOpeningRotationY(exitCell);

            tunnels[entryCell] = new TunnelRuntime
            {
                destCell = exitCell,
                forcedExitRotationY = exitOpenRot,
                openingRotationY = entryOpenRot,
                hasOpeningDirection = entryOpenRot >= 0,
                openingDirection = entryOpenRot >= 0 ? CardinalDirection(entryOpenRot) : Vector3.zero,
                pairColorIndex = tp.pairColorIndex
            };
            if (tp.bidirectional)
            {
                tunnels[exitCell] = new TunnelRuntime
                {
                    destCell = entryCell,
                    forcedExitRotationY = entryOpenRot,
                    openingRotationY = exitOpenRot,
                    hasOpeningDirection = exitOpenRot >= 0,
                    openingDirection = exitOpenRot >= 0 ? CardinalDirection(exitOpenRot) : Vector3.zero,
                    pairColorIndex = tp.pairColorIndex
                };
            }
        }
    }

    public void RegisterStation(Vector2Int cell, UnloadStation3D station)
    {
        stations[cell] = station;
    }

    public void UnregisterStation(Vector2Int cell)
    {
        stations.Remove(cell);
    }

        public bool IsTrack(Vector2Int cell)
    {
        if (!IsInside(cell)) return false;
        return LevelGridCellRules.IsTrack(rows[cell.y][cell.x]);
    }

    public bool IsBridge(Vector2Int cell, out Vector3 axis)
    {
        return bridgeAxes.TryGetValue(cell, out axis);
    }

    private bool CanEnterCell(Vector2Int target, Vector3 direction)
    {
        if (!IsTrack(target)) return false;
        if (gates.TryGetValue(target, out GateRuntime gate) &&
            Vector3.Dot(direction.normalized, gate.allowedDirection.normalized) <= 0.5f)
            return false;
        if (tunnels.TryGetValue(target, out TunnelRuntime tunnel) &&
            tunnel.hasOpeningDirection &&
            Vector3.Dot(direction.normalized, -tunnel.openingDirection.normalized) <= 0.5f)
            return false;
        return true;
    }

    private static Vector3 SnapToCardinalWorldDirection(Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.25f) return Vector3.zero;
        if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.z))
            return dir.x > 0f ? Vector3.right : Vector3.left;
        return dir.z > 0f ? Vector3.forward : Vector3.back;
    }

    public List<Vector3> GetValidDirections(Vector3 currentWorldPos)
    {
        Vector2Int current = WorldToCell(currentWorldPos);
        List<Vector3> valid = new List<Vector3>(4);
        foreach (Vector3 direction in WorldDirections)
        {
            Vector2Int target = current + WorldDirectionToCellDelta(direction);
            if (!CanEnterCell(target, direction)) continue;
            valid.Add(direction);
        }
        return valid;
    }

    public bool LeadsToBlockedCorridorDeadEnd(Vector3 currentWorldPos, Vector3 direction)
    {
        return LeadsToBlockedCorridorDeadEnd(WorldToCell(currentWorldPos), direction);
    }

    public bool LeadsToBlockedCorridorDeadEnd(Vector2Int startCell, Vector3 direction)
    {
        Vector3 heading = SnapToCardinalWorldDirection(direction);
        if (heading.sqrMagnitude < 0.25f) return false;

        Vector2Int cell = startCell + WorldDirectionToCellDelta(heading);
        if (!IsTrack(cell)) return false;
        if (!CanEnterCell(cell, heading)) return true;

        int maxSteps = Mathf.Max(16, Width * Length);
        for (int step = 0; step < maxSteps; step++)
        {
            if (stations.ContainsKey(cell)) return false;
            if (tunnels.ContainsKey(cell)) return false;
            if (gates.TryGetValue(cell, out GateRuntime enteredGate) && enteredGate.isReversible)
                return false;

            int exitCount = 0;
            Vector3 singleExit = Vector3.zero;
            bool hasStraightExit = false;
            bool blockedByDirectionalObstacle = false;

            foreach (Vector3 candidate in WorldDirections)
            {
                if (Vector3.Dot(candidate, -heading) > 0.5f) continue;

                Vector2Int next = cell + WorldDirectionToCellDelta(candidate);
                if (!IsTrack(next)) continue;

                if (CanEnterCell(next, candidate))
                {
                    exitCount++;
                    singleExit = candidate;
                    if (Vector3.Dot(candidate, heading) > 0.5f)
                        hasStraightExit = true;
                }
                else
                {
                    blockedByDirectionalObstacle = true;
                }
            }

            if (bridgeAxes.ContainsKey(cell) && hasStraightExit)
            {
                exitCount = 1;
                singleExit = heading;
            }

            if (exitCount == 0)
                return blockedByDirectionalObstacle;

            if (exitCount > 1)
                return false;

            heading = singleExit;
            cell = cell + WorldDirectionToCellDelta(heading);
            if (cell == startCell)
                return false;
        }

        return false;
    }

    public Vector2Int WorldToCell(Vector3 worldPos)
    {
        int cx = Mathf.RoundToInt((worldPos.x + offsetX) / TileSize);
        int cz = Mathf.RoundToInt((offsetZ - worldPos.z) / TileSize);
        return new Vector2Int(cx, cz);
    }

        public Vector3 SnapToCell(Vector3 worldPos)
    {
        return CellToWorld(WorldToCell(worldPos));
    }
        public Vector3 CellToWorld(Vector2Int cell, float y)
    {
        return new Vector3(cell.x * TileSize - offsetX, y, offsetZ - cell.y * TileSize);
    }
    public Vector3 CellToWorld(Vector2Int cell)
    {
        return new Vector3(cell.x * TileSize - offsetX, 0f, offsetZ - cell.y * TileSize);
    }

        public UnloadStation3D GetStation(Vector3 worldPos)
    {
        return GetStationAt(worldPos);
    }
    
    public UnloadStation3D GetStationAt(Vector3 worldPos)
    {
        Vector2Int cell = WorldToCell(worldPos);
        stations.TryGetValue(cell, out UnloadStation3D station);
        return station;
    }

        public IEnumerable<UnloadStation3D> GetStations()
    {
        return stations.Values;
    }
    public IEnumerable<UnloadStation3D> GetAllStations()
    {
        return stations.Values;
    }

    public void RegisterGatePresentation(Vector2Int cell, MineGate presentation)
    {
        if (presentation == null || !gates.TryGetValue(cell, out GateRuntime gate)) return;
        gate.presentation = presentation;
        SyncGatePresentation(gate);
    }

    public void NotifyTrainEntered(Vector3 worldPosition)
    {
        NotifyTrainEntered(worldPosition, 0f);
    }

    public void NotifyTrainEntered(Vector3 worldPosition, float visualFlipDelay)
    {
        Vector2Int cell = WorldToCell(worldPosition);
        if (!gates.TryGetValue(cell, out GateRuntime gate)) return;

        if (gate.isReversible)
        {
            int quota = Mathf.Max(1, gate.flipsAfterPasses);
            gate.passCount = Mathf.Min(gate.passCount + 1, quota);

            bool allReached = true;
            foreach (GateRuntime other in gates.Values)
            {
                if (!other.isReversible || other.groupId != gate.groupId) continue;
                int otherQuota = Mathf.Max(1, other.flipsAfterPasses);
                if (other.passCount < otherQuota)
                {
                    allReached = false;
                    break;
                }
            }

            if (allReached)
            {
                foreach (GateRuntime other in gates.Values)
                {
                    if (!other.isReversible || other.groupId != gate.groupId) continue;
                    other.isFlipped = !other.isFlipped;
                    other.allowedDirection = -other.allowedDirection;
                    other.rotation = Quaternion.LookRotation(other.allowedDirection, Vector3.up);
                    other.passCount = 0;
                    SyncGatePresentation(other, animateFlip: true, flipDelaySeconds: visualFlipDelay);
                }
            }
            else
            {
                SyncGatePresentation(gate, animateFlip: false);
            }
        }

        if (gate.presentation != null)
            gate.presentation.NotifyTrainEntered();
    }

    public List<GateRuntimeState> CaptureGateStates()
    {
        List<GateRuntimeState> states = new List<GateRuntimeState>(gates.Count);
        foreach (GateRuntime gate in gates.Values)
        {
            states.Add(new GateRuntimeState(
                gate.cell,
                gate.allowedDirection,
                gate.rotation,
                gate.isReversible,
                gate.passCount,
                gate.flipsAfterPasses,
                gate.isFlipped));
        }
        return states;
    }

    public void RestoreGateState(GateRuntimeState state)
    {
        if (!gates.TryGetValue(state.cell, out GateRuntime gate)) return;
        gate.allowedDirection = state.allowedDirection;
        gate.rotation = state.rotation;
        gate.passCount = state.passCount;
        gate.isFlipped = state.isFlipped;
        SyncGatePresentation(gate, animateFlip: false);
    }

    public int GetTunnelOpeningRotationY(Vector2Int cell)
    {
        return tunnels.TryGetValue(cell, out TunnelRuntime tunnel) ? tunnel.openingRotationY : -1;
    }

    private int ResolveDeadEndOpeningRotationY(Vector2Int cell)
    {
        int foundRot = -1;
        int count = 0;
        foreach (Vector3 dir in WorldDirections)
        {
            Vector2Int neighbor = cell + WorldDirectionToCellDelta(dir);
            if (!IsTrack(neighbor)) continue;
            count++;
            if (Mathf.Abs(dir.x) > Mathf.Abs(dir.z))
                foundRot = dir.x > 0f ? 90 : 270;
            else
                foundRot = dir.z > 0f ? 0 : 180;
        }
        return count == 1 ? foundRot : -1;
    }

    public void RegisterTunnelVisual(Vector2Int cell, TunnelPortalObstacleVisual3D visual)
    {
        if (visual == null) return;
        if (tunnels.TryGetValue(cell, out TunnelRuntime tunnel))
            tunnel.visual = visual;
    }

    public bool TryGetTunnelDestination(
        Vector3 worldPos,
        Vector3 incomingDir,
        out Vector2Int srcCell,
        out Vector2Int destCell,
        out Vector3 destWorld,
        out Vector3 exitDir,
        out bool isJunction,
        out bool isDeadEnd)
    {
        srcCell = WorldToCell(worldPos);
        if (!tunnels.TryGetValue(srcCell, out TunnelRuntime tunnel))
        {
            destCell = default;
            destWorld = default;
            exitDir = default;
            isJunction = false;
            isDeadEnd = false;
            return false;
        }

        destCell = tunnel.destCell;
        destWorld = CellToWorld(destCell, worldPos.y);
        List<Vector3> exits = GetValidDirections(destWorld);

        if (tunnel.forcedExitRotationY >= 0)
        {
            Vector3 forced = CardinalDirection(tunnel.forcedExitRotationY);
            if (ContainsDirection(exits, forced))
            {
                exitDir = forced;
                isJunction = false;
                isDeadEnd = false;
                return true;
            }
        }

        if (incomingDir.sqrMagnitude > 0.1f && ContainsDirection(exits, incomingDir))
        {
            exitDir = incomingDir.normalized;
            isJunction = false;
            isDeadEnd = false;
            return true;
        }

        if (exits.Count == 1)
        {
            exitDir = exits[0];
            isJunction = false;
            isDeadEnd = false;
            return true;
        }

        if (exits.Count > 1)
        {
            exitDir = Vector3.zero;
            isJunction = true;
            isDeadEnd = false;
            return true;
        }

        exitDir = Vector3.zero;
        isJunction = false;
        isDeadEnd = true;
        return true;
    }

    public void TriggerTunnelPulse(Vector2Int srcCell, Vector2Int destCell)
    {
        if (tunnels.TryGetValue(srcCell, out TunnelRuntime src) && src.visual != null)
            src.visual.PlayTransitPulse();
        if (tunnels.TryGetValue(destCell, out TunnelRuntime dest) && dest.visual != null)
            dest.visual.PlayTransitPulse();
    }

    private static bool ContainsDirection(List<Vector3> list, Vector3 dir)
    {
        Vector3 norm = dir.normalized;
        for (int i = 0; i < list.Count; i++)
        {
            if (Vector3.Dot(list[i].normalized, norm) > 0.9f)
                return true;
        }
        return false;
    }

        public UnloadStation3D GetStation(Vector2Int cell)
    {
        stations.TryGetValue(cell, out UnloadStation3D s);
        return s;
    }

    public bool IsBridge(Vector3 worldPos)
    {
        return bridgeAxes.ContainsKey(WorldToCell(worldPos));
    }

    public bool IsOverpassDirection(Vector3 worldPos, Vector3 dir)
    {
        if (bridgeAxes.TryGetValue(WorldToCell(worldPos), out Vector3 axis))
        {
            return Mathf.Abs(Vector3.Dot(dir.normalized, axis.normalized)) > 0.5f;
        }
        return false;
    }

    public bool IsSpecialTrack(Vector2Int cell)
    {
        return bridgeAxes.ContainsKey(cell) || gates.ContainsKey(cell) || stations.ContainsKey(cell) || tunnels.ContainsKey(cell);
    }

    public int CountTrackNeighbors(Vector2Int cell)
    {
        int count = 0;
        foreach (Vector3 direction in WorldDirections)
        {
            Vector2Int target = cell + WorldDirectionToCellDelta(direction);
            if (IsTrack(target)) count++;
        }
        return count;
    }

    public bool IsPlainTrack(Vector2Int cell)
    {
        return IsTrack(cell) && !IsSpecialTrack(cell);
    }

    public bool IsInside(Vector2Int cell)
    {
        return cell.x >= 0 && cell.x < Width && cell.y >= 0 && cell.y < Length;
    }

        public char GetCell(Vector2Int cell)
    {
        if (!IsInside(cell)) return '\0';
        return rows[cell.y][cell.x];
    }

    public static Vector2Int WorldDirectionToCellDelta(Vector3 direction)
    {
                return LevelGridDirectionRules.WorldToCellDelta(direction);
    }

        private static Vector3 CardinalDirection(int rotationY)
    {
        return LevelGridDirectionRules.RotationToWorldDirection(rotationY);
    }

    private static string[] TrimMaze(string maze)
    {
        if (string.IsNullOrEmpty(maze)) return Array.Empty<string>();
        string[] raw = maze.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < raw.Length; i++) raw[i] = raw[i].Trim();
        return raw;
    }

    private static void SyncGatePresentation(GateRuntime gate, bool animateFlip = false, float flipDelaySeconds = 0f)
    {
        if (gate.presentation == null) return;
        gate.presentation.RestoreRuntimeState(new MineGate.RuntimeState
        {
            rotation = gate.rotation,
            isReversible = gate.isReversible,
            passCount = gate.passCount,
            flipsAfterPasses = gate.flipsAfterPasses,
            isFlipped = gate.isFlipped,
            animateFlip = animateFlip,
            flipDelaySeconds = flipDelaySeconds
        });
    }
}








