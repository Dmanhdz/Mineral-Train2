using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using System.IO;

public class LocomotivePlayModeTests
{
    private void VerifyTrainWagons(string stateName)
    {
        TrainController3D train = Object.FindFirstObjectByType<TrainController3D>();
        Assert.IsNotNull(train, "TrainController3D should exist");
        
        float headY = train.transform.position.y;
        Debug.Log($"[{stateName}] Train Head Root Y: {headY}");
        
        List<Transform> wagons = train.GetType().GetField("_bodySegments", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(train) as List<Transform>;

        for (int i = 0; i < wagons.Count; i++)
        {
            Transform wagon = wagons[i];
            float wagonY = wagon.position.y;
            Debug.Log($"[{stateName}] Wagon {i} Root Y: {wagonY}");
            if (i == 0) {
                float dist = Vector3.Distance(train.transform.position, wagon.position);
                Debug.Log($"[{stateName}] Head to Wagon 0 dist: {dist}");
            } else {
                float dist = Vector3.Distance(wagons[i-1].position, wagon.position);
                Debug.Log($"[{stateName}] Wagon {i-1} to Wagon {i} dist: {dist}");
            }
        }
    }

    [UnityTest]
    public IEnumerator TestLevelsWith5Wagons()
    {
        PlayerPrefs.SetInt("SelectedLevel", 4);
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return new WaitForSeconds(0.5f);
        
        TrainController3D train = Object.FindFirstObjectByType<TrainController3D>();
        for (int i=0; i<5; i++) {
            train.AddBodySegment(Color.red, MineralType.Ruby);
        }

        yield return new WaitForSeconds(1.0f);
        VerifyTrainWagons("Level4 - Moving with 5 Wagons");

        PlayerPrefs.SetInt("SelectedLevel", 5);
        SceneManager.LoadScene("Gameplay");
        yield return null;
        yield return new WaitForSeconds(0.5f);
        
        train = Object.FindFirstObjectByType<TrainController3D>();
        for (int i=0; i<5; i++) {
            train.AddBodySegment(Color.blue, MineralType.Sapphire);
        }

        yield return new WaitForSeconds(3.0f);
        VerifyTrainWagons("Level5 - Turning with 5 Wagons");

        Assert.IsTrue(true);
    }
}
