using System.Text.Json;
using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Tests.Support;
using Innovayse.Plugins.MinFraud.Vendor;

namespace Innovayse.Plugins.MinFraud.Tests.Vendor;

/// <summary>Tests <see cref="MinFraudRequestWriter"/>.</summary>
public sealed class MinFraudRequestWriterTests
{
    /// <summary>The hash is the MD5 of the trimmed, lower-cased address.</summary>
    [Fact]
    public void HashEmail_IsMd5OfNormalisedAddress()
    {
        // MD5("test@maxmind.com")
        MinFraudRequestWriter.HashEmail(" Test@MaxMind.com ").Should().Be("977577b140bfb7c516e4746204fbdb01");
    }

    /// <summary>With hashing off the plain address is sent and no domain.</summary>
    [Fact]
    public void WriteOrder_HashOff_SendsPlainAddress()
    {
        using var body = Parse(MinFraudRequestWriter.WriteOrder(TestData.Order(), hashEmail: false));

        var email = body.RootElement.GetProperty("email");
        email.GetProperty("address").GetString().Should().Be("Ada@Example.com");
        email.TryGetProperty("domain", out _).Should().BeFalse();
    }

    /// <summary>Invalid values are left out instead of sent.</summary>
    [Fact]
    public void WriteOrder_InvalidValues_AreLeftOut()
    {
        var billing = new BillingAddress(
            new string('a', 256), "Line\nBreak", null, null, null, null, "toolong", null, "GBR", null);
        var order = new ScreeningOrder(7, "not-an-email", "1", billing, -5m, "euro");

        using var body = Parse(MinFraudRequestWriter.WriteOrder(order, hashEmail: true));
        var root = body.RootElement;

        root.TryGetProperty("email", out _).Should().BeFalse();
        root.TryGetProperty("device", out _).Should().BeFalse();
        root.GetProperty("billing").EnumerateObject().Should().BeEmpty();
        root.GetProperty("order").EnumerateObject().Should().BeEmpty();
    }

    /// <summary>An order without an invoice id is refused.</summary>
    [Fact]
    public void WriteOrder_InvoiceIdBelowOne_Throws()
    {
        var act = () => MinFraudRequestWriter.WriteOrder(TestData.Order(invoiceId: 0), hashEmail: true);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>Parses a body.</summary>
    /// <param name="body">The bytes.</param>
    /// <returns>The document.</returns>
    private static JsonDocument Parse(byte[] body)
    {
        return JsonDocument.Parse(body);
    }
}
