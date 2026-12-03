using System.Net;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Tests.Support;
using Innovayse.Plugins.MinFraud.Vendor;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Plugins.MinFraud.Tests.Screening;

/// <summary>
/// Tests <see cref="OrderScreener"/> end to end against a loopback <see cref="StubHttpServer"/> replaying documented
/// bodies: the verdicts, failing closed, and screening once.
/// </summary>
public sealed class OrderScreenerTests
{
    /// <summary>Scores below, between and above the thresholds give approve, review and reject.</summary>
    /// <param name="score">The risk score.</param>
    /// <param name="expected">The verdict.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData("0.01", Verdict.Approve)]
    [InlineData("30", Verdict.Review)]
    [InlineData("74.99", Verdict.Review)]
    [InlineData("75", Verdict.Reject)]
    [InlineData("99", Verdict.Reject)]
    public async Task ScreenAsync_Score_MapsToVerdict(string score, Verdict expected)
    {
        await using var server = await StubHttpServer.StartAsync();
        server.EnqueueOk(VendorBodies.ScoreOf(decimal.Parse(score, System.Globalization.CultureInfo.InvariantCulture)));
        var store = new InMemoryPluginStore();

        var result = await Screener(ClientFactory.For(server)).ScreenAsync(
            TestData.Settings(), TestData.Order(), store, CancellationToken.None);

        result.Verdict.Should().Be(expected);
        result.Reason.Should().Be(VerdictReason.RiskScore);
        result.VendorResponseId.Should().Be("5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae");
        (await ScreeningRecords.ReadAsync(store, 42, CancellationToken.None)).Should().BeEquivalentTo(result);
    }

    /// <summary>A vendor timeout holds the order for review and stores that, so a retry does not look up again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_VendorTimeout_HoldsOrderAndDoesNotRetryLookup()
    {
        await using var server = await StubHttpServer.StartAsync();
        server.Enqueue(new StubReply(HttpStatusCode.OK, VendorBodies.ScoreOf(0.01m), Delay: TimeSpan.FromMinutes(5)));
        var clock = new FakeTimeProvider();
        var store = new InMemoryPluginStore();
        var screener = Screener(ClientFactory.For(server, clock), clock);

        var pending = screener.ScreenAsync(TestData.Settings(), TestData.Order(), store, CancellationToken.None);
        await server.FirstRequestReceived.WaitAsync(TimeSpan.FromSeconds(30));
        clock.Advance(TimeSpan.FromSeconds(11));
        var result = await pending;

        result.Verdict.Should().Be(Verdict.Review);
        result.Reason.Should().Be(VerdictReason.VendorUnreachable);
        result.RiskScore.Should().BeNull();

        var again = await screener.ScreenAsync(TestData.Settings(), TestData.Order(), store, CancellationToken.None);
        again.Should().BeEquivalentTo(result);
        server.Requests.Should().HaveCount(1);
    }

    /// <summary>A malformed answer holds the order for review; it is never approved.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_MalformedAnswer_HoldsOrder()
    {
        await using var server = await StubHttpServer.StartAsync();
        server.EnqueueOk(VendorBodies.Malformed);

        var result = await Screener(ClientFactory.For(server)).ScreenAsync(
            TestData.Settings(), TestData.Order(), new InMemoryPluginStore(), CancellationToken.None);

        result.Verdict.Should().Be(Verdict.Review);
        result.Reason.Should().Be(VerdictReason.InvalidAnswer);
    }

    /// <summary>A screened order is answered from the store: one lookup, however many retries.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_Retry_DoesNotLookUpAgain()
    {
        await using var server = await StubHttpServer.StartAsync();
        server.EnqueueOk(VendorBodies.ScoreOf(10m));
        var store = new InMemoryPluginStore();
        var screener = Screener(ClientFactory.For(server));

        var first = await screener.ScreenAsync(TestData.Settings(), TestData.Order(), store, CancellationToken.None);
        var second = await screener.ScreenAsync(TestData.Settings(), TestData.Order(), store, CancellationToken.None);

        second.Should().BeEquivalentTo(first);
        server.Requests.Should().HaveCount(1);
    }

    /// <summary>While another process holds the claim, the order is answered as in progress, not looked up.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_Claimed_IsInProgressWithoutLookup()
    {
        var store = new InMemoryPluginStore();
        (await ScreeningRecords.TryClaimAsync(store, 42, CancellationToken.None)).Should().BeTrue();
        var client = new ScriptedMinFraudClient(new MinFraudAnswer("5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae", 1m, VendorDisposition.None));

        var result = await Screener(client).ScreenAsync(TestData.Settings(), TestData.Order(), store, CancellationToken.None);

        result.Verdict.Should().Be(Verdict.Review);
        result.Reason.Should().Be(VerdictReason.InProgress);
        client.Lookups.Should().Be(0);
        (await ScreeningRecords.ReadAsync(store, 42, CancellationToken.None)).Should().BeNull();
    }

    /// <summary>
    /// A lookup that is cancelled releases its claim, so the order is screened on the next attempt instead of staying
    /// "in progress" for good on a store whose claims never expire.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_CancelledLookup_ReleasesClaim()
    {
        var store = new InMemoryPluginStore();
        var client = new ScriptedMinFraudClient(new MinFraudAnswer("5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae", 1m, VendorDisposition.None))
        {
            CancelNextLookup = true,
        };
        var screener = Screener(client);

        var cancelled = () => screener.ScreenAsync(TestData.Settings(), TestData.Order(), store, CancellationToken.None);
        await cancelled.Should().ThrowAsync<OperationCanceledException>();

        var retried = await screener.ScreenAsync(TestData.Settings(), TestData.Order(), store, CancellationToken.None);

        retried.Reason.Should().NotBe(VerdictReason.InProgress);
        client.Lookups.Should().Be(2);
    }

    /// <summary>A stored record that cannot be read is a review and is not looked up again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_UnreadableRecord_IsReviewWithoutLookup()
    {
        var store = new InMemoryPluginStore();
        await store.SetAsync("minfraud.verdict.42", "{not json", CancellationToken.None);
        var client = new ScriptedMinFraudClient(MinFraudFailure.ServiceError);

        var result = await Screener(client).ScreenAsync(TestData.Settings(), TestData.Order(), store, CancellationToken.None);

        result.Verdict.Should().Be(Verdict.Review);
        result.Reason.Should().Be(VerdictReason.StoredRecordUnreadable);
        client.Lookups.Should().Be(0);
    }

    /// <summary>Builds a screener.</summary>
    /// <param name="client">The minFraud port.</param>
    /// <param name="time">The clock; the system clock when <see langword="null"/>.</param>
    /// <returns>The screener.</returns>
    private static OrderScreener Screener(IMinFraudClient client, TimeProvider? time = null)
    {
        return new OrderScreener(client, time ?? TimeProvider.System, NullLogger<OrderScreener>.Instance);
    }
}
