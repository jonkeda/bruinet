using System.Buffers;
using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Bruinet.Migrate.Proxy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;

namespace Bruinet.Cli.Migrate;

// The proxy's server: Kestrel in front, and each request sent on to the app its route table names. What Kestrel does
// before a request reaches the proxy, and what the proxy does about it, is in AD-059's tests (ProxyTests): its own
// Server header is off, its Date gives way to the app's, the path is read from the raw target, and an answer Kestrel
// writes itself (a request it refuses) is marked as the proxy's.
internal sealed class ProxyServer : IAsyncDisposable
{
    // Headers that belong to one connection and are not passed on (RFC 9110, 7.6.1).
    private static readonly HashSet<string> HopByHop = new(StringComparer.OrdinalIgnoreCase)
    {
        "Connection", "Keep-Alive", "Proxy-Authenticate", "Proxy-Authorization", "TE", "Trailer", "Transfer-Encoding", "Upgrade", "Content-Length",
    };

    private const string Proxy = "proxy";
    private const string NoRow = "-";
    private const string Text = "text/plain; charset=utf-8";

    private readonly WebApplication _app;
    private readonly IReadOnlyDictionary<string, string> _apps;
    private readonly RouteFile _table;
    private readonly bool _tell;

    private ProxyServer(WebApplication app, IReadOnlyDictionary<string, string> apps, RouteFile table, bool tell)
        => (_app, _apps, _table, _tell) = (app, apps, table, tell);

