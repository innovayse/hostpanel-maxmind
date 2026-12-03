using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Settings;

namespace Innovayse.Plugins.MinFraud.Tests.Support;

/// <summary>Settings and orders the tests share. The license key is a made-up test value.</summary>
internal static class TestData
{
    /// <summary>A made-up account id.</summary>
    public const string AccountId = "123456";

    /// <summary>A made-up license key; never a real credential.</summary>
    public const string LicenseKey = "test_license_key_0001";

    /// <summary>The review threshold of <see cref="Settings"/>.</summary>
    public const decimal Review = 30m;

    /// <summary>The reject threshold of <see cref="Settings"/>.</summary>
    public const decimal Reject = 75m;

    /// <summary>Builds settings for the Score service.</summary>
    /// <param name="hashEmail">Whether the email is hashed.</param>
    /// <param name="service">The service.</param>
    /// <returns>The settings.</returns>
    public static MinFraudSettings Settings(bool hashEmail = true, MinFraudService service = MinFraudService.Score)
    {
        return new MinFraudSettings(AccountId, LicenseKey, service, new RiskThresholds(Review, Reject), hashEmail);
    }

    /// <summary>Builds an order with every member filled.</summary>
    /// <param name="invoiceId">The invoice id.</param>
    /// <returns>The order.</returns>
    public static ScreeningOrder Order(int invoiceId = 42)
    {
        var billing = new BillingAddress(
            "Ada", "Lovelace", "Analytical Ltd", "1 Engine Way", null, "London", "LND", "N1 9GU", "gb", "+44 20 7946 0000");
        return new ScreeningOrder(invoiceId, " Ada@Example.com ", "81.2.69.160", billing, 19.99m, "EUR");
    }
}
