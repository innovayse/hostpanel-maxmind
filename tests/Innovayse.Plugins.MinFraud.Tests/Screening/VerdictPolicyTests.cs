using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Settings;
using Innovayse.Plugins.MinFraud.Vendor;

namespace Innovayse.Plugins.MinFraud.Tests.Screening;

/// <summary>Tests <see cref="VerdictPolicy"/>.</summary>
public sealed class VerdictPolicyTests
{
    /// <summary>The thresholds used.</summary>
    private static readonly RiskThresholds Thresholds = new(30m, 75m);

    /// <summary>A custom rule can make the verdict stricter but never looser than the score.</summary>
    /// <param name="score">The risk score.</param>
    /// <param name="disposition">The custom rule action.</param>
    /// <param name="verdict">The expected verdict.</param>
    /// <param name="reason">The expected reason.</param>
    [Theory]
    [InlineData(1, VendorDisposition.Reject, Verdict.Reject, VerdictReason.VendorRule)]
    [InlineData(1, VendorDisposition.ManualReview, Verdict.Review, VerdictReason.VendorRule)]
    [InlineData(80, VendorDisposition.Accept, Verdict.Reject, VerdictReason.RiskScore)]
    [InlineData(40, VendorDisposition.Test, Verdict.Review, VerdictReason.RiskScore)]
    [InlineData(40, VendorDisposition.ManualReview, Verdict.Review, VerdictReason.RiskScore)]
    [InlineData(1, VendorDisposition.None, Verdict.Approve, VerdictReason.RiskScore)]
    public void Decide_CombinesScoreAndRule(int score, VendorDisposition disposition, Verdict verdict, VerdictReason reason)
    {
        var answer = new MinFraudAnswer("5bc5d6c2-b2c8-40af-87f4-6d61af86b6ae", score, disposition);

        VerdictPolicy.Decide(answer, Thresholds).Should().Be((verdict, reason));
    }

    /// <summary>Every failure maps to a reason that is not a score.</summary>
    /// <param name="failure">The failure.</param>
    [Theory]
    [InlineData(MinFraudFailure.Unreachable)]
    [InlineData(MinFraudFailure.TimedOut)]
    [InlineData(MinFraudFailure.Unauthorized)]
    [InlineData(MinFraudFailure.InsufficientFunds)]
    [InlineData(MinFraudFailure.PermissionRequired)]
    [InlineData(MinFraudFailure.RequestInvalid)]
    [InlineData(MinFraudFailure.ServiceError)]
    [InlineData(MinFraudFailure.InvalidAnswer)]
    public void ReasonFor_Failure_IsNotAScoreReason(MinFraudFailure failure)
    {
        VerdictPolicy.ReasonFor(failure).Should().NotBe(VerdictReason.RiskScore).And.NotBe(VerdictReason.VendorRule);
    }
}
