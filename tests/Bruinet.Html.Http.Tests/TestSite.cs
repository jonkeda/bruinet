using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bruinet.Html.Http.Tests;

/// <summary>A small server-rendered site in the test process: pages, forms, redirects and a cookie.</summary>
public sealed class TestSite : IAsyncLifetime
{
    private WebApplication? _app;

    public string BaseUrl { get; private set; } = string.Empty;

    /// <summary>Every request the site answered, as "METHOD /path".</summary>
    public ConcurrentQueue<string> Requests { get; } = new();

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _app = builder.Build();
        _app.Use(async (context, next) =>
        {
            Requests.Enqueue($"{context.Request.Method} {context.Request.Path}{context.Request.QueryString}");
            await next(context);
        });

        _app.MapGet("/", () => Page("Home", """
            <h1 data-testid="heading">Home</h1>
            <p id="intro">Welcome <span hidden>secret</span><span style="display: none">gone</span>here.</p>
            <a data-testid="about-link" href="about">About</a>
            <a data-testid="away-link" href="http://example.invalid/">Away</a>
            <a data-testid="script-link" href="javascript:void(0)">Script</a>
            <button data-testid="scripted" onclick="doIt()">Scripted</button>
            <div data-testid="plain">Plain</div>
            <script>var hidden = "script text";</script>
            """));
        _app.MapGet("/about", () => Page("About", """<h1 data-testid="heading">About</h1><a data-testid="home-link" href="/">Home</a>"""));
        _app.MapGet("/text", () => Results.Text("Hello, <World>!", "text/plain"));
        _app.MapGet("/missing", () => Results.Content(Document("Missing", """<h1 data-testid="heading">Not Found</h1>"""), "text/html", statusCode: 404));
        _app.MapGet("/loop", () => Results.Redirect("/loop"));
        _app.MapGet("/language", (HttpRequest request) => Page("Language", $"<p data-testid=\"language\">{(request.Headers.AcceptLanguage.ToString() is { Length: > 0 } asked ? asked : "(none)")}</p>"));
        _app.MapGet("/to-language", () => Results.Redirect("/language"));

        _app.MapGet("/form", () => Page("Form", """
            <form method="post" action="/echo">
              <input data-testid="name" name="name" required>
              <input data-testid="email" name="email" type="email">
              <textarea data-testid="note" name="note"></textarea>
              <input data-testid="agree" name="agree" type="checkbox" value="yes">
              <input data-testid="size-s" name="size" type="radio" value="s" checked>
              <input data-testid="size-l" name="size" type="radio" value="l">
              <select data-testid="colour" name="colour"><option value="r">Red</option><option value="g">Green</option></select>
              <input name="token" type="hidden" value="t0ken">
              <input data-testid="off" name="off" value="x" disabled>
              <button data-testid="save" name="action" value="save">Save</button>
              <button data-testid="draft" name="action" value="draft" formnovalidate>Draft</button>
            </form>
            <form method="get" action="/search"><input data-testid="q" name="q"><input data-testid="go" type="submit" value="Go"></form>
            <form method="post" action="/echo" onsubmit="return check()"><button data-testid="scripted-save">Save</button></form>
            """));
        _app.MapPost("/echo", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            var fields = string.Join("", form.OrderBy(field => field.Key, StringComparer.Ordinal).Select(field => $"<li data-field=\"{field.Key}\">{field.Key}={field.Value}</li>"));
            return Page("Echo", $"<h1 data-testid=\"heading\">Echo</h1><ul data-testid=\"fields\">{fields}</ul>");
        });
        _app.MapGet("/search", (string? q) => Page("Search", $"<h1 data-testid=\"heading\">Results for {q}</h1>"));

        _app.MapPost("/login", (HttpContext context) =>
        {
            context.Response.Cookies.Append("user", "ada");
            return Results.Redirect("/me");
        });
        _app.MapGet("/login", () => Page("Login", """<form method="post" action="/login"><button data-testid="sign-in">Sign in</button></form>"""));
        _app.MapGet("/me", (HttpRequest request) => Page("Me", $"<h1 data-testid=\"heading\">{(request.Cookies.TryGetValue("user", out var user) ? $"Hello {user}" : "Nobody")}</h1>"));
        _app.MapPost("/keep", () => Results.Redirect("/echo", permanent: false, preserveMethod: true));
        _app.MapGet("/keep", () => Page("Keep", """<form method="post" action="/keep"><input name="kept" value="yes"><button data-testid="send">Send</button></form>"""));

        await _app.StartAsync();
        BaseUrl = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First().TrimEnd('/');
    }

    public async Task DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private static IResult Page(string title, string body) => Results.Content(Document(title, body), "text/html");

    private static string Document(string title, string body) => $"<!doctype html><html><head><title>{title}</title></head><body>{body}</body></html>";
}
