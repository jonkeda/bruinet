namespace Bruinet.FlaUI.Windowing;

/// <summary>
/// The app's top-level window, as UI Automation hands it out - and handed out again when it goes stale.
/// </summary>
/// <remarks>
/// An app may replace its main window: a start window or a sign-in window closes, or is only hidden
/// (Visual Studio's), and the real one opens. When the window is closed or hidden and the app's
/// process is known, the process's main window as it is then takes its place, and
/// <see cref="Handle"/> follows. A hidden window with nothing in its place (an app in the tray) stays.
/// </remarks>
internal sealed class AppWindow
{
    private const int ElementNotAvailable = unchecked((int)0x80040201);

    private readonly UIA3Automation _automation;
    private readonly Lock _gate = new();
    private readonly Func<IntPtr>? _mainWindowNow;
    private AutomationElement _element;
    private IntPtr _handle;
    private int _reattachments;

    /// <param name="automation">The automation the window is read with.</param>
    /// <param name="element">The window.</param>
    /// <param name="mainWindowNow">Reads the main window of the app's process as it is now, or zero; null when the process is not known.</param>
    internal AppWindow(UIA3Automation automation, AutomationElement element, Func<IntPtr>? mainWindowNow = null)
    {
        _automation = automation;
        _element = element;
        _handle = element.Properties.NativeWindowHandle.ValueOrDefault;
        _mainWindowNow = mainWindowNow;
    }

    private AppWindow(UIA3Automation automation, AutomationElement element, IntPtr handle)
    {
        _automation = automation;
        _element = element;
        _handle = handle;
    }

    /// <summary>Attaches to a window by handle, waiting for UI Automation to resolve it.</summary>
    internal static AppWindow FromHandle(UIA3Automation automation, IntPtr windowHandle)
        => new(automation, Attach(automation, windowHandle), windowHandle);

    /// <summary>The native handle. Zero when UI Automation reported none.</summary>
    /// <summary>The window's handle; the window that took its place, once the app has closed or hidden this one.</summary>
    internal IntPtr Handle
    {
        get
        {
            var handle = _handle;
            if (Closed(handle) || Replaced(handle))
            {
                // Follows as reading the element does, so whoever asks only for the handle (what to record, what is in front) is not left with the old one.
                _ = Element;
            }

            return _handle;
        }
    }

    /// <summary>The window's element, re-attached by handle if UI Automation has retired it.</summary>
    internal AutomationElement Element
    {
        get
        {
            var element = _element;
            var handle = _handle;

            // The window itself is asked, not only its element: UI Automation may keep answering for
            // the element of a window the app has closed.
            if (!Closed(handle) && !Replaced(handle) && (IsStillAvailable(element) || handle == IntPtr.Zero))
            {
                return element;
            }

            lock (_gate)
            {
                if (!ReferenceEquals(element, _element) && !Closed(_handle) && !Replaced(_handle) && IsStillAvailable(_element))
                {
                    return _element;
                }

                if (Replaced(_handle) && MainWindowNow() is { } shown)
                {
                    _element = Attach(_automation, shown);
                    _handle = shown;
                }
                else if (Closed(_handle))
                {
                    if (Successor() is not { } successor)
                    {
                        // Nothing took its place: the app is closing. The stale element says so to whoever reads it.
                        return _element;
                    }

                    _element = Attach(_automation, successor);
                    _handle = successor;
                }
                else
                {
                    _element = Attach(_automation, _handle);
                }

                Interlocked.Increment(ref _reattachments);
                return _element;
            }
        }
    }

    /// <summary>How many times the element had gone stale and was attached again.</summary>
    internal int Reattachments => Volatile.Read(ref _reattachments);

    // The process's main window as it is now, when that is another window than this one. One read, no wait.
    private IntPtr? MainWindowNow()
        => _mainWindowNow?.Invoke() is { } now && now != NoProcess && now != IntPtr.Zero && now != _handle && NativeMethods.IsWindow(now)
            ? now
            : null;

    // Whether the app hid this window and shows another as its main window. A hidden window alone
    // is not replaced: nothing is waited for, so an app that hides to the tray costs one read.
    private bool Replaced(IntPtr handle)
        => _mainWindowNow is not null && handle != IntPtr.Zero && NativeMethods.IsWindow(handle) && !NativeMethods.IsWindowVisible(handle)
           && MainWindowNow() is not null;

    // Whether the app has closed this window; never when its process is not known, where the window is all there is.
    private bool Closed(IntPtr handle) => _mainWindowNow is not null && handle != IntPtr.Zero && !NativeMethods.IsWindow(handle);

    /// <summary>What a main-window reader answers when the process has gone: nothing will take the window's place.</summary>
    internal static readonly IntPtr NoProcess = new(-1);

    // The window that took this one's place: only asked when this one no longer exists. The new
    // window may open a moment after the old one closed, so it is waited for, as attaching is; a
    // process that shows none (it is closing) leaves the answer to the attach, which says why.
    private IntPtr? Successor()
    {
        if (_mainWindowNow is null)
        {
            return null;
        }

        var timeoutMs = Bruinet.Core.Calls.CallBudget.Scaled(10_000);
        const int pollMs = 50;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < timeoutMs)
        {
            if (_mainWindowNow() == NoProcess)
            {
                return null;
            }

            if (MainWindowNow() is { } now)
            {
                return now;
            }

            Thread.Sleep(pollMs);
        }

        return null;
    }

    private static bool IsStillAvailable(AutomationElement element)
    {
        try
        {
            _ = element.Properties.ProcessId.Value;
            return true;
        }
        catch (System.Runtime.InteropServices.COMException stale)
            when (stale.HResult == ElementNotAvailable)
        {
            return false;
        }
    }

    /// <summary>
    /// Attaches to a window, waiting for UI Automation to be willing to resolve it.
    /// </summary>
    private static AutomationElement Attach(UIA3Automation automation, IntPtr windowHandle)
    {
        var timeoutMs = Bruinet.Core.Calls.CallBudget.Scaled(10_000);
        const int pollMs = 20;

        var clock = System.Diagnostics.Stopwatch.StartNew();
        Exception? last = null;

        while (clock.ElapsedMilliseconds < timeoutMs)
        {
            try
            {
                return automation.FromHandle(windowHandle);
            }
            catch (Exception attaching)
            {
                last = attaching;
                Thread.Sleep(pollMs);
            }
        }

        throw new InvalidOperationException(
            $"UI Automation would not resolve window 0x{windowHandle:X} within {timeoutMs} ms. "
            + "The window exists but the automation stack will not hand it over, which is not "
            + "the same as the app being absent.",
            last);
    }
}
