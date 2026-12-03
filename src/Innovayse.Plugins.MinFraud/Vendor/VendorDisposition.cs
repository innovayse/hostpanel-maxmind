namespace Innovayse.Plugins.MinFraud.Vendor;

/// <summary>The <c>disposition.action</c> minFraud sends when the account has custom rules.</summary>
public enum VendorDisposition
{
    /// <summary>No disposition was sent: the account has no custom rules.</summary>
    None = 0,

    /// <summary><c>accept</c>.</summary>
    Accept = 1,

    /// <summary><c>reject</c>.</summary>
    Reject = 2,

    /// <summary><c>manual_review</c>, and any action this plugin does not know, which fails closed.</summary>
    ManualReview = 3,

    /// <summary><c>test</c>: a rule in test mode, which does not decide.</summary>
    Test = 4,
}
