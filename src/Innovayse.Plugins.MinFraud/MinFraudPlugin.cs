using System.Globalization;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fraud;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Plugins.MinFraud.Endpoints;
using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Settings;
using Innovayse.Plugins.MinFraud.Vendor;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Plugins.MinFraud;

/// <summary>
/// The MaxMind minFraud plugin (an app plugin). It scores registrations and orders for the host's fraud check before they
/// are created (<see cref="IFraudScoringPlugin"/>), and answers the admin routes the manifest declares: the verdicts of a
/// client's invoices for the admin client panel, screening one invoice, and a connection test with the saved credentials.
/// The host checks the caller before any of them runs; the plugin also refuses every area but the admin one.
/// </summary>
public sealed class MinFraudPlugin : IPluginEndpoints, IPluginStatus, IFraudScoringPlugin
{
    /// <summary>The plugin id from <c>plugin.json</c>: the settings prefix and the name of the host's HTTP client.</summary>
    public const string PluginId = "maxmind-minfraud";

    /// <summary>The route listing the verdicts of the call's client.</summary>
    internal const string ScreeningsRoute = "/screenings";

    /// <summary>The route screening one invoice of the call's client.</summary>
    internal const string ScreenRoute = "/invoices/{invoiceId}/screen";

    /// <summary>The route testing the connection.</summary>
    internal const string ConnectionTestRoute = "/connection/test";

    /// <summary>The route parameter holding the invoice id.</summary>
    private const string InvoiceIdParameter = "invoiceId";

    /// <summary>HTTP 400.</summary>
    private const int BadRequest = 400;

    /// <summary>HTTP 403.</summary>
    private const int Forbidden = 403;

    /// <summary>HTTP 404.</summary>
    private const int NotFound = 404;

    /// <summary>HTTP 409.</summary>
    private const int Conflict = 409;

    /// <summary>The saved settings of this plugin.</summary>
    private readonly IConfiguration _configuration;

    /// <summary>The minFraud port.</summary>
    private readonly IMinFraudClient _client;

    /// <summary>Screens an order once and keeps the verdict.</summary>
    private readonly OrderScreener _screener;

    /// <summary>Where refusals are logged, without personal data or credentials.</summary>
    private readonly ILogger<MinFraudPlugin> _logger;

