using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class BannerQAEditModeTests
{
    [Test]
    public void ThemeAsset_HasBoostMessageTextColorSerialized()
    {
        var themePath = "Assets/UI/CommonUI/GameplayUITheme.asset";
        var theme = AssetDatabase.LoadAssetAtPath<GameplayUITheme>(themePath);
        Assert.IsNotNull(theme, "GameplayUITheme asset not found");

        SerializedObject so = new SerializedObject(theme);
        SerializedProperty sp = so.FindProperty("boostMessageTextColor");
        Assert.IsNotNull(sp, "boostMessageTextColor property not found");

        Color c = sp.colorValue;
        Assert.AreEqual(0.22f, c.r, 0.01f, "R should be 0.22");
        Assert.AreEqual(0.08f, c.g, 0.01f, "G should be 0.08");
        Assert.AreEqual(0.32f, c.b, 0.01f, "B should be 0.32");
        Assert.AreEqual(1f, c.a, 0.01f, "A should be 1.0");
    }
}
