namespace Innovayse.Plugins.MinFraud.Vendor;

/// <summary>The checked members of a successful minFraud Score or Insights answer this plugin uses.</summary>
/// <param name="Id">minFraud's response id (a UUID).</param>
/// <param name="RiskScore">The risk score, from 0.01 to 99.</param>
/// <param name="Disposition">The custom rule action, or <see cref="VendorDisposition.None"/>.</param>
public sealed record MinFraudAnswer(string Id, decimal RiskScore, VendorDisposition Disposition)
{
    /// <summary>
    /// Gets the country of the IP address (<c>ip_address.country.iso_code</c>, upper case), or <see langword="null"/>.
    /// Only Insights (and Factors) answer it; Score does not.
    /// </summary>
    public string? IpCountry { get; init; }

    /// <summary>
    /// Gets a value indicating whether the IP address is a known anonymizer (<c>ip_address.anonymizer</c>, or the deprecated
    /// <c>ip_address.traits</c> flags). Only Insights (and Factors) answer it; with Score it is always <see langword="false"/>.
    /// </summary>
    public bool IsAnonymousIp { get; init; }
}
