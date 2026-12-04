using UnityEngine;
using UnityEngine.UI;

public sealed class HomeLocomotiveHero : MonoBehaviour
{
    public static RawImage Create(Transform parent, GameObject locomotivePrefab, Vector2 size, Vector2 anchoredPos)
    {
        GameObject host = new GameObject("LocomotiveHero", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage), typeof(HomeLocomotiveHero));
        host.layer = parent.gameObject.layer;
        host.transform.SetParent(parent, false);

        RectTransform rt = host.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPos;

        HomeLocomotiveHero hero = host.GetComponent<HomeLocomotiveHero>();
        hero.locomotivePrefab = locomotivePrefab;
        hero.displayImage = host.GetComponent<RawImage>();
        hero.displayImage.raycastTarget = false;
        hero.SetupStage();
        return hero.displayImage;
    }

    public GameObject locomotivePrefab;
    private RawImage displayImage;
    private GameObject stageRoot;
    private Camera heroCamera;
    private RenderTexture heroRt;
    private Transform trainRoot;
    private Vector3 trainBaseLocalPos;

    private void SetupStage()
    {
        heroRt = new RenderTexture(640, 480, 16, RenderTextureFormat.ARGB32);
        heroRt.antiAliasing = 4;
        heroRt.Create();
        displayImage.texture = heroRt;

        stageRoot = new GameObject("HomeHero3DStage");
        stageRoot.transform.position = new Vector3(-750f, 120f, 0f);

        GameObject camGo = new GameObject("HeroCamera", typeof(Camera));
        camGo.transform.SetParent(stageRoot.transform, false);
        camGo.transform.localPosition = new Vector3(2.8f, 2.35f, -3.55f);
        camGo.transform.LookAt(stageRoot.transform.position + new Vector3(0.25f, 0.35f, 0f));
        heroCamera = camGo.GetComponent<Camera>();
        heroCamera.clearFlags = CameraClearFlags.SolidColor;
        heroCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        heroCamera.fieldOfView = 30f;
        heroCamera.targetTexture = heroRt;
        heroCamera.allowHDR = false;

        GameObject lightGo = new GameObject("HeroKeyLight", typeof(Light));
        lightGo.transform.SetParent(stageRoot.transform, false);
        lightGo.transform.localRotation = Quaternion.Euler(46f, -32f, 0f);
        Light key = lightGo.GetComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1.15f;
        key.color = new Color(1f, 0.97f, 0.90f, 1f);

        BuildTracks(stageRoot.transform);

        GameObject trainGo = new GameObject("TrainHeroConsist");
        trainGo.transform.SetParent(stageRoot.transform, false);
        trainBaseLocalPos = Vector3.zero;
        trainRoot = trainGo.transform;

        if (locomotivePrefab != null)
        {
            GameObject loco = Instantiate(locomotivePrefab, trainRoot, false);
            loco.transform.localPosition = new Vector3(0.75f, 0.14f, 0f);
            loco.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            loco.transform.localScale = Vector3.one * 0.72f;
        }
        else
        {
            BuildFallbackLocomotive(trainRoot, new Vector3(0.75f, 0.14f, 0f));
        }

        BuildMiniOreWagon(trainRoot, new Vector3(-0.35f, 0.14f, 0f), new Color(1f, 0.80f, 0.14f, 1f));
        BuildMiniOreWagon(trainRoot, new Vector3(-1.25f, 0.14f, 0f), new Color(0.18f, 0.70f, 0.98f, 1f));
    }

    private void Update()
    {
        if (trainRoot == null) return;
        float t = Time.unscaledTime;
        float bob = Mathf.Sin(t * 4.2f) * 0.025f;
        float sway = Mathf.Sin(t * 2.1f) * 1.4f;
        trainRoot.localPosition = trainBaseLocalPos + new Vector3(Mathf.Sin(t * 1.4f) * 0.06f, bob, 0f);
        trainRoot.localRotation = Quaternion.Euler(0f, 0f, sway);
    }

    private void OnDestroy()
    {
        if (heroCamera != null) heroCamera.targetTexture = null;
        if (heroRt != null)
        {
            heroRt.Release();
            Destroy(heroRt);
            heroRt = null;
        }
        if (stageRoot != null) Destroy(stageRoot);
    }

    private static void BuildTracks(Transform parent)
    {
        Color railColor = new Color(0.74f, 0.78f, 0.84f, 1f);
        Color woodColor = new Color(0.50f, 0.30f, 0.16f, 1f);
        CreateBox("RailL", parent, new Vector3(0f, 0.08f, -0.24f), new Vector3(4.2f, 0.06f, 0.06f), railColor);
        CreateBox("RailR", parent, new Vector3(0f, 0.08f, 0.24f), new Vector3(4.2f, 0.06f, 0.06f), railColor);
        for (int i = -5; i <= 5; i++)
        {
            CreateBox($"Tie_{i}", parent, new Vector3(i * 0.36f, 0.03f, 0f), new Vector3(0.12f, 0.05f, 0.72f), woodColor);
        }
    }

    private static void BuildFallbackLocomotive(Transform parent, Vector3 pos)
    {
        GameObject root = new GameObject("LocomotiveFallback");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = pos;
        CreateBox("Chassis", root.transform, new Vector3(0f, 0.18f, 0f), new Vector3(0.86f, 0.14f, 0.56f), new Color(0.24f, 0.22f, 0.30f, 1f));
        CreateBox("Boiler", root.transform, new Vector3(0.14f, 0.42f, 0f), new Vector3(0.56f, 0.36f, 0.46f), new Color(0.92f, 0.26f, 0.24f, 1f));
        CreateBox("Cab", root.transform, new Vector3(-0.24f, 0.50f, 0f), new Vector3(0.32f, 0.52f, 0.50f), new Color(1f, 0.76f, 0.18f, 1f));
        CreateBox("Chimney", root.transform, new Vector3(0.28f, 0.70f, 0f), new Vector3(0.14f, 0.24f, 0.14f), new Color(0.22f, 0.20f, 0.28f, 1f));
    }

    private static void BuildMiniOreWagon(Transform parent, Vector3 pos, Color oreColor)
    {
        GameObject wagon = new GameObject("MiniWagon");
        wagon.transform.SetParent(parent, false);
        wagon.transform.localPosition = pos;
        CreateBox("Tub", wagon.transform, new Vector3(0f, 0.26f, 0f), new Vector3(0.68f, 0.28f, 0.48f), new Color(0.54f, 0.36f, 0.22f, 1f));
        CreateBox("Rim", wagon.transform, new Vector3(0f, 0.41f, 0f), new Vector3(0.72f, 0.06f, 0.52f), new Color(0.38f, 0.25f, 0.16f, 1f));
        CreateBox("Ore", wagon.transform, new Vector3(0f, 0.48f, 0f), new Vector3(0.50f, 0.18f, 0.36f), oreColor);
    }

    private static void CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = DockVisualPalette.GetOpaqueMaterial(color);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}

