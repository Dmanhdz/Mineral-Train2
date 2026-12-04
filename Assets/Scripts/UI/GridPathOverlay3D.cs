using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Renders an in-game 3D LineRenderer trajectory over the grid rails for AI Hint / Auto-Play.
/// </summary>
public sealed class GridPathOverlay3D : MonoBehaviour
{
    private LineRenderer lineRenderer;
    private Material lineMaterial;

    public int PointCount => lineRenderer != null ? lineRenderer.positionCount : 0;

    private void EnsureLine()
    {
        if (lineRenderer != null) return;

        lineRenderer = gameObject.AddComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.loop = false;
        lineRenderer.startWidth = 0.16f;
        lineRenderer.endWidth = 0.10f;
        lineRenderer.numCornerVertices = 4;
        lineRenderer.numCapVertices = 4;
        lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            lineMaterial = new Material(shader);
            lineMaterial.color = new Color(0.18f, 0.95f, 1f, 0.92f);
            lineRenderer.sharedMaterial = lineMaterial;
        }

        lineRenderer.startColor = new Color(0.18f, 0.95f, 1f, 0.95f);
        lineRenderer.endColor = new Color(1f, 0.86f, 0.22f, 0.95f);
    }

    public void ShowPath(IReadOnlyList<PureGridCell> cells, RuntimeLevelGrid grid, float pathY, float bridgeY)
    {
        EnsureLine();
        if (cells == null || cells.Count < 2 || grid == null)
        {
            Clear();
            return;
        }

        int maxPoints = Mathf.Min(cells.Count, 80);
        lineRenderer.enabled = true;
        lineRenderer.positionCount = maxPoints;

        for (int i = 0; i < maxPoints; i++)
        {
            PureGridCell cell = cells[i];
            Vector3 world = grid.CellToWorld(new Vector2Int(cell.x, cell.z), pathY + 0.16f);
            if (i > 0 && grid.IsBridge(world))
            {
                PureGridCell prev = cells[i - 1];
                Vector3 dir = new Vector3(cell.x - prev.x, 0f, prev.z - cell.z);
                if (dir.sqrMagnitude > 0.01f && grid.IsOverpassDirection(world, dir))
                    world.y = bridgeY + 0.16f;
            }
            lineRenderer.SetPosition(i, world);
        }
    }

    public void Clear()
    {
        if (lineRenderer != null)
        {
            lineRenderer.positionCount = 0;
            lineRenderer.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (lineMaterial != null)
            Destroy(lineMaterial);
    }
}

