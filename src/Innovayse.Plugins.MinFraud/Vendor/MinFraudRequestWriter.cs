using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Innovayse.Plugins.MinFraud.Screening;

namespace Innovayse.Plugins.MinFraud.Vendor;

/// <summary>
/// Writes the JSON body of a minFraud request, following the documented request fields
/// (https://dev.maxmind.com/minfraud/api-documentation/requests). A value that breaks a documented constraint (too long,
/// a control character, a malformed country, currency or IP address) is left out rather than sent, so only valid data the
/// service needs leaves the host.
/// </summary>
public static class MinFraudRequestWriter
{
    /// <summary>The longest string field minFraud accepts unless stated otherwise, in characters.</summary>
    public const int MaxTextLength = 255;

    /// <summary>The documented <c>event.type</c> of an order.</summary>
    private const string PurchaseEvent = "purchase";

    /// <summary>The documented <c>event.type</c> of a new account.</summary>
    private const string AccountCreationEvent = "account_creation";

    /// <summary>The length of an ISO 3166-1 alpha-2 country code.</summary>
    private const int CountryLength = 2;

    /// <summary>The length of an ISO 4217 currency code.</summary>
    private const int CurrencyLength = 3;

    /// <summary>The longest ISO 3166-2 subdivision code minFraud accepts.</summary>
    private const int MaxRegionLength = 4;

    /// <summary>The largest order amount minFraud accepts.</summary>
    private const decimal MaxAmount = 9_999_999_999_999m;

    /// <summary>
    /// A documentation-only address (RFC 5737 TEST-NET-1) used by the connection test, so the probe carries no real
    /// person's data.
    /// </summary>
    private const string ProbeIpAddress = "192.0.2.1";

    /// <summary>Writes the body that screens an order.</summary>
    /// <param name="order">The order data.</param>
    /// <param name="hashEmail">Whether to send the email as an MD5 hash and its domain.</param>
    /// <returns>The UTF-8 JSON body.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="order"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The invoice id is below 1.</exception>
    public static byte[] WriteOrder(ScreeningOrder order, bool hashEmail)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentOutOfRangeException.ThrowIfLessThan(order.InvoiceId, 1);

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();

            json.WriteStartObject("event");
            json.WriteString("transaction_id", order.InvoiceId.ToString(CultureInfo.InvariantCulture));
            json.WriteString("type", PurchaseEvent);
            json.WriteEndObject();

            if (IpAddress(order.IpAddress) is { } ip)
            {
                json.WriteStartObject("device");
                json.WriteString("ip_address", ip);
                json.WriteEndObject();
            }

            WriteEmail(json, order.Email, hashEmail);
            WriteBilling(json, order.Billing);

            json.WriteStartObject("order");
            if (order.Amount >= 0 && order.Amount <= MaxAmount)
            {
                json.WriteNumber("amount", order.Amount);
            }

            if (Code(order.Currency, CurrencyLength, CurrencyLength, char.IsAsciiLetterUpper) is { } currency)
            {
                json.WriteString("currency", currency);
            }

            json.WriteEndObject();
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    /// <summary>
    /// Writes the body of a pre-creation score: <c>event.type</c> (<c>account_creation</c> or <c>purchase</c>),
    /// <c>device.ip_address</c>, <c>email.domain</c> and <c>billing.country</c> only. Every request field is optional in the
    /// documentation, so the address itself, names and the street address never leave the host here.
    /// </summary>
    /// <param name="check">The signals.</param>
    /// <returns>The UTF-8 JSON body.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public static byte[] WriteSignals(SignalCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();

            json.WriteStartObject("event");
            json.WriteString("type", check.IsRegistration ? AccountCreationEvent : PurchaseEvent);
            json.WriteEndObject();

            if (IpAddress(check.IpAddress) is { } ip)
            {
                json.WriteStartObject("device");
                json.WriteString("ip_address", ip);
                json.WriteEndObject();
            }

            if (Domain(check.EmailDomain) is { } domain)
            {
                json.WriteStartObject("email");
                json.WriteString("domain", domain);
                json.WriteEndObject();
            }

