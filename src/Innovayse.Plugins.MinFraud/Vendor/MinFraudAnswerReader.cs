using System.Text.Json;

namespace Innovayse.Plugins.MinFraud.Vendor;

/// <summary>
/// Reads a successful Score or Insights answer (https://dev.maxmind.com/minfraud/api-documentation/responses). Only
/// <c>id</c>, <c>risk_score</c>, <c>disposition.action</c>, <c>ip_address.country.iso_code</c> and the anonymizer flags
/// are read; anything else is ignored. An answer without a
/// valid id or score is refused, never filled in.
/// </summary>
public static class MinFraudAnswerReader
{
    /// <summary>The lowest risk score minFraud documents.</summary>
    public const decimal MinRiskScore = 0.01m;

    /// <summary>The highest risk score minFraud documents.</summary>
    public const decimal MaxRiskScore = 99m;

    /// <summary>The deepest JSON nesting accepted.</summary>
    private const int MaxDepth = 16;

    /// <summary>The documented anonymizer flags of <c>ip_address.anonymizer</c> and the deprecated <c>ip_address.traits</c>.</summary>
    private static readonly string[] AnonymizerFlags =
    [
        "is_anonymous", "is_anonymous_vpn", "is_hosting_provider", "is_public_proxy", "is_residential_proxy", "is_tor_exit_node",
    ];

    /// <summary>Reads an answer body.</summary>
    /// <param name="body">The UTF-8 body of a 200 answer.</param>
    /// <returns>The checked answer.</returns>
    /// <exception cref="MinFraudException">
    /// <see cref="MinFraudFailure.InvalidAnswer"/>: not JSON, not an object, or <c>id</c> or <c>risk_score</c> missing or invalid.
    /// </exception>
    public static MinFraudAnswer Read(ReadOnlyMemory<byte> body)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = MaxDepth });
        }
        catch (JsonException)
        {
            throw Invalid();
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Invalid();
            }

            if (!root.TryGetProperty("id", out var idElement)
                || idElement.ValueKind != JsonValueKind.String
                || !Guid.TryParse(idElement.GetString(), out var id))
            {
                throw Invalid();
            }

            if (!root.TryGetProperty("risk_score", out var scoreElement)
                || scoreElement.ValueKind != JsonValueKind.Number
                || !scoreElement.TryGetDecimal(out var score)
                || score < MinRiskScore
                || score > MaxRiskScore)
            {
                throw Invalid();
            }

            return new MinFraudAnswer(id.ToString("D"), score, ReadDisposition(root))
            {
                IpCountry = ReadIpCountry(root),
                IsAnonymousIp = ReadAnonymous(root),
            };
        }
    }

    /// <summary>Reads <c>ip_address.country.iso_code</c>; anything but two ASCII letters is no country.</summary>
    /// <param name="root">The answer object.</param>
    /// <returns>The upper-case code, or <see langword="null"/>.</returns>
    private static string? ReadIpCountry(JsonElement root)
    {
        if (!TryGetObject(root, "ip_address", out var ip)
            || !TryGetObject(ip, "country", out var country)
            || !country.TryGetProperty("iso_code", out var code)
            || code.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = code.GetString();
        return text is { Length: 2 } && text.All(char.IsAsciiLetter) ? text.ToUpperInvariant() : null;
    }

    /// <summary>
    /// Tells whether <c>ip_address.anonymizer</c> (or, in an older answer, the deprecated <c>ip_address.traits</c>) marks the
    /// address as an anonymizer: any of <c>is_anonymous</c>, <c>is_anonymous_vpn</c>, <c>is_hosting_provider</c>,
    /// <c>is_public_proxy</c>, <c>is_residential_proxy</c> or <c>is_tor_exit_node</c> is <see langword="true"/>.
    /// </summary>
    /// <param name="root">The answer object.</param>
    /// <returns><see langword="true"/> when a flag is set.</returns>
    private static bool ReadAnonymous(JsonElement root)
    {
        if (!TryGetObject(root, "ip_address", out var ip))
        {
            return false;
        }

        return (TryGetObject(ip, "anonymizer", out var anonymizer) && AnyFlag(anonymizer))
            || (TryGetObject(ip, "traits", out var traits) && AnyFlag(traits));
    }

    /// <summary>Tells whether any anonymizer flag of an object is <see langword="true"/>.</summary>
    /// <param name="flags">The <c>anonymizer</c> or <c>traits</c> object.</param>
    /// <returns><see langword="true"/> when one is set.</returns>
    private static bool AnyFlag(JsonElement flags)
    {
        return AnonymizerFlags.Any(name => flags.TryGetProperty(name, out var flag) && flag.ValueKind == JsonValueKind.True);
    }

    /// <summary>Reads a member that is a JSON object.</summary>
    /// <param name="parent">The object holding it.</param>
    /// <param name="name">The member name.</param>
    /// <param name="value">The member.</param>
    /// <returns><see langword="true"/> when the member exists and is an object.</returns>
    private static bool TryGetObject(JsonElement parent, string name, out JsonElement value)
    {
        return parent.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object;
    }

    /// <summary>Reads <c>disposition.action</c>; an unknown or malformed action fails closed as manual review.</summary>
    /// <param name="root">The answer object.</param>
    /// <returns>The disposition, or <see cref="VendorDisposition.None"/> when there is none.</returns>
    private static VendorDisposition ReadDisposition(JsonElement root)
    {
        if (!root.TryGetProperty("disposition", out var disposition) || disposition.ValueKind == JsonValueKind.Null)
        {
            return VendorDisposition.None;
        }

        if (disposition.ValueKind != JsonValueKind.Object
            || !disposition.TryGetProperty("action", out var action)
            || action.ValueKind != JsonValueKind.String)
        {
            return VendorDisposition.ManualReview;
        }

        return action.GetString() switch
        {
            "accept" => VendorDisposition.Accept,
            "reject" => VendorDisposition.Reject,
            "test" => VendorDisposition.Test,
            _ => VendorDisposition.ManualReview,
        };
    }

    /// <summary>Builds the invalid answer failure.</summary>
    /// <returns>The exception.</returns>
    private static MinFraudException Invalid()
    {
        return new MinFraudException(MinFraudFailure.InvalidAnswer);
    }
}
