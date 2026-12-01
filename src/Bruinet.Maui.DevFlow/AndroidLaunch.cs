using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Xml.Linq;
using Bruinet.Core.Exceptions;

namespace Bruinet.Maui.DevFlow;

/// <summary>
/// An Android app the runner launched over adb: installed, started by its launcher activity with the
/// launch settings as string extras (as the Appium runner passes them), and its agent's port on the
/// device forwarded to a free port here, which the agent's loopback-only server needs.
/// </summary>
internal sealed class AndroidLaunch : ILaunchedApp
{
    private readonly string _adb;
    private readonly string[] _device;
    private readonly string _package;

    private AndroidLaunch(string adb, string[] device, string package, int agentPort)
    {
        _adb = adb;
        _device = device;
        _package = package;
        AgentPort = agentPort;
    }

    /// <summary>The APKs this process installed, so a relaunch does not install one again.</summary>
    internal static ApkInstalls Installs { get; } = new();

    /// <summary>The port here that reaches the app's agent on the device.</summary>
    public int AgentPort { get; }

    /// <summary>Installs <paramref name="apk"/>, starts <paramref name="package"/> and forwards its agent's port.</summary>
    /// <param name="apk">The APK, built with the agent.</param>
    /// <param name="package">The app's package.</param>
    /// <param name="serial">The device or emulator, as adb lists it; null for the only one.</param>
    /// <param name="devicePort">The agent's port on the device: 9223 unless the app was built for another.</param>
    /// <param name="settings">The launch settings, passed as string extras.</param>
    public static AndroidLaunch Start(
        string apk, string package, string? serial, int devicePort, IReadOnlyDictionary<string, string> settings)
    {
        var adb = Adb();
        string[] device = string.IsNullOrWhiteSpace(serial) ? [] : ["-s", serial];

        // -g grants the runtime permissions, as Appium's autoGrantPermissions does: a permission prompt
        // is the system's, outside the agent's tree, and would cover the app.
        // Once per device and APK in a run: a reinstall drops the app's compiled code, which makes each
        // launch a cold start slow enough for Android to stop the app as not responding.
        if (Installs.ShouldInstall(serial, apk))
        {
            Run(adb, [.. device, "install", "-r", "-g", apk], TimeSpan.FromMinutes(3));
            Installs.Installed(serial, apk);
        }

        Run(adb, [.. device, "shell", "am", "force-stop", package]);

        // Bruinet's bridge, asked for as Android allows (an app is given no environment variables):
        // the app's Debug build reads this property at start; a launch setting of 0 leaves it off.
        var bridge = settings.TryGetValue("BRUINET_UIA_BRIDGE", out var asked) ? asked : "1";
        Run(adb, [.. device, "shell", "setprop", "debug.bruinet.bridge", bridge == "1" ? "1" : "0"]);

        // MAUI hashes the activity's name, so it is asked for rather than written down.
        var activity = Run(adb, [.. device, "shell", "cmd", "package", "resolve-activity", "--brief",
                "-a", "android.intent.action.MAIN", "-c", "android.intent.category.LAUNCHER", package])
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault(line => line.Contains('/', StringComparison.Ordinal))
            ?? throw new BruinetException($"'{package}' has no launcher activity on the device. Is the APK installed?");

        // A system activity the app opened (a picker, a prompt) outlives force-stop on top of the app's
        // task, and a plain start would land on it without starting the app; the launch clears the task.
        List<string> start = [.. device, "shell", "am", "start", "-W", "--activity-clear-task", "-n", activity];
        foreach (var (name, value) in settings)
        {
            if (value.Any(c => char.IsWhiteSpace(c) || c is '"' or '\''))
                throw new ArgumentException($"Launch setting '{name}' cannot travel as an Android extra: its value has whitespace or quotes.");
            start.AddRange(["--es", name, value]);
        }

        Run(adb, start);

        var hostPort = LaunchedApp.FreePort();
        Run(adb, [.. device, "forward", $"tcp:{hostPort}", $"tcp:{devicePort}"]);
        return new AndroidLaunch(adb, device, package, hostPort);
    }

    /// <summary>The app's process id on the device; 0 while it is not running.</summary>
    public int ProcessId
    {
        get
        {
            try
            {
                return int.TryParse(Run(_adb, [.. _device, "shell", "pidof", _package]).Trim().Split(' ')[0], NumberStyles.None,
                    CultureInfo.InvariantCulture, out var pid) ? pid : 0;
            }
            catch (BruinetException)
            {
                // pidof fails when nothing runs under the package.
                return 0;
            }
        }
    }

    public bool HasExited => ProcessId == 0;

    public string ExitDescription => $"'{_package}' stopped on the device";

    /// <summary>The screen as UiAutomator sees it: what the agent's tree leaves out, an alert among it.</summary>
    public XDocument DumpScreen()
    {
        const string file = "/data/local/tmp/bruinet-screen.xml";
        Run(_adb, [.. _device, "shell", "uiautomator", "dump", file], TimeSpan.FromSeconds(20));
        return XDocument.Parse(Run(_adb, [.. _device, "exec-out", "cat", file]));
    }

