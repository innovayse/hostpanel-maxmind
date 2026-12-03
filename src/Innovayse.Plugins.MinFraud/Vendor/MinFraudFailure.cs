namespace Innovayse.Plugins.MinFraud.Vendor;

/// <summary>Why a minFraud call did not give a usable answer.</summary>
public enum MinFraudFailure
{
    /// <summary>The connection was refused or dropped, or TLS failed.</summary>
    Unreachable = 1,

    /// <summary>The call or the read of the answer passed its deadline.</summary>
    TimedOut = 2,

    /// <summary>HTTP 401: the account id or the license key is wrong or missing.</summary>
    Unauthorized = 3,

    /// <summary>HTTP 402: the account has no funds left.</summary>
    InsufficientFunds = 4,

    /// <summary>HTTP 403: the account may not use this service.</summary>
    PermissionRequired = 5,

    /// <summary>HTTP 400 or 413: the request was refused as invalid.</summary>
    RequestInvalid = 6,

    /// <summary>HTTP 429, a 5xx, a redirect or any other status.</summary>
    ServiceError = 7,

    /// <summary>A 200 answer that is not the documented shape, is too large or came from another host.</summary>
    InvalidAnswer = 8,
}
