using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Plugins.MinFraud.Vendor;

namespace Innovayse.Plugins.MinFraud.Tests.Support;

/// <summary>Builds a <see cref="MinFraudClient"/> that talks to a <see cref="StubHttpServer"/>.</summary>
internal static class ClientFactory
{
    /// <summary>Builds the client.</summary>
    /// <param name="server">The stub server.</param>
    /// <param name="time">The clock of the deadlines; the system clock when <see langword="null"/>.</param>
    /// <returns>The client.</returns>
    public static MinFraudClient For(StubHttpServer server, TimeProvider? time = null)
    {
        // Like the host's plugin client: redirects are never followed.
        return new MinFraudClient(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }),
            new PluginHttp(time ?? TimeProvider.System),
            server.BaseAddress);
    }
}
