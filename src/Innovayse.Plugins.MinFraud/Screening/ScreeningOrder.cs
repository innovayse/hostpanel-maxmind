using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>
/// The order data sent for screening: only what minFraud needs. Personal members print as <c>***</c>. The invoice id is
/// the idempotency key: one invoice is screened once.
/// </summary>
/// <param name="InvoiceId">The host's invoice id of the order; at least 1.</param>
/// <param name="Email">The client's email address, or <see langword="null"/> when none is on file.</param>
/// <param name="IpAddress">The IP address the order was placed from, or <see langword="null"/> when not known.</param>
/// <param name="Billing">The billing address, or <see langword="null"/> when the host does not share one.</param>
/// <param name="Amount">The order total; not negative.</param>
/// <param name="Currency">The ISO 4217 alpha code of <paramref name="Amount"/>.</param>
public sealed partial record ScreeningOrder(
    int InvoiceId,
    [property: SecretMember] string? Email,
    [property: SecretMember] string? IpAddress,
    BillingAddress? Billing,
    decimal Amount,
    string Currency);
