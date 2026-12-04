using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.Linq;

public class HomeSceneBuilder
{
    public static void BuildHomeScene()
    {
        string scenePath = "Assets/Scenes/Home.unity";
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        
        // Setup Camera
        GameObject cameraObj = new GameObject("Main Camera", typeof(Camera));
        cameraObj.tag = "MainCamera";
        Camera cam = cameraObj.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.95f, 0.76f, 0.2f, 1f);

        // Add EventSystem to fix missing clicks
        GameObject eventSystemObj = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // Setup Canvas
        GameObject canvasObj = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // Background Image (Full screen)
        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(canvasObj.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.sizeDelta = Vector2.zero;
        
        Image bgImage = bgObj.GetComponent<Image>();
        Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/home_bg_ivory.png");
        if (bgSprite != null) {
            bgImage.sprite = bgSprite;
            bgImage.preserveAspect = true;
            
            // Make background cover the entire screen (Envelope Parent)
            AspectRatioFitter aspectFitter = bgObj.AddComponent<AspectRatioFitter>();
            aspectFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspectFitter.aspectRatio = (float)bgSprite.texture.width / bgSprite.texture.height;
        }

        // SafeArea
        GameObject safeAreaObj = new GameObject("SafeArea", typeof(RectTransform));
        safeAreaObj.transform.SetParent(canvasObj.transform, false);
        RectTransform safeAreaRt = safeAreaObj.GetComponent<RectTransform>();
        safeAreaRt.anchorMin = Vector2.zero;
        safeAreaRt.anchorMax = Vector2.one;
        safeAreaRt.sizeDelta = Vector2.zero;
        safeAreaObj.AddComponent<MobileSafeArea>();

        

        // Settings Button
        Sprite settingsSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/settings_gear.png");
        GameObject settingsObj = new GameObject("SettingsButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonPressScale));
        settingsObj.transform.SetParent(safeAreaRt, false);
        RectTransform settingsRt = settingsObj.GetComponent<RectTransform>();
        settingsRt.anchorMin = new Vector2(1f, 1f);
        settingsRt.anchorMax = new Vector2(1f, 1f);
        settingsRt.pivot = new Vector2(1f, 1f);
        settingsRt.anchoredPosition = new Vector2(-48, -146f);
        settingsRt.sizeDelta = new Vector2(112, 112);
        
        Image settingsImage = settingsObj.GetComponent<Image>();
        if (settingsSprite != null) { settingsImage.sprite = settingsSprite; settingsImage.preserveAspect = true; }

        // Play Button
        Sprite playSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/play_frame_wide_v2.png");
        GameObject playObj = new GameObject("PlayButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonPressScale));
        playObj.transform.SetParent(safeAreaRt, false);
        RectTransform playRt = playObj.GetComponent<RectTransform>();
        playRt.anchorMin = new Vector2(0.5f, 0f);
        playRt.anchorMax = new Vector2(0.5f, 0f);
        playRt.pivot = new Vector2(0.5f, 0f);
        playRt.anchoredPosition = new Vector2(0, 204f);
        playRt.sizeDelta = new Vector2(640f, 195f);

        Image playImage = playObj.GetComponent<Image>();
        if (playSprite != null)
        {
            playImage.sprite = playSprite;
            playImage.type = Image.Type.Simple; playImage.preserveAspect = true;
        }

        // Play Button Text
        GameObject playTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        playTextObj.transform.SetParent(playRt, false);
        RectTransform playTextRt = playTextObj.GetComponent<RectTransform>();
        playTextRt.anchorMin = Vector2.zero;
        playTextRt.anchorMax = Vector2.one;
        playTextRt.offsetMin = new Vector2(82f, 30f);
        playTextRt.offsetMax = new Vector2(-82f, -34f);
        
        TextMeshProUGUI playText = playTextObj.GetComponent<TextMeshProUGUI>();
        playText.text = "PLAY";
        playText.fontSize = 72;
        playText.enableAutoSizing = true;
        playText.fontSizeMin = 30f;
        playText.fontSizeMax = 72f;
        playText.textWrappingMode = TextWrappingModes.NoWrap;
        playText.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/TMP/Rowdies-Bold SDF.asset");
        playText.fontStyle = FontStyles.Bold;
        playText.alignment = TextAlignmentOptions.Center;
        playText.color = Color.white;
        playText.outlineWidth = 0f;
        

        // Attach HomeUI script
        HomeUI homeUI = canvasObj.AddComponent<HomeUI>();
        homeUI.playButton = playObj.GetComponent<Button>();
        homeUI.playText = playText;
        homeUI.settingsButton = settingsObj.GetComponent<Button>();
        homeUI.theme = AssetDatabase.LoadAssetAtPath<GameplayUITheme>("Assets/UI/CommonUI/GameplayUITheme.asset");
        homeUI.catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
        homeUI.locomotiveModelPrefab = null;

        EditorSceneManager.SaveScene(scene, scenePath);

        // Add to Build Settings at index 0
        List<EditorBuildSettingsScene> buildScenes = EditorBuildSettings.scenes.ToList();
        buildScenes.RemoveAll(s => s.path == scenePath);
        EditorBuildSettingsScene homeBuildScene = new EditorBuildSettingsScene(scenePath, true);
        buildScenes.Insert(0, homeBuildScene);
        EditorBuildSettings.scenes = buildScenes.ToArray();

        Debug.Log("Home scene built successfully!");
        EditorApplication.Exit(0);
    }
}

