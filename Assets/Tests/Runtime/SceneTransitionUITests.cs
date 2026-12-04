using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class SceneTransitionUITests
{
    [UnityTest]
    public IEnumerator Transition_CompletesAndInvokesAction()
    {
        bool actionInvoked = false;
        SceneTransitionUI.Transition(() => { actionInvoked = true; });
        
        Assert.IsTrue(SceneTransitionUI.IsTransitioning);
        
        // Wait for fade in (0.25) + yield (0.05) + fade out (0.25)
        yield return new WaitForSecondsRealtime(0.6f);
        
        Assert.IsTrue(actionInvoked);
        Assert.IsFalse(SceneTransitionUI.IsTransitioning);
        
        var canvasGroup = Object.FindFirstObjectByType<SceneTransitionUI>().GetComponent<CanvasGroup>();
        Assert.AreEqual(0f, canvasGroup.alpha);
        Assert.IsFalse(canvasGroup.blocksRaycasts);
    }

    [UnityTest]
    public IEnumerator Transition_ExceptionInAction_StillCompletes()
    {
        LogAssert.Expect(
            LogType.Error,
            new System.Text.RegularExpressions.Regex("^SceneTransitionUI midPointAction failed:"));
        SceneTransitionUI.Transition(() => { throw new System.Exception("Test exception"); });
        
        yield return new WaitForSecondsRealtime(0.6f);
        
        Assert.IsFalse(SceneTransitionUI.IsTransitioning);
        
        var canvasGroup = Object.FindFirstObjectByType<SceneTransitionUI>().GetComponent<CanvasGroup>();
        Assert.AreEqual(0f, canvasGroup.alpha);
        Assert.IsFalse(canvasGroup.blocksRaycasts);
    }
}
