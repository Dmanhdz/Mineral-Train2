using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Full-screen, persistent loading UI for scene changes and level rebuilds.</summary>
public sealed class SceneLoadingScreen : MonoBehaviour
{
    private const float FadeSeconds = 0.20f;
    private const float MinimumVisibleSeconds = 1.05f;
    private const float FillWidth = 752f;

    private static SceneLoadingScreen instance;
    private CanvasGroup group;
    private RectTransform fill;
    private Image fillImage;
    private TextMeshProUGUI status;
    private RectTransform[] tiles;
    private Texture2D roundedTexture;
    private Sprite roundedSprite;
    private float startedAt;
    private float progress;
    private float progressGoal;
    private bool busy;

    public static bool IsActive => instance != null && instance.busy;

    public static void LoadScene(string sceneName, string title, Action prepare = null)
    {
        if (string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"SceneLoadingScreen: Scene '{sceneName}' is unavailable.");
            return;
        }

        SceneLoadingScreen screen = GetOrCreate();
        if (!screen.Begin(title)) return;
        screen.StartCoroutine(screen.LoadSceneRoutine(sceneName, prepare));
    }

    public static void BuildLevel(int levelId, Func<bool> build)
    {
        if (build == null) return;
        SceneLoadingScreen screen = GetOrCreate();
        if (!screen.Begin($"LEVEL {levelId}")) return;
        screen.StartCoroutine(screen.BuildLevelRoutine(build));
    }

    private static SceneLoadingScreen GetOrCreate()
    {
        if (instance != null) return instance;
        GameObject root = new GameObject(
            "SceneLoadingScreen",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup));
        instance = root.AddComponent<SceneLoadingScreen>();
        instance.BuildView();
        DontDestroyOnLoad(root);
        return instance;
    }

    private void BuildView()
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 9999;
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        RectTransform root = GetComponent<RectTransform>();
        Stretch(root);
        roundedSprite = MakeRoundedSprite();

        RectTransform background = AddImage(
            "PurpleBackground", root, new Color(0.55f, 0.31f, 0.91f, 1f));
        Stretch(background);
        background.GetComponent<Image>().raycastTarget = true;

        RectTransform tileRoot = AddRect("MovingMapTiles", root);
        Stretch(tileRoot);
        tiles = new RectTransform[7];
        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i] = AddImage(
                "MapTile_" + i, tileRoot, new Color(0.78f, 0.61f, 1f, 0.24f), roundedSprite);
            Center(tiles[i], new Vector2(730f, 235f), new Vector2(0f, -1010f + 340f * i));
        }

        RectTransform safe = AddRect("SafeAreaContent", root);
        Stretch(safe);
        safe.gameObject.AddComponent<MobileSafeArea>();
        TMP_FontAsset font = FindFont();



        RectTransform bottom = AddRect("LoadingArea", safe);
        bottom.anchorMin = bottom.anchorMax = new Vector2(0.5f, 0f);
        bottom.pivot = new Vector2(0.5f, 0f);
        bottom.sizeDelta = new Vector2(900f, 320f);
        bottom.anchoredPosition = new Vector2(0f, 150f);

        TextMeshProUGUI loading = AddText("LoadingTitle", bottom, font, 62f);
        loading.text = "LOADING";
        loading.color = Color.white;
        Center(loading.rectTransform, new Vector2(780f, 80f), new Vector2(0f, 80f));

        status = AddText("LoadingStatus", bottom, font, 30f);
        status.color = new Color(1f, 0.94f, 0.75f, 1f);
        Center(status.rectTransform, new Vector2(800f, 60f), Vector2.zero);

        RectTransform frame = AddImage(
            "ProgressFrame", bottom, new Color(1f, 0.79f, 0.19f, 1f), roundedSprite);
        Center(frame, new Vector2(780f, 62f), new Vector2(0f, -80f));
        RectTransform track = AddImage(
            "ProgressTrack", frame, new Color(0.20f, 0.10f, 0.39f, 1f), roundedSprite);
        Stretch(track, new Vector2(6f, 6f));
        fill = AddImage(
            "ProgressFill", track, new Color(1f, 0.86f, 0.22f, 1f), roundedSprite);
        fill.anchorMin = fill.anchorMax = new Vector2(0f, 0.5f);
        fill.pivot = new Vector2(0f, 0.5f);
        fill.anchoredPosition = new Vector2(5f, 0f);
        fillImage = fill.GetComponent<Image>();
        SetProgress(0f);
    }

    private bool Begin(string title)
    {
        if (busy) return false;
        busy = true;
        startedAt = Time.unscaledTime;
        progressGoal = 0.06f;
        SetProgress(0f);
                status.text = "PREPARING TRACKS";
        group.alpha = 0f;
        group.interactable = true;
        group.blocksRaycasts = true;
        transform.SetAsLastSibling();
        return true;
    }

    private IEnumerator LoadSceneRoutine(string sceneName, Action prepare)
    {
        yield return Fade(1f);
        status.text = "LOADING MAP";
        progressGoal = 0.12f;
        yield return null; // Render the loader before switching scenes.

        AsyncOperation operation = null;
        Exception failure = null;
        try
        {
            prepare?.Invoke();
            operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null) throw new InvalidOperationException("Scene load did not start.");
        }
        catch (Exception error)
        {
            failure = error;
        }
        if (failure != null)
        {
            yield return Fail(failure);
            yield break;
        }

        while (!operation.isDone)
        {
            progressGoal = Mathf.Max(
                progressGoal, 0.12f + 0.76f * Mathf.Clamp01(operation.progress / 0.9f));
            yield return null;
        }
        yield return null; // Let the new scene finish Start and build its map.
        yield return Complete();
    }

    private IEnumerator BuildLevelRoutine(Func<bool> build)
    {
        yield return Fade(1f);
        status.text = "BUILDING ROUTE";
        progressGoal = 0.20f;
        yield return null; // Show one complete loader frame before the synchronous build.

        bool built = false;
        Exception failure = null;
        try
        {
            built = build();
        }
        catch (Exception error)
        {
            failure = error;
        }
        if (!built)
        {
            yield return Fail(failure);
            yield break;
        }
        yield return null;
        yield return Complete();
    }

    private IEnumerator Complete()
    {
        status.text = "READY TO ROLL";
        progressGoal = 1f;
        while (progress < 0.995f) yield return null;
        SetProgress(1f);
        while (Time.unscaledTime - startedAt < MinimumVisibleSeconds) yield return null;
        yield return Fade(0f);
        Finish();
    }

    private IEnumerator Fail(Exception error)
    {
        if (error != null) Debug.LogError($"SceneLoadingScreen: {error}");
        else Debug.LogError("SceneLoadingScreen: Level build failed; keeping the current map.");
        status.text = "LOAD FAILED";
        yield return new WaitForSecondsRealtime(0.25f);
        yield return Fade(0f);
        Finish();
    }

    private IEnumerator Fade(float target)
    {
        float initial = group.alpha;
        float elapsed = 0f;
        while (elapsed < FadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(initial, target, Mathf.Clamp01(elapsed / FadeSeconds));
            yield return null;
        }
        group.alpha = target;
    }

    private void Finish()
    {
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        busy = false;
    }

    private void Update()
    {
        if (!busy) return;
        float delta = Time.unscaledDeltaTime;
        SetProgress(Mathf.MoveTowards(progress, progressGoal, 5.5f * delta));
        float travel = (Time.unscaledTime - startedAt) * 65f;
        float cycle = tiles.Length * 340f;
        for (int i = 0; i < tiles.Length; i++)
        {
            float y = -1010f + i * 340f - travel;
            while (y < -1200f) y += cycle;
            tiles[i].anchoredPosition = new Vector2(0f, y);
        }
    }

    private void SetProgress(float value)
    {
        progress = Mathf.Clamp01(value);
        fill.sizeDelta = new Vector2(FillWidth * progress, 40f);
        fillImage.enabled = progress > 0.001f;
    }

    private static TMP_FontAsset FindFont()
    {
        if (GameUI.Instance != null && GameUI.Instance.theme != null)
            return GameUI.Instance.theme.uiFont;
        LevelSelectMapUI map = FindFirstObjectByType<LevelSelectMapUI>();
        if (map != null && map.theme != null) return map.theme.uiFont;
        return TMP_Settings.defaultFontAsset;
    }

    private static RectTransform AddRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static RectTransform AddImage(
        string name, Transform parent, Color color, Sprite sprite = null)
    {
        GameObject go = new GameObject(
            name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = sprite == null ? Image.Type.Simple : Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    private static TextMeshProUGUI AddText(string name, Transform parent, TMP_FontAsset font, float size)
    {
        GameObject go = new GameObject(
            name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.fontSizeMin = size * 0.65f;
        text.fontSizeMax = size;
        text.enableAutoSizing = true;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect, Vector2 inset = default)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = inset;
        rect.offsetMax = -inset;
    }

    private static void Center(RectTransform rect, Vector2 size, Vector2 offset)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = offset;
    }

    private Sprite MakeRoundedSprite()
    {
        const int size = 64;
        const float radius = 14f;
        roundedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        roundedTexture.name = "LoadingRoundedPanel";
        roundedTexture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - 32f) - 18f, 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - 32f) - 18f, 0f);
                byte alpha = (byte)(255f * Mathf.Clamp01(
                    radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy)));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        roundedTexture.SetPixels32(pixels);
        roundedTexture.Apply(false, false);
        return Sprite.Create(
            roundedTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (roundedSprite != null)
        {
            if (Application.isPlaying) Destroy(roundedSprite);
            else DestroyImmediate(roundedSprite);
        }
        if (roundedTexture != null)
        {
            if (Application.isPlaying) Destroy(roundedTexture);
            else DestroyImmediate(roundedTexture);
        }
    }
}





