namespace Innovayse.Plugins.MinFraud.Settings;

/// <summary>Why the saved settings cannot be used. No value carries a setting's content.</summary>
public enum SettingsProblem
{
    /// <summary>The settings are usable.</summary>
    None = 0,

    /// <summary>The account id is missing or not a number.</summary>
    AccountIdInvalid = 1,

    /// <summary>The license key is missing or has characters a key never has.</summary>
    LicenseKeyInvalid = 2,

    /// <summary>The service is not one this plugin knows.</summary>
    ServiceInvalid = 3,

    /// <summary>A threshold is not a number from 0 to 100, or the review threshold is above the reject threshold.</summary>
    ThresholdsInvalid = 4,
}
