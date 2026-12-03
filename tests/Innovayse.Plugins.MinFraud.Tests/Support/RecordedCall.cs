namespace Innovayse.Plugins.MinFraud.Tests.Support;

/// <summary>One request <see cref="StubHttpServer"/> received.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The path and query.</param>
/// <param name="Body">The body.</param>
/// <param name="Authorization">The Authorization header, or <see langword="null"/>.</param>
/// <param name="ContentType">The Content-Type header, or <see langword="null"/>.</param>
internal sealed record RecordedCall(string Method, string Path, string Body, string? Authorization, string? ContentType);
