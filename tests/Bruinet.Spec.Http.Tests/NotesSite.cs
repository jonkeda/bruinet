using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bruinet.Spec.Http.Tests;

/// <summary>
/// A small app in the test process with the things a screen's cells ask about: a sign-in, a form with a required
/// field, a refusal with a message, a field that must be in the request, and a title that is in use. The note's
/// page has a second form before it, with a field of the same name.
/// </summary>
public sealed class NotesSite : IAsyncLifetime
{
    private WebApplication? _app;

    public string BaseUrl { get; private set; } = string.Empty;

    /// <summary>Set to break a rule of the app: an empty title is taken.</summary>
    public bool TakesAnEmptyTitle { get; set; }

    /// <summary>How often the data was put back.</summary>
    public int Resets { get; private set; }

    public void Reset() => Resets++;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _app = builder.Build();

        _app.MapGet("/", () => Page("Notes", "<h1>Notes</h1><p>Saved.</p>"));
        _app.MapGet("/login", () => Page("Log In", LoginForm(null)));
        _app.MapPost("/login", async (HttpContext context) =>
        {
            var form = await context.Request.ReadFormAsync();
            if (form["user"].ToString().Length == 0)
                return Page("Log In", LoginForm("User is required."));
            if (form["password"].ToString().Length == 0)
                return Page("Log In", LoginForm("Password is required."));
            if (form["user"] != "ada" || form["password"] != "secret")
                return Page("Log In", LoginForm("Incorrect user."));
            context.Response.Cookies.Append("user", "ada");
            return Results.Redirect("/");
        });
        _app.MapGet("/new", (HttpContext context) => context.Request.Cookies["user"] is null
            ? Results.Redirect("/login")
            : Page("New Note", NoteForm(null, "A first title", string.Empty)));
        _app.MapPost("/new", async (HttpContext context) =>
        {
            if (context.Request.Cookies["user"] is null)
                return Results.Redirect("/login");
            var form = await context.Request.ReadFormAsync();
            if (!form.ContainsKey("title") || !form.ContainsKey("body"))
                return Results.StatusCode(400);
            string title = form["title"]!, body = form["body"]!;
            if (title.Length == 0 && !TakesAnEmptyTitle)
                return Page("New Note", NoteForm("Title is required.", title, body));
            if (title == "Taken")
                return Page("New Note", NoteForm($"The title {title} is in use.", title, body));
            return body == "again" ? Page("New Note", NoteForm(null, title, body)) : Results.Redirect("/");
        });

        await _app.StartAsync();
        BaseUrl = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First().TrimEnd('/');
    }

    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    private static string LoginForm(string? message) => $"""
        {(message is null ? string.Empty : $"<div class=\"flash\">{message}</div>")}
        <form method="post">
          <input name="user" required>
          <input name="password" type="password" required>
          <input type="submit" value="Log In">
        </form>
        """;

    private static string NoteForm(string? message, string title, string body) => $"""
        <form action="/find"><input name="title" placeholder="Find a note"><button>Find</button><button type="button">Save</button></form>
        {(message is null ? string.Empty : $"<div class=\"flash\">{message}</div>")}
        <form method="post">
          <input name="title" value="{title}" required>
          <textarea name="body">{body}</textarea>
          <button>Save</button>
        </form>
        """;

    private static IResult Page(string title, string body) =>
        Results.Content($"<!doctype html><html><head><title>{title}</title></head><body>{body}</body></html>", "text/html");
}
