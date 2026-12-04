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

        public GateRuntimeState(
            Vector2Int cell,
            Vector3 allowedDirection,
            Quaternion rotation)
        {
            this.cell = cell;
            this.allowedDirection = allowedDirection;
            this.rotation = rotation;
        }
    }

    private sealed class GateRuntime
    {
        public Vector2Int cell;
        public Vector3 allowedDirection;
        public Quaternion rotation;
        
        public MineGate presentation;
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
            Vector2Int cell = new Vector2Int(gate.x, gate.z);
            Quaternion rotation = Quaternion.Euler(0f, gate.rotationY, 0f);
            gates[cell] = new GateRuntime
            {
                cell = cell,
                allowedDirection = CardinalDirection(gate.rotationY),
                rotation = rotation
            };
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

    public List<Vector3> GetValidDirections(Vector3 currentWorldPos)
    {
        Vector2Int current = WorldToCell(currentWorldPos);
        List<Vector3> valid = new List<Vector3>(4);
        foreach (Vector3 direction in WorldDirections)
        {
            Vector2Int target = current + WorldDirectionToCellDelta(direction);
            if (!IsTrack(target)) continue;
            if (gates.TryGetValue(target, out GateRuntime gate) &&
                Vector3.Dot(direction.normalized, gate.allowedDirection.normalized) <= 0.5f)
                continue;
            valid.Add(direction);
        }
        return valid;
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
        // Gate is immutable in modern design. Keep method as no-op.
    }

    public List<GateRuntimeState> CaptureGateStates()
    {
        List<GateRuntimeState> states = new List<GateRuntimeState>(gates.Count);
        foreach (GateRuntime gate in gates.Values)
        {
            states.Add(new GateRuntimeState(
                gate.cell,
                gate.allowedDirection,
                gate.rotation));
        }
        return states;
    }

    public void RestoreGateState(GateRuntimeState state)
    {
        if (!gates.TryGetValue(state.cell, out GateRuntime gate)) return;
        gate.allowedDirection = state.allowedDirection;
        gate.rotation = state.rotation;
        SyncGatePresentation(gate);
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
        return bridgeAxes.ContainsKey(cell) || gates.ContainsKey(cell) || stations.ContainsKey(cell);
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

    private static void SyncGatePresentation(GateRuntime gate)
    {
        if (gate.presentation == null) return;
                gate.presentation.RestoreRuntimeState(new MineGate.RuntimeState
        {
            rotation = gate.rotation
        });
    }
}








