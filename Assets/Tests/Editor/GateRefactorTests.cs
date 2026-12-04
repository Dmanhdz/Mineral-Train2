using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;

public class GateRefactorTests
{
    private GameObject gateObject;

    [TearDown]
    public void TearDown()
    {
        if (gateObject != null)
        {
            Object.DestroyImmediate(gateObject);
        }
    }

    [Test]
    public void Gate_IsAlwaysOneWay()
    {
        gateObject = new GameObject();
        var gate = gateObject.AddComponent<MineGate>();
        
        gateObject.transform.rotation = Quaternion.Euler(0, 90, 0);
        
        Assert.IsTrue(gate.IsAllowedDirection(Vector3.right));
        Assert.IsFalse(gate.IsAllowedDirection(Vector3.left));
        Assert.IsFalse(gate.IsAllowedDirection(Vector3.forward));
        Assert.IsFalse(gate.IsAllowedDirection(Vector3.back));
    }

    [Test]
    public void Gate_DoesNotFlipAfterAnyNumberOfPasses()
    {
        gateObject = new GameObject();
        var gate = gateObject.AddComponent<MineGate>();
        gateObject.transform.rotation = Quaternion.Euler(0, 0, 0);

        for (int i = 0; i < 10; i++)
        {
            gate.NotifyTrainEntered();
        }

        Assert.AreEqual(Quaternion.Euler(0, 0, 0), gate.transform.rotation);
        Assert.IsTrue(gate.IsAllowedDirection(Vector3.forward));
    }

    [Test]
    public void RuntimeLevelGrid_GateAllowsOnlyConfiguredDirection()
    {
        gateObject = new GameObject();
        var gate = gateObject.AddComponent<MineGate>();
        gateObject.transform.rotation = Quaternion.Euler(0, 90, 0);

        Assert.IsTrue(gate.IsAllowedDirection(Vector3.right));
        Assert.IsFalse(gate.IsAllowedDirection(Vector3.left));
    }

    [Test]
    public void RuntimeLevelGrid_GateNeverMutates()
    {
        gateObject = new GameObject();
        var gate = gateObject.AddComponent<MineGate>();
        gateObject.transform.rotation = Quaternion.Euler(0, 180, 0);

        for (int i = 0; i < 10; i++)
        {
            gate.NotifyTrainEntered();
        }

        Assert.AreEqual(180f, gate.transform.eulerAngles.y, 0.1f);
        Assert.IsTrue(gate.IsAllowedDirection(Vector3.back));
    }

    [Test]
    public void Serialization_HasNoOldFields()
    {
        var gateType = typeof(GateConfig);
        Assert.IsNull(gateType.GetField("maxPasses"));

        var gridType = typeof(MineGate);
        Assert.IsNull(gridType.GetField("passesToFlip"));
        Assert.IsNull(gridType.GetField("_currentPasses"));

        var arrowType = typeof(LevelData).Assembly.GetType("ArrowConfig");
        Assert.IsNull(arrowType);

        var dataArrowField = typeof(LevelData).GetField("arrows");
        Assert.IsNull(dataArrowField);
    }
}