    /// <summary>A tap at a point of the screen, in its pixels: touch input, as the Appium runner's.</summary>
    public void Tap(int x, int y)
        => Run(_adb, [.. _device, "shell", "input", "tap", x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture)]);

    /// <summary>The device's locale (<c>en-US</c>): the one set for it, else the one it was built with; null when neither says.</summary>
    public string? Locale()
    {
        foreach (var property in new[] { "persist.sys.locale", "ro.product.locale" })
        {
            var value = Run(_adb, [.. _device, "shell", "getprop", property]).Trim();
            if (value.Length > 0)
                return value;
        }

        return null;
    }

    /// <summary>
    /// A drag from one point of the screen to another, in its pixels, that stops before the finger lifts:
    /// the content moves the distance dragged and does not fling on, so no row passes unseen.
    /// </summary>
    /// <remarks>
    /// The first move is short: where the finger lands on a tappable child, the list takes the touch over
    /// on that move and does not scroll by it, so a single long move would leave the list where it was.
    /// </remarks>
    public void Drag(int fromX, int fromY, int toX, int toY)
    {
        var (startX, startY) = (fromX + (toX - fromX) / 10, fromY + (toY - fromY) / 10);
        Run(_adb, [.. _device, "shell", string.Create(CultureInfo.InvariantCulture,
            $"input motionevent DOWN {fromX} {fromY}; input motionevent MOVE {startX} {startY}; input motionevent MOVE {toX} {toY}; sleep 0.2; input motionevent UP {toX} {toY}")]);
    }

    /// <summary>A swipe from one point of the screen to another, in its pixels: touch input, as the Appium runner's.</summary>
    public void Swipe(int fromX, int fromY, int toX, int toY, int durationMs = 300)
        => Run(_adb, [.. _device, "shell", "input", "swipe",
            fromX.ToString(CultureInfo.InvariantCulture), fromY.ToString(CultureInfo.InvariantCulture),
            toX.ToString(CultureInfo.InvariantCulture), toY.ToString(CultureInfo.InvariantCulture),
            durationMs.ToString(CultureInfo.InvariantCulture)]);

    /// <summary>Types into the focused field, as keys; adb's input takes a space as <c>%s</c>.</summary>
    public void Type(string text)
    {
        if (text.Length > 0)
            Run(_adb, [.. _device, "shell", "input", "text", text.Replace("%", "\\%", StringComparison.Ordinal).Replace(" ", "%s", StringComparison.Ordinal)]);
    }

    /// <summary>The device's Back key: the app's popups, sheets and pages take it as a user's back.</summary>
    public void Back() => Run(_adb, [.. _device, "shell", "input", "keyevent", "KEYCODE_BACK"]);

    /// <summary>Deletes <paramref name="count"/> characters before the cursor, as the Delete key does.</summary>
    public void Delete(int count)
    {
        if (count <= 0)
            return;
        Run(_adb, [.. _device, "shell", "input", "keyevent", "--longpress", "KEYCODE_MOVE_END"]);
        Run(_adb, [.. _device, "shell", "input", "keyevent", .. Enumerable.Repeat("KEYCODE_DEL", count)]);
    }

    public void Dispose()
    {
        try
        {
            Run(_adb, [.. _device, "shell", "am", "force-stop", _package]);
            Run(_adb, [.. _device, "forward", "--remove", $"tcp:{AgentPort}"]);
        }
        catch (Exception error) when (error is BruinetException or Win32Exception)
        {
            // The device has gone: there is nothing left to stop.
        }
    }

    // adb from the SDK the environment names, else the default SDK place, else the PATH.
    private static string Adb()
    {
        foreach (var sdk in new[]
                 {
                     Environment.GetEnvironmentVariable("ANDROID_HOME"),
                     Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk"),
                 })
        {
            if (string.IsNullOrWhiteSpace(sdk))
                continue;
            var adb = Path.Combine(sdk, "platform-tools", OperatingSystem.IsWindows() ? "adb.exe" : "adb");
            if (File.Exists(adb))
                return adb;
        }

        return "adb";
    }

    private static string Run(string adb, IReadOnlyList<string> arguments, TimeSpan? timeout = null)
    {
        var start = new ProcessStartInfo(adb)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start) ?? throw new BruinetException($"adb did not start: {adb}");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeout ?? TimeSpan.FromSeconds(60)))
        {
            process.Kill(entireProcessTree: true);
            throw new BruinetException($"adb {string.Join(' ', arguments)} did not finish in time.");
        }

        if (process.ExitCode != 0)
            throw new BruinetException($"adb {string.Join(' ', arguments)} failed: {error.Result.Trim()} {output.Result.Trim()}".Trim());
        return output.Result;
    }
}

/// <summary>
/// Which APK each device was given by this process, by the file's path, size and write time: an APK
/// built again is installed again.
/// </summary>
internal sealed class ApkInstalls
{
    private readonly Dictionary<string, string> _installed = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    /// <summary>Whether <paramref name="apk"/> must be installed on the device <paramref name="serial"/> names.</summary>
    public bool ShouldInstall(string? serial, string apk)
    {
        lock (_gate)
            return !_installed.TryGetValue(serial ?? string.Empty, out var given) || given != Identity(apk);
    }

    /// <summary>Records that the device <paramref name="serial"/> names now has <paramref name="apk"/>.</summary>
    public void Installed(string? serial, string apk)
    {
        lock (_gate)
            _installed[serial ?? string.Empty] = Identity(apk);
    }

    private static string Identity(string apk)
    {
        var file = new FileInfo(apk);
        return FormattableString.Invariant($"{file.FullName}|{file.Length}|{file.LastWriteTimeUtc.Ticks}");
    }
}
