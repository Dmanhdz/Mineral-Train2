using System.Collections.Generic;
using UnityEngine;

public sealed class TrainGridNavigator
{
    private readonly RuntimeLevelGrid grid;

    public RuntimeLevelGrid Grid => grid;

    public TrainGridNavigator(RuntimeLevelGrid runtimeGrid)
    {
        grid = runtimeGrid;
    }

    public Vector3 SnapToGrid(Vector3 worldPosition)
    {
        return grid != null ? grid.SnapToCell(worldPosition) : worldPosition;
    }

    public List<Vector3> GetValidDirections(Vector3 worldPosition)
    {
        return grid != null ? grid.GetValidDirections(worldPosition) : new List<Vector3>();
    }

    public Vector3 CalculateNextTarget(
        Vector3 currentPosition,
        Vector3 direction,
        float pathTrainY,
        float bridgeTrainY)
    {
        if (grid == null) return currentPosition;

        Vector2Int currentCell = grid.WorldToCell(currentPosition);
        Vector2Int nextCell = currentCell + RuntimeLevelGrid.WorldDirectionToCellDelta(direction);
        Vector3 next = grid.CellToWorld(nextCell, pathTrainY);
        if (grid.IsBridge(next) && grid.IsOverpassDirection(next, direction))
            next.y = bridgeTrainY;
        return next;
    }

    public bool IsBridge(Vector3 worldPosition)
    {
        return grid != null && grid.IsBridge(worldPosition);
    }

    public UnloadStation3D GetStation(Vector3 worldPosition)
    {
        return grid != null ? grid.GetStation(worldPosition) : null;
    }

    public void NotifyTrainEntered(Vector3 worldPosition)
    {
        grid?.NotifyTrainEntered(worldPosition);
    }

    public List<RuntimeLevelGrid.GateRuntimeState> CaptureGateStates()
    {
        return grid != null
            ? grid.CaptureGateStates()
            : new List<RuntimeLevelGrid.GateRuntimeState>();
    }

    public void RestoreGateState(RuntimeLevelGrid.GateRuntimeState state)
    {
        grid?.RestoreGateState(state);
    }

    public void UpdateSegmentLayer(GameObject segment, Vector3 moveDirection)
    {
        if (segment == null) return;

        int layer = LayerMask.NameToLayer("Default");
        if (grid != null && grid.IsBridge(segment.transform.position))
        {
            layer = grid.IsOverpassDirection(segment.transform.position, moveDirection)
                ? LayerMask.NameToLayer("Overpass")
                : LayerMask.NameToLayer("Underpass");
        }
        SetLayerRecursively(segment, layer);
    }

    private static void SetLayerRecursively(GameObject target, int layer)
    {
        if (target == null || layer < 0) return;
        target.layer = layer;
        foreach (Transform child in target.transform)
            SetLayerRecursively(child.gameObject, layer);
    }
}
