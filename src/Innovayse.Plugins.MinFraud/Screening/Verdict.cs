namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>What happens to a screened order.</summary>
public enum Verdict
{
    /// <summary>The order may be activated.</summary>
    Approve = 1,

    /// <summary>The order is held until an administrator decides. Every failure lands here: the check fails closed.</summary>
    Review = 2,

    /// <summary>The order is refused.</summary>
    Reject = 3,
}
