using Innovayse.Plugins.MinFraud.Screening;
using Innovayse.Plugins.MinFraud.Settings;

namespace Innovayse.Plugins.MinFraud.Vendor;

/// <summary>The port to the minFraud web service. Every failure is a <see cref="MinFraudException"/>.</summary>
public interface IMinFraudClient
{
    /// <summary>Screens one order. Each call is a billed lookup.</summary>
    /// <param name="settings">The credentials and service to use.</param>
    /// <param name="order">The order data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The checked answer.</returns>
    /// <exception cref="MinFraudException">The call failed or the answer is not usable.</exception>
    Task<MinFraudAnswer> ScreenAsync(MinFraudSettings settings, ScreeningOrder order, CancellationToken ct);

    /// <summary>Scores a registration or an order before it is created, from minimal signals. Each call is a billed lookup.</summary>
    /// <param name="settings">The credentials and service to use.</param>
    /// <param name="check">The signals sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The checked answer.</returns>
    /// <exception cref="MinFraudException">The call failed or the answer is not usable.</exception>
    Task<MinFraudAnswer> ScoreSignalsAsync(MinFraudSettings settings, SignalCheck check, CancellationToken ct);

    /// <summary>
    /// Proves the saved credentials work with a minimal lookup that carries no personal data. MaxMind has no free
    /// credential check, so this uses one query of the account.
    /// </summary>
    /// <param name="settings">The credentials and service to use.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The checked answer.</returns>
    /// <exception cref="MinFraudException">The call failed or the answer is not usable.</exception>
    Task<MinFraudAnswer> TestConnectionAsync(MinFraudSettings settings, CancellationToken ct);
}
