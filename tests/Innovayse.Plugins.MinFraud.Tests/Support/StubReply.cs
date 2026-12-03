using System.Net;

namespace Innovayse.Plugins.MinFraud.Tests.Support;

/// <summary>One scripted reply of <see cref="StubHttpServer"/>.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The body.</param>
/// <param name="ContentType">The media type of the body.</param>
/// <param name="Delay">How long to wait before answering, or <see langword="null"/> to answer at once.</param>
internal sealed record StubReply(
    HttpStatusCode Status,
    string Body,
    string ContentType = "application/json",
    TimeSpan? Delay = null);
