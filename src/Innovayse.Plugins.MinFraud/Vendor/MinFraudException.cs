namespace Innovayse.Plugins.MinFraud.Vendor;

/// <summary>
/// A minFraud call failed. The message is fixed per <see cref="MinFraudFailure"/> and holds no address, credential,
/// request value or vendor text, and there is no inner exception, whose message could hold them.
/// </summary>
public sealed class MinFraudException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="MinFraudException"/> class.</summary>
    /// <param name="failure">Why the call failed.</param>
    public MinFraudException(MinFraudFailure failure)
        : base($"The minFraud call failed: {failure}.")
    {
        Failure = failure;
    }

    /// <summary>Gets why the call failed.</summary>
    public MinFraudFailure Failure { get; }
}
