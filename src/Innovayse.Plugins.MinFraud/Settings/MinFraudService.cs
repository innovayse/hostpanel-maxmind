namespace Innovayse.Plugins.MinFraud.Settings;

/// <summary>The minFraud service an order is screened with.</summary>
public enum MinFraudService
{
    /// <summary>minFraud Score: the risk score and the IP risk only.</summary>
    Score = 1,

    /// <summary>minFraud Insights: the Score answer plus more data points; this plugin reads the same fields.</summary>
    Insights = 2,
}