            if (Code(check.BillingCountry, CountryLength, CountryLength, char.IsAsciiLetterUpper) is { } country)
            {
                json.WriteStartObject("billing");
                json.WriteString("country", country);
                json.WriteEndObject();
            }

            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    /// <summary>Writes the body of the connection test: a documentation-only IP address and nothing personal.</summary>
    /// <returns>The UTF-8 JSON body.</returns>
    public static byte[] WriteProbe()
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartObject("device");
            json.WriteString("ip_address", ProbeIpAddress);
            json.WriteEndObject();
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    /// <summary>Hashes an email address the way minFraud accepts it: MD5 of the trimmed, lower-cased address, in hex.</summary>
    /// <param name="address">The address.</param>
    /// <returns>32 lower-case hexadecimal characters.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="address"/> is <see langword="null"/>.</exception>
    public static string HashEmail(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var normalized = address.Trim().ToLowerInvariant();
#pragma warning disable CA5351 // The vendor protocol defines an MD5 of the address; it is a lookup key, not a security control.
        var digest = MD5.HashData(Encoding.UTF8.GetBytes(normalized));
#pragma warning restore CA5351
        return Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Writes the <c>email</c> object, plain or hashed, when the address is valid.</summary>
    /// <param name="json">The writer.</param>
    /// <param name="email">The address, or <see langword="null"/>.</param>
    /// <param name="hash">Whether to send the MD5 hash and the domain.</param>
    private static void WriteEmail(Utf8JsonWriter json, string? email, bool hash)
    {
        var address = Text(email);
        var at = address?.LastIndexOf('@') ?? -1;
        if (address is null || at <= 0 || at == address.Length - 1)
        {
            return;
        }

        json.WriteStartObject("email");
        if (hash)
        {
            json.WriteString("address", HashEmail(address));
            json.WriteString("domain", address[(at + 1)..].ToLowerInvariant());
        }
        else
        {
            json.WriteString("address", address);
        }

        json.WriteEndObject();
    }

    /// <summary>Writes the <c>billing</c> object with each valid member.</summary>
    /// <param name="json">The writer.</param>
    /// <param name="billing">The address, or <see langword="null"/>.</param>
    private static void WriteBilling(Utf8JsonWriter json, BillingAddress? billing)
    {
        if (billing is null)
        {
            return;
        }

        json.WriteStartObject("billing");
        WriteIfPresent(json, "first_name", Text(billing.FirstName));
        WriteIfPresent(json, "last_name", Text(billing.LastName));
        WriteIfPresent(json, "company", Text(billing.Company));
        WriteIfPresent(json, "address", Text(billing.Address));
        WriteIfPresent(json, "address_2", Text(billing.Address2));
        WriteIfPresent(json, "city", Text(billing.City));
        WriteIfPresent(json, "region", Code(billing.Region, 1, MaxRegionLength, c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c)));
        WriteIfPresent(json, "postal", Text(billing.Postal));
        WriteIfPresent(json, "country", Code(billing.Country, CountryLength, CountryLength, char.IsAsciiLetterUpper));
        WriteIfPresent(json, "phone_number", Text(billing.PhoneNumber));
        json.WriteEndObject();
    }

    /// <summary>Writes a string member when it has a value.</summary>
    /// <param name="json">The writer.</param>
    /// <param name="name">The member name.</param>
    /// <param name="value">The value, or <see langword="null"/> to leave the member out.</param>
    private static void WriteIfPresent(Utf8JsonWriter json, string name, string? value)
    {
        if (value is not null)
        {
            json.WriteString(name, value);
        }
    }

    /// <summary>Trims a text value and drops it when empty, too long or holding a control character.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The value to send, or <see langword="null"/>.</returns>
    private static string? Text(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxTextLength || trimmed.Any(char.IsControl))
        {
            return null;
        }

        return trimmed;
    }

    /// <summary>Upper-cases a code and drops it unless its length and characters are valid.</summary>
    /// <param name="value">The value.</param>
    /// <param name="minLength">The shortest valid length.</param>
    /// <param name="maxLength">The longest valid length.</param>
    /// <param name="allowed">Whether a character may appear.</param>
    /// <returns>The code to send, or <see langword="null"/>.</returns>
    private static string? Code(string? value, int minLength, int maxLength, Func<char, bool> allowed)
    {
        var code = value?.Trim().ToUpperInvariant();
        if (code is null || code.Length < minLength || code.Length > maxLength || !code.All(allowed))
        {
            return null;
        }

        return code;
    }

    /// <summary>
    /// Lower-cases an e-mail domain and drops it unless it looks like a host name: no <c>@</c>, no space or control
    /// character, at least one dot, at most <see cref="MaxTextLength"/> characters.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The domain to send, or <see langword="null"/>.</returns>
    private static string? Domain(string? value)
    {
        var domain = value?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(domain)
            || domain.Length > MaxTextLength
            || !domain.Contains('.')
            || domain.Any(c => c == '@' || char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            return null;
        }

        return domain;
    }

    /// <summary>Normalises an IPv4 or IPv6 address and drops one that does not parse.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The address in presentation format, or <see langword="null"/>.</returns>
    private static string? IpAddress(string? value)
    {
        var trimmed = value?.Trim();

        // IPAddress.TryParse also takes shorthand such as "1"; only the dotted or colon presentation form is sent.
        // A zone id ("fe80::1%eth0") names an interface of this host, never a client address, so it is not sent.
        var presentation = trimmed is not null && (trimmed.Contains('.') || trimmed.Contains(':')) && !trimmed.Contains('%');
        return presentation && IPAddress.TryParse(trimmed, out var address) ? address.ToString() : null;
    }
}
