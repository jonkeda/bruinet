using System.Text;
using Bruinet.Samples.Html.App;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Notes");

    // The contract and script pages are bare forms: no token, so a test reads only what the page is about.
    options.Conventions.AddFolderApplicationModelConvention("/Contracts", model => model.Filters.Add(new IgnoreAntiforgeryTokenAttribute()));
    options.Conventions.AddFolderApplicationModelConvention("/Script", model => model.Filters.Add(new IgnoreAntiforgeryTokenAttribute()));
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/sign-in";
        options.ReturnUrlParameter = "returnUrl";
    });
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<NoteStores>();
builder.Services.AddScoped(services => services.GetRequiredService<NoteStores>().For(services.GetRequiredService<IHttpContextAccessor>().HttpContext!));

var app = builder.Build();

// An error answers with a page and its status, as a real app does: /error/404, /error/500.
app.UseExceptionHandler("/error/500");
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();

app.MapGet("/", () => Results.Redirect("/notes"));
app.MapGet("/health", () => Results.Text("Healthy", "text/plain"));
// The language the request asked for, as the app got it: what a head sends as Accept-Language.
app.MapGet("/language", (HttpRequest request) => Results.Content(
    $"<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Language</title></head><body data-busy=\"false\"><p data-testid=\"asked\">{System.Net.WebUtility.HtmlEncode(request.Headers.AcceptLanguage.ToString() is { Length: > 0 } asked ? asked : "(none)")}</p></body></html>",
    "text/html"));
app.MapGet("/fail", string () => throw new InvalidOperationException("The sample fails here on purpose."));
app.MapGet("/old-notes", () => Results.Redirect("/notes", permanent: true));
app.MapPost("/notes/import", () => Results.Redirect("/contracts/echo", permanent: false, preserveMethod: true)).DisableAntiforgery();
app.MapGet("/notes.csv", (Notes notes, HttpContext context) =>
{
    var lines = notes.Of(context.User.Identity!.Name!).Select(note => $"{note.Id},\"{note.Title}\",{note.Category}");
    return Results.File(Encoding.UTF8.GetBytes(string.Join('\n', lines.Prepend("id,title,category"))), "text/csv", "notes.csv");
}).RequireAuthorization();

// Says which test the browser belongs to, for a head that cannot send the header (NoteStores).
app.MapGet("/_test/use/{id}", (string id, HttpContext context) =>
{
    context.Response.Cookies.Append(NoteStores.Cookie, id);
    return Results.Text($"Test data: {id}", "text/plain");
});

app.Run();
