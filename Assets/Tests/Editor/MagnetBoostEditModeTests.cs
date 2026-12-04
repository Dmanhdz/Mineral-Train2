using NUnit.Framework;
using UnityEngine;

public class MagnetBoostEditModeTests
{
    private GameObject trainObject;
    private GameObject magnetObject;
    private TrainController3D train;
    private MagnetBoostController magnet;

    [SetUp]
    public void SetUp()
    {
        trainObject = new GameObject("MagnetTestTrain");
        train = trainObject.AddComponent<TrainController3D>();
        magnetObject = new GameObject("MagnetBoost");
        magnet = magnetObject.AddComponent<MagnetBoostController>();
    }

    [TearDown]
    public void TearDown()
    {
        if (magnetObject != null) Object.DestroyImmediate(magnetObject);
        if (trainObject != null) Object.DestroyImmediate(trainObject);
    }

    [Test]
    public void Configure_ClampsInvalidSettingsAndKeepsUnlimitedUses()
    {
        magnet.Configure(train, 0, 0f);

        Assert.That(magnet.HasUnlimitedUses, Is.True);
        Assert.That(magnet.RadiusTiles, Is.EqualTo(0.1f).Within(0.0001f));
        Assert.That(magnet.IsActive, Is.False);
        Assert.That(magnet.RemainingMoves, Is.Zero);
    }

    [Test]
    public void Activate_ExpiresAfterExactlyThreeCompletedMoves()
    {
        magnet.Configure(train, 3, 2f);

        Assert.That(magnet.CanRequest, Is.True);
        magnet.Activate();
        Assert.That(magnet.IsActive, Is.True);
        Assert.That(magnet.RemainingMoves, Is.EqualTo(3));
        Transform indicator = magnetObject.transform.Find("MagnetRangeIndicator");
        Assert.That(indicator, Is.Not.Null);
        Assert.That(indicator.gameObject.activeSelf, Is.True);

        magnet.OnMoveCompleted();
        Assert.That(magnet.RemainingMoves, Is.EqualTo(2));
        magnet.OnMoveCompleted();
        Assert.That(magnet.RemainingMoves, Is.EqualTo(1));
        magnet.OnMoveCompleted();

        Assert.That(magnet.IsActive, Is.False);
        Assert.That(magnet.RemainingMoves, Is.Zero);
        Assert.That(indicator.gameObject.activeSelf, Is.False);
        Assert.That(magnet.CanRequest, Is.True);
    }

    [Test]
    public void RestoreRuntimeState_ReinstatesDurationConsumedByRewoundMove()
    {
        magnet.Configure(train, 3, 2f);
        magnet.Activate();
        MagnetBoostController.RuntimeState beforeMove = magnet.CaptureRuntimeState();

        magnet.OnMoveCompleted();
        Assert.That(magnet.RemainingMoves, Is.EqualTo(2));

        magnet.RestoreRuntimeState(beforeMove);

        Assert.That(magnet.IsActive, Is.True);
        Assert.That(magnet.RemainingMoves, Is.EqualTo(3));
    }
}
