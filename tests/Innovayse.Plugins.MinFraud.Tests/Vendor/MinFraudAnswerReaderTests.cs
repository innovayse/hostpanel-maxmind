using System.Text;
using Innovayse.Plugins.MinFraud.Tests.Support;
using Innovayse.Plugins.MinFraud.Vendor;

namespace Innovayse.Plugins.MinFraud.Tests.Vendor;

/// <summary>Tests <see cref="MinFraudAnswerReader"/>.</summary>
public sealed class MinFraudAnswerReaderTests
{
    /// <summary>Every documented disposition action is read; an unknown one fails closed as manual review.</summary>
    /// <param name="action">The action.</param>
    /// <param name="expected">The disposition.</param>
    [Theory]
    [InlineData("accept", VendorDisposition.Accept)]
    [InlineData("reject", VendorDisposition.Reject)]
    [InlineData("manual_review", VendorDisposition.ManualReview)]
    [InlineData("test", VendorDisposition.Test)]
    [InlineData("something_new", VendorDisposition.ManualReview)]
    public void Read_Disposition_IsMapped(string action, VendorDisposition expected)
    {
        var answer = MinFraudAnswerReader.Read(Bytes(VendorBodies.DispositionOf(action)));

        answer.Disposition.Should().Be(expected);
    }

    /// <summary>An answer without a disposition has none.</summary>
    [Fact]
    public void Read_NoDisposition_IsNone()
    {
        MinFraudAnswerReader.Read(Bytes(VendorBodies.ScoreOf(12.5m))).Disposition.Should().Be(VendorDisposition.None);
    }

    /// <summary>Answers that break the documented shape or range are refused.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"risk_score\": 10}")]
    [InlineData("{\"id\": \"not-a-uuid\", \"risk_score\": 10}")]
    [InlineData("{\"id\": \"5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae\"}")]
    [InlineData("{\"id\": \"5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae\", \"risk_score\": \"10\"}")]
    [InlineData("{\"id\": \"5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae\", \"risk_score\": 0}")]
    [InlineData("{\"id\": \"5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae\", \"risk_score\": 99.5}")]
    [InlineData(VendorBodies.Malformed)]
    public void Read_InvalidAnswer_Throws(string body)
    {
        var act = () => MinFraudAnswerReader.Read(Bytes(body));

        act.Should().Throw<MinFraudException>().Which.Failure.Should().Be(MinFraudFailure.InvalidAnswer);
    }

    /// <summary>Encodes a body.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The UTF-8 bytes.</returns>
    private static byte[] Bytes(string text)
    {
        return Encoding.UTF8.GetBytes(text);
    }
}
