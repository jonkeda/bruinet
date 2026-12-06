using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Bruinet.Narrator;

/// <summary>
/// A Terminal slide's <c>Run</c>: the command run for real when the video is made, in the script's folder, its output
/// kept as it came. The slide shows each line at the moment it came, a long wait shortened and marked.
/// </summary>
public static class BddSlideRun
{
    /// <summary>The output file in the slide's folder: the command on its first line after <c>&gt; </c>, then what it wrote.</summary>
    public const string OutputName = "run.txt";

    /// <summary>The longest wait between two lines the slide shows; a longer one is shortened to it and marked.</summary>
    public static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(1.5);

    /// <summary>The longest a command may run before it is stopped.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(15);

    /// <summary>The file beside an output that says when each of its lines came, in seconds from the start.</summary>
    /// <param name="outputPath">The output file.</param>
    public static string TimesOf(string outputPath) => outputPath + ".times.json";

    /// <summary>Runs the command in <paramref name="workingFolder"/> and writes what it wrote, with when, into <paramref name="folder"/>.</summary>
    /// <param name="command">The command, as typed in a terminal.</param>
    /// <param name="workingFolder">Where it runs: the script's folder.</param>
    /// <param name="folder">The slide's folder.</param>
    /// <param name="cancellationToken">Stops it.</param>
    /// <returns>The output file, and a warning when the command failed or was stopped; null when it ended well.</returns>
    public static async Task<(string Output, string? Warning)> RunAsync(string command, string workingFolder, string folder, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        Directory.CreateDirectory(folder);
        var info = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", "/d /s /c \"" + command + "\"")
            : new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", command } };
        info.WorkingDirectory = workingFolder;
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        info.UseShellExecute = false;
        info.CreateNoWindow = true;
        info.StandardOutputEncoding = Encoding.UTF8;
        info.StandardErrorEncoding = Encoding.UTF8;
        info.Environment["NO_COLOR"] = "1";

        var lines = new List<(double At, string Text)>();
        var clock = Stopwatch.StartNew();
        using var process = Process.Start(info) ?? throw new InvalidOperationException($"'{command}' did not start.");
        void Take(object sender, DataReceivedEventArgs args)
        {
            if (args.Data is { } text)
            {
                lock (lines)
                {
                    lines.Add((clock.Elapsed.TotalSeconds, text));
                }
            }
        }

        process.OutputDataReceived += Take;
        process.ErrorDataReceived += Take;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Limit);
        string? warning = null;
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                warning = string.Create(CultureInfo.InvariantCulture, $"'{command}' ended with {process.ExitCode}: the slide shows what it wrote.");
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            warning = $"'{command}' ran longer than {Limit.TotalMinutes} minutes and was stopped: the slide shows what it wrote until then.";
        }

        List<(double At, string Text)> taken;
        lock (lines)
        {
            taken = [.. lines];
        }

        // Blank lines before the first line and after the last are not shown, so the times stay with their lines.
        while (taken.Count > 0 && taken[0].Text.Trim().Length == 0)
        {
            taken.RemoveAt(0);
        }

        while (taken.Count > 0 && taken[^1].Text.Trim().Length == 0)
        {
            taken.RemoveAt(taken.Count - 1);
        }

        var output = Path.Combine(folder, OutputName);
        await File.WriteAllTextAsync(output, "> " + command + "\n" + string.Join("\n", taken.Select(line => line.Text)) + "\n", cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(TimesOf(output), JsonSerializer.Serialize(taken.Select(line => Math.Round(line.At, 3)).ToList()), cancellationToken).ConfigureAwait(false);
        return (output, warning);
    }

    /// <summary>When each line of an output came, read from beside it; null for an output written before, with no times.</summary>
    /// <param name="outputPath">The output file.</param>
    public static IReadOnlyList<double>? ReadTimes(string outputPath)
    {
        var path = TimesOf(outputPath);
        return File.Exists(path) ? JsonSerializer.Deserialize<List<double>>(File.ReadAllText(path)) : null;
    }

    /// <summary>
    /// The moments the slide shows the lines at, from the first: each wait as it was, a wait longer than
    /// <see cref="LongestWait"/> shortened to it. With each, how long the wait before it really was when it was shortened.
    /// </summary>
    /// <param name="times">When each line came, in seconds from the start.</param>
    public static IReadOnlyList<(double At, double? Waited)> Shown(IReadOnlyList<double> times)
    {
        ArgumentNullException.ThrowIfNull(times);
        var shown = new List<(double, double?)>();
        var (at, before) = (0.0, 0.0);
        foreach (var time in times)
        {
            var wait = Math.Max(0, time - before);
            var cut = wait > LongestWait.TotalSeconds;
            at += cut ? LongestWait.TotalSeconds : wait;
            shown.Add((Math.Round(at, 3), cut ? Math.Round(wait, 1) : null));
            before = time;
        }

        return shown;
    }
}
