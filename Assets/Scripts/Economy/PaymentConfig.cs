using System;
using UnityEngine;

[CreateAssetMenu(fileName = "PaymentConfig", menuName = "MineralTrain/PaymentConfig")]
public class PaymentConfig : ScriptableObject
{
    public bool useRealPayments = true;
    [Tooltip("Optional override (e.g. https://your-site.netlify.app or http://localhost:8888). Leave blank on WebGL to use the current page origin.")]
    public string apiBaseUrl = "";
    [Min(1f)] public float pollIntervalSeconds = 2.5f;
    [Min(3f)] public float requestTimeoutSeconds = 15f;

    private static PaymentConfig cached;

    public static PaymentConfig GetOrDefault()
    {
        if (cached != null) return cached;
        PaymentConfig loaded = Resources.Load<PaymentConfig>("PaymentConfig");
        if (loaded != null)
        {
            cached = loaded;
            return cached;
        }
        cached = CreateInstance<PaymentConfig>();
        return cached;
    }

    public static string ResolveApiBaseUrl(string configuredBaseUrl, RuntimePlatform platform, string absoluteUrl)
    {
        if (!string.IsNullOrWhiteSpace(configuredBaseUrl))
            return configuredBaseUrl.Trim().TrimEnd('/');

        if (platform == RuntimePlatform.WebGLPlayer && !string.IsNullOrWhiteSpace(absoluteUrl))
        {
            if (Uri.TryCreate(absoluteUrl.Trim(), UriKind.Absolute, out Uri uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
            }
        }

        return string.Empty;
    }

    public static string GetResolvedApiBaseUrl()
    {
        PaymentConfig cfg = GetOrDefault();
        if (cfg == null || !cfg.useRealPayments) return string.Empty;
        return ResolveApiBaseUrl(cfg.apiBaseUrl, Application.platform, Application.absoluteURL);
    }

    public static bool IsRealPaymentActive => !string.IsNullOrEmpty(GetResolvedApiBaseUrl());

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BootstrapPurchaseService()
    {
        PaymentConfig cfg = GetOrDefault();
        string baseUrl = GetResolvedApiBaseUrl();
        if (!string.IsNullOrEmpty(baseUrl))
        {
            SimulatedPurchaseService.Current = new PayOSPurchaseService(baseUrl, cfg.pollIntervalSeconds, cfg.requestTimeoutSeconds);
        }
    }
}

