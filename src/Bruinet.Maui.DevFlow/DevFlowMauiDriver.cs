using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Bruinet.Core.Exceptions;
using Bruinet.Core.Locators;
using Bruinet.Maui.Configuration;
using Bruinet.Maui.Enums;
using Bruinet.Maui.Interfaces;

namespace Bruinet.Maui.DevFlow;

/// <summary>
/// Bruinet's MAUI driver over the MauiDevFlow agent the app carries (AD-037):
/// lookup in the app's own visual tree, actions as the agent performs them (a tap invokes, a fill
/// sets the text), navigation through Shell and the navigation stack. The same page objects and
/// controls that drive the app through FlaUI and Appium drive it here.
/// </summary>
/// <remarks>
/// <para>
/// It reports the platform the app runs on and otherwise answers as Windows' UI Automation does,
/// since the agent's tree is like that one: off-screen elements are in it, finding is not seeing.
/// </para>
/// <para>
/// Every lookup reads the whole tree in one call and matches it here, so a page another page covers
/// is left out, as a platform's tree leaves it out. A read is kept for <see cref="SnapshotAge"/> and
/// dropped at every action; the next read waits as long as the last one took.
/// </para>
/// </remarks>
public sealed class DevFlowMauiDriver : IMauiDriver
{
    /// <summary>The agent's port when neither the options nor DevFlow's broker give one.</summary>
    public const int DefaultPort = 9223;

    private const int BrokerPort = 19223;

    // BruinetBridgeGate.EnableVariable: the bridge's run-time switch in the app.
    private const string BridgeVariable = "BRUINET_UIA_BRIDGE";
    private static readonly TimeSpan SnapshotAge = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan MaxReadPause = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LaunchTimeout = TimeSpan.FromSeconds(90);

    private readonly MauiDriverOptions? _options;
    private IDevFlowAgent _agent;
    private ILaunchedApp? _app;
    private DevFlowTree? _snapshot;
    private bool _snapshotNative;
    private long _snapshotAt;
    private TimeSpan _lastReadTook;
    private bool _dialogOpen;
    private bool _disposed;

    internal DevFlowMauiDriver(IDevFlowAgent agent, MauiPlatform platform, ILaunchedApp? app = null, MauiDriverOptions? options = null)
    {
        _agent = agent;
        Platform = platform;
        _app = app;
        _options = options;
        if (agent is DevFlowAgent real && app is not null)
            real.AppGone = () => app.HasExited ? app.ExitDescription : null;
    }

    /// <summary>
    /// Launches the app at <see cref="MauiDriverOptions.AppPath"/> (Windows) and waits for its agent,
    /// or, without an app path, attaches to the app whose agent answers on <see cref="MauiDriverOptions.DevFlowPort"/>.
    /// <c>MauiDriverFactory</c> calls it for <see cref="MauiRunner.DevFlow"/>.
    /// </summary>
    /// <param name="options">The driver options.</param>
    /// <returns>The driver, its agent answering.</returns>
    public static IMauiDriver Start(MauiDriverOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (CanLaunch(options))
        {
            var (agent, app) = Launch(options);
            return new DevFlowMauiDriver(agent, PlatformOf(agent, options.Platform), app, options);
        }

        if (string.IsNullOrWhiteSpace(options.AppPath) || options.DevFlowPort is not null)
            return Attach(options.DevFlowPort ?? DefaultPort, options);

        throw new PlatformNotSupportedException(
            $"The DevFlow runner launches a Windows app, an Android APK and an iOS simulator .app so far. For {options.Platform}, start the app "
            + "built with its DevFlow agent and set BRUINET_DEVFLOW_PORT, so the runner attaches to it.");
    }

