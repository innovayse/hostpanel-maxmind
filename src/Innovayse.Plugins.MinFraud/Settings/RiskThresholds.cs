namespace Innovayse.Plugins.MinFraud.Settings;

/// <summary>
/// The risk scores, set by the operator, from which an order is held for review or rejected. Both are on the 0 to 100
/// scale minFraud scores on, and <see cref="Review"/> is never above <see cref="Reject"/>.
/// </summary>
public sealed record RiskThresholds
{
    /// <summary>The lowest score a threshold may have.</summary>
    public const decimal Minimum = 0m;

    /// <summary>The highest score a threshold may have.</summary>
    public const decimal Maximum = 100m;

    /// <summary>Initializes a new instance of the <see cref="RiskThresholds"/> class.</summary>
    /// <param name="review">The score from which an order is held for review.</param>
    /// <param name="reject">The score from which an order is rejected.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A threshold is outside 0 to 100, or <paramref name="review"/> is above <paramref name="reject"/>.
    /// </exception>
    public RiskThresholds(decimal review, decimal reject)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(review, Minimum);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(review, Maximum);
        ArgumentOutOfRangeException.ThrowIfLessThan(reject, Minimum);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(reject, Maximum);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(review, reject);
        Review = review;
        Reject = reject;
    }

    /// <summary>Gets the score from which an order is held for review.</summary>
    public decimal Review { get; }

    /// <summary>Gets the score from which an order is rejected.</summary>
    public decimal Reject { get; }

    /// <summary>Tells whether two values make valid thresholds, without throwing.</summary>
    /// <param name="review">The review threshold.</param>
    /// <param name="reject">The reject threshold.</param>
    /// <returns><see langword="true"/> when the constructor would accept them.</returns>
    public static bool AreValid(decimal review, decimal reject)
    {
        return review >= Minimum && review <= Maximum && reject >= Minimum && reject <= Maximum && review <= reject;
    }
}
