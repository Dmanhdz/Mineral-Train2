using NUnit.Framework;
using UnityEngine;

public class MobileInputEditModeTests
{
    [TestCase(100f, 10f, 1f, 0f, 0f)]
    [TestCase(-100f, 10f, -1f, 0f, 0f)]
    [TestCase(10f, 100f, 0f, 0f, 1f)]
    [TestCase(10f, -100f, 0f, 0f, -1f)]
    public void SwipeMapsToExpectedGridDirection(
        float deltaX,
        float deltaY,
        float expectedX,
        float expectedY,
        float expectedZ)
    {
        Vector3 direction = TrainController3D.GetCardinalDirectionFromSwipe(
            new Vector2(deltaX, deltaY),
            45f);

        Assert.That(direction, Is.EqualTo(new Vector3(expectedX, expectedY, expectedZ)));
    }

    [Test]
    public void ShortDragDoesNotBecomeSwipe()
    {
        Vector3 direction = TrainController3D.GetCardinalDirectionFromSwipe(
            new Vector2(20f, 15f),
            45f);

        Assert.That(direction, Is.EqualTo(Vector3.zero));
    }
}
