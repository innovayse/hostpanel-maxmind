using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Settings;

namespace Innovayse.Plugins.MinFraud.Vendor;

/// <summary>
/// Calls the minFraud v2.0 web service (https://dev.maxmind.com/minfraud/api-documentation/requests): a <c>POST</c> of a
/// JSON body to <c>/minfraud/v2.0/score</c> or <c>/minfraud/v2.0/insights</c> with HTTP basic authentication, the account
/// id as user name and the license key as password. The credential is sent only to the address the request was built
/// for, redirects are never followed, and the answer is read with a size limit and a deadline.
/// </summary>
public sealed class MinFraudClient : IMinFraudClient
{
    /// <summary>The production address of the service; it routes to the nearest data centre.</summary>
    public static readonly Uri ProductionAddress = new("https://minfraud.maxmind.com/");

    /// <summary>The path of the Score service.</summary>
    private const string ScorePath = "minfraud/v2.0/score";

    /// <summary>The path of the Insights service.</summary>
    private const string InsightsPath = "minfraud/v2.0/insights";

    /// <summary>The media type of the request body.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The authentication scheme minFraud uses.</summary>
    private const string BasicScheme = "Basic";

    /// <summary>The largest answer read; a Score or Insights answer is a few kilobytes.</summary>
    private const int MaxAnswerBytes = 256 * 1024;

    /// <summary>How long the request may take until the headers arrive.</summary>
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);

    /// <summary>How long reading the answer may take.</summary>
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Creates the HTTP client for one call: the host's named client in production.</summary>
    private readonly Func<HttpClient> _clients;

    /// <summary>The SDK's bounded send and read helpers.</summary>
    private readonly PluginHttp _http;

    /// <summary>The address of the service, with a trailing slash.</summary>
    private readonly Uri _baseAddress;

    /// <summary>Initializes a new instance of the <see cref="MinFraudClient"/> class.</summary>
    /// <param name="clients">Creates the HTTP client for one call.</param>
    /// <param name="http">The SDK's bounded send and read helpers.</param>
    /// <param name="baseAddress">The service address: <see cref="ProductionAddress"/> outside tests.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="baseAddress"/> is not absolute.</exception>
    public MinFraudClient(Func<HttpClient> clients, PluginHttp http, Uri baseAddress)
    {
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(baseAddress);
        if (!baseAddress.IsAbsoluteUri)
        {
            throw new ArgumentException("The service address must be absolute.", nameof(baseAddress));
        }

        _clients = clients;
        _http = http;
        _baseAddress = baseAddress;
    }

    /// <inheritdoc />
    public Task<MinFraudAnswer> ScreenAsync(MinFraudSettings settings, ScreeningOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(order);
        return PostAsync(settings, MinFraudRequestWriter.WriteOrder(order, settings.HashEmail), ct);
    }

    /// <inheritdoc />
    public Task<MinFraudAnswer> ScoreSignalsAsync(MinFraudSettings settings, SignalCheck check, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(check);
        return PostAsync(settings, MinFraudRequestWriter.WriteSignals(check), ct);
    }

    /// <inheritdoc />
    public Task<MinFraudAnswer> TestConnectionAsync(MinFraudSettings settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return PostAsync(settings, MinFraudRequestWriter.WriteProbe(), ct);
    }

    /// <summary>Maps an HTTP status other than 200 to a failure, following the documented error statuses.</summary>
    /// <param name="status">The status.</param>
    /// <returns>The failure.</returns>
    internal static MinFraudFailure FailureFor(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.Unauthorized => MinFraudFailure.Unauthorized,
            HttpStatusCode.PaymentRequired => MinFraudFailure.InsufficientFunds,
            HttpStatusCode.Forbidden => MinFraudFailure.PermissionRequired,
            HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge => MinFraudFailure.RequestInvalid,
            _ => MinFraudFailure.ServiceError,
        };
    }

    /// <summary>Sends one request and reads its answer.</summary>
    /// <param name="settings">The credentials and service.</param>
    /// <param name="body">The JSON body.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The checked answer.</returns>
    /// <exception cref="MinFraudException">The call failed or the answer is not usable.</exception>
    private async Task<MinFraudAnswer> PostAsync(MinFraudSettings settings, byte[] body, CancellationToken ct)
    {
        var address = new Uri(_baseAddress, settings.Service == MinFraudService.Insights ? InsightsPath : ScorePath);
        using var request = new HttpRequestMessage(HttpMethod.Post, address);
        request.Content = new ByteArrayContent(body);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(JsonMediaType) { CharSet = Encoding.UTF8.WebName };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = BasicAuthorization(settings);

        try
        {
            using var response = await _http.SendAsync(_clients(), request, SendTimeout, ct);
            PluginHttp.EnsureFinalHost(response, address);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw new MinFraudException(FailureFor(response.StatusCode));
            }

            var answer = await _http.ReadBoundedAsync(response, MaxAnswerBytes, ReadTimeout, ct);
            return MinFraudAnswerReader.Read(answer);
        }
        catch (PluginHttpException ex)
        {
            throw new MinFraudException(ex.Fault switch
            {
                PluginHttpFault.TimedOut => MinFraudFailure.TimedOut,
                PluginHttpFault.Transport => MinFraudFailure.Unreachable,
                _ => MinFraudFailure.InvalidAnswer,
            });
        }
    }

    /// <summary>Builds the basic authentication header from the account id and the license key.</summary>
    /// <param name="settings">The credentials.</param>
    /// <returns>The header value.</returns>
    private static AuthenticationHeaderValue BasicAuthorization(MinFraudSettings settings)
    {
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.AccountId}:{settings.LicenseKey}"));
        return new AuthenticationHeaderValue(BasicScheme, token);
    }
}
