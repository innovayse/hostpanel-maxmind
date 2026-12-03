using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fraud;
using Hostpanel.Sdk.Plugins.Manifest;

using Innovayse.Plugins.MinFraud.Tests.Support;

namespace Innovayse.Plugins.MinFraud.Tests;

/// <summary>
/// The shipped <c>plugin.json</c> against the code: what it declares is what the plugin class is, reads and needs.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// The first host release expected to ship the pinned <c>Hostpanel.Sdk</c> 3.19.0, the first SDK with
    /// <c>IFraudScoringPlugin</c>. Provisional: the SDK's <c>PluginSdkHostReleases</c> table has no row for 3.19.0 yet.
    /// Move it together with the SDK pin in <c>Directory.Packages.props</c> once that row exists.
    /// </summary>
    private const string FirstHostWithPinnedSdk = "0.12.0";

    /// <summary>
    /// The minor version of the pinned <c>Hostpanel.Sdk</c> 3.19.0.
    /// </summary>
    private const int PinnedSdkMinor = 19;

    /// <summary>
    /// The settings that hold a credential and must be stored encrypted by the host.
    /// </summary>
    private static readonly string[] SecretKeys = ["licenseKey"];

    /// <summary>
    /// The serializer options that read the manifest the way the SDK does.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Reads the shipped manifest into the SDK model.
    /// </summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(RepositoryFiles.ManifestText(), Options)
            ?? throw new InvalidOperationException("The manifest did not read.");
    }

    /// <summary>
    /// The manifest is a version 2 app plugin with the id the code uses.
    /// </summary>
    [Fact]
    public void Manifest_TheShippedFile_DeclaresAV2AppPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.App, manifest.Type);
        Assert.Equal(MinFraudPlugin.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
    }

    /// <summary>
    /// The entry point is the plugin class, which serves the admin routes and scores orders and registrations.
    /// </summary>
    [Fact]
    public void Manifest_TheEntryPoint_IsTheFraudScoringPlugin()
    {
        var manifest = Load();

        var type = typeof(MinFraudPlugin).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(MinFraudPlugin), type);
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(type));
        Assert.True(typeof(IFraudScoringPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The manifest lists the fraud-scoring capability the plugin class implements.
    /// </summary>
    [Fact]
    public void Manifest_TheCapabilities_ListFraudScoring()
    {
        using var manifest = RepositoryFiles.ManifestDocument();

        var capabilities = manifest.RootElement.GetProperty("capabilities").EnumerateArray()
            .Select(capability => capability.GetString());

        Assert.Contains(PluginCapabilities.FraudScoring, capabilities);
    }

    /// <summary>
    /// The plugin needs the first host release that ships the SDK it is built against.
    /// </summary>
    [Fact]
    public void Manifest_TheMinimumHost_IsTheFirstHostShippingThePinnedSdk()
    {
        using var manifest = RepositoryFiles.ManifestDocument();

        Assert.Equal(FirstHostWithPinnedSdk, manifest.RootElement.GetProperty("minHostVersion").GetString());
    }

    /// <summary>
    /// The plugin is built against the pinned SDK, so the minimum host above is the right one.
    /// </summary>
    [Fact]
    public void Plugin_TheAssembly_IsBuiltAgainstThePinnedSdk()
    {
        var sdk = typeof(MinFraudPlugin).Assembly.GetReferencedAssemblies()
            .Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
        Assert.Equal(PinnedSdkMinor, sdk.Version?.Minor);
    }

    /// <summary>
    /// The version of the manifest is the version of the assembly.
    /// </summary>
    [Fact]
    public void Manifest_TheVersion_MatchesTheAssembly()
    {
        var assemblyVersion = typeof(MinFraudPlugin).Assembly.GetName().Version
            ?? throw new InvalidOperationException("The assembly has no version.");

        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// Every credential is a required secret setting, so the host stores it encrypted and never shows it again.
    /// </summary>
    [Fact]
    public void Manifest_TheCredentials_AreRequiredSecrets()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        foreach (var key in SecretKeys)
        {
            Assert.Equal(PluginSettingType.Secret, settings[key].Type);
            Assert.True(settings[key].Required, $"The secret setting {key} must be required.");
        }
    }

    /// <summary>
    /// A select setting that has a default defaults to one of its options.
    /// </summary>
    [Fact]
    public void Manifest_TheSelectDefaults_AreOptions()
    {
        var selects = Load().GetSettings().Where(s => s.Type == PluginSettingType.Select && s.Default is not null);
        foreach (var setting in selects)
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>
    /// Every label and description of a setting is a key of the English locale.
    /// </summary>
    [Fact]
    public void Manifest_TheSettingTexts_AreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            if (setting.Description is not null)
            {
                Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
            }
        }
    }
}
