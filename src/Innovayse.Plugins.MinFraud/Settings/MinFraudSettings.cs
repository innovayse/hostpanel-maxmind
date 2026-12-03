using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.MinFraud.Settings;

/// <summary>The checked settings the operator saved for this plugin. The license key prints as <c>***</c>.</summary>
/// <param name="AccountId">The MaxMind account id, digits only; the user name of basic authentication.</param>
/// <param name="LicenseKey">The license key; the password of basic authentication. Never logged or returned.</param>
/// <param name="Service">The service orders are screened with.</param>
/// <param name="Thresholds">The scores from which an order is held for review or rejected.</param>
/// <param name="HashEmail">Whether the email address is sent as an MD5 hash and a domain instead of in plain text.</param>
public sealed partial record MinFraudSettings(
    string AccountId,
    [property: SecretMember] string LicenseKey,
    MinFraudService Service,
    RiskThresholds Thresholds,
    bool HashEmail);
