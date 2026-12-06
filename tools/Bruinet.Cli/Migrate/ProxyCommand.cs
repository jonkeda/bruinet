using System.CommandLine;
using Bruinet.Migrate.Proxy;

namespace Bruinet.Cli.Migrate;

// bruinet migrate proxy: the proxy in front of a migration's two apps (AD-059). Which app answers an address is the
// migration's route table; how an address of the table is written is the old technology's pack's proxy/form.json.
internal static class ProxyCommand
{
    public static Command Build(CliIo io)
    {
        var routes = new Option<string>("--routes") { Description = "The migration's route table (proxy/routes.md): the first table with the columns Address and App.", Required = true };
        var form = new Option<string?>("--form") { Description = $"The old technology's form of an address: the pack's proxy/{AddressForm.FileName}. Without it an address is matched as it is written." };
        var port = new Option<int>("--port") { Description = "The port the proxy serves on, on 127.0.0.1.", DefaultValueFactory = _ => 5002 };
        var old = new Option<string>("--old") { Description = "The old app's address.", DefaultValueFactory = _ => "http://127.0.0.1:5000" };
        var @new = new Option<string>("--new") { Description = "The new app's address.", DefaultValueFactory = _ => "http://127.0.0.1:5001" };
        var name = new Option<string?>("--name") { Description = "The app's name, for the line the proxy prints." };
        var host = new Option<string>("--host") { Description = "The name the proxy is asked by, for the line it prints: an app that answers only to a name is reached by that name.", DefaultValueFactory = _ => "127.0.0.1" };
        var tell = new Option<bool>("--tell") { Description = "For a test run: say at /_migration where the apps are." };
        var check = new Option<bool>("--check") { Description = "Only read the table with the form, say how many rows it has and how many go to the new app, and stop: exit 1 with what cannot be read." };
        var command = new Command("proxy", "The proxy in front of a migration's two apps: one address for the user, and the route table says which app answers which address. A switch is one word in the table, read again when the file changes. The answer says X-Migration-App and X-Migration-Route; /_bruinet is never passed on. Runs until stopped; exit 2 when the table or the form cannot be read.")
        {
            routes, form, port, old, @new, name, host, tell, check,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var table = Path.GetFullPath(parsed.GetValue(routes)!, io.CurrentDirectory);
            var apps = new Dictionary<string, string>(StringComparer.Ordinal) { ["old"] = parsed.GetValue(old)!, ["new"] = parsed.GetValue(@new)! };
            RouteFile file;
            try
            {
                var given = parsed.GetValue(form);
                var addresses = given is { Length: > 0 } ? AddressForm.Read(Path.GetFullPath(given, io.CurrentDirectory)) : AddressForm.Literal;
                file = new RouteFile(table, apps.Keys, "old", addresses, io.Out, io.Error);
            }
            catch (Exception error) when (error is RouteTableException or AddressFormException or IOException)
            {
                await io.Error.WriteLineAsync($"{table}: {error.Message}").ConfigureAwait(false);
                return parsed.GetValue(check) ? 1 : 2;
            }

            if (parsed.GetValue(check))
            {
                await io.Out.WriteLineAsync($"{Path.GetFileName(table)}: {file.Routes.Count} rows, {file.Routes.Count(route => route.App == "new")} to the new app").ConfigureAwait(false);
                return 0;
            }

            var serving = parsed.GetValue(port);
            await using var server = await ProxyServer.StartAsync(serving, apps, file, parsed.GetValue(tell), cancel).ConfigureAwait(false);
            await io.Out.WriteLineAsync(ProxyPath.Line(serving, parsed.GetValue(name), parsed.GetValue(host)!)).ConfigureAwait(false);
            await io.Out.FlushAsync(cancel).ConfigureAwait(false);
            await server.StoppedAsync(cancel).ConfigureAwait(false);
            return 0;
        });
        return command;
    }
}
