using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Bruinet.WebForms.Starter;

/// <summary>
/// The built site on IIS Express, on a port. IIS Express answers only to the name <c>localhost</c>. The app bridge
/// is on when the starter was started with <c>BRUINET_BRIDGE=1</c>: then its reset needs the seed's copy.
/// </summary>
internal sealed class IisExpress : IDisposable
{
    private const string Program = @"C:\Program Files\IIS Express\iisexpress.exe";
    private const string BridgeFile = "Bruinet.Bridge.SystemWeb.dll";
    private static readonly TimeSpan Ready = TimeSpan.FromSeconds(180);
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);

    private readonly Process _process;
    private readonly int _port;

    private IisExpress(Process process, int port) => (_process, _port) = (process, port);

    /// <summary><c>start</c>: IIS Express until it stops, or is stopped.</summary>
    public static async Task<int> RunAsync(Options options)
    {
        var script = options.MaybePath("--seed-script");
        if (Environment.GetEnvironmentVariable("BRUINET_BRIDGE") == "1" && script is not null && !File.Exists(script))
        {
            throw new StarterException("the bridge's reset needs the seed's copy: start the app once with --seed.");
        }

        using var app = Start(options.Path("--site"), options.Port("--port"), quiet: false, bridgeOff: false);
        await app._process.WaitForExitAsync().ConfigureAwait(false);
        return app._process.ExitCode;
    }

    public static IisExpress Start(string site, int port, bool quiet, bool bridgeOff)
    {
        if (!File.Exists(Path.Combine(site, "bin", BridgeFile)))
        {
            throw new StarterException($"the app at {site} is not built with its bridge: run the set-up first.");
        }

        if (!File.Exists(Program))
        {
            throw new StarterException($"IIS Express is not found at {Program}.");
        }

        var environment = bridgeOff
            ? new Dictionary<string, string?> { ["BRUINET_BRIDGE"] = null, ["BRUINET_BRIDGE_KEY"] = null }
            : null;
        var process = Processes.Start(Program, [$"/path:{site}", $"/port:{port.ToString(CultureInfo.InvariantCulture)}", "/systray:false"], redirect: quiet, environment);
        if (quiet)
        {
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        return new IisExpress(process, port);
    }

    /// <summary>Until the site answers 200 at its root. The first request makes the database if it is not there, and
    /// seeds it: that takes a while.</summary>
    public async Task WaitForAsync()
    {
        var url = new Uri($"http://localhost:{_port.ToString(CultureInfo.InvariantCulture)}/");
        using var client = new HttpClient { Timeout = Ready };
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < Ready)
        {
            if (_process.HasExited)
            {
                throw new StarterException("IIS Express stopped before the app answered.");
            }

            try
            {
                using var answer = await client.GetAsync(url).ConfigureAwait(false);
                if (answer.StatusCode == HttpStatusCode.OK)
                {
                    return;
                }
            }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
            {
                // Not listening yet, or not answering in time.
            }

            await Task.Delay(Poll).ConfigureAwait(false);
        }

        throw new StarterException($"{url} did not answer in {Ready.TotalSeconds:0} seconds.");
    }

    public static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit(30_000);
        }

        _process.Dispose();
    }
}
