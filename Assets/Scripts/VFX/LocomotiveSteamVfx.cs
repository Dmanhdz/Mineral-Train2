using UnityEngine;

/// <summary>
/// Emits soft procedural steam puffs from the locomotive's chimney while moving.
/// Purely visual child ParticleSystem with zero physics/colliders.
/// </summary>
public sealed class LocomotiveSteamVfx : MonoBehaviour
{
    private TrainController3D _train;
    private ParticleSystem _steamPs;
    private ParticleSystem.EmissionModule _emission;

    private void Start()
    {
        _train = GetComponent<TrainController3D>();
        CreateSteamEmitter();
    }

    private void CreateSteamEmitter()
    {
        if (_steamPs != null) return;

        GameVfxManager.EnsureInstance();
        GameObject child = new GameObject("LocomotiveSteamPuffs");
        child.transform.SetParent(transform, false);
        child.transform.localPosition = new Vector3(0f, 0.78f, 0.26f);

        _steamPs = child.AddComponent<ParticleSystem>();
        _steamPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _steamPs.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
        main.startColor = new Color(1f, 0.98f, 0.94f, 0.55f);
        main.gravityModifier = -0.18f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var shape = _steamPs.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.05f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var sizeOverLifetime = _steamPs.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.85f));

        var colorOverLifetime = _steamPs.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = fade;

        _emission = _steamPs.emission;
        _emission.rateOverTime = 1.5f;

        var renderer = _steamPs.GetComponent<ParticleSystemRenderer>();
        if (GameVfxManager.Instance != null)
            renderer.sharedMaterial = GameVfxManager.Instance.GetAlphaParticleMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        _steamPs.Play();
    }

    private void Update()
    {
        if (_steamPs == null || _train == null) return;

        bool visible = _train.PresentationVisible;
        if (!visible)
        {
            _emission.rateOverTime = 0f;
            return;
        }

        _emission.rateOverTime = _train.IsMoving ? 11f : 1.5f;
    }
}

