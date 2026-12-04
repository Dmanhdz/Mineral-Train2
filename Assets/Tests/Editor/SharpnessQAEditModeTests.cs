using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.IO;

public class SharpnessQAEditModeTests
{
    [Test]
    public void URP_RenderScaleIsOne_And_MSAA_Enabled()
    {
        string[] urpAssets = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
        Assert.Greater(urpAssets.Length, 0, "No URP Asset found in project.");
        foreach (string guid in urpAssets)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            Assert.AreEqual(1.0f, asset.renderScale, 0.01f, $"URP Asset {asset.name} has Render Scale != 1.0");
            Assert.GreaterOrEqual(asset.msaaSampleCount, 2, $"URP Asset {asset.name} has MSAA disabled or < 2x");
        }
    }

    [Test]
    public void CommonUITextures_AreUncompressed_NoMipmaps_And_Bilinear()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/UI/CommonUI" });
        Assert.Greater(guids.Length, 0, "No textures found in Assets/UI/CommonUI");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;
            
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, $"Texture {path} is not Sprite");
            Assert.IsFalse(importer.mipmapEnabled, $"Texture {path} has MipMaps enabled");
            Assert.AreEqual(FilterMode.Bilinear, importer.filterMode, $"Texture {path} is not Bilinear");

            // Check actual platform settings!
            string[] platforms = new[] { "Standalone", "Android", "iPhone" };
            foreach (string platform in platforms)
            {
                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
                
                // If it's overridden, check compression format
                if (settings.overridden)
                {
                    Assert.AreEqual(TextureImporterFormat.RGBA32, settings.format, $"Texture {path} on {platform} is not uncompressed (RGBA32)");
                }
                else
                {
                    TextureImporterPlatformSettings def = importer.GetDefaultPlatformTextureSettings();
                    Assert.AreEqual(TextureImporterCompression.Uncompressed, def.textureCompression, $"Texture {path} Default is not Uncompressed");
                }
            }
        }
    }
}
