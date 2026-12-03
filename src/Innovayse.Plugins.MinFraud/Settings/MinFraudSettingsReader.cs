using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Plugins.MinFraud.Settings;

/// <summary>
/// Reads and checks the settings saved for this plugin under <c>integration:{pluginId}:{key}</c>. A value that cannot be
/// used is reported as a <see cref="SettingsProblem"/>, never guessed, so a broken configuration fails closed.
/// </summary>
public static class MinFraudSettingsReader
{
    /// <summary>The key of the account id setting.</summary>
    public const string AccountIdKey = "accountId";

    /// <summary>The key of the license key setting.</summary>
    public const string LicenseKeyKey = "licenseKey";

    /// <summary>The key of the service setting.</summary>
    public const string ServiceKey = "service";

    /// <summary>The key of the review threshold setting.</summary>
    public const string ReviewThresholdKey = "reviewThreshold";

    /// <summary>The key of the reject threshold setting.</summary>
    public const string RejectThresholdKey = "rejectThreshold";

    /// <summary>The key of the hash email setting.</summary>
    public const string HashEmailKey = "hashEmail";

    /// <summary>The review threshold when none is saved, matching the manifest default.</summary>
    public const decimal DefaultReviewThreshold = 30m;

    /// <summary>The reject threshold when none is saved, matching the manifest default.</summary>
    public const decimal DefaultRejectThreshold = 75m;

    /// <summary>The longest account id accepted, in digits.</summary>
    private const int MaxAccountIdLength = 20;

    /// <summary>The longest license key accepted, in characters.</summary>
    private const int MaxLicenseKeyLength = 255;

    /// <summary>The first printable ASCII character after the space.</summary>
    private const char FirstPrintable = '!';

    /// <summary>The last printable ASCII character.</summary>
    private const char LastPrintable = '~';

    /// <summary>The saved value of the Score service.</summary>
    private const string ScoreValue = "score";

    /// <summary>The saved value of the Insights service.</summary>
    private const string InsightsValue = "insights";

    /// <summary>Reads the settings of one plugin.</summary>
    /// <param name="configuration">The configuration the host built the plugin with.</param>
    /// <param name="pluginId">The plugin id, the middle segment of every key.</param>
    /// <returns>The settings, or the first problem found.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="configuration"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="pluginId"/> is empty or white space.</exception>
    public static SettingsReadResult Read(IConfiguration configuration, string pluginId)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);

        var accountId = configuration[Key(pluginId, AccountIdKey)]?.Trim();
        if (accountId is null || !IsAccountId(accountId))
        {
            return Fail(SettingsProblem.AccountIdInvalid);
        }

        var licenseKey = configuration[Key(pluginId, LicenseKeyKey)]?.Trim();
        if (licenseKey is null || !IsLicenseKey(licenseKey))
        {
            return Fail(SettingsProblem.LicenseKeyInvalid);
        }

        var serviceText = configuration[Key(pluginId, ServiceKey)]?.Trim().ToLowerInvariant();
        MinFraudService? service = serviceText switch
        {
            null or "" or ScoreValue => MinFraudService.Score,
            InsightsValue => MinFraudService.Insights,
            _ => null,
        };
        if (service is not { } chosen)
        {
            return Fail(SettingsProblem.ServiceInvalid);
        }

        if (!TryReadDecimal(configuration[Key(pluginId, ReviewThresholdKey)], DefaultReviewThreshold, out var review)
            || !TryReadDecimal(configuration[Key(pluginId, RejectThresholdKey)], DefaultRejectThreshold, out var reject)
            || !RiskThresholds.AreValid(review, reject))
        {
            return Fail(SettingsProblem.ThresholdsInvalid);
        }

        // Hashing is the privacy-preserving default: only an explicit "false" sends the plain address.
        var hashEmail = !bool.TryParse(configuration[Key(pluginId, HashEmailKey)], out var hash) || hash;
        var settings = new MinFraudSettings(accountId, licenseKey, chosen, new RiskThresholds(review, reject), hashEmail);
        return new SettingsReadResult(settings, SettingsProblem.None);
    }

    /// <summary>Builds the configuration key of one setting.</summary>
    /// <param name="pluginId">The plugin id.</param>
    /// <param name="key">The setting key from <c>plugin.json</c>.</param>
    /// <returns>The key <c>integration:{pluginId}:{key}</c>.</returns>
    private static string Key(string pluginId, string key)
    {
        return $"integration:{pluginId}:{key}";
    }

    /// <summary>Builds the result of a problem.</summary>
    /// <param name="problem">The problem found.</param>
    /// <returns>A result without settings.</returns>
    private static SettingsReadResult Fail(SettingsProblem problem)
    {
        return new SettingsReadResult(null, problem);
    }

    /// <summary>Tells whether a value is a MaxMind account id: 1 to 20 ASCII digits.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> for an account id.</returns>
    private static bool IsAccountId(string value)
    {
        return value.Length is > 0 and <= MaxAccountIdLength && value.All(char.IsAsciiDigit);
    }

    /// <summary>Tells whether a value can be a license key: 1 to 255 printable ASCII characters with no space.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when it can be sent as the basic authentication password.</returns>
    private static bool IsLicenseKey(string value)
    {
        return value.Length is > 0 and <= MaxLicenseKeyLength && value.All(c => c is >= FirstPrintable and <= LastPrintable);
    }

    /// <summary>Reads a decimal in the invariant culture, using a default when the value is absent.</summary>
    /// <param name="value">The saved text, or <see langword="null"/>.</param>
    /// <param name="fallback">The value when nothing is saved.</param>
    /// <param name="result">The number read.</param>
    /// <returns><see langword="false"/> when text is saved but is not a number.</returns>
    private static bool TryReadDecimal(string? value, decimal fallback, out decimal result)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            result = fallback;
            return true;
        }

        return decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out result);
    }
}
