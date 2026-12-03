using Innovayse.Plugins.MinFraud.Settings;
using Innovayse.Plugins.MinFraud.Tests.Support;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Plugins.MinFraud.Tests.Settings;

/// <summary>Tests <see cref="MinFraudSettingsReader"/>.</summary>
public sealed class MinFraudSettingsReaderTests
{
    /// <summary>The plugin id used.</summary>
    private const string PluginId = "maxmind-minfraud";

    /// <summary>Complete settings are read with the defaults filled in.</summary>
    [Fact]
    public void Read_Complete_UsesDefaults()
    {
        var read = MinFraudSettingsReader.Read(Configuration(), PluginId);

        read.Problem.Should().Be(SettingsProblem.None);
        read.Settings!.Service.Should().Be(MinFraudService.Score);
        read.Settings.Thresholds.Review.Should().Be(30m);
        read.Settings.Thresholds.Reject.Should().Be(75m);
        read.Settings.HashEmail.Should().BeTrue();
    }

    /// <summary>The printed settings never show the license key.</summary>
    [Fact]
    public void Settings_ToString_MasksLicenseKey()
    {
        TestData.Settings().ToString().Should().NotContain(TestData.LicenseKey).And.Contain("***");
    }

    /// <summary>Unusable values are reported, never guessed.</summary>
    /// <param name="key">The setting to change.</param>
    /// <param name="value">The value.</param>
    /// <param name="problem">The expected problem.</param>
    [Theory]
    [InlineData("accountId", "", SettingsProblem.AccountIdInvalid)]
    [InlineData("accountId", "12a", SettingsProblem.AccountIdInvalid)]
    [InlineData("licenseKey", "", SettingsProblem.LicenseKeyInvalid)]
    [InlineData("licenseKey", "has space", SettingsProblem.LicenseKeyInvalid)]
    [InlineData("service", "factors", SettingsProblem.ServiceInvalid)]
    [InlineData("reviewThreshold", "abc", SettingsProblem.ThresholdsInvalid)]
    [InlineData("reviewThreshold", "80", SettingsProblem.ThresholdsInvalid)]
    [InlineData("rejectThreshold", "101", SettingsProblem.ThresholdsInvalid)]
    public void Read_Invalid_ReportsProblem(string key, string value, SettingsProblem problem)
    {
        var read = MinFraudSettingsReader.Read(Configuration((key, value)), PluginId);

        read.Problem.Should().Be(problem);
        read.Settings.Should().BeNull();
    }

    /// <summary>Only an explicit false turns hashing off.</summary>
    [Fact]
    public void Read_HashEmailFalse_TurnsHashingOff()
    {
        MinFraudSettingsReader.Read(Configuration(("hashEmail", "false")), PluginId).Settings!.HashEmail.Should().BeFalse();
    }

    /// <summary>Builds a configuration with valid credentials and the given overrides.</summary>
    /// <param name="overrides">The settings to change.</param>
    /// <returns>The configuration.</returns>
    private static IConfiguration Configuration(params (string Key, string Value)[] overrides)
    {
        var values = new Dictionary<string, string?>
        {
            [$"integration:{PluginId}:accountId"] = TestData.AccountId,
            [$"integration:{PluginId}:licenseKey"] = TestData.LicenseKey,
        };
        foreach (var (key, value) in overrides)
        {
            values[$"integration:{PluginId}:{key}"] = value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}
