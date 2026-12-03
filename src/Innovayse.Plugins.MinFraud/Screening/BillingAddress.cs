using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>
/// The billing address of an order, as far as the host shares it. Every personal member prints as <c>***</c>. Each
/// member is optional: one the host does not provide is left out of the request instead of guessed.
/// </summary>
/// <param name="FirstName">The first name on the order.</param>
/// <param name="LastName">The last name on the order.</param>
/// <param name="Company">The company on the order.</param>
/// <param name="Address">The first street line.</param>
/// <param name="Address2">The second street line.</param>
/// <param name="City">The city.</param>
/// <param name="Region">The ISO 3166-2 subdivision code without the country prefix, for example <c>CA</c>.</param>
/// <param name="Postal">The postal code.</param>
/// <param name="Country">The ISO 3166-1 alpha-2 country code.</param>
/// <param name="PhoneNumber">The phone number, digits and punctuation.</param>
public sealed partial record BillingAddress(
    [property: SecretMember] string? FirstName,
    [property: SecretMember] string? LastName,
    [property: SecretMember] string? Company,
    [property: SecretMember] string? Address,
    [property: SecretMember] string? Address2,
    [property: SecretMember] string? City,
    string? Region,
    [property: SecretMember] string? Postal,
    string? Country,
    [property: SecretMember] string? PhoneNumber);
