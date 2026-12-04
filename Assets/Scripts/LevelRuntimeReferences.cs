using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(menuName = "Mineral Train/Level Runtime References")]
public class LevelRuntimeReferences : ScriptableObject
{
    public GameObject woodTilePrefab;
    public GameObject railPrefab;
    public GameObject bridgePrefab;
    public GameObject stationGroupPrefab;
    public GameObject boatPrefab;
    public GameObject trainPrefab;
    public GameObject wagonPrefab;
    public GameObject mineralPrefab;
    public GameObject mineGatePrefab;
    public GameObject waterPrefab;
    public Material waterMaterial;
}
