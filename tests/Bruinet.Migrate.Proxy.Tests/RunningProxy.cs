using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Bruinet.Migrate.Proxy.Tests;

// The proxy as a migration starts it: by its command line, on a free port, until the test is done. The tests know it
// by that alone, so the same tests hold whatever the proxy is written in (AD-059).
internal sealed class RunningProxy : IDisposable
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(1);

    private readonly Process _process;
    private readonly StringBuilder _said = new();

    private RunningProxy(Process process, int port)
    {
        _process = process;
        Port = port;
    }

    public int Port { get; }

    /// <summary>What it printed so far, on both streams.</summary>
    public string Said
    {
        get
        {
            lock (_said)
            {
                return _said.ToString();
            }
        }
    }

    /// <summary>
    /// Starts the proxy in front of the two apps, with the route table and a form of address (a file under
    /// <c>Forms</c>, or a path), and waits for the line that says it serves.
    /// </summary>
    public static RunningProxy Start(string old, string @new, string routes, string? form = "tests", bool tell = false, string? name = null, string? host = null)
    {
        var port = FreePort();
        var start = new ProcessStartInfo
        {
            FileName = "dotnet",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var argument in (string[])[Bruinet, "migrate", "proxy", "--routes", routes, "--port", port.ToString(CultureInfo.InvariantCulture), "--old", old, "--new", @new])
        {
            start.ArgumentList.Add(argument);
        }

        if (form is not null)
        {
            start.ArgumentList.Add("--form");
            start.ArgumentList.Add(Path.IsPathRooted(form) ? form : Path.Combine(AppContext.BaseDirectory, "Forms", form + ".form.json"));
        }

        if (tell)
        {
            start.ArgumentList.Add("--tell");
        }

        if (name is not null)
        {
            start.ArgumentList.Add("--name");
            start.ArgumentList.Add(name);
        }

        if (host is not null)
        {
            start.ArgumentList.Add("--host");
            start.ArgumentList.Add(host);
        }

        var process = Process.Start(start) ?? throw new InvalidOperationException("The proxy did not start.");
        var running = new RunningProxy(process, port);
        var serving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.OutputDataReceived += (_, line) => running.Heard(line.Data, serving);
        process.ErrorDataReceived += (_, line) => running.Heard(line.Data, null);
        process.EnableRaisingEvents = true;
        process.Exited += (_, _) => serving.TrySetResult();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!serving.Task.Wait(StartTimeout) || process.HasExited)
        {
            running.Dispose();
            throw new InvalidOperationException($"The proxy does not serve: {running.Said}");
        }

        return running;
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
        }

        _process.WaitForExit();
        _process.Dispose();
    }

    // The bruinet command line, built beside these tests in the same configuration.
    private static string Bruinet
    {
        get
        {
            var configuration = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)).Parent!.Name;
            return Path.Combine(Repository.Root, "tools", "Bruinet.Cli", "bin", configuration, "net10.0", "bruinet.dll");
        }
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private void Heard(string? line, TaskCompletionSource? serving)
    {
        if (line is null)
        {
            return;
        }

        lock (_said)
        {
            _said.AppendLine(line);
        }

        if (serving is not null && line.Contains(" on http://", StringComparison.Ordinal))
        {
            serving.TrySetResult();
        }
    }
}
