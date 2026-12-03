using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Fraud;
using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Tests.Support;
using Innovayse.Plugins.MinFraud.Vendor;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Plugins.MinFraud.Tests.Endpoints;

/// <summary>Tests the pre-creation score of <see cref="MinFraudPlugin"/> (<see cref="IFraudScoringPlugin"/>).</summary>
public sealed class FraudScoringTests
{
    /// <summary>The documented response id.</summary>
    private const string AnswerId = "5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae";

    /// <summary>A registration from a known address.</summary>
    private static readonly FraudScoringContext Registration = new(
        FraudScoringEvent.Registration, "203.0.113.9", "ada@example.com", "example.com", "AM", null, null, null, null);

    /// <summary>Only the IP address, the e-mail domain and the billing country are sent, and the event is an account creation.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScoreAsync_SendsMinimalSignals()
    {
        var client = new ScriptedMinFraudClient(new MinFraudAnswer(AnswerId, 12.3m, VendorDisposition.None));

        await Plugin(Valid(), client).ScoreAsync(Registration, CancellationToken.None);

        client.LastSignals.Should().Be(new SignalCheck(true, "203.0.113.9", "example.com", "AM"));
    }

    /// <summary>The written body holds the documented fields and no e-mail address, hashed or plain.</summary>
    [Fact]
    public void WriteSignals_HoldsOnlyTheMinimalFields()
    {
        using var body = JsonDocument.Parse(
            MinFraudRequestWriter.WriteSignals(new SignalCheck(false, "203.0.113.9", "Example.COM", "AM")));
        var root = body.RootElement;

        root.GetProperty("event").GetProperty("type").GetString().Should().Be("purchase");
        root.GetProperty("device").GetProperty("ip_address").GetString().Should().Be("203.0.113.9");
        root.GetProperty("email").GetProperty("domain").GetString().Should().Be("example.com");
        root.GetProperty("email").TryGetProperty("address", out _).Should().BeFalse();
        root.GetProperty("billing").GetProperty("country").GetString().Should().Be("AM");
        root.GetProperty("billing").EnumerateObject().Should().ContainSingle();
        root.TryGetProperty("order", out _).Should().BeFalse();
    }

    /// <summary>A malformed domain or country is left out.</summary>
    [Fact]
    public void WriteSignals_InvalidValues_AreLeftOut()
    {
        using var body = JsonDocument.Parse(
            MinFraudRequestWriter.WriteSignals(new SignalCheck(true, "203.0.113.9", "ada@example.com", "ARM")));

        body.RootElement.TryGetProperty("email", out _).Should().BeFalse();
        body.RootElement.TryGetProperty("billing", out _).Should().BeFalse();
        body.RootElement.GetProperty("event").GetProperty("type").GetString().Should().Be("account_creation");
    }

    /// <summary>The score is rounded up, a reject rule is high risk, an anonymizer is an anonymous IP, and the country is kept.</summary>
    [Fact]
    public void ToScore_MapsTheAnswer()
    {
        var answer = new MinFraudAnswer(AnswerId, 42.01m, VendorDisposition.Reject) { IpCountry = "US", IsAnonymousIp = true };

        var score = MinFraudPlugin.ToScore(answer);

        score.Score.Should().Be(43);
        score.Reasons.Should().Equal(FraudScoreReason.HighRisk, FraudScoreReason.AnonymousIp);
        score.IpCountry.Should().Be("US");
    }

    /// <summary>A failure of the service is no answer, so the host decides alone.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScoreAsync_ServiceFailure_IsNull()
    {
        var score = await Plugin(Valid(), new ScriptedMinFraudClient(MinFraudFailure.TimedOut))
            .ScoreAsync(Registration, CancellationToken.None);

        score.Should().BeNull();
    }

    /// <summary>The host stopping to wait is no answer, never an exception (fail-open by contract).</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScoreAsync_CancelledByHost_IsNull()
    {
        var client = new ScriptedMinFraudClient(new MinFraudAnswer(AnswerId, 1m, VendorDisposition.None)) { CancelNextLookup = true };
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var score = await Plugin(Valid(), client).ScoreAsync(Registration, cts.Token);

        score.Should().BeNull();
    }

    /// <summary>Unusable settings ask nothing and answer nothing.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScoreAsync_InvalidSettings_IsNullWithoutLookup()
    {
        var client = new ScriptedMinFraudClient(new MinFraudAnswer(AnswerId, 1m, VendorDisposition.None));

        var score = await Plugin(new ConfigurationBuilder().Build(), client).ScoreAsync(Registration, CancellationToken.None);

        score.Should().BeNull();
        client.Lookups.Should().Be(0);
    }

    /// <summary>An Insights answer gives the IP country and the anonymizer flag; a deprecated traits flag counts too.</summary>
    /// <param name="ipAddress">The <c>ip_address</c> member of the answer.</param>
    [Theory]
    [InlineData("""{ "risk": 0.01, "country": { "iso_code": "de" }, "anonymizer": { "is_anonymous_vpn": true } }""")]
    [InlineData("""{ "risk": 0.01, "country": { "iso_code": "de" }, "traits": { "is_tor_exit_node": true } }""")]
    public void Reader_InsightsSignals_AreRead(string ipAddress)
    {
        var body = $$"""{ "id": "{{AnswerId}}", "risk_score": 5.5, "ip_address": {{ipAddress}} }""";

        var answer = MinFraudAnswerReader.Read(Encoding.UTF8.GetBytes(body));

        answer.IpCountry.Should().Be("DE");
        answer.IsAnonymousIp.Should().BeTrue();
    }

    /// <summary>A Score answer has neither, so nothing is guessed.</summary>
    [Fact]
    public void Reader_ScoreAnswer_HasNoIpSignals()
    {
        var answer = MinFraudAnswerReader.Read(Encoding.UTF8.GetBytes(VendorBodies.ScoreOf(12.5m)));

        answer.IpCountry.Should().BeNull();
        answer.IsAnonymousIp.Should().BeFalse();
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
            configuration, client, TimeProvider.System, NullLogger<OrderScreener>.Instance, NullLogger<MinFraudPlugin>.Instance);
    }
}
