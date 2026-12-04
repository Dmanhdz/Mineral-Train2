using PrimeTween;
using UnityEngine;

/// <summary>
/// Non-drifting PrimeTween camera shake helper for tray-full, boost impacts, and collisions.
/// </summary>
public sealed class CameraJuiceController : MonoBehaviour
{
    private Tween _shakeTween;
    private Vector3 _baseLocalPos;
    private bool _hasBasePos;

    public static void Shake(float strength = 0.14f, float duration = 0.22f)
    {
        if (!Application.isPlaying) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        CameraJuiceController ctrl = cam.GetComponent<CameraJuiceController>();
        if (ctrl == null)
            ctrl = cam.gameObject.AddComponent<CameraJuiceController>();
        ctrl.TriggerShake(strength, duration);
    }

    private void TriggerShake(float strength, float duration)
    {
        if (_shakeTween.isAlive)
        {
            _shakeTween.Stop();
            if (_hasBasePos)
                transform.localPosition = _baseLocalPos;
        }
        else
        {
            _baseLocalPos = transform.localPosition;
            _hasBasePos = true;
        }

        _shakeTween = Tween.ShakeLocalPosition(
            transform,
            strength: new Vector3(strength, strength * 0.8f, 0f),
            duration: duration,
            frequency: 18,
            useUnscaledTime: true);
    }

    private void OnDisable()
    {
        if (_shakeTween.isAlive)
            _shakeTween.Stop();
        if (_hasBasePos)
            transform.localPosition = _baseLocalPos;
        _hasBasePos = false;
    }
}

