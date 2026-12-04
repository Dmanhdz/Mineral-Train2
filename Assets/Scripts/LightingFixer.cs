using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class LightingFixer : MonoBehaviour
{
    private VolumeProfile _runtimeProfile;
    private GameObject _volumeObject;

    private void Awake()
    {
        // Warm golden-hour trilight ambient matching Home sunset & crystal palette
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.95f, 0.89f, 0.80f);
        RenderSettings.ambientEquatorColor = new Color(0.86f, 0.78f, 0.68f);
        RenderSettings.ambientGroundColor = new Color(0.56f, 0.45f, 0.36f);

        Light sun = RenderSettings.sun;
        if (sun == null)
        {
            Light[] allLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light l in allLights)
            {
                if (l.type == LightType.Directional) { sun = l; break; }
            }
        }
        if (sun != null)
        {
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
        }

        ConfigurePostProcessing();
    }

    private void ConfigurePostProcessing()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData != null)
                camData.renderPostProcessing = true;
        }

        if (_volumeObject != null) return;

        _volumeObject = new GameObject("RuntimePostProcessVolume");
        _volumeObject.transform.SetParent(transform, false);
        Volume volume = _volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;

        _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();

        Bloom bloom = _runtimeProfile.Add<Bloom>(true);
        bloom.threshold.Override(0.92f);
        bloom.intensity.Override(0.32f);
        bloom.scatter.Override(0.55f);

        ColorAdjustments colorAdj = _runtimeProfile.Add<ColorAdjustments>(true);
        colorAdj.postExposure.Override(0.06f);
        colorAdj.contrast.Override(8f);
        colorAdj.saturation.Override(14f);

        volume.sharedProfile = _runtimeProfile;
    }

    private void OnDestroy()
    {
        if (_runtimeProfile != null)
            Destroy(_runtimeProfile);
    }
}
