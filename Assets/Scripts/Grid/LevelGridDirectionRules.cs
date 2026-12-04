using UnityEngine;

public static class LevelGridDirectionRules
{
    public static int RotationToDirectionIndex(int rotationY)
    {
        int normalized = rotationY % 360;
        if (normalized < 0) normalized += 360;

        switch (normalized)
        {
            case 90: return 1;
            case 180: return 2;
            case 270: return 3;
            default: return 0;
        }
    }

    public static Vector2Int RotationToCellDelta(int rotationY)
    {
        switch (RotationToDirectionIndex(rotationY))
        {
            case 1: return Vector2Int.right;
            case 2: return Vector2Int.up;
            case 3: return Vector2Int.left;
            default: return Vector2Int.down;
        }
    }

    public static Vector2Int WorldToCellDelta(Vector3 worldDirection)
    {
        return new Vector2Int(
            Mathf.RoundToInt(worldDirection.x),
            -Mathf.RoundToInt(worldDirection.z));
    }

    public static Vector3 CellToWorldDirection(Vector2Int cellDelta)
    {
        return new Vector3(cellDelta.x, 0f, -cellDelta.y);
    }

    public static Vector3 RotationToWorldDirection(int rotationY)
    {
        return CellToWorldDirection(RotationToCellDelta(rotationY));
    }
}
