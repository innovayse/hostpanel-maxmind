using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.MinFraud.Endpoints;
using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Tests.Support;
using Innovayse.Plugins.MinFraud.Vendor;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Plugins.MinFraud.Tests.Endpoints;

/// <summary>Tests the routes of <see cref="MinFraudPlugin"/>.</summary>
public sealed class MinFraudPluginTests
{
    /// <summary>The invoice of the client in these tests.</summary>
    private static readonly PluginClientInvoice Invoice = new(
        42, PluginInvoiceStatus.Unpaid, 19.99m, "EUR", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, null);

    /// <summary>A client area call is refused.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task HandleAsync_ClientArea_IsForbidden()
    {
        var reply = await Plugin(Valid(), Approving()).HandleAsync(
            Call(PluginRouteMethod.Get, "/screenings", area: PluginArea.Client), CancellationToken.None);

        reply.Status.Should().Be(403);
    }

    /// <summary>An invoice that is not the client's is not found and not screened.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Screen_OtherInvoice_IsNotFound()
    {
        var client = Approving();
        var reply = await Plugin(Valid(), client).HandleAsync(Screen("99"), CancellationToken.None);

        reply.Status.Should().Be(404);
        client.Lookups.Should().Be(0);
    }

    /// <summary>A malformed invoice id is refused.</summary>
    /// <param name="raw">The route value.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("4 2")]
    [InlineData("abc")]
    public async Task Screen_InvalidInvoiceId_IsBadRequest(string raw)
    {
        var reply = await Plugin(Valid(), Approving()).HandleAsync(Screen(raw), CancellationToken.None);

        reply.Status.Should().Be(400);
    }

    /// <summary>Unusable settings screen nothing and store nothing, so the order is never approved by them.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Screen_SettingsInvalid_IsConflictAndStoresNothing()
    {
        var client = Approving();
        var store = new InMemoryPluginStore();

        var reply = await Plugin(new ConfigurationBuilder().Build(), client).HandleAsync(Screen("42", store), CancellationToken.None);

        reply.Status.Should().Be(409);
        client.Lookups.Should().Be(0);
        (await ScreeningRecords.ReadAsync(store, 42, CancellationToken.None)).Should().BeNull();
    }

    /// <summary>A screened invoice is answered and then listed for the admin panel.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Screen_ThenList_ShowsVerdictAndScore()
    {
        var store = new InMemoryPluginStore();
        var plugin = Plugin(Valid(), Approving());

        var screened = await plugin.HandleAsync(Screen("42", store), CancellationToken.None);
        var listed = await plugin.HandleAsync(Call(PluginRouteMethod.Get, "/screenings", store: store), CancellationToken.None);

        screened.Body.Should().BeOfType<ScreeningRow>().Which.Verdict.Should().Be("approve");
        var row = listed.Body.Should().BeAssignableTo<IEnumerable<ScreeningRow>>().Subject.Should().ContainSingle().Subject;
        row.InvoiceId.Should().Be(42);
        row.RiskScore.Should().Be(1m);
        row.Reason.Should().Be("risk_score");
    }

    /// <summary>A failed connection test answers the failure word and never the credentials.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task TestConnection_Unauthorized_ReportsWithoutSecrets()
    {
        var reply = await Plugin(Valid(), new ScriptedMinFraudClient(MinFraudFailure.Unauthorized))
            .HandleAsync(Call(PluginRouteMethod.Post, "/connection/test"), CancellationToken.None);

        var body = reply.Body.Should().BeOfType<ConnectionTestReply>().Subject;
        body.Ok.Should().BeFalse();
        body.Outcome.Should().Be("unauthorized");
        body.ToString().Should().NotContain(TestData.LicenseKey);
    }

    /// <summary>Builds a client that approves with score 1.</summary>
    /// <returns>The client.</returns>
    private static ScriptedMinFraudClient Approving()
    {
        return new ScriptedMinFraudClient(new MinFraudAnswer("5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae", 1m, VendorDisposition.None));
    }

    /// <summary>Builds a configuration with valid credentials.</summary>
    /// <returns>The configuration.</returns>
    private static IConfiguration Valid()
    {
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["integration:maxmind-minfraud:accountId"] = TestData.AccountId,
            ["integration:maxmind-minfraud:licenseKey"] = TestData.LicenseKey,
        }).Build();
    }

    /// <summary>Builds the plugin.</summary>
    /// <param name="configuration">The settings.</param>
    /// <param name="client">The minFraud port.</param>
    /// <returns>The plugin.</returns>
    private static MinFraudPlugin Plugin(IConfiguration configuration, IMinFraudClient client)
    {
        return new MinFraudPlugin(
            configuration,
            client,
            TimeProvider.System,
            NullLogger<OrderScreener>.Instance,
            NullLogger<MinFraudPlugin>.Instance);
    }

    /// <summary>Builds the screen call of an invoice.</summary>
    /// <param name="invoiceId">The route value.</param>
    /// <param name="store">The store; a new one when <see langword="null"/>.</param>
    /// <returns>The call.</returns>
    private static PluginCall Screen(string invoiceId, IPluginStore? store = null)
    {
        return Call(
            PluginRouteMethod.Post,
            "/invoices/{invoiceId}/screen",
            new Dictionary<string, string> { ["invoiceId"] = invoiceId },
            store);
    }

    /// <summary>Builds an admin call for the client of <see cref="Invoice"/>.</summary>
    /// <param name="method">The method.</param>
    /// <param name="route">The route template.</param>
    /// <param name="routeValues">The route values.</param>
    /// <param name="store">The store; a new one when <see langword="null"/>.</param>
    /// <param name="area">The area.</param>
    /// <returns>The call.</returns>
    private static PluginCall Call(
        PluginRouteMethod method,
        string route,
        IReadOnlyDictionary<string, string>? routeValues = null,
        IPluginStore? store = null,
        PluginArea area = PluginArea.Admin)
    {
        return new PluginCall
        {
            Area = area,
            Method = method,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "admin-ref", ClientRef = "client-ref" },
            Host = new StubHostApi(new PluginClientProfile("Ada", "ada@example.com", "EUR", "en"), [Invoice]),
            Store = store ?? new InMemoryPluginStore(),
            RouteValues = routeValues ?? new Dictionary<string, string>(),
            Context = new Dictionary<string, string> { ["clientId"] = "7" },
        };
    }
}
