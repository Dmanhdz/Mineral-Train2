using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed class PayOSPurchaseService : IPurchaseService
{
    [Serializable]
    private sealed class CreateOrderRequest
    {
        public string productId;
        public string playerId;
    }

    [Serializable]
    public sealed class CreateOrderResponse
    {
        public bool ok;
        public string error;
        public long orderCode;
        public string productId;
        public int amount;
        public bool demoPriceMode;
        public string description;
        public string checkoutUrl;
        public string qrCode;
        public string accountName;
        public string accountNumber;
        public string bin;
        public string status;
    }

    [Serializable]
    public sealed class OrderStatusResponse
    {
        public bool ok;
        public string error;
        public long orderCode;
        public string productId;
        public int amount;
        public string status;
        public bool fulfilled;
    }

    [Serializable]
    private sealed class ClaimOrderRequest
    {
        public long orderCode;
        public string playerId;
    }

    [Serializable]
    public sealed class ClaimOrderResponse
    {
        public bool ok;
        public string error;
        public bool alreadyClaimed;
        public long orderCode;
        public string productId;
    }

    [Serializable]
    private sealed class CancelOrderRequest
    {
        public long orderCode;
        public string reason;
    }

    [Serializable]
    public sealed class PendingOrderItem
    {
        public long orderCode;
        public string productId;
        public int amount;
        public string status;
    }

    [Serializable]
    public sealed class PendingOrdersResponse
    {
        public bool ok;
        public string error;
        public PendingOrderItem[] orders;
    }

    private readonly string apiBaseUrl;
    public readonly float PollIntervalSeconds;
    public readonly float RequestTimeoutSeconds;

    public PayOSPurchaseService(string apiBaseUrl, float pollIntervalSeconds = 2.5f, float requestTimeoutSeconds = 15f)
    {
        this.apiBaseUrl = (apiBaseUrl ?? string.Empty).Trim().TrimEnd('/');
        PollIntervalSeconds = Mathf.Max(1f, pollIntervalSeconds);
        RequestTimeoutSeconds = Mathf.Max(3f, requestTimeoutSeconds);
    }

    public void Purchase(ShopProductDefinition product, Action<bool, string> onComplete)
    {
        // Interactive VietQR checkout is orchestrated by ShopPopupUI via CreateOrderRoutine/PollStatusRoutine/ClaimOrderRoutine.
        onComplete?.Invoke(false, LocalizationService.Get("shop.payos_error"));
    }

    public void RestorePurchases(Action<string> onComplete)
    {
        onComplete?.Invoke(LocalizationService.Get("shop.restore_toast"));
    }

    public IEnumerator CreateOrderRoutine(ShopProductDefinition product, Action<CreateOrderResponse, string> onComplete)
    {
        if (product == null || string.IsNullOrEmpty(apiBaseUrl))
        {
            onComplete?.Invoke(null, LocalizationService.Get("shop.payos_error"));
            yield break;
        }

        string payload = JsonUtility.ToJson(new CreateOrderRequest
        {
            productId = product.productId,
            playerId = PlayerDataService.PlayerId
        });

        using UnityWebRequest req = BuildPostJsonRequest($"{apiBaseUrl}/api/payments/create", payload);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success && string.IsNullOrEmpty(req.downloadHandler?.text))
        {
            onComplete?.Invoke(null, req.error ?? LocalizationService.Get("shop.payos_error"));
            yield break;
        }

        CreateOrderResponse parsed = SafeParse<CreateOrderResponse>(req.downloadHandler?.text);
        if (parsed == null || !parsed.ok)
        {
            onComplete?.Invoke(null, !string.IsNullOrEmpty(parsed?.error) ? parsed.error : LocalizationService.Get("shop.payos_error"));
            yield break;
        }

        onComplete?.Invoke(parsed, null);
    }

    public IEnumerator PollStatusRoutine(long orderCode, Action<OrderStatusResponse, string> onComplete)
    {
        if (orderCode <= 0 || string.IsNullOrEmpty(apiBaseUrl))
        {
            onComplete?.Invoke(null, LocalizationService.Get("shop.payos_error"));
            yield break;
        }

        using UnityWebRequest req = UnityWebRequest.Get($"{apiBaseUrl}/api/payments/status?orderCode={orderCode}");
        req.timeout = Mathf.CeilToInt(RequestTimeoutSeconds);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success && string.IsNullOrEmpty(req.downloadHandler?.text))
        {
            onComplete?.Invoke(null, req.error ?? LocalizationService.Get("shop.payos_error"));
            yield break;
        }

        OrderStatusResponse parsed = SafeParse<OrderStatusResponse>(req.downloadHandler?.text);
        if (parsed == null || !parsed.ok)
        {
            onComplete?.Invoke(null, !string.IsNullOrEmpty(parsed?.error) ? parsed.error : LocalizationService.Get("shop.payos_error"));
            yield break;
        }

        onComplete?.Invoke(parsed, null);
    }

    public IEnumerator ClaimOrderRoutine(long orderCode, ShopProductDefinition product, Action<bool, string> onComplete)
    {
        if (orderCode <= 0 || product == null || string.IsNullOrEmpty(apiBaseUrl))
        {
            onComplete?.Invoke(false, LocalizationService.Get("shop.payos_error"));
            yield break;
        }

        string payload = JsonUtility.ToJson(new ClaimOrderRequest
        {
            orderCode = orderCode,
            playerId = PlayerDataService.PlayerId
        });

        using UnityWebRequest req = BuildPostJsonRequest($"{apiBaseUrl}/api/payments/claim", payload);
        yield return req.SendWebRequest();

        ClaimOrderResponse parsed = SafeParse<ClaimOrderResponse>(req.downloadHandler?.text);
        if (parsed == null || !parsed.ok)
        {
            onComplete?.Invoke(false, !string.IsNullOrEmpty(parsed?.error) ? parsed.error : LocalizationService.Get("shop.payos_error"));
            yield break;
        }

        if (!parsed.alreadyClaimed)
        {
            SimulatedPurchaseService.GrantProductRewards(product);
            AudioManager.PlaySfx(SfxId.CoinGain);
            Haptics.Vibrate();
        }

        onComplete?.Invoke(true, LocalizationService.Get("shop.success"));
    }

    public IEnumerator CancelOrderRoutine(long orderCode, Action onComplete = null)
    {
        if (orderCode > 0 && !string.IsNullOrEmpty(apiBaseUrl))
        {
            string payload = JsonUtility.ToJson(new CancelOrderRequest
            {
                orderCode = orderCode,
                reason = "Cancelled in game"
            });
            using UnityWebRequest req = BuildPostJsonRequest($"{apiBaseUrl}/api/payments/cancel", payload);
            yield return req.SendWebRequest();
        }
        onComplete?.Invoke();
    }

    public IEnumerator RestorePurchasesRoutine(ShopCatalog catalog, Action<int, string> onComplete)
    {
        if (catalog == null || string.IsNullOrEmpty(apiBaseUrl))
        {
            onComplete?.Invoke(0, LocalizationService.Get("shop.restore_toast"));
            yield break;
        }

        string playerId = UnityWebRequest.EscapeURL(PlayerDataService.PlayerId);
        using UnityWebRequest req = UnityWebRequest.Get($"{apiBaseUrl}/api/payments/claim?playerId={playerId}");
        req.timeout = Mathf.CeilToInt(RequestTimeoutSeconds);
        yield return req.SendWebRequest();

        PendingOrdersResponse listRes = SafeParse<PendingOrdersResponse>(req.downloadHandler?.text);
        if (listRes == null || !listRes.ok || listRes.orders == null || listRes.orders.Length == 0)
        {
            onComplete?.Invoke(0, LocalizationService.Get("shop.restore_toast"));
            yield break;
        }

        int restoredCount = 0;
        foreach (PendingOrderItem item in listRes.orders)
        {
            if (item == null || item.orderCode <= 0) continue;
            ShopProductDefinition product = catalog.products.Find(p => p.productId == item.productId);
            if (product == null) continue;

            bool claimed = false;
            yield return ClaimOrderRoutine(item.orderCode, product, (ok, _) => claimed = ok);
            if (claimed) restoredCount++;
        }

        string message = restoredCount > 0
            ? LocalizationService.Format("shop.payos_restored_fmt", restoredCount)
            : LocalizationService.Get("shop.restore_toast");
        onComplete?.Invoke(restoredCount, message);
    }

    private UnityWebRequest BuildPostJsonRequest(string url, string jsonBody)
    {
        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
        UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        req.timeout = Mathf.CeilToInt(RequestTimeoutSeconds);
        return req;
    }

    public static T SafeParse<T>(string json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonUtility.FromJson<T>(json);
        }
        catch
        {
            return null;
        }
    }
}

