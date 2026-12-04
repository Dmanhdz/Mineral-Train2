using System.Reflection;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UndoConfirmationEditModeTests
{
    private GameObject gameUiObject;
    private GameUI gameUi;
    private GameplayUITheme theme;
    private UndoBoostController controller;
    private Sprite panelSprite;
    private Sprite headerSprite;
    private Sprite yellowSprite;
    private Sprite blueSprite;

    [SetUp]
    public void SetUp()
    {
        typeof(GameUI).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)
            .SetValue(null, null);

        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        panelSprite = CreateSprite(new Color(0.3f, 0.1f, 0.4f, 1f));
        headerSprite = CreateSprite(new Color(0.4f, 0.2f, 0.5f, 1f));
        yellowSprite = CreateSprite(new Color(1f, 0.8f, 0.1f, 1f));
        blueSprite = CreateSprite(new Color(0.1f, 0.4f, 0.8f, 1f));
        theme.panelPurple = panelSprite;
        theme.headerPurple = headerSprite;
        theme.buttonYellow = yellowSprite;
        theme.buttonBlue = blueSprite;
        theme.uiFont = TMP_Settings.defaultFontAsset;

        gameUiObject = new GameObject("GameUI", typeof(Canvas));
        Canvas canvas = gameUiObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        gameUi = gameUiObject.AddComponent<GameUI>();
        gameUi.theme = theme;

        controller = new GameObject("UndoController").AddComponent<UndoBoostController>();
    }

    [TearDown]
    public void TearDown()
    {
        if (gameUi != null)
            gameUi.HideUndoConfirmation(controller);
        if (controller != null)
            Object.DestroyImmediate(controller.gameObject);
        if (gameUiObject != null)
            Object.DestroyImmediate(gameUiObject);
        typeof(GameUI).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)
            .SetValue(null, null);

        DestroySprite(panelSprite);
        DestroySprite(headerSprite);
        DestroySprite(yellowSprite);
        DestroySprite(blueSprite);
        if (theme != null) Object.DestroyImmediate(theme);
    }

    [Test]
    public void Hierarchy_IsCorrect()
    {
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUiObject.transform.Find("UndoConfirmationRoot");

        Assert.IsNotNull(root);
        Assert.AreEqual(2, root.childCount);
        Assert.IsNotNull(root.Find("Overlay"));
        Assert.IsNotNull(root.Find("SafeAreaContent"));
        Assert.IsNotNull(root.Find("SafeAreaContent").GetComponent<MobileSafeArea>());
        Assert.IsNotNull(root.Find("SafeAreaContent/Card"));
        Assert.IsNotNull(root.Find("SafeAreaContent/Card/Header"));
        Assert.IsNotNull(root.Find("SafeAreaContent/Card/Header/Title"));
        Assert.IsNotNull(root.Find("SafeAreaContent/Card/Description"));
        Assert.IsNotNull(root.Find("SafeAreaContent/Card/UndoButton"));
        Assert.IsNotNull(root.Find("SafeAreaContent/Card/UndoButton/Text"));
        Assert.IsNotNull(root.Find("SafeAreaContent/Card/CancelButton"));
        Assert.IsNotNull(root.Find("SafeAreaContent/Card/CancelButton/Text"));
        Assert.IsNull(gameUiObject.transform.Find("UndoConfirmButton"));
        Assert.IsNull(gameUiObject.transform.Find("UndoCancelButton"));
    }

    [Test]
    public void TypographyAndSprites_AreCorrect()
    {
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUiObject.transform.Find("UndoConfirmationRoot");
        Image card = root.Find("SafeAreaContent/Card").GetComponent<Image>();
        Image header = root.Find("SafeAreaContent/Card/Header").GetComponent<Image>();
        TextMeshProUGUI title = root.Find("SafeAreaContent/Card/Header/Title").GetComponent<TextMeshProUGUI>();
        TextMeshProUGUI description = root.Find("SafeAreaContent/Card/Description").GetComponent<TextMeshProUGUI>();
        TextMeshProUGUI undoText = root.Find("SafeAreaContent/Card/UndoButton/Text").GetComponent<TextMeshProUGUI>();
        TextMeshProUGUI cancelText = root.Find("SafeAreaContent/Card/CancelButton/Text").GetComponent<TextMeshProUGUI>();

        Assert.AreEqual(theme.panelPurple, card.sprite);
        Assert.AreEqual(theme.headerPurple, header.sprite);
        Assert.AreEqual(theme.buttonYellow, root.Find("SafeAreaContent/Card/UndoButton").GetComponent<Image>().sprite);
        Assert.AreEqual(theme.buttonBlue, root.Find("SafeAreaContent/Card/CancelButton").GetComponent<Image>().sprite);
        Assert.AreEqual(theme.uiFont, title.font);
        Assert.AreEqual(theme.uiFont, description.font);
        Assert.AreEqual("REWIND LAST MOVE?", title.text);
        Assert.AreEqual(new Color(1f, 0.84f, 0.20f, 1f), title.color);
        Assert.AreEqual("Return the train to the previous junction", description.text);
        Assert.AreEqual("UNDO", undoText.text);
        Assert.AreEqual("CANCEL", cancelText.text);
        Assert.IsTrue(title.enableAutoSizing);
        Assert.AreEqual(TextWrappingModes.NoWrap, title.textWrappingMode);
        Assert.IsFalse(title.raycastTarget);
        Assert.IsFalse(description.raycastTarget);
    }

    [Test]
    public void RaycastContract_IsCorrect()
    {
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUiObject.transform.Find("UndoConfirmationRoot");

        Assert.IsTrue(root.Find("Overlay").GetComponent<Image>().raycastTarget);
        Assert.IsNotNull(root.Find("Overlay").GetComponent<EventTrigger>());
        Assert.IsFalse(root.Find("SafeAreaContent/Card").GetComponent<Image>().raycastTarget);
        Assert.IsFalse(root.Find("SafeAreaContent/Card/Header").GetComponent<Image>().raycastTarget);
        Assert.IsFalse(root.Find("SafeAreaContent/Card/Header/Title").GetComponent<TextMeshProUGUI>().raycastTarget);
        Assert.IsFalse(root.Find("SafeAreaContent/Card/Description").GetComponent<TextMeshProUGUI>().raycastTarget);
        Assert.IsTrue(root.Find("SafeAreaContent/Card/UndoButton").GetComponent<Image>().raycastTarget);
        Assert.IsTrue(root.Find("SafeAreaContent/Card/CancelButton").GetComponent<Image>().raycastTarget);
        Assert.IsFalse(root.Find("SafeAreaContent/Card/UndoButton/Text").GetComponent<TextMeshProUGUI>().raycastTarget);
        Assert.IsFalse(root.Find("SafeAreaContent/Card/CancelButton/Text").GetComponent<TextMeshProUGUI>().raycastTarget);
    }

    [Test]
    public void Buttons_UsePressScaleAndTargetGraphic()
    {
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUiObject.transform.Find("UndoConfirmationRoot");
        foreach (string buttonName in new[] { "UndoButton", "CancelButton" })
        {
            Button button = root.Find("SafeAreaContent/Card/" + buttonName).GetComponent<Button>();
            Image image = button.GetComponent<Image>();
            Assert.IsNotNull(button.GetComponent<UIButtonPressScale>());
            Assert.AreSame(image, button.targetGraphic);
        }
    }

    [Test]
    public void Layout_UsesCenteredCard()
    {
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUiObject.transform.Find("UndoConfirmationRoot");
        RectTransform rootRect = root.GetComponent<RectTransform>();
        RectTransform cardRect = root.Find("SafeAreaContent/Card").GetComponent<RectTransform>();
        RectTransform undoRect = root.Find("SafeAreaContent/Card/UndoButton").GetComponent<RectTransform>();
        RectTransform cancelRect = root.Find("SafeAreaContent/Card/CancelButton").GetComponent<RectTransform>();

        Assert.AreEqual(gameUiObject.transform, root.parent);
        Assert.AreEqual(Vector2.zero, rootRect.anchorMin);
        Assert.AreEqual(Vector2.one, rootRect.anchorMax);
        Assert.AreEqual(Vector2.zero, rootRect.offsetMin);
        Assert.AreEqual(Vector2.zero, rootRect.offsetMax);
        Assert.AreEqual(new Vector2(720f, 410f), cardRect.sizeDelta);
        Assert.AreEqual(Vector2.zero, cardRect.anchoredPosition);
        Assert.AreEqual(new Vector2(230f, 86f), undoRect.sizeDelta);
        Assert.AreEqual(undoRect.sizeDelta, cancelRect.sizeDelta);
        Assert.AreEqual(-130f, undoRect.anchoredPosition.x, 0.001f);
        Assert.AreEqual(130f, cancelRect.anchoredPosition.x, 0.001f);
        Assert.Less(
            Mathf.Abs(undoRect.anchoredPosition.x) + undoRect.sizeDelta.x * 0.5f,
            cardRect.sizeDelta.x * 0.5f - 80f,
            "UNDO button must remain comfortably inside the Card border.");
        Assert.Less(
            Mathf.Abs(cancelRect.anchoredPosition.x) + cancelRect.sizeDelta.x * 0.5f,
            cardRect.sizeDelta.x * 0.5f - 80f,
            "CANCEL button must remain comfortably inside the Card border.");
    }

    [Test]
    public void LegacyThemeFields_AreRemoved()
    {
        Assert.IsNull(typeof(GameplayUITheme).GetField("undoConfirmBg"));
        Assert.IsNull(typeof(GameplayUITheme).GetField("undoCancelBg"));

        GameplayUITheme serializedTheme = AssetDatabase.LoadAssetAtPath<GameplayUITheme>(
            "Assets/UI/CommonUI/GameplayUITheme.asset");
        if (serializedTheme != null)
        {
            SerializedObject serializedObject = new SerializedObject(serializedTheme);
            Assert.IsNull(serializedObject.FindProperty("undoConfirmBg"));
            Assert.IsNull(serializedObject.FindProperty("undoCancelBg"));
        }
    }

    [Test]
    public void Ownership_PreventsWrongControllerFromClosing()
    {
        UndoBoostController otherController = new GameObject("OtherUndoController")
            .AddComponent<UndoBoostController>();
        gameUi.ShowUndoConfirmation(controller);
        gameUi.HideUndoConfirmation(otherController);

        Transform root = gameUiObject.transform.Find("UndoConfirmationRoot");
        Assert.IsTrue(root.gameObject.activeSelf);
        gameUi.HideUndoConfirmation(controller);
        Assert.IsFalse(root.gameObject.activeSelf);
        Object.DestroyImmediate(otherController.gameObject);
    }

    [Test]
    public void ShowMultipleTimes_CreatesOneModalAndOneEventSet()
    {
        gameUi.ShowUndoConfirmation(controller);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUiObject.transform.Find("UndoConfirmationRoot");
        EventTrigger overlayTrigger = root.Find("Overlay").GetComponent<EventTrigger>();

        Assert.AreEqual(1, gameUiObject.transform.GetComponentsInChildren<Transform>(true)
            .Count(transform => transform.name == "UndoConfirmationRoot"));
        Assert.AreEqual(1, overlayTrigger.triggers.Count);
        Assert.AreEqual(EventTriggerType.PointerClick, overlayTrigger.triggers[0].eventID);
        Assert.AreEqual(2, root.Find("SafeAreaContent/Card").GetComponentsInChildren<UIButtonPressScale>(true).Length);
        Assert.AreEqual(2, root.Find("SafeAreaContent/Card").GetComponentsInChildren<Button>(true).Length);
    }

    private static Sprite CreateSprite(Color color)
    {
        Texture2D texture = new Texture2D(2, 2);
        texture.SetPixels(new[] { color, color, color, color });
        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        return sprite;
    }

    private static void DestroySprite(Sprite sprite)
    {
        if (sprite == null) return;
        Texture2D texture = sprite.texture;
        Object.DestroyImmediate(sprite);
        if (texture != null) Object.DestroyImmediate(texture);
    }
}
