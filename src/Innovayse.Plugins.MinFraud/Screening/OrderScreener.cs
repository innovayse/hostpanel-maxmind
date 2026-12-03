using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.MinFraud.Settings;
using Innovayse.Plugins.MinFraud.Vendor;
using Microsoft.Extensions.Logging;

namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>
/// Screens an order once and keeps the verdict. A stored verdict is answered as it is, without a new lookup, so a retry
/// never bills twice. A failed or invalid lookup is stored as a review: the order is held for an administrator and is
/// never approved automatically, and it is not looked up again on a retry either.
/// </summary>
public sealed class OrderScreener
{
    /// <summary>The minFraud port.</summary>
    private readonly IMinFraudClient _client;

    /// <summary>The clock verdicts are stamped with.</summary>
    private readonly TimeProvider _time;

    /// <summary>Where verdicts and failures are logged, without personal data or credentials.</summary>
    private readonly ILogger<OrderScreener> _logger;

    /// <summary>Initializes a new instance of the <see cref="OrderScreener"/> class.</summary>
    /// <param name="client">The minFraud port.</param>
    /// <param name="time">The clock verdicts are stamped with.</param>
    /// <param name="logger">Where verdicts and failures are logged.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public OrderScreener(IMinFraudClient client, TimeProvider time, ILogger<OrderScreener> logger)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);
        _client = client;
        _time = time;
        _logger = logger;
    }

    /// <summary>Screens an order unless it already has a verdict.</summary>
    /// <param name="settings">The checked settings.</param>
    /// <param name="order">The order data.</param>
    /// <param name="store">The plugin store of the order's client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The stored verdict, a new one, or a review with <see cref="VerdictReason.InProgress"/> (not stored) while another
    /// process screens the same order.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public async Task<ScreeningResult> ScreenAsync(
        MinFraudSettings settings,
        ScreeningOrder order,
        IPluginStore store,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(store);

        if (await ScreeningRecords.ReadAsync(store, order.InvoiceId, ct) is { } existing)
        {
            return existing;
        }

        if (!await ScreeningRecords.TryClaimAsync(store, order.InvoiceId, ct))
        {
            return new ScreeningResult(
                order.InvoiceId, Verdict.Review, VerdictReason.InProgress, null, null, _time.GetUtcNow());
        }

        // Another process may have stored a verdict between the read and the claim.
        if (await ScreeningRecords.ReadAsync(store, order.InvoiceId, ct) is { } raced)
        {
            await ScreeningRecords.ReleaseAsync(store, order.InvoiceId, ct);
            return raced;
        }

        ScreeningResult result;
        try
        {
            result = await LookUpAsync(settings, order, ct);
            await ScreeningRecords.WriteAsync(store, result, ct);
        }
        finally
        {
            // Released even when the lookup or the write is cancelled or throws: on a store without
            // IPluginStoreAdvanced a claim has no lifetime, so one left behind would hold the order in review for good.
            await ScreeningRecords.ReleaseAsync(store, order.InvoiceId, CancellationToken.None);
        }

        _logger.LogInformation(
            "minFraud screened invoice {InvoiceId}: {Verdict} ({Reason})", order.InvoiceId, result.Verdict, result.Reason);
        return result;
    }

    /// <summary>Calls minFraud and turns the answer or the failure into a verdict.</summary>
    /// <param name="settings">The checked settings.</param>
    /// <param name="order">The order data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verdict; a review for every failure.</returns>
    private async Task<ScreeningResult> LookUpAsync(MinFraudSettings settings, ScreeningOrder order, CancellationToken ct)
    {
        try
        {
            var answer = await _client.ScreenAsync(settings, order, ct);
            var (verdict, reason) = VerdictPolicy.Decide(answer, settings.Thresholds);
            return new ScreeningResult(order.InvoiceId, verdict, reason, answer.RiskScore, answer.Id, _time.GetUtcNow());
        }
        catch (MinFraudException ex)
        {
            _logger.LogWarning(
                "minFraud lookup for invoice {InvoiceId} failed ({Failure}); the order is held for review",
                order.InvoiceId,
                ex.Failure);
            return new ScreeningResult(
                order.InvoiceId, Verdict.Review, VerdictPolicy.ReasonFor(ex.Failure), null, null, _time.GetUtcNow());
        }
    }
}
