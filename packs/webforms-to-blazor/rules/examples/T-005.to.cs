using System.Globalization;
using Microsoft.AspNetCore.Components.Endpoints;

namespace Eshop.Web;

/// <summary>
/// The footer's two values from the app's own session (D-002): the machine's name and the time the session began, set
/// when a session begins, as the old app's <c>Global.Session_Start</c> set them. ASP.NET Core has no session start of
/// its own, so a request to a page that finds neither value sets both, before the page is written; the session's
/// cookie goes with that answer.
/// </summary>
internal static class FooterSession
{
    private const string MachineName = "MachineName";
    private const string StartTime = "SessionStartTime";

    /// <summary>The session, kept in the app's memory as the old app kept it (<c>sessionState mode="InProc"</c>).</summary>
    public static IServiceCollection AddFooterSession(this IServiceCollection services)
    {
        services.AddDistributedMemoryCache();
        services.AddSession();
        return services;
    }

    /// <summary>The session, and its start on a request to a page; a static file or an address no page has starts none.</summary>
    public static void UseFooterSession(this WebApplication app)
    {
        app.UseSession();
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>() is not null)
            {
                await context.Session.LoadAsync(context.RequestAborted);
                if (context.Session.GetString(MachineName) is null)
                {
                    context.Session.SetString(MachineName, Environment.MachineName);
                    context.Session.SetString(StartTime, DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                }
            }

            await next(context);
        });
    }

    /// <summary>
    /// What the footer shows: the old label's <c>{MachineName}, {SessionStartTime}</c>, the time written as
    /// <c>DateTime.ToString()</c> writes it under the request's culture (TGT.R9). Nothing where no session began: the 404
    /// page, which no page's request reached.
    /// </summary>
    public static string Text(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var session = context.Features.Get<Microsoft.AspNetCore.Http.Features.ISessionFeature>()?.Session;
        if (session?.GetString(StartTime) is not { } start)
        {
            return string.Empty;
        }

        var time = DateTime.Parse(start, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToString(CultureInfo.CurrentCulture);
        return $"{session.GetString(MachineName)}, {time}";
    }
}
