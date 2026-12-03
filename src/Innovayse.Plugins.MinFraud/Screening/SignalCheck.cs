using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>
/// What is sent when the host asks for a score before a registration or an order is created: the IP address, the domain of
/// the e-mail address and the billing country, and nothing else (data minimisation: no address, name or full e-mail). The
/// IP address prints as <c>***</c>.
/// </summary>
/// <param name="IsRegistration">Whether an account is being registered (otherwise an order is being placed).</param>
/// <param name="IpAddress">The caller's IP address.</param>
/// <param name="EmailDomain">The domain of the e-mail address, or <see langword="null"/>.</param>
/// <param name="BillingCountry">The ISO 3166-1 alpha-2 billing country, or <see langword="null"/>.</param>
public sealed partial record SignalCheck(
    bool IsRegistration,
    [property: SecretMember] string IpAddress,
    string? EmailDomain,
    string? BillingCountry);
