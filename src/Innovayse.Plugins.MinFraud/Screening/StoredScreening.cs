using System.Text.Json.Serialization;

namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>The stored form of a <see cref="ScreeningResult"/>, versioned so a later format can be told apart.</summary>
/// <param name="Version">The format version; <see cref="CurrentVersion"/> today.</param>
/// <param name="Verdict">The verdict, as its number.</param>
/// <param name="Reason">The reason, as its number.</param>
/// <param name="RiskScore">The risk score, or <see langword="null"/>.</param>
/// <param name="VendorResponseId">minFraud's response id, or <see langword="null"/>.</param>
/// <param name="ScreenedAt">When the verdict was reached.</param>
internal sealed record StoredScreening(
    [property: JsonPropertyName("v")] int Version,
    [property: JsonPropertyName("verdict")] int Verdict,
    [property: JsonPropertyName("reason")] int Reason,
    [property: JsonPropertyName("riskScore")] decimal? RiskScore,
    [property: JsonPropertyName("vendorId")] string? VendorResponseId,
    [property: JsonPropertyName("at")] DateTimeOffset ScreenedAt)
{
    /// <summary>The format version written today.</summary>
    public const int CurrentVersion = 1;
}
