using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class HomeThemeUpdater
{
    private static readonly string[] SpritePaths =
    {
        "Assets/UI/Home/home_bg_ivory.png",
        "Assets/UI/Home/logo_mineral_train.png",
        "Assets/UI/Home/play_frame_wide_v2.png",
        "Assets/UI/Home/settings_gear.png",
        "Assets/UI/CommonUI/icon_back_button.png",
        "Assets/UI/Home/home_side_frame.png",
        "Assets/UI/Home/home_bottom_nav_bar.png",
        "Assets/UI/Home/home_nav_tab_active.png",
        "Assets/UI/Home/home_badge_pill.png",
        "Assets/UI/CommonUI/common_pill_bar.png",
        "Assets/UI/CommonUI/common_inside_card.png",
        "Assets/UI/CommonUI/icon_coin.png",
        "Assets/UI/CommonUI/icon_heart.png",
        "Assets/UI/CommonUI/icon_heart_infinite.png",
        "Assets/UI/CommonUI/icon_plus.png",
        "Assets/UI/Home/icon_shop.png",
        "Assets/UI/Home/icon_home.png",
        "Assets/UI/Home/icon_levels.png",
        "Assets/UI/Home/icon_daily_chest.png",
        "Assets/UI/Home/icon_streak_flame.png",
        "Assets/UI/Home/icon_help.png",
        "Assets/UI/Shop/shop_coins_bag.png",
        "Assets/UI/Shop/shop_coins_pile.png",
        "Assets/UI/Shop/shop_bundle_chest.png",
        "Assets/UI/Shop/shop_super_cart.png",
    };

    [MenuItem("MineralTrain/Update Theme & Home Scene")]
    public static void RunFromBatchmode()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        foreach (string path in SpritePaths)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("Missing texture at " + path);
                continue;
            }
            bool dirty = importer.textureType != TextureImporterType.Sprite ||
                         importer.spriteImportMode != SpriteImportMode.Single ||
                         !importer.alphaIsTransparency ||
                         importer.mipmapEnabled ||
                         importer.filterMode != FilterMode.Bilinear ||
                         importer.textureCompression != TextureImporterCompression.Uncompressed;
            if (dirty)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spritePixelsPerUnit = 100f;
                importer.SaveAndReimport();
            }
        }

        ApplyNineSliceBorder("Assets/UI/CommonUI/common_inside_yellow.png", new Vector4(56f, 56f, 56f, 56f));
        ApplyNineSliceBorder("Assets/UI/CommonUI/common_inside_purple.png", new Vector4(110f, 66f, 110f, 66f));
        ApplyNineSliceBorder("Assets/UI/CommonUI/common_pill_bar.png", new Vector4(80f, 38f, 80f, 38f));
        ApplyNineSliceBorder("Assets/UI/CommonUI/common_inside_card.png", new Vector4(52f, 52f, 52f, 52f));
        ApplyNineSliceBorder("Assets/UI/Home/home_bottom_nav_bar.png", new Vector4(56f, 48f, 56f, 48f));
        ApplyNineSliceBorder("Assets/UI/Home/home_nav_tab_active.png", new Vector4(36f, 36f, 36f, 36f));
        ApplyNineSliceBorder("Assets/UI/Home/home_badge_pill.png", new Vector4(26f, 18f, 26f, 18f));

        GameplayUITheme theme = AssetDatabase.LoadAssetAtPath<GameplayUITheme>("Assets/UI/CommonUI/GameplayUITheme.asset");
        if (theme != null)
        {
            theme.homeBackground = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/home_bg_ivory.png");
            theme.homeLogo = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/logo_mineral_train.png");
            theme.playButtonFrame = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/play_frame_wide_v2.png");
            theme.homeSettingsButton = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/settings_gear.png");
            theme.iconBackButton = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CommonUI/icon_back_button.png");
            theme.homeSideFrame = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/home_side_frame.png");
            theme.homeBottomNavBar = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/home_bottom_nav_bar.png");
            theme.homeNavTabActive = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/home_nav_tab_active.png");
            theme.homeBadgePill = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/home_badge_pill.png");
            theme.commonPillBar = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CommonUI/common_pill_bar.png");
            theme.commonInsideCard = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CommonUI/common_inside_card.png");
            theme.shopCoinsBag = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Shop/shop_coins_bag.png");
            theme.shopCoinsPile = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Shop/shop_coins_pile.png");
            theme.shopBundleChest = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Shop/shop_bundle_chest.png");
            theme.shopSuperCart = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Shop/shop_super_cart.png");
            theme.iconCoin = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CommonUI/icon_coin.png");
            theme.iconHeart = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CommonUI/icon_heart.png");
            theme.iconHeartInfinite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CommonUI/icon_heart_infinite.png");
            theme.iconPlus = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/CommonUI/icon_plus.png");
            theme.iconShop = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/icon_shop.png");
            theme.iconHome = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/icon_home.png");
            theme.iconLevels = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/icon_levels.png");
            theme.iconDailyChest = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/icon_daily_chest.png");
            theme.iconStreakFlame = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/icon_streak_flame.png");
            theme.iconHelp = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Home/icon_help.png");
            EditorUtility.SetDirty(theme);
        }

        // Also save ShopCatalog asset in Resources so it can be inspected/edited in Inspector too.
        const string shopPath = "Assets/Resources/ShopCatalog.asset";
        ShopCatalog catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(shopPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<ShopCatalog>();
            ShopCatalog.PopulateDefaultProducts(catalog.products);
            AssetDatabase.CreateAsset(catalog, shopPath);
        }
        else
        {
            ShopCatalog.PopulateDefaultProducts(catalog.products);
            EditorUtility.SetDirty(catalog);
        }

        AssetDatabase.SaveAssets();
        HomeSceneBuilder.BuildHomeScene();
    }

    private static void ApplyNineSliceBorder(string path, Vector4 border)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        if (importer.spriteBorder != border)
        {
            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }
    }
}

