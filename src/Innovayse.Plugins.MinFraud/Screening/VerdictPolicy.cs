using Innovayse.Plugins.MinFraud.Settings;
using Innovayse.Plugins.MinFraud.Vendor;

namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>
/// Turns a minFraud answer or failure into a verdict. The score is compared with the operator's thresholds, and a custom
/// rule on the MaxMind account can only make the verdict stricter, never looser. Every failure is a review: the check
/// fails closed and never approves an order it could not screen.
/// </summary>
public static class VerdictPolicy
{
    /// <summary>Decides the verdict of a valid answer.</summary>
    /// <param name="answer">The checked answer.</param>
    /// <param name="thresholds">The operator's thresholds.</param>
    /// <returns>The verdict and why.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static (Verdict Verdict, VerdictReason Reason) Decide(MinFraudAnswer answer, RiskThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(thresholds);

        var byScore = answer.RiskScore >= thresholds.Reject
            ? Verdict.Reject
            : answer.RiskScore >= thresholds.Review ? Verdict.Review : Verdict.Approve;

        Verdict? byRule = answer.Disposition switch
        {
            VendorDisposition.Reject => Verdict.Reject,
            VendorDisposition.ManualReview => Verdict.Review,
            _ => null,
        };

        return byRule is { } rule && rule > byScore
            ? (rule, VerdictReason.VendorRule)
            : (byScore, VerdictReason.RiskScore);
    }

    /// <summary>Gives the reason recorded for a failed call; the verdict of every failure is <see cref="Verdict.Review"/>.</summary>
    /// <param name="failure">Why the call failed.</param>
    /// <returns>The reason.</returns>
    public static VerdictReason ReasonFor(MinFraudFailure failure)
    {
        return failure switch
        {
            MinFraudFailure.Unreachable or MinFraudFailure.TimedOut => VerdictReason.VendorUnreachable,
            MinFraudFailure.Unauthorized or MinFraudFailure.InsufficientFunds or MinFraudFailure.PermissionRequired
                => VerdictReason.VendorRefused,
            MinFraudFailure.RequestInvalid => VerdictReason.RequestInvalid,
            MinFraudFailure.InvalidAnswer => VerdictReason.InvalidAnswer,
            _ => VerdictReason.VendorError,
        };
    }
}