    private static bool CanLaunch(MauiDriverOptions options)
        => options.Platform switch
        {
            MauiPlatform.Windows => OperatingSystem.IsWindows() && options.AppPath?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true,
            MauiPlatform.Android => options.AppPath?.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) == true,
            MauiPlatform.iOS => OperatingSystem.IsMacOS()
                                && options.AppPath?.TrimEnd('/').EndsWith(".app", StringComparison.OrdinalIgnoreCase) == true,
            _ => false,
        };

    /// <summary>
    /// Installs and starts the APK on the device or emulator the options name (as for Appium: <c>udid</c>),
    /// forwards the agent's port, and waits for the agent of that process. The package is the one the
    /// Appium options wait for (<c>appPackage</c>, <c>appWaitPackage</c>).
    /// </summary>
    private static (IDevFlowAgent Agent, ILaunchedApp App) LaunchOnAndroid(MauiDriverOptions options)
    {
        var package = (options.AdditionalCapabilities.GetValueOrDefault("appPackage")
                       ?? options.AdditionalCapabilities.GetValueOrDefault("appWaitPackage")) as string
                      ?? throw new ArgumentException(
                          "The DevFlow runner needs the app's package to start it on Android: set appPackage or appWaitPackage in the options.");
        var serial = options.Udid ?? options.AdditionalCapabilities.GetValueOrDefault("udid") as string;

        var app = AndroidLaunch.Start(options.AppPath!, package, serial, options.DevFlowPort ?? DefaultPort, options.LaunchSettings);
        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < LaunchTimeout)
        {
            var agent = new DevFlowAgent(app.AgentPort);
            var status = agent.Status();
            if (status is { Running: true } && (status.App?.PackageId == package || status.App?.ProcessId == app.ProcessId))
                return (agent, app);
            agent.Dispose();

            // Android stops an app that does not finish starting in time, silently while error dialogs
            // are hidden: its agent will not come, so the launch fails now rather than at the timeout.
            if (app.HasExited)
            {
                app.Dispose();
                throw new BruinetException(
                    $"{app.ExitDescription} {deadline.Elapsed.TotalSeconds:0} s after it started, before its DevFlow agent answered. "
                    + "A start that takes too long is stopped as not responding: see adb logcat for 'ANR in'.");
            }

            Thread.Sleep(500);
        }

        app.Dispose();
        throw new BruinetException(
            $"'{package}' started, and its DevFlow agent did not answer within {LaunchTimeout.TotalSeconds:0} s on the forwarded port. "
            + "Was the APK built with -p:BruinetDevFlow=true (builder.AddMauiDevFlowAgent())?");
    }

    private static DevFlowMauiDriver Attach(int port, MauiDriverOptions options)
    {
        var agent = new DevFlowAgent(port);
        if (agent.Status() is not { Running: true })
        {
            agent.Dispose();
            throw new BruinetException(
                $"No DevFlow agent answers on port {port}. Start the app built with its agent "
                + "(builder.AddMauiDevFlowAgent()), or set APPIUM_APP_PATH so the runner launches it.");
        }

        return new DevFlowMauiDriver(agent, PlatformOf(agent, options.Platform), app: null, options);
    }

    /// <summary>
    /// Launches the app with a free port of its own in <c>BRUINET_DEVFLOW_PORT</c> (unless the options
    /// name one), so two apps of one run do not share 9223, and waits for the agent of that process:
    /// on that port, on the one DevFlow's broker gave it, or on 9223 for an app that does not read the variable.
    /// </summary>
    private static (IDevFlowAgent Agent, ILaunchedApp App) Launch(MauiDriverOptions options)
    {
        var appPath = options.AppPath!;
        if (!File.Exists(appPath) && !(options.Platform == MauiPlatform.iOS && Directory.Exists(appPath)))
            throw new FileNotFoundException($"The app to launch is not there. Build it with -p:BruinetDevFlow=true: {appPath}", appPath);
        if (options.Platform == MauiPlatform.Android)
            return LaunchOnAndroid(options);

        var asked = options.DevFlowPort ?? LaunchedApp.FreePort();
        var environment = new Dictionary<string, string>(options.LaunchSettings, StringComparer.Ordinal)
        {
            [LaunchedApp.PortVariable] = asked.ToString(CultureInfo.InvariantCulture),
        };

        // Turns the app's Bruinet bridge on, as the FlaUI runner does; a launch setting may turn it off.
        environment.TryAdd(BridgeVariable, "1");
        if (!string.IsNullOrWhiteSpace(options.Placement))
            environment["BRUINET_AUT_PLACE"] = options.Placement;

        ILaunchedApp app = options.Platform == MauiPlatform.iOS
            ? IosLaunch.Start(appPath, options.Udid ?? options.AdditionalCapabilities.GetValueOrDefault("udid") as string, environment)
            : LaunchedApp.Start(appPath, environment, LaunchTimeout);
        var deadline = Stopwatch.StartNew();
        string? lastWrongApp = null;
        while (deadline.Elapsed < LaunchTimeout)
        {
            if (app.HasExited)
                throw new BruinetException($"{app.ExitDescription} before its DevFlow agent answered: {appPath}");

            foreach (var port in new[] { asked, BrokerPortOf(app.ProcessId) ?? asked, DefaultPort }.Distinct())
            {
                var agent = new DevFlowAgent(port);
                var status = agent.Status();
                if (status is { Running: true } && status.App?.ProcessId == app.ProcessId)
                    return (agent, app);
                if (status?.App?.ProcessId is { } other && other != app.ProcessId && port == asked)
                    lastWrongApp = $"port {port} answers for another app ({status.App.Name}, process {other})";
                agent.Dispose();
            }

            Thread.Sleep(250);
        }

        app.Dispose();
        throw new BruinetException(
            $"The app's DevFlow agent did not answer within {LaunchTimeout.TotalSeconds:0} s. "
            + (lastWrongApp is null
                ? "Was it built with -p:BruinetDevFlow=true (builder.AddMauiDevFlowAgent())?"
                : $"Its port is taken: {lastWrongApp}. Close that app, or give this one another port (BRUINET_DEVFLOW_PORT)."));
    }

    /// <summary>The port DevFlow's broker gave the agent of process <paramref name="processId"/>, when a broker runs.</summary>
    private static int? BrokerPortOf(int processId)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(500) };
            var json = http.GetStringAsync(new Uri($"http://127.0.0.1:{BrokerPort}/api/agents")).GetAwaiter().GetResult();
            using var agents = JsonDocument.Parse(json);
            if (agents.RootElement.ValueKind != JsonValueKind.Array)
                return null;
            foreach (var agent in agents.RootElement.EnumerateArray())
            {
                if (agent.TryGetProperty("processId", out var pid) && pid.TryGetInt32(out var id) && id == processId
                    && agent.TryGetProperty("port", out var port) && port.TryGetInt32(out var number))
                    return number;
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            // No broker: the agent serves on its own port.
        }

        return null;
    }

    private static MauiPlatform PlatformOf(IDevFlowAgent agent, MauiPlatform asked)
        => agent.Status()?.Device?.Platform?.ToLowerInvariant() switch
        {
            "winui" or "windows" => MauiPlatform.Windows,
            "android" => MauiPlatform.Android,
            "ios" => MauiPlatform.iOS,
            _ => asked,
        };

    internal IDevFlowAgent Agent => _agent;

    #region Lookup

    /// <summary>
    /// The app's tree as it is now, read at most <see cref="SnapshotAge"/> ago and not since an action.
    /// Native nodes (a dialog, on Windows) cost four times a plain read, so they are read only when a
    /// dialog is asked for (<paramref name="dialogs"/>), and while one is open.
    /// </summary>
    internal DevFlowTree Snapshot(bool dialogs = false)
    {
        var native = dialogs || _dialogOpen;
        if (_snapshot is null || (native && !_snapshotNative) || Stopwatch.GetElapsedTime(_snapshotAt) > SnapshotAge)
        {
            // The agent walks the tree on the app's UI thread: a wait that read again at once would
            // hold that thread, and the app could not draw, navigate or take input (an ANR on Android).
            // The next read waits as long as the last one took, so the app keeps at least half the thread.
            var rest = _lastReadTook - Stopwatch.GetElapsedTime(_snapshotAt);
            if (_snapshotAt != 0 && rest > TimeSpan.Zero)
                Thread.Sleep(rest < MaxReadPause ? rest : MaxReadPause);

            var started = Stopwatch.GetTimestamp();
            var windows = _agent.Tree(native);
            if (native && (AndroidAlert() ?? IosAlert()) is { } alert)
                windows = [.. windows, alert];
            _snapshot = new DevFlowTree(windows, modalsCover: Platform != MauiPlatform.Windows);
            _snapshotNative = native;
            _snapshotAt = Stopwatch.GetTimestamp();
            _lastReadTook = Stopwatch.GetElapsedTime(started, _snapshotAt);
            if (native)
                _dialogOpen = _snapshot.ActiveDialog() is not null;
        }

        return _snapshot;
    }

    /// <summary>
    /// The alert on an Android screen, which the agent's tree does not show, read from a UiAutomator
    /// dump (<see cref="AndroidDialogs"/>). A dump takes a second or two, so it is taken only when the
    /// app's bridge says an alert is open, or when the app cannot say.
    /// </summary>
    private Microsoft.Maui.DevFlow.Driver.ElementInfo? AndroidAlert()
    {
        if (_app is not AndroidLaunch android)
            return null;

        var asked = _agent.BridgeExchange(null, "CurrentAlert");
        if (asked.Declared && asked.Delivered && asked.Value.Length == 0)
            return null;

        return AndroidDialogs.Read(android.DumpScreen());
    }

    /// <summary>
    /// The alert on an iOS screen, which the agent's tree does not show either, as the app's bridge
    /// describes it (<see cref="IosDialogs"/>). On iOS only: the route answers there alone.
    /// </summary>
    private Microsoft.Maui.DevFlow.Driver.ElementInfo? IosAlert()
        => Platform == MauiPlatform.iOS ? IosDialogs.Read(_agent.Alert()) : null;

    /// <summary>Whether <paramref name="id"/> is a node of an alert read outside the agent's tree (Android or iOS).</summary>
    internal static bool IsNativeDialogNode(string? id) => AndroidDialogs.IsDialogNode(id) || IosDialogs.IsDialogNode(id);

    /// <summary>A press of an alert's button: a tap over adb on Android, through the app's bridge on iOS.</summary>
    internal void TapNativeDialog(Microsoft.Maui.DevFlow.Driver.ElementInfo node)
    {
        if (IosDialogs.IsDialogNode(node.Id))
        {
            IosDialogAct(new { action = "press", button = node.Text }, $"press '{node.Text}' on the alert");
            return;
        }

        TapAndroidDialog(node);
    }

    /// <summary>Types into an alert's field: over adb on Android, through the app's bridge on iOS.</summary>
    internal void TypeIntoNativeDialog(Microsoft.Maui.DevFlow.Driver.ElementInfo field, string text, bool replace)
    {
        if (IosDialogs.IsDialogNode(field.Id))
        {
            IosDialogAct(new { action = "fill", text, replace }, "type into the alert");
            return;
        }

        TypeIntoAndroidDialog(field, text, replace);
    }

    private void IosDialogAct(object request, string what)
    {
        var answer = _agent.Alert(request);
        using (var json = answer is null ? null : JsonDocument.Parse(answer))
        {
            if (json is null || !json.RootElement.TryGetProperty("delivered", out var delivered) || !delivered.GetBoolean())
            {
                var reason = json?.RootElement.TryGetProperty("reason", out var why) == true ? why.GetString() : "the app has no alert route";
                throw new BruinetException($"Could not {what}: {reason}.");
            }
        }

        Changed();
        Settle();
    }

    /// <summary>Whether lists here scroll by touch: on Android, where the agent's scroll moves no list.</summary>
    internal bool SwipesLists => _app is AndroidLaunch;

    /// <summary>
    /// A swipe over a list on Android, over adb: forward moves the content on (the finger goes up). The
    /// agent's jump to an index does not count as the user's scroll, so a paging list's
    /// RemainingItemsThreshold fires only on this, and its scroll by an amount moves no Android list.
    /// </summary>
    internal void SwipeList(Microsoft.Maui.DevFlow.Driver.ElementInfo list, bool forward)
    {
        if (_app is not AndroidLaunch android || list.WindowBounds is not { Width: > 0, Height: > 0 } bounds)
            return;

        // The agent's bounds are in device-independent units; adb's input is in pixels.
        var scale = ScreenPixelsPerUnit;
        var x = (int)((bounds.X + bounds.Width / 2) * scale);
        var low = (int)((bounds.Y + bounds.Height * 0.8) * scale);
        var high = (int)((bounds.Y + bounds.Height * 0.2) * scale);
        android.Swipe(x, forward ? low : high, x, forward ? high : low);
        Changed();
        Settle();
    }

    /// <summary>
    /// A step over a list on Android: a drag over most of the list that stops before the finger lifts, so
    /// every row it passes is in view before or after it. The
    /// agent's jump to an index realizes a screen of new rows at once, which held a heavy list's UI thread
    /// for 12 s where a finger's drag over the same rows takes about 1.
    /// </summary>
    internal void DragList(Microsoft.Maui.DevFlow.Driver.ElementInfo list)
    {
        if (_app is not AndroidLaunch android || list.WindowBounds is not { Width: > 0, Height: > 0 } bounds)
            return;

        var scale = ScreenPixelsPerUnit;
        var x = (int)((bounds.X + bounds.Width / 2) * scale);
        android.Drag(x, (int)((bounds.Y + bounds.Height * 0.85) * scale), x, (int)((bounds.Y + bounds.Height * 0.15) * scale));
        Changed();
        Settle();
    }

    /// <inheritdoc />
    /// <remarks>The agent's bounds are device-independent units; on Android adb works in pixels.</remarks>
    public double ScreenPixelsPerUnit
        => _app is not AndroidLaunch ? 1.0
            : _density ??= _agent.Status()?.Device?.DisplayDensity is > 0 and var density ? density : 1;

    private double? _density;

    /// <summary>A tap on a node of an Android alert, over adb.</summary>
    internal void TapAndroidDialog(Microsoft.Maui.DevFlow.Driver.ElementInfo node)
    {
        var (x, y) = AndroidDialogs.Centre(node);
        ((AndroidLaunch)_app!).Tap(x, y);
        Changed();
        Settle();
    }

    /// <summary>Types into an Android alert's field over adb: tapped first, its text replaced or appended to.</summary>
    internal void TypeIntoAndroidDialog(Microsoft.Maui.DevFlow.Driver.ElementInfo field, string text, bool replace)
    {
        var android = (AndroidLaunch)_app!;
        var (x, y) = AndroidDialogs.Centre(field);
        android.Tap(x, y);
        if (replace)
            android.Delete(field.Text?.Length ?? 0);
        android.Type(text);
        Changed();
    }

    /// <summary>
    /// A list row's item index, as UI Automation's <c>PositionInSet</c> gives it on Windows: asked of the
    /// app's bridge once per tree read and list, and matched to the agent's ids, which are made from
    /// each element's <c>Element.Id</c> (its AutomationId, with the id's first 8 hex digits where the
    /// AutomationId repeats; the first 12 without one). Null without a bridge, or for a row it cannot place.
    /// </summary>
    internal int? RowIndex(DevFlowNode row)
    {
        if (row.Parent is not { } list || !DevFlowLocators.IsItemsView(list) || ListAutomationId(list) is not { } listId)
            return null;

        var tree = Snapshot();
        if (!_rowIndexes.TryGetValue(tree, out var byList))
        {
            byList = [];
            _rowIndexes.Clear();
            _rowIndexes[tree] = byList;
        }

        if (!byList.TryGetValue(list.Id, out var indexes))
            byList[list.Id] = indexes = MatchRows(list, _agent.Rows(listId));
        return indexes.TryGetValue(row.Id, out var index) && index >= 0 ? index : null;
    }

    /// <summary>
    /// Whether a list row is a container still showing an item the list no longer has, as the app's
    /// bridge says: left out of lookups, as a platform tree drops the removed item's row.
    /// </summary>
    internal bool IsRemovedRow(DevFlowNode row)
    {
        if (row.Parent is not { } list || !DevFlowLocators.IsItemsView(list) || ListAutomationId(list) is null)
            return false;
        _ = RowIndex(row);
        // Also a row the app no longer lists, though it answered for the list: on Android a removed
        // item's row stays in the tree while it animates out, after the count has changed.
        return _rowIndexes.TryGetValue(Snapshot(), out var byList) && byList.TryGetValue(list.Id, out var indexes)
               && indexes.ContainsKey(Answered)
               && (!indexes.TryGetValue(row.Id, out var index) || index == -2);
    }

    // The id the app's bridge finds a list by: a list a control wraps without one (MauiCore's
    // PageableCollectionView) goes by its nearest named ancestor, which the bridge resolves to the list inside.
    internal static string? ListAutomationId(DevFlowNode list)
    {
        for (var node = list; node is not null; node = node.Parent)
        {
            if (node.AutomationId is { Length: > 0 } id)
                return id;
        }

        return null;
    }

    // In a list's matched rows: the app's bridge answered for that list.
    private const string Answered = "\u0000answered";

    private readonly Dictionary<DevFlowTree, Dictionary<string, Dictionary<string, int>>> _rowIndexes = [];

    /// <summary>
    /// Taps the node through the app's bridge when its tap is a platform behavior's (the toolkit's
    /// TouchBehavior), which the agent's tap never reaches. The bridge finds the node's view by its
    /// AutomationId and the <c>Element.Id</c> start the agent's id carries, or for the bare AutomationId
    /// (the first view the agent met with it) by none of the starts its namesakes carry. With
    /// <paramref name="longPress"/> it runs the behavior's long-press command instead.
    /// </summary>
    internal BridgeAnswer TapBehavior(DevFlowNode node, bool longPress = false)
    {
        var prefix = ElementIdPrefix(node);
        if (prefix is null && node.AutomationId is not { Length: > 0 })
            return BridgeAnswer.None("the node has neither an AutomationId nor an element id");

        var exclude = prefix is not null ? [] : Snapshot().All
            .Where(other => other.AutomationId == node.AutomationId && other.Id != node.Id)
            .Select(ElementIdPrefix)
            .OfType<string>()
            .ToList();
        return _agent.TapBehavior(node.AutomationId is { Length: > 0 } ? node.AutomationId : null, prefix, exclude, longPress);
    }

    /// <summary>Opens a SwipeView node on a side through the app's bridge, by the <c>Element.Id</c> start its id carries.</summary>
    internal BridgeAnswer OpenSwipe(DevFlowNode swipeView, string side)
        => ElementIdPrefix(swipeView) is { } prefix
            ? _agent.OpenSwipe(prefix, side)
            : BridgeAnswer.None("the SwipeView's id carries no element id");

    // The start of the view's Element.Id (lowercase hex) the agent's id carries: all of a 12-digit id
    // (a view without an AutomationId) or the 8 digits after an AutomationId's '_'; none for the bare
    // AutomationId, the first view the agent met with it.
    private static string? ElementIdPrefix(DevFlowNode node) => ElementIdPrefix(node.Id, node.AutomationId);

    private static string? ElementIdPrefix(string id, string? automationId)
    {
        if (id.Length == 12 && automationId is null)
            return id;
        // Only the 8 digits the agent adds after the AutomationId: an AutomationId may itself end in
        // '_' and 8 hex digits (a date such as _20261123), which is then the bare AutomationId.
        var tail = id[^Math.Min(id.Length, 8)..];
        return automationId is { Length: > 0 } && id.Length == automationId.Length + 9
               && id.StartsWith(automationId + "_", StringComparison.Ordinal) && tail.All(char.IsAsciiHexDigitLower)
            ? tail
            : null;
    }

    private static Dictionary<string, int> MatchRows(DevFlowNode list, IReadOnlyList<(string ElementId, string? AutomationId, int Index)>? rows)
    {
        var matched = new Dictionary<string, int>(StringComparer.Ordinal);
        if (rows is null)
            return matched;
        matched[Answered] = 0;

        var left = rows.ToList();
        // Every child the agent lists claims its row by id, also one the tree leaves out (a container
        // iOS keeps without bounds), so that a bare AutomationId is not left two rows to choose from.
        foreach (var row in list.Info.Children ?? [])
        {
            if (ElementIdPrefix(row.Id, row.AutomationId) is not { } prefix)
                continue;

            var found = left.FindIndex(candidate => candidate.ElementId.StartsWith(prefix, StringComparison.Ordinal));
            if (found >= 0)
            {
                matched[row.Id] = left[found].Index;
                left.RemoveAt(found);
            }
        }

        var plain = list.Children.Where(row => ElementIdPrefix(row) is null).ToList();

        // A row whose id is its bare AutomationId (the first the agent met with it) takes the one row
        // left with that AutomationId; where several are left (iOS keeps realized cells off screen), the
        // one whose index follows the row before it or precedes the row after it.
        var children = list.Children.ToList();
        foreach (var row in plain)
        {
            var same = left.Where(candidate => candidate.AutomationId == row.AutomationId).ToList();
            // Candidates with one index are alike: group headers (-1), of which iOS also keeps one it
            // made only to measure, outside the agent's tree, and which no neighbour's index tells apart.
            if (same.Count > 1 && same.All(candidate => candidate.Index == same[0].Index))
                same = [same[0]];
            if (same.Count > 1)
            {
                var at = children.IndexOf(row);
                int? before = at > 0 && matched.TryGetValue(children[at - 1].Id, out var b) && b >= 0 ? b + 1 : null;
                int? after = at + 1 < children.Count && matched.TryGetValue(children[at + 1].Id, out var a) && a >= 0 ? a - 1 : null;
                same = same.Where(candidate => candidate.Index == before || candidate.Index == after).ToList();
            }

            if (same.Count == 1)
            {
                matched[row.Id] = same[0].Index;
                left.Remove(same[0]);
            }
        }

        return matched;
    }

    /// <summary>The popup page on top, a child of the main window the app's bridge names a popup, or null.</summary>
    internal DevFlowNode? TopPopup()
    {
        if (Snapshot().MainWindow is not { } window || _agent.Popups() is not { Count: > 0 } popups)
            return null;

        return window.Children.LastOrDefault(page => page.Shown
            && ElementIdPrefix(page) is { } prefix && popups.Any(id => id.StartsWith(prefix, StringComparison.Ordinal)));
    }

    /// <summary>Drops the kept tree: the app changes after an action.</summary>
    internal void Changed() => _snapshot = null;

    public IReadOnlyList<IMauiElement> FindElements(Locator locator)
    {
        ArgumentNullException.ThrowIfNull(locator);
        var tree = Snapshot();
        return tree.Windows.SelectMany(window => Find(window, locator)).ToList();
    }

    internal IReadOnlyList<IMauiElement> Find(DevFlowNode root, Locator locator, bool includeHidden = false, string? rowKey = null)
    {
        var found = DevFlowLocators.Match(root, locator, _agent.QueryCss)
            .Where(node => includeHidden || node.Shown && !IsRemovedRow(node))
            .Select(node => (IMauiElement)new DevFlowMauiElement(this, node.Id, rowKey))
            .ToList();

        // A media element's transport controls, which the platform draws outside the agent's tree,
        // stand in under WinUI's ids for the media elements on screen (DevFlowMediaPart). See AD-037.
        if (found.Count == 0 && locator is { Strategy: LocatorStrategy.AutomationId, Parent: null }
            && DevFlowMediaPart.Parts.Contains(locator.Value))
        {
            return root.DescendantsAndSelf()
                .Where(node => node.Type == "MediaElement" && (includeHidden || node.Shown))
                .Select(node => (IMauiElement)new DevFlowMediaPart(this, node.Id, locator.Value))
                .ToList();
        }

        return found;
    }

    #endregion

    #region Session, platform, the app

    public void Close() => Quit();

    public void Quit()
    {
        if (_disposed)
            return;

        _disposed = true;
        _agent.ReleaseLease();
        _agent.Dispose();
        _app?.Dispose();
        _app = null;
    }

    public byte[] GetScreenshot() => _agent.Screenshot();

    public byte[] TakeScreenshot() => _agent.Screenshot();

    public MauiPlatform Platform { get; }

    /// <summary>
    /// The device's culture on Android and the iOS simulator, from its locale: the app formats dates and
    /// times with it, and the fixture reads them with it (as for Appium). Null on Windows, where the app
    /// runs on this machine with its culture, and where the device does not say.
    /// </summary>
    public CultureInfo? DeviceCulture
    {
        get
        {
            var locale = _app switch
            {
                AndroidLaunch android => android.Locale(),
                IosLaunch ios => ios.Locale(),
                _ => null,
            };
            if (locale is null)
                return null;
            try
            {
                return CultureInfo.GetCultureInfo(locale.Replace('_', '-'));
            }
            catch (CultureNotFoundException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Shell's tabs and flyout items, as the agent draws them: its own <c>Tab</c> and <c>FlyoutItem</c>
    /// nodes, directly under the Shell (the scope itself), named by the agent's type so Shell's own
    /// FlyoutItem and Tab elements, which describe the structure, are not taken for them.
    /// </summary>
    public ShellChromeLocators ShellChrome { get; } = new(
        TabHost: Locator.ByXPath("."),
        Tab: Locator.ByClassName("Microsoft.Maui.DevFlow.Agent.Core.Tab"),
        FlyoutHost: Locator.ByXPath("."),
        FlyoutItem: Locator.ByClassName("Microsoft.Maui.DevFlow.Agent.Core.FlyoutItem"));

    public IMauiElement AppElement => new DevFlowMauiElement(this, id: null);

    public string Context { get; set; } = "NATIVE_APP";

    public IReadOnlyCollection<string> Contexts => ["NATIVE_APP"];

    public string CurrentWindowHandle => "devflow-" + (_app?.ProcessId.ToString(CultureInfo.InvariantCulture) ?? "attached");

    public IReadOnlyCollection<string> WindowHandles => [CurrentWindowHandle];

    public string GetPageSource() => Snapshot().Format();

    /// <inheritdoc />
    /// <remarks>On iOS the system's share sheet over the app, which the agent's tree does not show, read through the app's bridge.</remarks>
    public bool IsAnotherAppInFront() => Platform == MauiPlatform.iOS && _agent.SheetOpen();

    /// <inheritdoc />
    /// <remarks>Closes the iOS share sheet through the app's bridge.</remarks>
    public void ReturnToApp()
    {
        if (Platform != MauiPlatform.iOS || !_agent.SheetOpen())
            return;

        var answer = _agent.CloseSheet();
        if (!answer.Delivered)
            throw new InvalidOperationException($"Could not close the share sheet: {answer.Reason}");
        Changed();
    }

    public string GetAutomationTree() => GetPageSource();

    public object? ExecuteScript(string script, params object[] args)
        => throw new RouteUnavailableException(
            "The DevFlow runner runs no scripts; a Blazor WebView's would go through DevFlow's CDP bridge, which Bruinet does not use yet.");

    #endregion

    #region Navigation

    public void NavigateTo(string destination)
    {
        ArgumentException.ThrowIfNullOrEmpty(destination);
        Act(_agent.Navigate(destination), $"navigate to '{destination}'");
    }

    /// <summary>
    /// Goes back as a device's back key does: an open dialog closes first, by its dismissing button,
    /// then the page. Without it a back under an alert went to the page behind and left the alert open.
    /// </summary>
    public void NavigateBack()
    {
        if (Snapshot(dialogs: true).ActiveDialog() is { } dialog
            && dialog.DescendantsAndSelf().LastOrDefault(node => node.Type == "Button") is { } dismiss)
        {
            if (IsNativeDialogNode(dismiss.Id))
                TapNativeDialog(dismiss.Info);
            else
                Act(_agent.Tap(dismiss.Info), "close the dialog");
            return;
        }

        // On Android the device's Back key, as a user's: the agent's back pops the page stack and
        // passes a popup (a Mopups sheet) shown above it.
        if (_app is AndroidLaunch android)
        {
            android.Back();
            Changed();
            return;
        }

        // Elsewhere the app's own back press, so a page that asks before it is left (unsaved input)
        // asks; the agent's back pops without asking and stays for popups, modals and older bridges.
        if (_agent.BackPressed() is { Delivered: true })
        {
            Changed();
            return;
        }

        Act(_agent.Back(), "go back");
    }

    public int NavigationDepth() => Snapshot().NavigationDepth();

    // The Shell route where there is one, else the top page's AutomationId, else its type, as the
    // other heads answer (PageNavigation.WaitArrived looks a page up by it).
    public string CurrentRoute()
    {
        if (_agent.Status()?.Route is { Length: > 0 } route)
            return route;

        var top = Snapshot().TopPage();
        return top is null ? string.Empty : string.IsNullOrEmpty(top.AutomationId) ? top.Type : top.AutomationId;
    }

    public void Refresh() => Changed();

    /// <summary>
    /// A launched app is closed and launched again, as a device's reset relaunches it; an attached
    /// one is taken back to its first page.
    /// </summary>
    public void ResetAppState()
    {
        Changed();
        if (_app is not null && _options is not null)
        {
            _agent.ReleaseLease();
            _agent.Dispose();
            _app.Dispose();
            (_agent, _app) = Launch(_options);
            return;
        }

        for (var guard = 0; guard < 20 && NavigationDepth() > 1; guard++)
            NavigateBack();
    }

    /// <summary>
    /// A menu bar or context menu item by its <c>AutomationId</c>, raised by the app's bridge without
    /// opening a menu, as the Windows bridge raises it. The agent alone names menu bar items by their
    /// title path and shows no context menus, so without the bridge there is no route.
    /// </summary>
    public void InvokeMenuItem(string automationId)
    {
        ArgumentException.ThrowIfNullOrEmpty(automationId);
        var answer = _agent.BridgeExchange(null, "InvokeMenuItem", automationId);
        Changed();
        if (!answer.Declared)
        {
            throw new RouteUnavailableException(
                $"The DevFlow runner cannot raise the menu item '{automationId}': the app carries no Bruinet bridge "
                + "(AddBruinetBridge, BRUINET_UIA_BRIDGE=1), and the agent names menu items by title path, not AutomationId.");
        }

        // As on Windows: the outcome travels in the answer, and "disabled" is a refusal a user would meet too.
        if (answer.Delivered)
        {
            if (answer.Value != "disabled")
                return;
            throw new ElementNotReadyException(Locator.ByAutomationId(automationId), NotReadyReason.Disabled,
                "the menu item is disabled, so a user could not have picked it either");
        }

        var reason = answer.HResult switch
        {
            unchecked((int)0x80070057) => "no AutomationId was given",
            unchecked((int)0x80040201) => "no menu item on any open page carries that AutomationId. Menu items are matched "
                                          + "by the id in the app's markup, not by their text",
            _ => answer.Reason,
        };
        throw new BruinetException($"Could not invoke menu item '{automationId}': {reason}.");
    }

    #endregion

    #region Gestures

    // What the app's bridge declares on the element, else what the agent can do semantically.
    public bool SupportsGesture(string automationId, MauiGesture gesture)
        => _agent.BridgeDeclares(automationId, gesture.ToString())
           || gesture is not MauiGesture.Pinch and not MauiGesture.Pan && Declared(automationId) is not null;

    public void PerformGesture(string automationId, MauiGesture gesture, int arg1, int arg2)
        => (Declared(automationId) ?? throw new BruinetException($"No element carries the AutomationId '{automationId}'."))
            .PerformGesture(gesture, arg1, arg2);

    private DevFlowMauiElement? Declared(string automationId)
        => Snapshot().Windows.SelectMany(window => Find(window, Locator.ByAutomationId(automationId), includeHidden: true))
            .FirstOrDefault() as DevFlowMauiElement;

    #endregion

    /// <summary>Throws when the agent said no to an action; drops the kept tree either way.</summary>
    internal void Act(bool done, string what)
    {
        Changed();
        if (!done)
            throw new BruinetException($"The DevFlow agent could not {what}.");
        Settle();
    }

    /// <summary>
    /// Whether the app has finished its queued work, as its bridge's <c>IsIdle</c> verb says (it waits
    /// for a post to the UI thread to run). True where the app carries no bridge: there is nothing to ask.
    /// </summary>
    public bool IsIdle(int timeoutMs = 2000)
    {
        var answer = _agent.BridgeExchange(null, "IsIdle", Math.Max(0, timeoutMs).ToString(CultureInfo.InvariantCulture));
        return !answer.Declared || answer.Delivered && bool.TryParse(answer.Value, out var idle) && idle;
    }

    /// <summary>
    /// Lets the app finish what an action queued before the next read, as the FlaUI runner does after
    /// a write: a row deleted left its count changed and its container still showing it a moment
    /// longer. An app that never answers is asked a few times, then not again.
    /// </summary>
    internal void Settle()
    {
        if (_settleUnanswered >= 3)
            return;

        var answer = _agent.BridgeExchange(null, "IsIdle", "1000");
        _settleUnanswered = answer.Delivered ? 0 : _settleUnanswered + 1;
        Changed();
    }

    private int _settleUnanswered;

    /// <summary>
    /// Shuts the flyout of the Shell holding a tapped flyout item where it is still presented: what the
    /// platform's selection of the item does. The Shell is the item's topmost ancestor below the window.
    /// </summary>
    internal void CloseFlyout(DevFlowNode item)
    {
        var shell = item;
        while (shell.Parent is { } parent && parent.Type != "Window")
            shell = parent;
        if (string.Equals(_agent.GetProperty(shell.Id, "FlyoutIsPresented"), "true", StringComparison.OrdinalIgnoreCase))
            Act(_agent.SetProperty(shell.Info, "FlyoutIsPresented", "false"), "close the Shell's flyout");
    }

    public void Dispose() => Quit();

    public override string ToString() => $"DevFlow ({Platform}): {Snapshot().TopPage()?.Type}";
}