    /// <summary>The proxy on a port of 127.0.0.1, serving. <paramref name="apps"/> gives each app's name its address; with
    /// <paramref name="tell"/>, for a test run, it says at /_migration where the apps are.</summary>
    public static async Task<ProxyServer> StartAsync(int port, IReadOnlyDictionary<string, string> apps, RouteFile table, bool tell, CancellationToken cancel)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(options =>
        {
            // The app's own Server goes through; the proxy adds none of its own.
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = null;
            options.Listen(IPAddress.Loopback, port, listen => listen.Use(next => connection => MarkedAsync(connection, next)));
        });
        var app = builder.Build();
        var server = new ProxyServer(app, apps, table, tell);
        app.Run(server.AnswerAsync);
        await app.StartAsync(cancel).ConfigureAwait(false);
        return server;
    }

    /// <summary>Waits until the run is stopped.</summary>
    public async Task StoppedAsync(CancellationToken cancel)
    {
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using (cancel.Register(() => stopped.TrySetResult()).ConfigureAwait(false))
        {
            await stopped.Task.ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }

    // Every connection writes through a marker, which knows whether the proxy is answering.
    private static async Task MarkedAsync(ConnectionContext connection, ConnectionDelegate next)
    {
        var transport = connection.Transport;
        var marker = new MarkingWriter(transport.Output);
        connection.Transport = new Duplex(transport.Input, marker);
        connection.Features.Set(marker);
        try
        {
            await next(connection).ConfigureAwait(false);
        }
        finally
        {
            connection.Transport = transport;
        }
    }

    private async Task AnswerAsync(HttpContext context)
    {
        var marker = context.Features.Get<MarkingWriter>();
        marker?.Answering = true;
        try
        {
            await ForwardAsync(context).ConfigureAwait(false);
            await context.Response.CompleteAsync().ConfigureAwait(false);
        }
        finally
        {
            marker?.Answering = false;
        }
    }

    private async Task ForwardAsync(HttpContext context)
    {
        var request = context.Request;
        var raw = context.Features.Get<IHttpRequestFeature>()!.RawTarget;
        var path = ProxyPath.AsAppReads(raw);
        if (ProxyPath.IsReserved(path))
        {
            await OwnAsync(context, StatusCodes.Status404NotFound, Text, "Not found.\n", Proxy, NoRow).ConfigureAwait(false);
            return;
        }

        if (_tell && path == ProxyPath.Own && HttpMethods.IsGet(request.Method))
        {
            // A test run asks each app's bridge at the app's own address, so it must know them.
            await OwnAsync(context, StatusCodes.Status200OK, "application/json", JsonSerializer.Serialize(new { apps = _apps }), Proxy, NoRow).ConfigureAwait(false);
            return;
        }

        var (app, row) = _table.AppFor(path);
        byte[]? body;
        try
        {
            body = await BodyAsync(request, context.RequestAborted).ConfigureAwait(false);
        }
        catch (BadHttpRequestException error)
        {
            context.Response.Headers.Connection = "close";
            await OwnAsync(context, StatusCodes.Status400BadRequest, Text, $"The request's body cannot be read: {error.Message}\n", Proxy, NoRow).ConfigureAwait(false);
            return;
        }

        // Every header as it came, also one that is there twice. The Host stays the proxy's, so an address an app
        // writes points back here.
        var headers = request.Headers.Where(header => !HopByHop.Contains(header.Key))
            .SelectMany(header => header.Value.Select(value => (header.Key, value ?? string.Empty)))
            .Append(("X-Forwarded-For", context.Connection.RemoteIpAddress?.ToString() ?? string.Empty));
        AppAnswer answer;
        try
        {
            answer = await AppConnection.SendAsync(new Uri(_apps[app]), request.Method, ProxyPath.Forwarded(raw), headers, body, context.RequestAborted).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or SocketException or InvalidDataException
            || (error is OperationCanceledException && !context.RequestAborted.IsCancellationRequested))
        {
            await OwnAsync(context, StatusCodes.Status502BadGateway, Text, $"The {app} app did not answer: {error.Message}\n", app, row).ConfigureAwait(false);
            return;
        }

        await PassOnAsync(context, answer, app, row).ConfigureAwait(false);
    }

    // The request's body, whole: by its length, or put together from chunks by Kestrel. None when it has neither.
    private static async Task<byte[]?> BodyAsync(HttpRequest request, CancellationToken cancel)
    {
        var chunked = request.Headers.TransferEncoding.Any(value => value?.Contains("chunked", StringComparison.OrdinalIgnoreCase) == true);
        if (request.ContentLength is null && !chunked)
        {
            return null;
        }

        using var body = new MemoryStream();
        await request.Body.CopyToAsync(body, cancel).ConfigureAwait(false);
        return body.ToArray();
    }

    private static async Task PassOnAsync(HttpContext context, AppAnswer answer, string app, string row)
    {
        var response = context.Response;
        response.StatusCode = answer.Status;
        context.Features.Get<IHttpResponseFeature>()!.ReasonPhrase = answer.Reason;
        // The app's own Server and Date go through, each once: set, not added to what Kestrel put there.
        foreach (var header in answer.Headers.Where(header => !HopByHop.Contains(header.Name)).GroupBy(header => header.Name, StringComparer.OrdinalIgnoreCase))
        {
            response.Headers[header.Key] = new StringValues([.. header.Select(value => value.Value)]);
        }

        // A response to HEAD says how long the page would be, and sends none of it. An answer that has no body by its
        // status (not modified, no content) gets no length at all, unless the app gave one.
        var said = long.TryParse(answer["Content-Length"], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var length) ? length : (long?)null;
        var head = HttpMethods.IsHead(context.Request.Method);
        var bodiless = answer.Status is StatusCodes.Status204NoContent or StatusCodes.Status304NotModified;
        if (head)
        {
            response.ContentLength = said;
        }
        else if (!bodiless || said is not null)
        {
            response.ContentLength = bodiless ? said : answer.Content.Length;
        }

        response.Headers["X-Migration-App"] = app;
        response.Headers["X-Migration-Route"] = row;
        if (!head && !bodiless)
        {
            await response.Body.WriteAsync(answer.Content, context.RequestAborted).ConfigureAwait(false);
        }
    }

    private static async Task OwnAsync(HttpContext context, int status, string kind, string text, string app, string row)
    {
        var content = Encoding.UTF8.GetBytes(text);
        var response = context.Response;
        response.StatusCode = status;
        response.ContentType = kind;
        response.ContentLength = content.Length;
        response.Headers["X-Migration-App"] = app;
        response.Headers["X-Migration-Route"] = row;
        if (!HttpMethods.IsHead(context.Request.Method))
        {
            await response.Body.WriteAsync(content, context.RequestAborted).ConfigureAwait(false);
        }
    }

    private sealed class Duplex(PipeReader input, PipeWriter output) : IDuplexPipe
    {
        public PipeReader Input { get; } = input;

        public PipeWriter Output { get; } = output;
    }

    // What goes out on one connection. An answer Kestrel writes by itself, when the proxy is not answering (a request
    // it refuses before the proxy sees it: a length that is no number, a header too long), is the proxy's answer too,
    // and says so, as every answer says which app gave it.
    internal sealed class MarkingWriter(PipeWriter inner) : PipeWriter
    {
        private static readonly byte[] Start = "HTTP/1.1 "u8.ToArray();
        private static readonly byte[] End = "\r\n\r\n"u8.ToArray();
        private static readonly byte[] Said = "\r\nX-Migration-App:"u8.ToArray();
        private static readonly byte[] Mark = "X-Migration-App: proxy\r\nX-Migration-Route: -\r\n"u8.ToArray();

        private readonly ArrayBufferWriter<byte> _pending = new();

        public bool Answering { get; set; }

        public override void Advance(int bytes) => _pending.Advance(bytes);

        public override Memory<byte> GetMemory(int sizeHint = 0) => _pending.GetMemory(sizeHint);

        public override Span<byte> GetSpan(int sizeHint = 0) => _pending.GetSpan(sizeHint);

        public override void CancelPendingFlush() => inner.CancelPendingFlush();

        public override void Complete(Exception? exception = null)
        {
            Pass();
            inner.Complete(exception);
        }

        public override async ValueTask CompleteAsync(Exception? exception = null)
        {
            Pass();
            await inner.CompleteAsync(exception).ConfigureAwait(false);
        }

        public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default)
        {
            Pass();
            return inner.FlushAsync(cancellationToken);
        }

        private void Pass()
        {
            var written = _pending.WrittenSpan;
            if (written.IsEmpty)
            {
                return;
            }

            var end = written.IndexOf(End);
            if (!Answering && written.StartsWith(Start) && end > 0 && written[..(end + 2)].IndexOf(Said) < 0)
            {
                inner.Write(written[..(end + 2)]);
                inner.Write(Mark);
                inner.Write(written[(end + 2)..]);
            }
            else
            {
                inner.Write(written);
            }

            _pending.ResetWrittenCount();
        }
    }
}
