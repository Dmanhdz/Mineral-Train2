using Coffee.UIEffects;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attaches mob-sakai/UIEffect UIShiny to a uGUI Graphic and sweeps a glossy highlight
/// periodically using PrimeTween (zero-GC, unscaled time).
/// </summary>
public sealed class UIShineDecorator : MonoBehaviour
{
    private UIShiny _shiny;
    private Tween _sweepTween;
    private float _nextSweepTime;
    private float _interval = 3.6f;
    private float _duration = 0.78f;

    public static UIShineDecorator Attach(
        GameObject target,
        float interval = 3.6f,
        float duration = 0.78f,
        float width = 0.24f,
        float brightness = 0.85f)
    {
        if (target == null || target.GetComponent<Graphic>() == null) return null;

        UIShineDecorator decorator = target.GetComponent<UIShineDecorator>();
        if (decorator == null)
            decorator = target.AddComponent<UIShineDecorator>();

        decorator.Configure(interval, duration, width, brightness);
        return decorator;
    }

    private void Configure(float interval, float duration, float width, float brightness)
    {
        _interval = Mathf.Max(1.0f, interval);
        _duration = Mathf.Max(0.25f, duration);

        _shiny = GetComponent<UIShiny>();
        if (_shiny == null)
            _shiny = gameObject.AddComponent<UIShiny>();

        _shiny.effectFactor = 0f;
        _shiny.width = Mathf.Clamp01(width);
        _shiny.rotation = 135f;
        _shiny.softness = 0.85f;
        _shiny.brightness = Mathf.Clamp01(brightness);
        _shiny.gloss = 0.85f;

        _nextSweepTime = Time.unscaledTime + 0.8f;
    }

    private void Update()
    {
        if (_shiny == null || _sweepTween.isAlive) return;
        if (Time.unscaledTime < _nextSweepTime) return;

        _nextSweepTime = Time.unscaledTime + _interval;
        _shiny.effectFactor = 0f;
        _sweepTween = Tween.Custom(
            this,
            startValue: 0f,
            endValue: 1f,
            duration: _duration,
            onValueChange: (self, value) =>
            {
                if (self != null && self._shiny != null)
                    self._shiny.effectFactor = value;
            },
            ease: Ease.InOutSine,
            useUnscaledTime: true);
    }

    private void OnDisable()
    {
        if (_sweepTween.isAlive)
            _sweepTween.Stop();
    }
}

