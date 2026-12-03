namespace Innovayse.Plugins.MinFraud.Settings;

/// <summary>The outcome of reading the saved settings: usable settings, or the first problem found.</summary>
/// <param name="Settings">The settings, or <see langword="null"/> when <paramref name="Problem"/> is not <c>None</c>.</param>
/// <param name="Problem">Why the settings cannot be used; <see cref="SettingsProblem.None"/> when they can.</param>
public sealed record SettingsReadResult(MinFraudSettings? Settings, SettingsProblem Problem);
