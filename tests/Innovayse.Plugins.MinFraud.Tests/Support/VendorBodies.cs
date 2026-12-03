using System.Globalization;

namespace Innovayse.Plugins.MinFraud.Tests.Support;

/// <summary>
/// Reply bodies taken from the minFraud response documentation
/// (https://dev.maxmind.com/minfraud/api-documentation/responses). <see cref="DocumentedScore"/> is the documented Score
/// example verbatim; the others change only the <c>risk_score</c> or the <c>disposition</c> of it.
/// </summary>
internal static class VendorBodies
{
    /// <summary>The documented Score example, verbatim.</summary>
    public const string DocumentedScore = """
        {
          "disposition": {
            "action": "accept",
            "reason": "custom_rule",
            "rule_label": "my_custom_rule"
          },
          "funds_remaining": 25,
          "id": "5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae",
          "ip_address": {
            "risk": 0.01
          },
          "queries_remaining": 5000,
          "risk_score": 0.01,
          "warnings": [
            {
              "code": "INPUT_INVALID",
              "input_pointer": "/shipping/city",
              "warning": "Encountered value at /shipping/city that does not meet the required constraints"
            }
          ]
        }
        """;

    /// <summary>
    /// An error body of the documented shape (<c>code</c> and <c>error</c>) for a wrong license key. The code is
    /// documented; the <c>error</c> text is free text the vendor may change, so this one is a placeholder.
    /// </summary>
    public const string AuthorizationInvalid = """
        {"code":"AUTHORIZATION_INVALID","error":"placeholder text"}
        """;

    /// <summary>The media type of a documented error body.</summary>
    public const string ErrorMediaType = "application/vnd.maxmind.com-error+json; charset=UTF-8; version=2.0";

    /// <summary>A body that is not JSON at all.</summary>
    public const string Malformed = "{\"id\": \"5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae\", \"risk_score\": ";

    /// <summary>The documented example with another risk score and no disposition.</summary>
    /// <param name="riskScore">The risk score.</param>
    /// <returns>The body.</returns>
    public static string ScoreOf(decimal riskScore)
    {
        var score = riskScore.ToString(CultureInfo.InvariantCulture);
        return $$"""
            {
              "funds_remaining": 25,
              "id": "5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae",
              "ip_address": { "risk": 0.01 },
              "queries_remaining": 5000,
              "risk_score": {{score}}
            }
            """;
    }

    /// <summary>The documented example with a low score and another disposition action.</summary>
    /// <param name="action">The disposition action.</param>
    /// <returns>The body.</returns>
    public static string DispositionOf(string action)
    {
        return DocumentedScore.Replace("\"action\": \"accept\"", $"\"action\": \"{action}\"", StringComparison.Ordinal);
    }
}
