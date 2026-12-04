using UnityEngine;

/// <summary>Only disposable presentation nodes may carry this marker.</summary>
[DisallowMultipleComponent]
public sealed class TrainDecoration3D : MonoBehaviour
{
    public static bool IsDecorative(Transform leaf, Transform structuralRoot)
    {
        for (Transform node = leaf; node != null; node = node.parent)
        {
            if (node.GetComponent<TrainDecoration3D>() != null) return true;
            if (node == structuralRoot) break;
        }
        return false;
    }
}
