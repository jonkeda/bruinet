using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// A program a migration's settings name by its command line: run in the folder that holds the record, with no input,
// its output passed on. Stopped with everything it started.
internal sealed class AppProcess : IDisposable
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(30);

    private readonly Process _process;

    private AppProcess(Process process, string program) => (_process, Program) = (process, program);

    public string Program { get; }

    public int ExitCode => _process.ExitCode;

    /// <summary>Starts the program; its output goes where this process's goes, or nowhere when <paramref name="quiet"/>.</summary>
    public static AppProcess Start(IReadOnlyList<string> words, string folder, IReadOnlyDictionary<string, string?> environment, bool quiet = false)
    {
        var process = Launch(words, folder, environment, redirect: quiet);
        if (quiet)
        {
            // Read and dropped, so a program that says much is never held up by a full pipe.
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        return new(process, words[0]);
    }

    /// <summary>Runs a command line of the settings to its end, its output passed on.</summary>
    public static async Task<int> RunAsync(CommandLine line, MigrationSettings settings, IReadOnlyDictionary<string, string?> environment, CancellationToken cancel)
    {
        using var process = Start(MigrationSettings.Filled(line, settings.Values()), settings.Folder, environment);
        return await process.WaitAsync(cancel).ConfigureAwait(false);
    }

    /// <summary>Runs a command line of the settings to its end and gives what it said, on both streams.</summary>
    public static Task<(int Exit, string Said)> ReadAsync(CommandLine line, MigrationSettings settings, IReadOnlyDictionary<string, string?> environment, CancellationToken cancel)
        => ReadAsync(MigrationSettings.Filled(line, settings.Values()), settings.Folder, environment, cancel);

    /// <summary>Runs a program to its end in a folder and gives what it said, on both streams.</summary>
    public static async Task<(int Exit, string Said)> ReadAsync(IReadOnlyList<string> words, string folder, IReadOnlyDictionary<string, string?> environment, CancellationToken cancel)
    {
        using var process = Launch(words, folder, environment, redirect: true);
        var said = new StringBuilder();
        process.OutputDataReceived += (_, data) => Add(said, data.Data);
        process.ErrorDataReceived += (_, data) => Add(said, data.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            await process.WaitForExitAsync(cancel).ConfigureAwait(false);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }

        lock (said)
        {
            return (process.ExitCode, said.ToString());
        }
    }

    /// <summary>A port nobody listens on now, on the loopback address.</summary>
    public static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>
    /// Asks <paramref name="ready"/> until it answers: with <paramref name="status"/> when one is given, else with any
    /// answer at all (an app with no page there yet answers 404). Null when it did; else what went wrong, as the end of a
    /// sentence. A host start-up loop: there is nothing to wait on but the answer.
    /// </summary>
    public async Task<string?> WaitReadyAsync(Uri ready, int? status, TimeSpan timeout, CancellationToken cancel)
    {
        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < timeout)
        {
            if (_process.HasExited)
            {
                return $"stopped before it answered (exit {_process.ExitCode}).";
            }

            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            attempt.CancelAfter(timeout - clock.Elapsed);
            try
            {
                using var answer = await client.GetAsync(ready, attempt.Token).ConfigureAwait(false);
                if (status is null || (int)answer.StatusCode == status)
                {
                    return null;
                }
            }
            catch (HttpRequestException)
            {
                // Not listening yet.
            }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
            {
                // No answer in the time left.
            }

            await Task.Delay(Poll, cancel).ConfigureAwait(false);
        }

        return $"did not answer {ready} in {timeout.TotalSeconds:0} seconds.";
    }

    /// <summary>Done when the program stops.</summary>
    public Task ExitedAsync() => _process.WaitForExitAsync();

    public async Task<int> WaitAsync(CancellationToken cancel)
    {
        await _process.WaitForExitAsync(cancel).ConfigureAwait(false);
        return _process.ExitCode;
    }

    /// <summary>Stops the program and everything it started.</summary>
    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit(StopWait);
        }

        _process.Dispose();
    }

    private static Process Launch(IReadOnlyList<string> words, string folder, IReadOnlyDictionary<string, string?> environment, bool redirect)
    {
        var start = new ProcessStartInfo(words[0])
        {
            UseShellExecute = false,
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = redirect,
            RedirectStandardError = redirect,
        };
        foreach (var word in words.Skip(1))
        {
            start.ArgumentList.Add(word);
        }

        foreach (var (name, value) in environment)
        {
            if (value is null)
            {
                // Windows' variables ignore case: every spelling of the name goes.
                foreach (var spelled in start.Environment.Keys.Where(found => string.Equals(found, name, StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    start.Environment.Remove(spelled);
                }
            }
            else
            {
                start.Environment[name] = value;
            }
        }

        var process = Process.Start(start) ?? throw new InvalidOperationException($"{words[0]} did not start.");

        // No input: the program's input is not this command's, which a test run's host closes to stop it.
        process.StandardInput.Close();
        return process;
    }

    private static void Add(StringBuilder said, string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (said)
        {
            said.AppendLine(line);
        }
    }
}
