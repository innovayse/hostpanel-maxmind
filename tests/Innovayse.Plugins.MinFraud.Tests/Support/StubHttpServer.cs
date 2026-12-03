using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Innovayse.Plugins.MinFraud.Tests.Support;

/// <summary>
/// A real Kestrel server on a random loopback port that replays scripted replies and records every request, the same
/// shape as the host's <c>StubHttpServer</c> fixture, so the client is tested through the real <see cref="HttpClient"/>
/// pipeline instead of a mocked handler.
/// </summary>
internal sealed class StubHttpServer : IAsyncDisposable
{
    /// <summary>The running web application.</summary>
    private readonly WebApplication _app;

    /// <summary>The replies still to serve, in order.</summary>
    private readonly ConcurrentQueue<StubReply> _replies = new();

    /// <summary>Every request received, in arrival order.</summary>
    private readonly ConcurrentQueue<RecordedCall> _requests = new();

    /// <summary>Completed when the first request has been recorded.</summary>
    private readonly TaskCompletionSource _firstRequest = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Initializes a new instance of the <see cref="StubHttpServer"/> class.</summary>
    /// <param name="app">The application, not yet started.</param>
    private StubHttpServer(WebApplication app)
    {
        _app = app;
        _app.Run(ServeAsync);
    }

    /// <summary>Gets the address the server listens on, with a trailing slash.</summary>
    public Uri BaseAddress { get; private set; } = new("http://127.0.0.1/");

    /// <summary>Gets the requests received so far.</summary>
    public IReadOnlyList<RecordedCall> Requests => [.. _requests];

    /// <summary>Gets a task that completes once the first request is recorded.</summary>
    public Task FirstRequestReceived => _firstRequest.Task;

    /// <summary>Starts a server on a free loopback port.</summary>
    /// <returns>The running server.</returns>
    public static async Task<StubHttpServer> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var server = new StubHttpServer(builder.Build());
        await server._app.StartAsync();
        var address = server._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        server.BaseAddress = new Uri(address.TrimEnd('/') + "/");
        return server;
    }

    /// <summary>Queues a reply.</summary>
    /// <param name="reply">The reply.</param>
    public void Enqueue(StubReply reply)
    {
        _replies.Enqueue(reply);
    }

    /// <summary>Queues a 200 JSON reply.</summary>
    /// <param name="json">The body.</param>
    public void EnqueueOk(string json)
    {
        _replies.Enqueue(new StubReply(HttpStatusCode.OK, json));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    /// <summary>Records the request and answers with the next scripted reply, or 404 when none is left.</summary>
    /// <param name="context">The request.</param>
    /// <returns>A task that completes when the reply is written.</returns>
    private async Task ServeAsync(HttpContext context)
    {
        using var reader = new StreamReader(context.Request.Body);
        var body = await reader.ReadToEndAsync();
        _requests.Enqueue(new RecordedCall(
            context.Request.Method,
            context.Request.Path + context.Request.QueryString.Value,
            body,
            context.Request.Headers.Authorization.FirstOrDefault(),
            context.Request.ContentType));
        _firstRequest.TrySetResult();

        var reply = _replies.TryDequeue(out var next) ? next : new StubReply(HttpStatusCode.NotFound, string.Empty);
        if (reply.Delay is { } delay)
        {
            try
            {
                await Task.Delay(delay, context.RequestAborted);
            }
            catch (OperationCanceledException)
            {
                // The caller gave up, which is what a held reply is for.
                return;
            }
        }

        context.Response.StatusCode = (int)reply.Status;
        context.Response.ContentType = reply.ContentType;
        await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(reply.Body));
    }
}
