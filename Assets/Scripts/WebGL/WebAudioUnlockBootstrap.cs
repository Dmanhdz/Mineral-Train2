using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>
/// Handles browser WebAudio autoplay restrictions by unlocking WebAudio and
/// resuming active music on the user's first pointer or keyboard gesture.
/// </summary>
public sealed class WebAudioUnlockBootstrap : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void WebGLUnlockAudio();

    private bool unlocked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindAnyObjectByType<WebAudioUnlockBootstrap>() != null) return;
        GameObject go = new GameObject("WebAudioUnlockBootstrap");
        DontDestroyOnLoad(go);
        go.AddComponent<WebAudioUnlockBootstrap>();
    }

    private void Update()
    {
        if (unlocked) return;
        bool pointerDown = Pointer.current != null && Pointer.current.press.wasPressedThisFrame;
        bool keyDown = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        if (!pointerDown && !keyDown) return;

        unlocked = true;
        try { WebGLUnlockAudio(); } catch { }
        AudioManager.RefreshSettings();
    }
#endif
}

