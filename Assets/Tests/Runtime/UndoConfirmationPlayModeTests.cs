using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class UndoConfirmationPlayModeTests
{
    private float originalTimeScale;
    private GameObject canvasObject;
    private GameObject eventSystemObject;
    private GameUI gameUi;
    private GameplayUITheme theme;
    private UndoBoostController controller;
    private TrainController3D train;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        originalTimeScale = Time.timeScale;
        Time.timeScale = 1f;

        GameUI existing = GameUI.Instance;
        if (existing != null)
        {
            UnityEngine.Object.Destroy(existing.gameObject);
            yield return null;
        }

        theme = ScriptableObject.CreateInstance<GameplayUITheme>();
        theme.uiFont = TMP_Settings.defaultFontAsset;

        canvasObject = new GameObject(
            "UndoConfirmationTestCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);

        gameUi = canvasObject.AddComponent<GameUI>();
        gameUi.theme = theme;
        controller = new GameObject("UndoConfirmationTestController")
            .AddComponent<UndoBoostController>();

        if (EventSystem.current == null)
        {
            eventSystemObject = new GameObject(
                "UndoConfirmationTestEventSystem",
                typeof(EventSystem));
        }
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = originalTimeScale;
        if (train != null) UnityEngine.Object.Destroy(train.gameObject);
        if (controller != null) UnityEngine.Object.Destroy(controller.gameObject);
        if (canvasObject != null) UnityEngine.Object.Destroy(canvasObject);
        if (eventSystemObject != null) UnityEngine.Object.Destroy(eventSystemObject);
        if (theme != null) UnityEngine.Object.Destroy(theme);
        yield return null;
    }

    [UnityTest]
    public IEnumerator OpeningAnimation_CompletesWhileTimeScaleIsZero()
    {
        Time.timeScale = 0f;
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");
        CanvasGroup group = root.GetComponent<CanvasGroup>();
        Transform card = root.Find("SafeAreaContent/Card");

        Assert.IsTrue(root.gameObject.activeSelf);
        Assert.IsTrue(group.blocksRaycasts);
        Assert.That(group.alpha, Is.LessThan(1f));

        yield return new WaitForSecondsRealtime(0.25f);

        Assert.AreEqual(1f, group.alpha, 0.001f);
        Assert.AreEqual(Vector3.one, card.localScale);
    }

    [UnityTest]
    public IEnumerator OverlayClick_CancelsAndHidesModal()
    {
        SetPrivateField(controller, "isWaitingForConfirmation", true);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");
        EventTrigger trigger = root.Find("Overlay").GetComponent<EventTrigger>();
        PointerEventData click = new PointerEventData(EventSystem.current)
        {
            position = new Vector2(-10000f, -10000f)
        };

        Assert.AreEqual(2, root.childCount);
        Assert.IsNotNull(root.Find("Overlay"));
        Assert.IsNotNull(root.Find("SafeAreaContent"));
        Assert.IsNotNull(root.Find("SafeAreaContent").GetComponent<MobileSafeArea>());
        Assert.AreEqual(1, trigger.triggers.Count);
        trigger.triggers[0].callback.Invoke(click);
        yield return null;

        Assert.IsFalse(controller.IsWaitingForConfirmation);
        Assert.IsFalse(root.gameObject.activeSelf);
    }

    [UnityTest]
    public IEnumerator CancelButton_CallsCancelConfirmation()
    {
        SetPrivateField(controller, "isWaitingForConfirmation", true);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");

        root.Find("SafeAreaContent/Card/CancelButton").GetComponent<Button>().onClick.Invoke();
        yield return null;

        Assert.IsFalse(controller.IsWaitingForConfirmation);
        Assert.IsFalse(root.gameObject.activeSelf);
    }

    [UnityTest]
    public IEnumerator UndoButton_CallsConfirmUndo()
    {
        GameObject trainObject = new GameObject("UndoConfirmationTestTrain");
        RuntimeLevelGrid grid = trainObject.AddComponent<RuntimeLevelGrid>();
        train = trainObject.AddComponent<TrainController3D>();
        train.ConfigureGrid(grid);
        controller.Configure(train, 1);
        PrimeTrainUndoHistory(train);
        SetPrivateField(controller, "isWaitingForConfirmation", true);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");

        root.Find("SafeAreaContent/Card/UndoButton").GetComponent<Button>().onClick.Invoke();

        Assert.IsTrue(controller.IsRewinding);
        Assert.IsFalse(controller.IsWaitingForConfirmation);
        Assert.IsFalse(root.gameObject.activeSelf);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Cancel_DoesNotConsumeUndoOrExecuteHistory()
    {
        CreateConfiguredTrain(1, true);
        SetPrivateField(controller, "isWaitingForConfirmation", true);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");

        root.Find("SafeAreaContent/Card/CancelButton").GetComponent<Button>().onClick.Invoke();
        yield return null;

        Assert.AreEqual(1, controller.RemainingUses);
        Assert.IsTrue(train.HasUndoHistory);
        Assert.IsFalse(controller.IsWaitingForConfirmation);
        Assert.IsFalse(GetPrivateField<bool>(train, "undoControlsLocked"));
        Assert.IsFalse(GetPrivateField<bool>(train, "undoStopRequested"));
        Assert.IsFalse(root.gameObject.activeSelf);
    }

    [UnityTest]
    public IEnumerator ConfirmFailure_DoesNotConsumeUseAndCancelsFlow()
    {
        CreateConfiguredTrain(1, false);
        SetPrivateField(controller, "isWaitingForConfirmation", true);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");

        root.Find("SafeAreaContent/Card/UndoButton").GetComponent<Button>().onClick.Invoke();
        yield return null;

        Assert.AreEqual(1, controller.RemainingUses);
        Assert.IsFalse(controller.IsRewinding);
        Assert.IsFalse(controller.IsWaitingForConfirmation);
        Assert.IsFalse(root.gameObject.activeSelf);
    }

    [UnityTest]
    public IEnumerator ConfirmSuccess_ConsumesOneFiniteUse()
    {
        CreateConfiguredTrain(1, true);
        SetPrivateField(controller, "isWaitingForConfirmation", true);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");

        root.Find("SafeAreaContent/Card/UndoButton").GetComponent<Button>().onClick.Invoke();

        Assert.AreEqual(0, controller.RemainingUses);
        Assert.IsTrue(controller.IsRewinding);
        Assert.IsFalse(controller.IsWaitingForConfirmation);
        Assert.IsFalse(root.gameObject.activeSelf);
        yield return null;
    }

    [UnityTest]
    public IEnumerator FullCanvasOverlay_CoversCanvasAndCardStaysInSafeArea()
    {
        gameUi.ShowUndoConfirmation(controller);
        yield return null;

        Transform root = gameUi.transform.Find("UndoConfirmationRoot");
        RectTransform rootRect = root.GetComponent<RectTransform>();
        RectTransform overlayRect = root.Find("Overlay").GetComponent<RectTransform>();
        RectTransform safeRect = root.Find("SafeAreaContent").GetComponent<RectTransform>();
        RectTransform cardRect = root.Find("SafeAreaContent/Card").GetComponent<RectTransform>();
        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();

        Assert.AreEqual(canvasObject.transform, root.parent);
        AssertRectMatches(rootRect, canvasRect, 0.5f);
        AssertRectMatches(overlayRect, rootRect, 0.5f);
        AssertBoundsInside(cardRect, safeRect, 0.5f);
    }

    [UnityTest]
    public IEnumerator Overlay_BlocksGameplayRaycastOutsideCard()
    {
        SetPrivateField(controller, "isWaitingForConfirmation", true);
        gameUi.ShowUndoConfirmation(controller);
        yield return null;

        Transform root = gameUi.transform.Find("UndoConfirmationRoot");
        RectTransform cardRect = root.Find("SafeAreaContent/Card").GetComponent<RectTransform>();
        Vector2 outsideCard = new Vector2(8f, Screen.height * 0.5f);
        if (RectTransformUtility.RectangleContainsScreenPoint(cardRect, outsideCard, null))
            outsideCard = new Vector2(Screen.width - 8f, Screen.height * 0.5f);

        PointerEventData pointer = new PointerEventData(EventSystem.current)
        {
            position = outsideCard
        };
        var results = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, results);

        Assert.That(results.Count, Is.GreaterThan(0));
        Assert.AreEqual("Overlay", results[0].gameObject.name);
        root.Find("Overlay").GetComponent<EventTrigger>().triggers[0].callback.Invoke(pointer);
        yield return null;
        Assert.IsFalse(controller.IsWaitingForConfirmation);
        Assert.IsFalse(root.gameObject.activeSelf);
    }

    [UnityTest]
    public IEnumerator RepeatedOpenClose_ClearsRaycastBlocker()
    {
        SetPrivateField(controller, "isWaitingForConfirmation", true);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");
        CanvasGroup group = root.GetComponent<CanvasGroup>();

        for (int i = 0; i < 3; i++)
        {
            gameUi.HideUndoConfirmation(controller);
            Assert.IsFalse(root.gameObject.activeSelf);
            Assert.AreEqual(0f, group.alpha);
            Assert.IsFalse(group.blocksRaycasts);
            Assert.IsFalse(group.interactable);
            SetPrivateField(controller, "isWaitingForConfirmation", true);
            gameUi.ShowUndoConfirmation(controller);
        }

        gameUi.HideUndoConfirmation(controller);
        Assert.IsFalse(root.gameObject.activeSelf);
        Assert.AreEqual(0f, group.alpha);
        Assert.IsFalse(group.blocksRaycasts);
        Assert.IsFalse(group.interactable);
        yield return null;
    }

    [UnityTest]
    public IEnumerator WrongController_CannotCloseOrConfirmOwnerModal()
    {
        UndoBoostController other = new GameObject("OtherUndoController").AddComponent<UndoBoostController>();
        SetPrivateField(controller, "isWaitingForConfirmation", true);
        SetPrivateField(other, "isWaitingForConfirmation", true);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");

        gameUi.HideUndoConfirmation(other);
        root.Find("SafeAreaContent/Card/UndoButton").GetComponent<Button>().onClick.Invoke();
        yield return null;

        Assert.IsTrue(other.IsWaitingForConfirmation);
        Assert.IsTrue(root.gameObject.activeSelf);
        gameUi.HideUndoConfirmation(controller);
        UnityEngine.Object.Destroy(other.gameObject);
    }

    [UnityTest]
    public IEnumerator NoHistory_ShowsWarningWithoutOpeningModal()
    {
        CreateConfiguredTrain(1, false);
        controller.ActivateOrCancel();
        yield return null;

        Assert.IsNull(gameUi.transform.Find("UndoConfirmationRoot"));
        TextMeshProUGUI warning = gameUi.UiRoot.Find("BoostMessageContainer/TextMeshProUGUI")
            .GetComponent<TextMeshProUGUI>();
        Assert.AreEqual("No moves to undo! Try later", warning.text);
        Assert.IsTrue(warning.transform.parent.gameObject.activeSelf);
        gameUi.HideBoostMessage();
    }

    [UnityTest]
    public IEnumerator RepeatedShow_DoesNotDuplicateModalOrEvents()
    {
        gameUi.ShowUndoConfirmation(controller);
        gameUi.ShowUndoConfirmation(controller);
        gameUi.ShowUndoConfirmation(controller);
        Transform root = gameUi.transform.Find("UndoConfirmationRoot");
        EventTrigger trigger = root.Find("Overlay").GetComponent<EventTrigger>();

        Assert.AreEqual(1, gameUi.transform.GetComponentsInChildren<Transform>(true)
            .Count(item => item.name == "UndoConfirmationRoot"));
        Assert.AreEqual(1, trigger.triggers.Count);
        Assert.AreEqual(2, root.Find("SafeAreaContent/Card").GetComponentsInChildren<Button>(true).Length);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DestroyingGameUi_LeavesNoModalOrSingleton()
    {
        gameUi.ShowUndoConfirmation(controller);
        Assert.IsNotNull(gameUi.transform.Find("UndoConfirmationRoot"));

        UnityEngine.Object.Destroy(canvasObject);
        canvasObject = null;
        gameUi = null;
        yield return null;

        Assert.IsNull(GameUI.Instance);
        Assert.IsFalse(Resources.FindObjectsOfTypeAll<Transform>()
            .Any(item => item != null && item.name == "UndoConfirmationRoot"));
    }

    private void CreateConfiguredTrain(int uses, bool withHistory)
    {
        GameObject trainObject = new GameObject("UndoConfirmationTestTrain");
        RuntimeLevelGrid grid = trainObject.AddComponent<RuntimeLevelGrid>();
        train = trainObject.AddComponent<TrainController3D>();
        train.ConfigureGrid(grid);
        controller.Configure(train, uses);
        SetPrivateField(controller, "unlimitedUses", false);
        SetPrivateField(controller, "remainingUses", uses);
        if (withHistory) PrimeTrainUndoHistory(train);
    }

    private static void AssertRectMatches(RectTransform actual, RectTransform expected, float tolerance)
    {
        Vector3[] actualCorners = new Vector3[4];
        Vector3[] expectedCorners = new Vector3[4];
        actual.GetWorldCorners(actualCorners);
        expected.GetWorldCorners(expectedCorners);
        for (int i = 0; i < 4; i++)
            Assert.That(Vector3.Distance(actualCorners[i], expectedCorners[i]), Is.LessThanOrEqualTo(tolerance));
    }

    private static void AssertBoundsInside(RectTransform child, RectTransform parent, float tolerance)
    {
        Vector3[] childCorners = new Vector3[4];
        Vector3[] parentCorners = new Vector3[4];
        child.GetWorldCorners(childCorners);
        parent.GetWorldCorners(parentCorners);
        for (int i = 0; i < 4; i++)
        {
            Assert.That(childCorners[i].x, Is.GreaterThanOrEqualTo(parentCorners[0].x - tolerance));
            Assert.That(childCorners[i].x, Is.LessThanOrEqualTo(parentCorners[2].x + tolerance));
            Assert.That(childCorners[i].y, Is.GreaterThanOrEqualTo(parentCorners[0].y - tolerance));
            Assert.That(childCorners[i].y, Is.LessThanOrEqualTo(parentCorners[1].y + tolerance));
        }
    }

    private static void PrimeTrainUndoHistory(TrainController3D target)
    {
        const BindingFlags instancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
        Type recordType = typeof(TrainController3D).GetNestedType(
            "UndoMoveRecord",
            BindingFlags.NonPublic);
        object record = Activator.CreateInstance(recordType, true);
        object history = typeof(TrainController3D).GetField("_undoHistory", instancePrivate)
            .GetValue(target);
        history.GetType().GetMethod("Push").Invoke(history, new[] { record });
        typeof(TrainController3D).GetField("undoControlsLocked", instancePrivate)
            .SetValue(target, true);
    }

    private static T GetPrivateField<T>(object target, string fieldName)
    {
        return (T)target.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(target, value);
    }
}