    /// <summary>Initializes a new instance of the <see cref="MinFraudPlugin"/> class; the host calls this one.</summary>
    /// <param name="configuration">This plugin's saved settings.</param>
    /// <param name="httpClients">The host's client factory; the client named after the plugin id is used.</param>
    /// <param name="screenerLogger">The logger of the screener.</param>
    /// <param name="logger">The logger of the plugin.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public MinFraudPlugin(
        IConfiguration configuration,
        IHttpClientFactory httpClients,
        ILogger<OrderScreener> screenerLogger,
        ILogger<MinFraudPlugin> logger)
        : this(
            configuration,
            new MinFraudClient(
                () => httpClients.CreateClient(PluginId),
                new PluginHttp(TimeProvider.System),
                MinFraudClient.ProductionAddress),
            TimeProvider.System,
            screenerLogger,
            logger)
    {
        ArgumentNullException.ThrowIfNull(httpClients);
    }

    /// <summary>Initializes a new instance of the <see cref="MinFraudPlugin"/> class with its parts given.</summary>
    /// <param name="configuration">This plugin's saved settings.</param>
    /// <param name="client">The minFraud port.</param>
    /// <param name="time">The clock verdicts are stamped with.</param>
    /// <param name="screenerLogger">The logger of the screener.</param>
    /// <param name="logger">The logger of the plugin.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    internal MinFraudPlugin(
        IConfiguration configuration,
        IMinFraudClient client,
        TimeProvider time,
        ILogger<OrderScreener> screenerLogger,
        ILogger<MinFraudPlugin> logger)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(logger);
        _configuration = configuration;
        _client = client;
        _screener = new OrderScreener(client, time, screenerLogger);
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (call.Area != PluginArea.Admin)
        {
            return PluginReply.Problem(Forbidden, "admin_only");
        }

        return (call.Method, call.Route) switch
        {
            (PluginRouteMethod.Get, ScreeningsRoute) => await ListScreeningsAsync(call, ct),
            (PluginRouteMethod.Post, ScreenRoute) => await ScreenInvoiceAsync(call, ct),
            (PluginRouteMethod.Post, ConnectionTestRoute) => await TestConnectionAsync(ct),
            _ => PluginReply.Problem(NotFound, "route_unknown"),
        };
    }

    /// <inheritdoc />
    public Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        // The status never calls minFraud: every lookup is billed, and the host may ask for the status often.
        var read = MinFraudSettingsReader.Read(_configuration, PluginId);
        var report = read.Problem == SettingsProblem.None
            ? new PluginStatusReport(PluginHealth.Healthy, "Settings are complete. Use the connection test to check the credentials.")
            : new PluginStatusReport(PluginHealth.Unavailable, $"Settings are not usable: {read.Problem}. Orders are held for review.");
        return Task.FromResult(report);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Sends the IP address, the e-mail domain and the billing country only (see <see cref="SignalCheck"/>). The host decides
    /// with its own thresholds, so this answers the score and the signals, not a verdict, and stores nothing. Every failure
    /// is <see langword="null"/>: the host's own signals then decide, and nothing is guessed.
    /// </remarks>
    public async Task<FraudScore?> ScoreAsync(FraudScoringContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        var read = MinFraudSettingsReader.Read(_configuration, PluginId);
        if (read.Settings is not { } settings)
        {
            _logger.LogWarning("minFraud settings are not usable ({Problem}); no score was asked for", read.Problem);
            return null;
        }

        var check = new SignalCheck(
            context.Event == FraudScoringEvent.Registration, context.IpAddress, context.EmailDomain, context.BillingCountry);
        try
        {
            var answer = await _client.ScoreSignalsAsync(settings, check, ct);
            return ToScore(answer);
        }
        catch (MinFraudException ex)
        {
            _logger.LogWarning("minFraud score failed ({Failure}); the host decides without it", ex.Failure);
            return null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host stopped waiting; the contract answers a timeout with no score, never with an exception.
            _logger.LogWarning("minFraud score was cancelled by the host; the host decides without it");
            return null;
        }
    }

    /// <summary>Puts a minFraud answer in the host's terms.</summary>
    /// <param name="answer">The checked answer.</param>
    /// <returns>The score, rounded up to a whole number in 1 to 99; a reject or review rule of the account is high risk.</returns>
    internal static FraudScore ToScore(MinFraudAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);

        var score = (int)Math.Clamp(Math.Ceiling(answer.RiskScore), FraudScore.MinScore, FraudScore.MaxScore);
        List<FraudScoreReason> reasons = [];
        if (answer.Disposition is VendorDisposition.Reject or VendorDisposition.ManualReview)
        {
            reasons.Add(FraudScoreReason.HighRisk);
        }

        if (answer.IsAnonymousIp)
        {
            reasons.Add(FraudScoreReason.AnonymousIp);
        }

        return FraudScore.Create(score, reasons, answer.IpCountry);
    }

    /// <summary>Lists the verdicts of the invoices of the call's client, newest invoice first.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The rows; empty when the call has no client or nothing was screened.</returns>
    private static async Task<PluginReply> ListScreeningsAsync(PluginCall call, CancellationToken ct)
    {
        var invoices = await call.Host.ListInvoicesAsync(ct);
        List<ScreeningRow> rows = [];
        foreach (var invoice in invoices)
        {
            if (await ScreeningRecords.ReadAsync(call.Store, invoice.Id, ct) is { } result)
            {
                rows.Add(ScreeningRow.From(result));
            }
        }

        return PluginReply.Json(rows);
    }

    /// <summary>Screens one invoice of the call's client, once.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verdict row, or a problem.</returns>
    private async Task<PluginReply> ScreenInvoiceAsync(PluginCall call, CancellationToken ct)
    {
        if (!call.RouteValues.TryGetValue(InvoiceIdParameter, out var raw)
            || !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var invoiceId)
            || invoiceId < 1)
        {
            return PluginReply.Problem(BadRequest, "invoice_id_invalid");
        }

        // The host binds Host to the page's client, so an invoice of another client is simply not in the list.
        var invoice = (await call.Host.ListInvoicesAsync(ct)).FirstOrDefault(candidate => candidate.Id == invoiceId);
        if (invoice is null)
        {
            return PluginReply.Problem(NotFound, "invoice_not_found");
        }

        var read = MinFraudSettingsReader.Read(_configuration, PluginId);
        if (read.Settings is not { } settings)
        {
            // Nothing is screened and nothing is stored, so the order stays unapproved and is screened once fixed.
            _logger.LogWarning("minFraud settings are not usable ({Problem}); invoice {InvoiceId} was not screened", read.Problem, invoiceId);
            return PluginReply.Problem(Conflict, "settings_invalid");
        }

        var profile = await call.Host.GetProfileAsync(ct);

        // The SDK shares no IP address or billing address with a plugin yet (see README, "SDK gaps"), so they are not sent.
        var order = new ScreeningOrder(invoiceId, profile?.Email, null, null, invoice.Total, invoice.Currency);
        var result = await _screener.ScreenAsync(settings, order, call.Store, ct);
        return PluginReply.Json(ScreeningRow.From(result));
    }

    /// <summary>Tests the saved credentials with one minimal lookup.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether minFraud accepted them.</returns>
    private async Task<PluginReply> TestConnectionAsync(CancellationToken ct)
    {
        var read = MinFraudSettingsReader.Read(_configuration, PluginId);
        if (read.Settings is not { } settings)
        {
            return PluginReply.Json(new ConnectionTestReply(false, "settings_invalid"));
        }

        try
        {
            await _client.TestConnectionAsync(settings, ct);
            return PluginReply.Json(new ConnectionTestReply(true, "ok"));
        }
        catch (MinFraudException ex)
        {
            _logger.LogWarning("minFraud connection test failed ({Failure})", ex.Failure);
            return PluginReply.Json(new ConnectionTestReply(false, ToWord(ex.Failure)));
        }
    }

    /// <summary>Turns a failure into a stable snake_case word.</summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The word.</returns>
    private static string ToWord(MinFraudFailure failure)
    {
        return failure switch
        {
            MinFraudFailure.Unreachable => "unreachable",
            MinFraudFailure.TimedOut => "timed_out",
            MinFraudFailure.Unauthorized => "unauthorized",
            MinFraudFailure.InsufficientFunds => "insufficient_funds",
            MinFraudFailure.PermissionRequired => "permission_required",
            MinFraudFailure.RequestInvalid => "request_invalid",
            MinFraudFailure.InvalidAnswer => "invalid_answer",
            _ => "service_error",
        };
    }
}
