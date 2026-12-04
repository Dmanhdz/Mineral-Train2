using UnityEngine;

[CreateAssetMenu(fileName = "LevelSelectMapTransitionData", menuName = "LevelSelect/MapTransitionData")]
public class LevelSelectMapTransitionData : ScriptableObject
{
    public string transitionId;
    public string fromSegmentId;
    public string toSegmentId;
    public Sprite background;
    public float height = 360f;
}
