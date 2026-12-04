using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

public static class Haptics
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void WebGLVibrate(int durationMs);
#endif

    public static void Vibrate()
    {
        if (!GameSettingsService.HapticsEnabled)
            return;

#if UNITY_ANDROID && !UNITY_EDITOR
        Handheld.Vibrate();
#elif UNITY_WEBGL && !UNITY_EDITOR
        try { WebGLVibrate(20); } catch { }
#endif
    }
}
