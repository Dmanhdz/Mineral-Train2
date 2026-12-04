using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System;

public class SceneTransitionUI : MonoBehaviour
{
    private static SceneTransitionUI _instance;
    private CanvasGroup _canvasGroup;
    private Image _overlay;
    private bool _isTransitioning;

    public static bool IsTransitioning => _instance != null && _instance._isTransitioning;

    public static void Transition(Action midPointAction)
    {
        if (_instance == null) CreateInstance();
        if (_instance._isTransitioning) return;
        _instance.StartCoroutine(_instance.TransitionRoutine(midPointAction));
    }

    private static void CreateInstance()
    {
        var go = new GameObject("SceneTransitionUI");
        DontDestroyOnLoad(go);
        
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 9999;
        
        go.AddComponent<GraphicRaycaster>();
        
        _instance = go.AddComponent<SceneTransitionUI>();
        
        var cg = go.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;
        cg.interactable = false;
        _instance._canvasGroup = cg;

        var imgGo = new GameObject("Overlay");
        imgGo.transform.SetParent(go.transform, false);
        var img = imgGo.AddComponent<Image>();
        img.color = new Color(0.1f, 0f, 0.15f, 1f);
        img.raycastTarget = true;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        _instance._overlay = img;
    }

    private IEnumerator TransitionRoutine(Action midPointAction)
    {
        _isTransitioning = true;
        _canvasGroup.blocksRaycasts = true;
        _canvasGroup.interactable = true;

        float duration = 0.25f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _canvasGroup.alpha = Mathf.Clamp01(elapsed / duration);
            yield return null;
        }
        _canvasGroup.alpha = 1f;

        yield return null;

        try 
        {
            midPointAction?.Invoke();
        }
        catch (Exception e)
        {
            Debug.LogError($"SceneTransitionUI midPointAction failed: {e}");
        }

        yield return null;

        elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _canvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / duration);
            yield return null;
        }
        
        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;
        _isTransitioning = false;
    }
}
