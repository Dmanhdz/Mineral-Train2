using System;
using System.Collections;
using UnityEngine;

public class SimulatedPurchaseService : IPurchaseService
{
    private const string StarterPurchasedKey = "ShopStarterPurchased";
    private const string FreshPickExpiryTicksKey = "ShopFreshPickExpiryUtcTicks";
    private const int FreshPickCycleHours = 24;

    private static IPurchaseService activeService;

    public static IPurchaseService Current
    {
        get => activeService ?? (activeService = new SimulatedPurchaseService());
        set => activeService = value;
    }

    public static bool IsProductAvailable(ShopProductDefinition product)
    {
        if (product == null) return false;
        if (product.oneTimeOnly && PlayerPrefs.GetInt(GetOneTimeKey(product.productId), 0) != 0)
            return false;
        return true;
    }

    public static TimeSpan GetFreshPickRemainingTime()
    {
        DateTime now = PlayerDataService.UtcNowProvider();
        string raw = PlayerPrefs.GetString(FreshPickExpiryTicksKey, string.Empty);
        if (!long.TryParse(raw, out long expiryTicks) || expiryTicks <= now.Ticks)
        {
            expiryTicks = now.AddHours(FreshPickCycleHours).Ticks;
            PlayerPrefs.SetString(FreshPickExpiryTicksKey, expiryTicks.ToString());
            PlayerPrefs.Save();
        }
        TimeSpan rem = new DateTime(expiryTicks, DateTimeKind.Utc) - now;
        return rem > TimeSpan.Zero ? rem : TimeSpan.Zero;
    }

    public static void GrantProductRewards(ShopProductDefinition product)
    {
        if (product == null) return;
        if (product.coins > 0) PlayerDataService.AddCoins(product.coins);
        if (product.shovel > 0) PlayerDataService.AddBoost(PlayerDataService.BoostKind.Shovel, product.shovel);
        if (product.boomerang > 0) PlayerDataService.AddBoost(PlayerDataService.BoostKind.Boomerang, product.boomerang);
        if (product.undo > 0) PlayerDataService.AddBoost(PlayerDataService.BoostKind.Undo, product.undo);
        if (product.magnet > 0) PlayerDataService.AddBoost(PlayerDataService.BoostKind.Magnet, product.magnet);
        if (product.infiniteHeartMinutes > 0) PlayerDataService.AddInfiniteHeartMinutes(product.infiniteHeartMinutes);

        if (product.oneTimeOnly)
        {
            PlayerPrefs.SetInt(GetOneTimeKey(product.productId), 1);
            PlayerPrefs.Save();
        }
    }

    public void Purchase(ShopProductDefinition product, Action<bool, string> onComplete)
    {
        if (product == null || !IsProductAvailable(product))
        {
            onComplete?.Invoke(false, string.Empty);
            return;
        }
        GrantProductRewards(product);
        AudioManager.PlaySfx(SfxId.CoinGain);
        Haptics.Vibrate();
        onComplete?.Invoke(true, LocalizationService.Get("shop.success"));
    }

    public IEnumerator PurchaseWithDelay(ShopProductDefinition product, float delaySeconds, Action<bool, string> onComplete)
    {
        float elapsed = 0f;
        while (elapsed < delaySeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        Purchase(product, onComplete);
    }

    public void RestorePurchases(Action<string> onComplete)
    {
        onComplete?.Invoke(LocalizationService.Get("shop.restore_toast"));
    }

    private static string GetOneTimeKey(string productId)
    {
        if (productId == "starter_pack") return StarterPurchasedKey;
        return "ShopPurchased_" + productId;
    }
}
