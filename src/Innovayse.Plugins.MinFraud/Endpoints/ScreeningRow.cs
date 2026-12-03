using System.Text.Json.Serialization;
using Innovayse.Plugins.MinFraud.Screening;

namespace Innovayse.Plugins.MinFraud.Endpoints;

/// <summary>One verdict as the admin panel shows it. It carries no personal data and no vendor text.</summary>
/// <param name="InvoiceId">The invoice of the order.</param>
/// <param name="Verdict">The verdict: <c>approve</c>, <c>review</c> or <c>reject</c>.</param>
/// <param name="RiskScore">minFraud's risk score, or <see langword="null"/> when there was no valid answer.</param>
/// <param name="Reason">Why, as a stable lower-case word.</param>
/// <param name="ScreenedAt">When the verdict was reached, or <see langword="null"/> for an unreadable record.</param>
/// <param name="VendorResponseId">minFraud's response id for a support request, or <see langword="null"/>.</param>
public sealed record ScreeningRow(
    [property: JsonPropertyName("invoiceId")] int InvoiceId,
    [property: JsonPropertyName("verdict")] string Verdict,
    [property: JsonPropertyName("riskScore")] decimal? RiskScore,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("screenedAt")] DateTimeOffset? ScreenedAt,
    [property: JsonPropertyName("vendorResponseId")] string? VendorResponseId)
{
    /// <summary>Builds the row of a verdict.</summary>
    /// <param name="result">The verdict.</param>
    /// <returns>The row.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is <see langword="null"/>.</exception>
    public static ScreeningRow From(ScreeningResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new ScreeningRow(
            result.InvoiceId,
            result.Verdict.ToString().ToLowerInvariant(),
            result.RiskScore,
            ToWord(result.Reason),
            result.ScreenedAt == DateTimeOffset.MinValue ? null : result.ScreenedAt,
            result.VendorResponseId);
    }

    /// <summary>Turns a reason into a stable snake_case word.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The word.</returns>
    private static string ToWord(VerdictReason reason)
    {
        return reason switch
        {
            VerdictReason.RiskScore => "risk_score",
            VerdictReason.VendorRule => "vendor_rule",
            VerdictReason.VendorUnreachable => "vendor_unreachable",
            VerdictReason.VendorRefused => "vendor_refused",
            VerdictReason.RequestInvalid => "request_invalid",
            VerdictReason.VendorError => "vendor_error",
            VerdictReason.InvalidAnswer => "invalid_answer",
            VerdictReason.StoredRecordUnreadable => "stored_record_unreadable",
            VerdictReason.InProgress => "in_progress",
            _ => "unknown",
        };
    }
}
