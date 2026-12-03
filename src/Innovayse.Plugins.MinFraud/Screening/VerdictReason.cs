namespace Innovayse.Plugins.MinFraud.Screening;

/// <summary>Why a verdict was reached. It carries no vendor text, address or credential.</summary>
public enum VerdictReason
{
    /// <summary>The risk score compared with the operator's thresholds decided.</summary>
    RiskScore = 1,

    /// <summary>A custom rule on the MaxMind account (the disposition) decided, being stricter than the score.</summary>
    VendorRule = 2,

    /// <summary>minFraud could not be reached or did not answer in time.</summary>
    VendorUnreachable = 3,

    /// <summary>minFraud refused the credentials, the account has no funds or lacks the permission.</summary>
    VendorRefused = 4,

    /// <summary>minFraud refused the request as invalid.</summary>
    RequestInvalid = 5,

    /// <summary>minFraud answered with an error of its own or a status this plugin does not expect.</summary>
    VendorError = 6,

    /// <summary>The answer was not the documented shape or its values were out of range.</summary>
    InvalidAnswer = 7,

    /// <summary>A stored verdict could not be read back.</summary>
    StoredRecordUnreadable = 8,

    /// <summary>Another process is screening the same order right now.</summary>
    InProgress = 9,
}
