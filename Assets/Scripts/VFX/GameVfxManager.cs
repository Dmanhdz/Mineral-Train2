using UnityEngine;

/// <summary>
/// Runtime procedural ParticleSystem VFX spawner (zero external prefab dependencies).
/// Generates soft glow crystal bursts, delivery sparks, tray-full celebrations, boost impacts, and Victory confetti.
/// </summary>
public sealed class GameVfxManager : MonoBehaviour
{
    private static GameVfxManager _instance;

    private Texture2D _glowTexture;
    private Material _additiveParticleMat;
    private Material _alphaParticleMat;
    private readonly System.Collections.Generic.Queue<ParticleSystem> _burstPool = new System.Collections.Generic.Queue<ParticleSystem>(16);
    private AnimationCurve _cachedBurstSizeCurve;
    private readonly ParticleSystem.Burst[] _scratchBursts = new ParticleSystem.Burst[1];

    public static GameVfxManager Instance
    {
        get
        {
            if (_instance == null && Application.isPlaying)
                EnsureInstance();
            return _instance;
        }
    }

    public static void EnsureInstance()
    {
        if (_instance != null || !Application.isPlaying) return;
        GameVfxManager existing = FindAnyObjectByType<GameVfxManager>();
        if (existing != null)
        {
            _instance = existing;
            return;
        }
        GameObject go = new GameObject("GameVfxManager");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GameVfxManager>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        if (_additiveParticleMat != null) Destroy(_additiveParticleMat);
        if (_alphaParticleMat != null) Destroy(_alphaParticleMat);
        if (_glowTexture != null) Destroy(_glowTexture);
    }

    public static void SpawnMineralPickupBurst(Vector3 worldPos, Color color)
    {
        if (!Application.isPlaying) return;
        EnsureInstance();
        _instance?.SpawnBurstInternal("VFX_MineralPickup", worldPos + Vector3.up * 0.1f, color, 18, 0.45f, 2.8f, 0.22f, true);
    }

    public static void SpawnTrayUnloadSpark(Vector3 worldPos, Color color)
    {
        if (!Application.isPlaying) return;
        EnsureInstance();
        _instance?.SpawnBurstInternal("VFX_TrayUnloadSpark", worldPos + Vector3.up * 0.08f, color, 9, 0.34f, 1.9f, 0.15f, true);
    }

    public static void SpawnTrayFullCelebration(Vector3 worldPos, Color color)
    {
        if (!Application.isPlaying) return;
        EnsureInstance();
        _instance?.SpawnBurstInternal("VFX_TrayFull", worldPos + Vector3.up * 0.25f, Color.Lerp(color, new Color(1f, 0.88f, 0.28f, 1f), 0.35f), 34, 0.72f, 4.2f, 0.28f, true);
    }

    public static void SpawnBoostImpactBurst(Vector3 worldPos, Color color)
    {
        if (!Application.isPlaying) return;
        EnsureInstance();
        _instance?.SpawnBurstInternal("VFX_BoostImpact", worldPos + Vector3.up * 0.18f, color, 22, 0.45f, 3.2f, 0.24f, true);
    }

    public static void SpawnVictoryConfetti(Camera cam)
    {
        if (!Application.isPlaying || cam == null) return;
        EnsureInstance();
        _instance?.SpawnConfettiInternal(cam);
    }

    public Material GetAlphaParticleMaterial()
    {
        EnsureAssets();
        return _alphaParticleMat;
    }

    private void EnsureAssets()
    {
        if (_glowTexture == null)
        {
            const int size = 64;
            _glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - dist), 1.85f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            _glowTexture.SetPixels32(pixels);
            _glowTexture.Apply(false, true);
        }

        if (_additiveParticleMat == null)
            _additiveParticleMat = CreateParticleMaterial(additive: true);
        if (_alphaParticleMat == null)
            _alphaParticleMat = CreateParticleMaterial(additive: false);
    }

    private Material CreateParticleMaterial(bool additive)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material mat = new Material(shader);
        mat.mainTexture = _glowTexture;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _glowTexture);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        return mat;
    }

    private void SpawnBurstInternal(string goName, Vector3 pos, Color color, int count, float lifetime, float speed, float startSize, bool additive)
    {
        EnsureAssets();
        ParticleSystem ps = AcquirePooledBurst(goName);
        ps.transform.position = pos;
        ps.gameObject.SetActive(true);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.25f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.55f, startSize);
        main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.45f));
        main.gravityModifier = 0.85f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.None;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        _scratchBursts[0] = new ParticleSystem.Burst(0f, (short)count);
        emission.SetBursts(_scratchBursts);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = additive ? _additiveParticleMat : _alphaParticleMat;

        ps.Play();
        StartCoroutine(ReturnBurstAfterDelay(ps, lifetime + 0.35f));
    }

    private ParticleSystem AcquirePooledBurst(string goName)
    {
        while (_burstPool.Count > 0)
        {
            ParticleSystem pooled = _burstPool.Dequeue();
            if (pooled != null)
            {
                pooled.gameObject.name = goName;
                return pooled;
            }
        }

        if (_cachedBurstSizeCurve == null)
        {
            _cachedBurstSizeCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.7f, 0.55f),
                new Keyframe(1f, 0f));
        }

        GameObject go = new GameObject(goName);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.12f;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, _cachedBurstSizeCurve);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return ps;
    }

    private System.Collections.IEnumerator ReturnBurstAfterDelay(ParticleSystem ps, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (ps == null) yield break;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.gameObject.SetActive(false);
        if (_burstPool.Count < 32)
            _burstPool.Enqueue(ps);
        else
            Destroy(ps.gameObject);
    }

    private void SpawnConfettiInternal(Camera cam)
    {
        EnsureAssets();
        GameObject go = new GameObject("VFX_VictoryConfetti");
        Transform camT = cam.transform;
        go.transform.position = camT.position + camT.forward * 5.2f + camT.up * 1.4f;
        go.transform.rotation = Quaternion.LookRotation(-camT.forward, camT.up);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.4f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
        main.gravityModifier = 0.55f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.82f, 0.18f), 0f),
                new GradientColorKey(new Color(0.18f, 0.88f, 1f), 0.25f),
                new GradientColorKey(new Color(1f, 0.28f, 0.62f), 0.5f),
                new GradientColorKey(new Color(0.32f, 0.94f, 0.36f), 0.75f),
                new GradientColorKey(new Color(1f, 0.55f, 0.16f), 1f)
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(g);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(3.6f, 0.6f, 0.8f);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = _alphaParticleMat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Play();
    }
}

