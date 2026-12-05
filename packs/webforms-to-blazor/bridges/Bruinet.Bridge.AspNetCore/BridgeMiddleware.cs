using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Bruinet.Bridges.AspNetCore;

/// <summary>
/// Bruinet's app bridge in an ASP.NET Core app: the new app of a Web Forms migration. The app's test build puts it in
/// front, first in the pipeline; the app's own projects never name it. It does nothing unless the app was started
/// with <c>BRUINET_BRIDGE=1</c>.
/// </summary>
public static class BridgeMiddleware
{
    /// <summary>Puts the bridge in front of the app when it was started for a test run; says whether it did.</summary>
    /// <param name="app">The app's pipeline, before anything of the app's own.</param>
    /// <param name="configure">The seeds and, when the app has one, its clock.</param>
    public static bool UseBruinetBridge(this IApplicationBuilder app, Action<BridgeOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(configure);
        var options = new BridgeOptions();
        configure(options);
        if (!BridgeCore.Active(options.Environment))
        {
            return false;
        }

        var services = app.ApplicationServices;
        var core = new BridgeCore(
            options.Name,
            "new",
            options.Environment("BRUINET_BRIDGE_KEY"),
            [.. options.Seeds.Keys],
            seed => options.Seeds[seed](services),
            options.Clock is { } clock ? unix => clock(services, unix) : null);
        app.Use((context, next) => InvokeAsync(context, next, core));
        return true;
    }

    private static async Task InvokeAsync(HttpContext context, Func<Task> next, BridgeCore core)
    {
        var request = context.Request;
        var path = request.Path.Value ?? "/";
        if (!BridgeCore.IsBridgePath(path))
        {
            var test = BridgeCore.TestOf(request.Headers[BridgeCore.TestHeader].FirstOrDefault(), request.Headers.Cookie.FirstOrDefault());
            if (test is not null)
            {
                context.Items[BridgeCore.TestItem] = test;
                var target = context.Features.Get<IHttpRequestFeature>()?.RawTarget ?? (request.PathBase + request.Path).ToUriComponent();
                core.Record(test, request.Method, BridgeCore.PathAsSent(target));
            }

            await next().ConfigureAwait(false);
            return;
        }

        using var body = new MemoryStream();
        await request.Body.CopyToAsync(body, context.RequestAborted).ConfigureAwait(false);
        var connection = context.Connection;
        var local = connection.RemoteIpAddress is { } remote && (IPAddress.IsLoopback(remote) || remote.Equals(connection.LocalIpAddress));
        var asked = new BridgeRequest(
            request.Method,
            path,
            request.QueryString.HasValue ? request.QueryString.Value![1..] : "",
            name => request.Headers[name].FirstOrDefault(),
            local,
            body.ToArray);
        var answer = await core.AnswerAsync(asked).ConfigureAwait(false);

        var response = context.Response;
        response.StatusCode = answer.Status;
        response.ContentType = "application/json";
        response.Headers.CacheControl = "no-store";
        await response.WriteAsync(answer.Json, context.RequestAborted).ConfigureAwait(false);
    }
}

/// <summary>What the app gives its bridge: its seeds, and its clock when it has one.</summary>
public sealed class BridgeOptions
{
    /// <summary>The bridge's name in <c>describe</c>.</summary>
    public string Name { get; set; } = "aspnetcore";

    /// <summary>Where <c>BRUINET_BRIDGE</c> and <c>BRUINET_BRIDGE_KEY</c> are read; the process's environment unless a test gives another.</summary>
    public Func<string, string?> Environment { get; set; } = System.Environment.GetEnvironmentVariable;

    internal Dictionary<string, Func<IServiceProvider, Task>> Seeds { get; } = new(StringComparer.Ordinal);

    internal Func<IServiceProvider, ulong?, Task>? Clock { get; private set; }

    /// <summary>A seed: its name, and what loads it. The bridge answers when the task is done.</summary>
    public BridgeOptions Seed(string name, Func<IServiceProvider, Task> load)
    {
        Seeds[name] = load;
        return this;
    }

    /// <summary>The app's clock: set to a second since 1970, or back to the real clock with null.</summary>
    public BridgeOptions SetClock(Func<IServiceProvider, ulong?, Task> set)
    {
        Clock = set;
        return this;
    }
}
