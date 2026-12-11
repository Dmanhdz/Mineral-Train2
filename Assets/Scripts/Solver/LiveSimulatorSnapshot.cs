using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Captures the live 3D gameplay state (locomotive, wagons, minerals, boat queues)
/// into a PureGameplaySimulator instance for real-time A*/BFS/DFS solving.
/// </summary>
public static class LiveSimulatorSnapshot
{
    public static bool TryCapture(
        LevelData levelData,
        TrainController3D train,
        RuntimeLevelGrid grid,
        out PureGameplaySimulator simulator,
        out string error)
    {
        simulator = null;
        error = string.Empty;

        if (levelData == null || train == null || grid == null)
        {
            error = "Missing levelData, train, or runtime grid.";
            return false;
        }

        if (!PureGameplayDefinition.TryCreate(levelData, out PureGameplayDefinition definition, out List<string> errors))
        {
            error = errors != null && errors.Count > 0 ? errors[0] : "Invalid level definition.";
            return false;
        }

        PureGameplayState state = new PureGameplayState();
        Vector2Int headCell = grid.WorldToCell(train.transform.position);
        state.headCell = new PureGridCell(headCell.x, headCell.y);
        bool hasDir = train.CurrentDirection.sqrMagnitude >= 0.1f;
        state.hasDirection = hasDir;
        state.direction = hasDir ? WorldDirectionToPure(train.CurrentDirection) : PureGridDirection.North;
        state.headIsOverpass = hasDir &&
                               definition.IsBridge(state.headCell) &&
                               definition.IsOverpassDirection(state.headCell, state.direction);
        state.currentWaveIndex = MineralSpawner3D.Instance != null
            ? MineralSpawner3D.Instance.CurrentFixedWaveIndex
            : 0;

        state.cargo.AddRange(train.GetLoadedCargoTypes());

        IReadOnlyList<Transform> bodySegments = train.BodySegments;
        for (int i = 0; i < bodySegments.Count; i++)
        {
            Transform seg = bodySegments[i];
            if (seg == null) continue;
            Vector2Int c = grid.WorldToCell(seg.position);
            PureGridCell pCell = new PureGridCell(c.x, c.y);
            bool overpass = definition.IsBridge(pCell) && seg.position.y > train.pathTrainY + 0.15f;
            state.bodySegments.Add(new PureBodySegmentState(pCell, overpass));
        }

        Mineral3D[] activeMinerals = Object.FindObjectsByType<Mineral3D>(FindObjectsSortMode.None);
        for (int i = 0; i < activeMinerals.Length; i++)
        {
            Mineral3D mineral = activeMinerals[i];
            if (mineral == null || mineral.IsCollected || !mineral.gameObject.activeInHierarchy) continue;
            Vector2Int mc = grid.WorldToCell(mineral.transform.position);
            PureGridCell cell = new PureGridCell(mc.x, mc.y);
            if (definition.IsInside(cell))
                state.remainingMinerals[cell] = mineral.mineralType;
        }

        foreach (KeyValuePair<PureGridCell, PureStationDefinition> pair in definition.Stations)
        {
            PureStationRuntimeState runtimeStation = new PureStationRuntimeState(pair.Value);
            UnloadStation3D sceneStation = grid.GetStation(new Vector2Int(pair.Key.x, pair.Key.z));
            if (sceneStation != null && sceneStation.boatQueue != null)
            {
                runtimeStation.currentBoatIndex = sceneStation.boatQueue.ActiveBoatIndex;
                runtimeStation.currentBoatLoad = sceneStation.boatQueue.ActiveBoatLoad;
            }
            state.stations[pair.Key] = runtimeStation;
        }

        foreach (KeyValuePair<PureGridCell, PureGateDefinition> pair in definition.Gates)
            state.gates[pair.Key] = new PureGateRuntimeState(pair.Value);

        List<RuntimeLevelGrid.GateRuntimeState> liveGates = grid.CaptureGateStates();
        for (int i = 0; i < liveGates.Count; i++)
        {
            RuntimeLevelGrid.GateRuntimeState live = liveGates[i];
            PureGridCell pCell = new PureGridCell(live.cell.x, live.cell.y);
            if (state.gates.TryGetValue(pCell, out PureGateRuntimeState gs))
            {
                gs.currentDirection = WorldDirectionToPure(live.allowedDirection);
                gs.passCount = live.passCount;
                gs.isFlipped = live.isFlipped;
            }
        }

        simulator = PureGameplaySimulator.CreateFromState(definition, state);
        return simulator != null;
    }

    public static PureGridDirection WorldDirectionToPure(Vector3 dir)
    {
        Vector2Int delta = RuntimeLevelGrid.WorldDirectionToCellDelta(dir);
        if (delta.x > 0) return PureGridDirection.East;
        if (delta.x < 0) return PureGridDirection.West;
        if (delta.y < 0) return PureGridDirection.North;
        return PureGridDirection.South;
    }

    public static Vector3 PureDirectionToWorld(PureGridDirection dir)
    {
        switch (dir)
        {
            case PureGridDirection.North: return Vector3.forward;
            case PureGridDirection.East: return Vector3.right;
            case PureGridDirection.South: return Vector3.back;
            case PureGridDirection.West: return Vector3.left;
            default: return Vector3.forward;
        }
    }
}

