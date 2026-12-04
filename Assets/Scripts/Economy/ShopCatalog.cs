using System;
using System.Collections.Generic;
using UnityEngine;

public enum ShopSectionKind
{
    FreshPick,
    Bundle,
    CoinPack
}

[Serializable]
public class ShopProductDefinition
{
    public string productId;
    public string titleKey;
    public string priceLabel;
    public string badgeText;
    public ShopSectionKind section;
    public bool oneTimeOnly;
    public int coins;
    public int shovel;
    public int boomerang;
    public int undo;
    public int magnet;
    public int infiniteHeartMinutes;
}

[CreateAssetMenu(fileName = "ShopCatalog", menuName = "MineralTrain/ShopCatalog")]
public class ShopCatalog : ScriptableObject
{
    public List<ShopProductDefinition> products = new List<ShopProductDefinition>();

    private static ShopCatalog runtimeDefault;

    public static ShopCatalog GetOrDefault(ShopCatalog assigned = null)
    {
        if (assigned != null && assigned.products != null && assigned.products.Count > 0)
            return assigned;

        ShopCatalog loaded = Resources.Load<ShopCatalog>("ShopCatalog");
        if (loaded != null && loaded.products != null && loaded.products.Count > 0)
            return loaded;

        if (runtimeDefault == null)
        {
            runtimeDefault = CreateInstance<ShopCatalog>();
            PopulateDefaultProducts(runtimeDefault.products);
        }
        return runtimeDefault;
    }

    public static void PopulateDefaultProducts(List<ShopProductDefinition> list)
    {
        if (list == null) return;
        list.Clear();

        // 1. Fresh Pick (limited 24h UTC offer)
        list.Add(new ShopProductDefinition
        {
            productId = "fresh_pick",
            titleKey = "shop.fresh_pick",
            priceLabel = "149.000 đ",
            badgeText = "-75%",
            section = ShopSectionKind.FreshPick,
            oneTimeOnly = false,
            coins = 2800,
            shovel = 1,
            infiniteHeartMinutes = 30
        });

        // 2. Bundles (Starter -> XXL, Shrink replaced with Magnet, NO ads items)
        list.Add(new ShopProductDefinition
        {
            productId = "starter_pack",
            titleKey = "shop.starter_pack",
            priceLabel = "149.000 đ",
            badgeText = "1x",
            section = ShopSectionKind.Bundle,
            oneTimeOnly = true,
            coins = 3000,
            shovel = 1,
            boomerang = 1,
            undo = 1,
            magnet = 1,
            infiniteHeartMinutes = 60
        });
        list.Add(new ShopProductDefinition
        {
            productId = "small_pack",
            titleKey = "shop.small_pack",
            priceLabel = "199.000 đ",
            section = ShopSectionKind.Bundle,
            coins = 2500,
            infiniteHeartMinutes = 30
        });
        list.Add(new ShopProductDefinition
        {
            productId = "medium_pack",
            titleKey = "shop.medium_pack",
            priceLabel = "399.000 đ",
            section = ShopSectionKind.Bundle,
            coins = 7500,
            shovel = 2,
            boomerang = 2,
            infiniteHeartMinutes = 120
        });
        list.Add(new ShopProductDefinition
        {
            productId = "large_pack",
            titleKey = "shop.large_pack",
            priceLabel = "799.000 đ",
            section = ShopSectionKind.Bundle,
            coins = 20000,
            shovel = 4,
            boomerang = 4,
            undo = 4,
            magnet = 4,
            infiniteHeartMinutes = 240
        });
        list.Add(new ShopProductDefinition
        {
            productId = "xl_pack",
            titleKey = "shop.xl_pack",
            priceLabel = "1.499.000 đ",
            section = ShopSectionKind.Bundle,
            coins = 40000,
            shovel = 8,
            boomerang = 8,
            undo = 8,
            magnet = 8,
            infiniteHeartMinutes = 480
        });
        list.Add(new ShopProductDefinition
        {
            productId = "xxl_pack",
            titleKey = "shop.xxl_pack",
            priceLabel = "2.999.000 đ",
            badgeText = "BEST",
            section = ShopSectionKind.Bundle,
            coins = 90000,
            shovel = 12,
            boomerang = 12,
            undo = 12,
            magnet = 12,
            infiniteHeartMinutes = 1440
        });

        // 3. Coin Packs
        AddCoinPack(list, "coins_1000", 1000, "59.000 đ");
        AddCoinPack(list, "coins_5000", 5000, "249.000 đ");
        AddCoinPack(list, "coins_10000", 10000, "499.000 đ");
        AddCoinPack(list, "coins_25000", 25000, "999.000 đ");
        AddCoinPack(list, "coins_50000", 50000, "1.799.000 đ");
        AddCoinPack(list, "coins_100000", 100000, "2.999.000 đ");
    }

    private static void AddCoinPack(List<ShopProductDefinition> list, string id, int coins, string price)
    {
        list.Add(new ShopProductDefinition
        {
            productId = id,
            titleKey = "shop.coin_pack_fmt",
            priceLabel = price,
            section = ShopSectionKind.CoinPack,
            coins = coins
        });
    }
}

