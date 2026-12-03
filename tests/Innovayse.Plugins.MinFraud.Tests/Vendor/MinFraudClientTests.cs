using System.Net;
using System.Text;
using System.Text.Json;
using Innovayse.Plugins.MinFraud.Settings;
using Innovayse.Plugins.MinFraud.Tests.Support;
using Innovayse.Plugins.MinFraud.Vendor;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Plugins.MinFraud.Tests.Vendor;

/// <summary>Tests <see cref="MinFraudClient"/> against a real loopback server.</summary>
public sealed class MinFraudClientTests
{
    /// <summary>The documented answer is read, and the request has the documented path, auth and body.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_DocumentedAnswer_IsReadAndRequestIsWellFormed()
    {
        await using var server = await StubHttpServer.StartAsync();
        server.EnqueueOk(VendorBodies.DocumentedScore);

        var answer = await ClientFactory.For(server).ScreenAsync(TestData.Settings(), TestData.Order(), CancellationToken.None);

        answer.Id.Should().Be("5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae");
        answer.RiskScore.Should().Be(0.01m);
        answer.Disposition.Should().Be(VendorDisposition.Accept);

        var call = server.Requests.Should().ContainSingle().Subject;
        call.Method.Should().Be("POST");
        call.Path.Should().Be("/minfraud/v2.0/score");
        var expected = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{TestData.AccountId}:{TestData.LicenseKey}"));
        call.Authorization.Should().Be($"Basic {expected}");
        call.ContentType.Should().StartWith("application/json");

        using var body = JsonDocument.Parse(call.Body);
        var root = body.RootElement;
        root.GetProperty("event").GetProperty("transaction_id").GetString().Should().Be("42");
        root.GetProperty("event").GetProperty("type").GetString().Should().Be("purchase");
        root.GetProperty("device").GetProperty("ip_address").GetString().Should().Be("81.2.69.160");
        root.GetProperty("email").GetProperty("address").GetString().Should().Be(MinFraudRequestWriter.HashEmail("ada@example.com"));
        root.GetProperty("email").GetProperty("domain").GetString().Should().Be("example.com");
        root.GetProperty("billing").GetProperty("country").GetString().Should().Be("GB");
        root.GetProperty("order").GetProperty("amount").GetDecimal().Should().Be(19.99m);
        root.GetProperty("order").GetProperty("currency").GetString().Should().Be("EUR");
        call.Body.Should().NotContain("Ada@Example.com", "the address is hashed by default");
    }

    /// <summary>The Insights service posts to its own path.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_Insights_UsesInsightsPath()
    {
        await using var server = await StubHttpServer.StartAsync();
        server.EnqueueOk(VendorBodies.DocumentedScore);

        await ClientFactory.For(server).ScreenAsync(
            TestData.Settings(service: MinFraudService.Insights), TestData.Order(), CancellationToken.None);

        server.Requests.Single().Path.Should().Be("/minfraud/v2.0/insights");
    }

    /// <summary>Each documented error status maps to its failure.</summary>
    /// <param name="status">The status.</param>
    /// <param name="failure">The expected failure.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, MinFraudFailure.Unauthorized)]
    [InlineData(HttpStatusCode.PaymentRequired, MinFraudFailure.InsufficientFunds)]
    [InlineData(HttpStatusCode.Forbidden, MinFraudFailure.PermissionRequired)]
    [InlineData(HttpStatusCode.BadRequest, MinFraudFailure.RequestInvalid)]
    [InlineData(HttpStatusCode.TooManyRequests, MinFraudFailure.ServiceError)]
    [InlineData(HttpStatusCode.ServiceUnavailable, MinFraudFailure.ServiceError)]
    [InlineData(HttpStatusCode.Found, MinFraudFailure.ServiceError)]
    public async Task ScreenAsync_ErrorStatus_MapsToFailure(HttpStatusCode status, MinFraudFailure failure)
    {
        await using var server = await StubHttpServer.StartAsync();
        server.Enqueue(new StubReply(status, VendorBodies.AuthorizationInvalid, VendorBodies.ErrorMediaType));

        var act = () => ClientFactory.For(server).ScreenAsync(TestData.Settings(), TestData.Order(), CancellationToken.None);

        var thrown = await act.Should().ThrowAsync<MinFraudException>();
        thrown.Which.Failure.Should().Be(failure);
        thrown.Which.Message.Should().NotContain(TestData.LicenseKey).And.NotContain(TestData.AccountId);
        thrown.Which.InnerException.Should().BeNull();
    }

    /// <summary>A malformed 200 answer is refused as invalid.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_MalformedAnswer_IsInvalid()
    {
        await using var server = await StubHttpServer.StartAsync();
        server.EnqueueOk(VendorBodies.Malformed);

        var act = () => ClientFactory.For(server).ScreenAsync(TestData.Settings(), TestData.Order(), CancellationToken.None);

        (await act.Should().ThrowAsync<MinFraudException>()).Which.Failure.Should().Be(MinFraudFailure.InvalidAnswer);
    }

    /// <summary>A vendor that does not answer before the deadline is a timeout, without waiting in real time.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_VendorTimeout_IsTimedOut()
    {
        await using var server = await StubHttpServer.StartAsync();
        server.Enqueue(new StubReply(HttpStatusCode.OK, VendorBodies.DocumentedScore, Delay: TimeSpan.FromMinutes(5)));
        var clock = new FakeTimeProvider();

        var pending = ClientFactory.For(server, clock).ScreenAsync(TestData.Settings(), TestData.Order(), CancellationToken.None);
        await server.FirstRequestReceived.WaitAsync(TimeSpan.FromSeconds(30));
        clock.Advance(TimeSpan.FromSeconds(11));

        var act = () => pending;
        (await act.Should().ThrowAsync<MinFraudException>()).Which.Failure.Should().Be(MinFraudFailure.TimedOut);
    }

    /// <summary>A refused connection is unreachable.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ScreenAsync_NothingListening_IsUnreachable()
    {
        var server = await StubHttpServer.StartAsync();
        var client = ClientFactory.For(server);
        await server.DisposeAsync();

        var act = () => client.ScreenAsync(TestData.Settings(), TestData.Order(), CancellationToken.None);

        (await act.Should().ThrowAsync<MinFraudException>()).Which.Failure.Should().Be(MinFraudFailure.Unreachable);
    }

    /// <summary>The connection test sends no personal data.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task TestConnectionAsync_SendsOnlyDocumentationAddress()
    {
        await using var server = await StubHttpServer.StartAsync();
        server.EnqueueOk(VendorBodies.DocumentedScore);

        await ClientFactory.For(server).TestConnectionAsync(TestData.Settings(), CancellationToken.None);

        server.Requests.Single().Body.Should().Be("{\"device\":{\"ip_address\":\"192.0.2.1\"}}");
    }
}
