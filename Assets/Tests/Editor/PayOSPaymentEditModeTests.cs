using NUnit.Framework;
using UnityEngine;

public class PayOSPaymentEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        PlayerDataService.ResetAll();
    }

    [TearDown]
    public void TearDown()
    {
        PlayerDataService.ResetAll();
    }

    [Test]
    public void ResolveApiBaseUrl_UsesExplicitUrlOrWebGLOrigin()
    {
        Assert.AreEqual(
            "https://mineral-train.netlify.app",
            PaymentConfig.ResolveApiBaseUrl("https://mineral-train.netlify.app/", RuntimePlatform.WindowsEditor, ""));

        Assert.AreEqual(
            "https://mineral-train.netlify.app",
            PaymentConfig.ResolveApiBaseUrl("", RuntimePlatform.WebGLPlayer, "https://mineral-train.netlify.app/index.html?lvl=1"));

        Assert.AreEqual(
            string.Empty,
            PaymentConfig.ResolveApiBaseUrl("", RuntimePlatform.WindowsEditor, "file:///D:/MineralTrain"));
    }

    [Test]
    public void PayOSPurchaseService_ParsesServerJsonResponses()
    {
        string createJson = "{\"ok\":true,\"orderCode\":1733290001123,\"productId\":\"starter_pack\",\"amount\":149000,\"demoPriceMode\":false,\"description\":\"MT STARTER 001123\",\"checkoutUrl\":\"https://pay.payos.vn/web/abc\",\"qrCode\":\"000201\",\"accountName\":\"NGUYEN VAN A\",\"accountNumber\":\"11223344\",\"bin\":\"970422\",\"status\":\"PENDING\"}";
        var created = PayOSPurchaseService.SafeParse<PayOSPurchaseService.CreateOrderResponse>(createJson);
        Assert.NotNull(created);
        Assert.IsTrue(created.ok);
        Assert.AreEqual(1733290001123L, created.orderCode);
        Assert.AreEqual("starter_pack", created.productId);
        Assert.AreEqual(149000, created.amount);
        Assert.AreEqual("https://pay.payos.vn/web/abc", created.checkoutUrl);

        string statusJson = "{\"ok\":true,\"orderCode\":1733290001123,\"productId\":\"starter_pack\",\"amount\":149000,\"status\":\"PAID\",\"fulfilled\":false}";
        var status = PayOSPurchaseService.SafeParse<PayOSPurchaseService.OrderStatusResponse>(statusJson);
        Assert.NotNull(status);
        Assert.AreEqual("PAID", status.status);
        Assert.IsFalse(status.fulfilled);

        string claimJson = "{\"ok\":true,\"alreadyClaimed\":false,\"orderCode\":1733290001123,\"productId\":\"starter_pack\"}";
        var claim = PayOSPurchaseService.SafeParse<PayOSPurchaseService.ClaimOrderResponse>(claimJson);
        Assert.NotNull(claim);
        Assert.IsTrue(claim.ok);
        Assert.IsFalse(claim.alreadyClaimed);
    }

    [Test]
    public void PlayerDataService_PlayerId_IsStableAcrossReads()
    {
        string id1 = PlayerDataService.PlayerId;
        string id2 = PlayerDataService.PlayerId;
        Assert.IsFalse(string.IsNullOrEmpty(id1));
        Assert.AreEqual(id1, id2);
        Assert.AreEqual(32, id1.Length);
    }

    [Test]
    public void PayOSLocalizationKeys_ExistInEnglishAndVietnamese()
    {
        int prevLang = LocalizationService.CurrentLanguage;
        try
        {
            string[] keys =
            {
                "shop.payos_confirm_title",
                "shop.payos_confirm_body",
                "shop.payos_waiting_title",
                "shop.payos_waiting_body",
                "shop.payos_open_qr",
                "shop.payos_check_now",
                "shop.payos_checking",
                "shop.payos_cancelled",
                "shop.payos_error",
                "shop.payos_restored_fmt",
                "shop.payos_bank_info_fmt"
            };

            for (int lang = 0; lang < LocalizationService.LanguageCount; lang++)
            {
                LocalizationService.SetLanguage(lang);
                foreach (string key in keys)
                {
                    string val = LocalizationService.Get(key);
                    Assert.IsFalse(string.IsNullOrEmpty(val), $"Missing value for {key}");
                    Assert.AreNotEqual(key, val, $"Untranslated key {key}");
                }
            }
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang);
        }
    }
}

