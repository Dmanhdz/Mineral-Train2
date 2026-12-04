using System;

public interface IPurchaseService
{
    void Purchase(ShopProductDefinition product, Action<bool, string> onComplete);
    void RestorePurchases(Action<string> onComplete);
}

