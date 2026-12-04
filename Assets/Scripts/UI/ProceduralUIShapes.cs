using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class UICircleGraphic : MaskableGraphic
{
    [SerializeField, Range(12, 96)] private int segments = 48;

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        Rect bounds = rectTransform.rect;
        Vector2 center = bounds.center;
        float radius = Mathf.Min(bounds.width, bounds.height) * 0.5f;
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;
        vertex.position = center;
        vertexHelper.AddVert(vertex);

        int count = Mathf.Max(12, segments);
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            vertex.position = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            vertexHelper.AddVert(vertex);
        }

        for (int i = 0; i < count; i++)
            vertexHelper.AddTriangle(0, i + 1, ((i + 1) % count) + 1);
    }
}

[RequireComponent(typeof(CanvasRenderer))]
public sealed class UIRoundedRectGraphic : MaskableGraphic
{
    [SerializeField, Range(0f, 0.5f)] private float radiusRatio = 0.12f;
    [SerializeField, Range(2, 12)] private int cornerSegments = 8;

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        Rect bounds = rectTransform.rect;
        Vector2 center = bounds.center;
        float radius = Mathf.Min(bounds.width, bounds.height) * radiusRatio;
        radius = Mathf.Clamp(radius, 0f, Mathf.Min(bounds.width, bounds.height) * 0.5f);
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;
        vertex.position = center;
        vertexHelper.AddVert(vertex);

        Vector2[] cornerCenters =
        {
            new Vector2(bounds.xMax - radius, bounds.yMin + radius),
            new Vector2(bounds.xMax - radius, bounds.yMax - radius),
            new Vector2(bounds.xMin + radius, bounds.yMax - radius),
            new Vector2(bounds.xMin + radius, bounds.yMin + radius)
        };
        float[] startAngles = { -90f, 0f, 90f, 180f };
        int steps = Mathf.Max(2, cornerSegments);
        int perimeterCount = 0;

        for (int corner = 0; corner < 4; corner++)
        {
            for (int step = 0; step <= steps; step++)
            {
                float angle = (startAngles[corner] + 90f * step / steps) * Mathf.Deg2Rad;
                vertex.position = cornerCenters[corner] +
                    new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                vertexHelper.AddVert(vertex);
                perimeterCount++;
            }
        }

        for (int i = 0; i < perimeterCount; i++)
            vertexHelper.AddTriangle(0, i + 1, ((i + 1) % perimeterCount) + 1);
    }
}

[RequireComponent(typeof(CanvasRenderer))]
public sealed class UITriangleGraphic : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        Rect bounds = rectTransform.rect;
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;

        vertex.position = new Vector2(bounds.xMin, bounds.yMax);
        vertexHelper.AddVert(vertex);
        vertex.position = new Vector2(bounds.xMax, bounds.yMax);
        vertexHelper.AddVert(vertex);
        vertex.position = new Vector2(bounds.center.x, bounds.yMin);
        vertexHelper.AddVert(vertex);
        vertexHelper.AddTriangle(0, 1, 2);
    }
}
