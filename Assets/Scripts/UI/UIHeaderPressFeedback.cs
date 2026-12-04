using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Visible press feedback for a button cut out of a baked header image.</summary>
public sealed class UIHeaderPressFeedback : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private const float MinimumPressSeconds = 0.12f;
    private const float ReleaseSeconds = 0.10f;

    private Graphic shade;
    private RectTransform shadeRect;
    private Color pressedColor;
    private Vector2 originalPosition;
    private Vector3 originalScale;
    private Coroutine releaseRoutine;
    private float pressedAt;
    private bool pressed;

    public void Configure(Graphic graphic, Color color)
    {
        shade = graphic;
        shadeRect = graphic.rectTransform;
        pressedColor = color;
        originalPosition = shadeRect.anchoredPosition;
        originalScale = shadeRect.localScale;
        Apply(0f);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        Button button = GetComponent<Button>();
        if (shade == null || (button != null && !button.interactable)) return;

        if (releaseRoutine != null) StopCoroutine(releaseRoutine);
        releaseRoutine = null;
        pressed = true;
        pressedAt = Time.unscaledTime;
        Apply(1f);
    }

    public void OnPointerUp(PointerEventData eventData) => Release();

    public void OnPointerExit(PointerEventData eventData) => Release();

    private void Release()
    {
        if (!pressed || shade == null) return;
        pressed = false;
        if (releaseRoutine != null) StopCoroutine(releaseRoutine);
        releaseRoutine = StartCoroutine(ReleaseRoutine());
    }

    private IEnumerator ReleaseRoutine()
    {
        while (Time.unscaledTime - pressedAt < MinimumPressSeconds)
            yield return null;

        float elapsed = 0f;
        while (elapsed < ReleaseSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            Apply(1f - Mathf.Clamp01(elapsed / ReleaseSeconds));
            yield return null;
        }

        Apply(0f);
        releaseRoutine = null;
    }

    private void Apply(float strength)
    {
        if (shade == null) return;
        Color color = pressedColor;
        color.a *= strength;
        shade.color = color;
        shadeRect.anchoredPosition = originalPosition + Vector2.down * (4f * strength);
        shadeRect.localScale = originalScale * (1f - 0.04f * strength);
    }

    private void OnDisable()
    {
        if (releaseRoutine != null) StopCoroutine(releaseRoutine);
        releaseRoutine = null;
        pressed = false;
        Apply(0f);
    }
}
