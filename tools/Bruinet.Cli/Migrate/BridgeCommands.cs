using System.CommandLine;
using Bruinet.Migrate.Bridges;

namespace Bruinet.Cli.Migrate;

// bruinet bridge: the app bridge, the part inside a web app under test that answers what a test cannot reach from
// outside. One protocol for every language; these commands ask a running app.
internal static class BridgeCommands
{
    public static Command Build(CliIo io) => new("bridge", "The app bridge of a web app under test (docs/migrate/app-bridge.md): what a running app's bridge says it is, and whether it keeps the protocol.")
    {
        Check(io),
        Describe(io),
    };

    private static Command Check(CliIo io)
    {
        var app = new Argument<string>("app") { Description = "The app's own address, such as http://127.0.0.1:5000. Not a proxy in front of it." };
        var off = new Option<string?>("--off") { Description = "The address of the same app started without BRUINET_BRIDGE. Checks that it shows no bridge." };
        var key = new Option<string?>("--key") { Description = "The key the bridge was started with (BRUINET_BRIDGE_KEY). Checks that it refuses without it." };
        var noReset = new Option<bool>("--no-reset") { Description = "Do not load a seed. Without this the check resets the app's data to each seed the bridge names." };
        var command = new Command("check", "The conformance suite: asks a running app's bridge everything the protocol says and reports what differs. A bridge in any language is done when this finds nothing. It resets the app's data unless told not to. Exit 1 on a finding.")
        {
            app, off, key, noReset,
        };
        command.Action(io, parsed =>
        {
            using var on = new AppBridgeClient(Address(parsed.GetValue(app)!), parsed.GetValue(key));
            using var other = parsed.GetValue(off) is { } address ? new AppBridgeClient(Address(address)) : null;
            var conformance = new AppBridgeConformance(on, other, parsed.GetValue(key), reset: !parsed.GetValue(noReset));
            IReadOnlyList<string> findings;
            try
            {
                findings = conformance.Run();
            }
            catch (AppBridgeException exception)
            {
                io.Error.WriteLine(exception.Message);
                return 2;
            }

            foreach (var line in conformance.Checked)
            {
                io.Out.WriteLine($"checked  {line}");
            }

            foreach (var finding in findings)
            {
                io.Out.WriteLine($"finding  {finding}");
            }

            io.Error.WriteLine($"{conformance.Checked.Count} checks on {parsed.GetValue(app)}; {findings.Count} findings");
            return findings.Count == 0 ? 0 : 1;
        });
        return command;
    }

    private static Command Describe(CliIo io)
    {
        var app = new Argument<string>("app") { Description = "The app's own address." };
        var key = new Option<string?>("--key") { Description = "The key the bridge was started with." };
        var command = new Command("describe", "What a running app's bridge says it is: its name, its protocol, its verbs with their kind, its seeds.")
        {
            app, key,
        };
        command.Action(io, parsed =>
        {
            using var bridge = new AppBridgeClient(Address(parsed.GetValue(app)!), parsed.GetValue(key));
            AppBridgeDescription description;
            try
            {
                description = bridge.Describe();
            }
            catch (AppBridgeException exception)
            {
                io.Error.WriteLine(exception.Message);
                return 2;
            }

            io.Out.WriteLine($"{description.Bridge}, protocol {description.Protocol}");
            foreach (var verb in description.Verbs)
            {
                io.Out.WriteLine($"  {verb.Kind,-6} {verb.Name}");
            }

            if (description.Seeds.Count > 0)
            {
                io.Out.WriteLine($"  seeds: {string.Join(", ", description.Seeds)}");
            }

            return 0;
        });
        return command;
    }

    private static Uri Address(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps)
            ? address
            : throw new ArgumentException($"'{text}' is not an http address.");
}
