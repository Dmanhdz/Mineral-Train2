using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class BoostHexagonGraphic : MaskableGraphic
{
    [SerializeField, Range(0.08f, 0.35f)]
    private float sideInset = 0.20f;

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();

        Rect bounds = rectTransform.rect;
        float inset = bounds.width * sideInset;
        Vector2 center = bounds.center;
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;

        vertex.position = center;
        vertexHelper.AddVert(vertex);

        Vector2[] corners =
        {
            new Vector2(bounds.xMin + inset, bounds.yMin),
            new Vector2(bounds.xMax - inset, bounds.yMin),
            new Vector2(bounds.xMax, center.y),
            new Vector2(bounds.xMax - inset, bounds.yMax),
            new Vector2(bounds.xMin + inset, bounds.yMax),
            new Vector2(bounds.xMin, center.y)
        };

        foreach (Vector2 corner in corners)
        {
            vertex.position = corner;
            vertexHelper.AddVert(vertex);
        }

        for (int i = 0; i < corners.Length; i++)
            vertexHelper.AddTriangle(0, i + 1, ((i + 1) % corners.Length) + 1);
    }
}
