using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Configuration;
using System.Web.Hosting;

namespace Bruinet.Bridges.SystemWeb;

/// <summary>
/// Bruinet's app bridge in a System.Web app: the old app of a Web Forms migration. A test start puts it in, without a
/// change to the app's code: the built file in the app's <c>bin</c>, and the module in its Web.config, under
/// <c>&lt;system.webServer&gt;&lt;modules&gt;</c> without a precondition, so that it sees every request, also one for
/// an address the app does not have. It does nothing unless the app was started with <c>BRUINET_BRIDGE=1</c>.
/// </summary>
/// <remarks>
/// A seed is a SQL script, read from the Web.config's appSettings: <c>bruinet:bridge:seeds</c> names the seeds
/// (<c>default</c>, or several between commas), <c>bruinet:bridge:seed:&lt;name&gt;</c> is its script (a full path,
/// or <c>~/</c> from the app's root), <c>bruinet:bridge:connection</c> the connection string it runs on, and
/// <c>bruinet:bridge:restart</c> set to <c>true</c> makes the app start again after the seed, so nothing it held in
/// memory is left: an id block, a cache, the sessions, and the bridge's own records.
/// </remarks>
public sealed class BridgeModule : IHttpModule
{
    private const string Setting = "bruinet:bridge:";

    /// <summary>The mark on a request that is recorded, so that a request IIS makes inside it is not recorded again.</summary>
    private const string RecordedHeader = "X-Bruinet-Recorded";

    private static readonly Lazy<BridgeCore?> Core = new(Create);

    public void Init(HttpApplication context)
    {
        if (context is null || Core.Value is null)
        {
            return;
        }

        context.BeginRequest += (sender, _) => BeginRequest((HttpApplication)sender, Core.Value);
    }

    public void Dispose()
    {
    }

    private static BridgeCore? Create()
    {
        if (!BridgeCore.Active(Environment.GetEnvironmentVariable))
        {
            return null;
        }

        var settings = WebConfigurationManager.AppSettings;
        var seeds = (settings[Setting + "seeds"] ?? "").Split(',').Select(seed => seed.Trim()).Where(seed => seed.Length > 0).ToList();
        return new BridgeCore("webforms", "old", Environment.GetEnvironmentVariable("BRUINET_BRIDGE_KEY"), seeds, LoadSeed, clock: null);
    }

    private static void BeginRequest(HttpApplication application, BridgeCore core)
    {
        var context = application.Context;
        var request = context.Request;
        if (!BridgeCore.IsBridgePath(request.Path))
        {
            var test = BridgeCore.TestOf(request.Headers[BridgeCore.TestHeader], request.Headers["Cookie"]);
            if (test is null)
            {
                return;
            }

            context.Items[BridgeCore.TestItem] = test;
            // IIS runs the pipeline again for a request it makes inside one: the default document, an error page.
            // Such a request carries the headers of the one it is in, so the mark says it was recorded already.
            if (request.Headers[RecordedHeader] is not null)
            {
                return;
            }

            // The path as sent, with its escapes: RawUrl is decoded already.
            core.Record(test, request.HttpMethod, BridgeCore.PathAsSent(request.ServerVariables["UNENCODED_URL"] ?? request.RawUrl));
            request.Headers.Set(RecordedHeader, "1");
            return;
        }

        var query = request.Url.Query;
        var asked = new BridgeRequest(
            request.HttpMethod,
            request.Path,
            query.StartsWith("?", StringComparison.Ordinal) ? query.Substring(1) : query,
            name => request.Headers[name],
            request.IsLocal,
            () => Body(request));
        var answer = core.AnswerAsync(asked).GetAwaiter().GetResult();

        var response = context.Response;
        response.Clear();
        response.StatusCode = answer.Status;
        response.TrySkipIisCustomErrors = true;
        response.ContentType = "application/json";
        response.Cache.SetCacheability(HttpCacheability.NoCache);
        response.Cache.SetNoStore();
        response.Write(answer.Json);
        application.CompleteRequest();
    }

    private static byte[] Body(HttpRequest request)
    {
        using var copy = new MemoryStream();
        request.InputStream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>Runs the seed's script, batch by batch, in one transaction; then starts the app again when asked to.</summary>
    private static Task LoadSeed(string seed)
    {
        var settings = WebConfigurationManager.AppSettings;
        var script = settings[Setting + "seed:" + seed] ?? throw new ConfigurationErrorsException($"No script for the seed '{seed}' ({Setting}seed:{seed}).");
        var path = script.StartsWith("~/", StringComparison.Ordinal) ? HostingEnvironment.MapPath(script) : script;
        var name = settings[Setting + "connection"] ?? throw new ConfigurationErrorsException($"No connection string named for the seeds ({Setting}connection).");
        var connectionString = WebConfigurationManager.ConnectionStrings[name]?.ConnectionString
            ?? throw new ConfigurationErrorsException($"No connection string '{name}'.");

        IReadOnlyList<string> batches = SqlScript.Batches(File.ReadAllText(path));
        using (var connection = new SqlConnection(connectionString))
        {
            connection.Open();
            using var transaction = connection.BeginTransaction();
            foreach (var batch in batches)
            {
#pragma warning disable CA2100 // the script is the test start's own file, named in the app's Web.config
                using var command = new SqlCommand(batch, connection, transaction);
#pragma warning restore CA2100
                command.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        if (string.Equals(settings[Setting + "restart"], "true", StringComparison.OrdinalIgnoreCase))
        {
            // After this request: the next one is answered by the app started again.
            HttpRuntime.UnloadAppDomain();
        }

        return Task.FromResult(0);
    }
}
