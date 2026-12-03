using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Plugins.MinFraud.Tests.Support;

/// <summary>Host facts for one client: a profile and its invoices. SSH access is not used by this plugin.</summary>
/// <param name="profile">The client's profile, or <see langword="null"/> for a call without a client.</param>
/// <param name="invoices">The client's invoices.</param>
internal sealed class StubHostApi(PluginClientProfile? profile, IReadOnlyList<PluginClientInvoice> invoices) : IPluginHostApi
{
    /// <inheritdoc />
    public Task<PluginClientProfile?> GetProfileAsync(CancellationToken ct)
    {
        return Task.FromResult(profile);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientService>> ListServicesAsync(CancellationToken ct)
    {
        return Task.FromResult<IReadOnlyList<PluginClientService>>([]);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientInvoice>> ListInvoicesAsync(CancellationToken ct)
    {
        return Task.FromResult(invoices);
    }

    /// <inheritdoc />
    public Task<PluginSshAccess> IssueSshAccessAsync(int serviceId, string label, CancellationToken ct)
    {
        throw new NotSupportedException("The plugin never asks for SSH access.");
    }

    /// <inheritdoc />
    public Task RevokeSshAccessAsync(int serviceId, Guid keyId, CancellationToken ct)
    {
        throw new NotSupportedException("The plugin never asks for SSH access.");
    }
}
