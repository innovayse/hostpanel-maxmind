using System.Globalization;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>
/// Keeps the verdict of each screened order in the plugin store, one key per invoice, so an order is screened and
/// billed once. A claim key, written atomically where the host's store supports it, keeps two processes from screening
/// the same order at the same moment.
/// </summary>
public static class ScreeningRecords
{
    /// <summary>The prefix of a verdict key.</summary>
    private const string VerdictPrefix = "minfraud.verdict.";

    /// <summary>The prefix of a claim key.</summary>
    private const string ClaimPrefix = "minfraud.claim.";

    /// <summary>The value of a claim.</summary>
    private const string ClaimValue = "screening";

    /// <summary>
    /// How long a claim lives. It outlasts any call (two 10 second deadlines), and a claim left by a process that died
    /// expires so the order can be screened again.
    /// </summary>
    private static readonly TimeSpan ClaimLifetime = TimeSpan.FromMinutes(5);

    /// <summary>Reads the stored verdict of an invoice.</summary>
    /// <param name="store">The plugin store of the invoice's client.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The verdict; <see langword="null"/> when the invoice was never screened. A record that cannot be read answers a
    /// review with <see cref="VerdictReason.StoredRecordUnreadable"/>, never an approval and never a fresh lookup.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public static async Task<ScreeningResult?> ReadAsync(IPluginStore store, int invoiceId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(store);
        var text = await store.GetAsync(VerdictKey(invoiceId), ct);
        if (text is null)
        {
            return null;
        }

        return Parse(invoiceId, text) ?? new ScreeningResult(
            invoiceId, Verdict.Review, VerdictReason.StoredRecordUnreadable, null, null, DateTimeOffset.MinValue);
    }

    /// <summary>Writes the verdict of an invoice.</summary>
    /// <param name="store">The plugin store of the invoice's client.</param>
    /// <param name="result">The verdict.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the verdict is saved.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static Task WriteAsync(IPluginStore store, ScreeningResult result, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(result);
        var stored = new StoredScreening(
            StoredScreening.CurrentVersion,
            (int)result.Verdict,
            (int)result.Reason,
            result.RiskScore,
            result.VendorResponseId,
            result.ScreenedAt);
        return store.SetAsync(VerdictKey(result.InvoiceId), JsonSerializer.Serialize(stored), ct);
    }

    /// <summary>
    /// Claims an invoice for screening. On a store with atomic writes only one process wins; on an older host the claim
    /// is a plain read then write, so two processes racing within the same instant could both screen (documented).
    /// </summary>
    /// <param name="store">The plugin store of the invoice's client.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when this caller may screen the invoice.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public static async Task<bool> TryClaimAsync(IPluginStore store, int invoiceId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(store);
        var key = ClaimKey(invoiceId);
        if (store is IPluginStoreAdvanced advanced)
        {
            return await advanced.SetIfAbsentAsync(key, ClaimValue, ClaimLifetime, ct);
        }

        if (await store.GetAsync(key, ct) is not null)
        {
            return false;
        }

        await store.SetAsync(key, ClaimValue, ct);
        return true;
    }

    /// <summary>Releases the claim on an invoice once its verdict is stored.</summary>
    /// <param name="store">The plugin store of the invoice's client.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the claim is gone.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    public static async Task ReleaseAsync(IPluginStore store, int invoiceId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(store);
        await store.RemoveAsync(ClaimKey(invoiceId), ct);
    }

    /// <summary>Builds the verdict key of an invoice.</summary>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>The key.</returns>
    private static string VerdictKey(int invoiceId)
    {
        return VerdictPrefix + invoiceId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Builds the claim key of an invoice.</summary>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>The key.</returns>
    private static string ClaimKey(int invoiceId)
    {
        return ClaimPrefix + invoiceId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Parses a stored record, refusing anything that is not a known version with defined values.</summary>
    /// <param name="invoiceId">The invoice the record belongs to.</param>
    /// <param name="text">The stored text.</param>
    /// <returns>The verdict, or <see langword="null"/> when the record cannot be read.</returns>
    private static ScreeningResult? Parse(int invoiceId, string text)
    {
        StoredScreening? stored;
        try
        {
            stored = JsonSerializer.Deserialize<StoredScreening>(text);
        }
        catch (JsonException)
        {
            return null;
        }

        if (stored is null
            || stored.Version != StoredScreening.CurrentVersion
            || !Enum.IsDefined(typeof(Verdict), stored.Verdict)
            || !Enum.IsDefined(typeof(VerdictReason), stored.Reason))
        {
            return null;
        }

        return new ScreeningResult(
            invoiceId,
            (Verdict)stored.Verdict,
            (VerdictReason)stored.Reason,
            stored.RiskScore,
            stored.VendorResponseId,
            stored.ScreenedAt);
    }
}
