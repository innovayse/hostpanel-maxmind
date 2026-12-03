using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Settings;
using Innovayse.Plugins.MinFraud.Vendor;

namespace Innovayse.Plugins.MinFraud.Tests.Support;

/// <summary>A minFraud port that answers a fixed answer or failure and counts its lookups.</summary>
internal sealed class ScriptedMinFraudClient : IMinFraudClient
{
    /// <summary>The answer to give, or <see langword="null"/> to fail.</summary>
    private readonly MinFraudAnswer? _answer;

    /// <summary>The failure to throw when there is no answer.</summary>
    private readonly MinFraudFailure _failure;

    /// <summary>Initializes a new instance of the <see cref="ScriptedMinFraudClient"/> class that answers.</summary>
    /// <param name="answer">The answer.</param>
    public ScriptedMinFraudClient(MinFraudAnswer answer)
    {
        _answer = answer;
    }

    /// <summary>Initializes a new instance of the <see cref="ScriptedMinFraudClient"/> class that fails.</summary>
    /// <param name="failure">The failure.</param>
    public ScriptedMinFraudClient(MinFraudFailure failure)
    {
        _failure = failure;
    }

    /// <summary>Gets the number of lookups made.</summary>
    public int Lookups { get; private set; }

    /// <summary>Gets or sets whether the next lookup is cancelled, as when the caller stops waiting.</summary>
    public bool CancelNextLookup { get; set; }

    /// <summary>Gets the signals of the last pre-creation score, or <see langword="null"/>.</summary>
    public SignalCheck? LastSignals { get; private set; }

    /// <inheritdoc />
    public Task<MinFraudAnswer> ScreenAsync(MinFraudSettings settings, ScreeningOrder order, CancellationToken ct)
    {
        Lookups++;
        return Answer();
    }

    /// <inheritdoc />
    public Task<MinFraudAnswer> ScoreSignalsAsync(MinFraudSettings settings, SignalCheck check, CancellationToken ct)
    {
        Lookups++;
        LastSignals = check;
        return Answer();
    }

    /// <inheritdoc />
    public Task<MinFraudAnswer> TestConnectionAsync(MinFraudSettings settings, CancellationToken ct)
    {
        Lookups++;
        return Answer();
    }

    /// <summary>Gives the scripted answer or failure.</summary>
    /// <returns>The answer.</returns>
    private Task<MinFraudAnswer> Answer()
    {
        if (CancelNextLookup)
        {
            CancelNextLookup = false;
            return Task.FromCanceled<MinFraudAnswer>(new CancellationToken(canceled: true));
        }

        return _answer is { } answer
            ? Task.FromResult(answer)
            : Task.FromException<MinFraudAnswer>(new MinFraudException(_failure));
    }
}
