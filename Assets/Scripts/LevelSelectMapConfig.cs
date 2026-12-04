using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "LevelSelectMapConfig", menuName = "LevelSelect/MapConfig")]
public class LevelSelectMapConfig : ScriptableObject
{
    public List<LevelSelectMapSegmentData> segmentsBottomToTop = new List<LevelSelectMapSegmentData>();
    public List<LevelSelectMapTransitionData> transitions = new List<LevelSelectMapTransitionData>();
    public float segmentHeight = 1920f;
    
    public Sprite trainMarkerSprite;
    public TMPro.TMP_FontAsset nodeFont;
}

