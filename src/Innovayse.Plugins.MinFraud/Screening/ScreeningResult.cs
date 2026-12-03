namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>The stored outcome of screening one order.</summary>
/// <param name="InvoiceId">The invoice the order belongs to.</param>
/// <param name="Verdict">What happens to the order.</param>
/// <param name="Reason">Why.</param>
/// <param name="RiskScore">minFraud's risk score from 0.01 to 99, or <see langword="null"/> when there was no valid answer.</param>
/// <param name="VendorResponseId">minFraud's response id for a support request, or <see langword="null"/>.</param>
/// <param name="ScreenedAt">When the verdict was reached (UTC).</param>
public sealed record ScreeningResult(
    int InvoiceId,
    Verdict Verdict,
    VerdictReason Reason,
    decimal? RiskScore,
    string? VendorResponseId,
    DateTimeOffset ScreenedAt);
