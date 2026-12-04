using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UIButtonPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private Tween _scaleTween;
    private Vector3 originalScale = Vector3.one;
    private bool isPressed = false;
    private Graphic[] graphics;
    private Color[] originalColors;

    public bool tintChildren = false;
    public Color pressedTint = new Color(0.8f, 0.8f, 0.8f, 1f);

    private void Awake()
    {
        originalScale = transform.localScale;
        if (tintChildren)
        {
            graphics = GetComponentsInChildren<Graphic>(true);
            originalColors = new Color[graphics.Length];
            for (int i = 0; i < graphics.Length; i++)
                originalColors[i] = graphics[i].color;
        }
    }

    private void OnDisable()
    {
        if (_scaleTween.isAlive)
            _scaleTween.Stop();

        if (isPressed)
        {
            isPressed = false;
            transform.localScale = originalScale;
            ApplyChildTint(false);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        var selectable = GetComponent<Selectable>();
        if (selectable != null && !selectable.interactable) return;

        isPressed = true;
        AudioManager.PlaySfx(SfxId.Button);
        ApplyChildTint(true);

        if (_scaleTween.isAlive) _scaleTween.Stop();
        _scaleTween = Tween.Scale(
            transform,
            endValue: originalScale * 0.92f,
            duration: 0.06f,
            ease: Ease.OutQuad,
            useUnscaledTime: true);
    }

    public void OnPointerUp(PointerEventData eventData) => HandleRelease();
    public void OnPointerExit(PointerEventData eventData) => HandleRelease();

    private void HandleRelease()
    {
        if (!isPressed) return;
        isPressed = false;
        ApplyChildTint(false);

        if (_scaleTween.isAlive) _scaleTween.Stop();
        _scaleTween = Tween.Scale(
            transform,
            endValue: originalScale,
            duration: 0.16f,
            ease: Ease.OutBack,
            useUnscaledTime: true);
    }

    private void ApplyChildTint(bool pressed)
    {
        if (!tintChildren || graphics == null) return;
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
                graphics[i].color = pressed ? (originalColors[i] * pressedTint) : originalColors[i];
        }
    }
}
