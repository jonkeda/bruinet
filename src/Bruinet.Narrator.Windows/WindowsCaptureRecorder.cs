using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;

[assembly: Bruinet.Recording.ScreenRecorder(typeof(Bruinet.Recording.Windows.WindowsCaptureRecorder))]

namespace Bruinet.Recording.Windows;

/// <summary>
/// Records a window or a monitor through Windows.Graphics.Capture: frames from the compositor, so a
/// window behind others still records as it looks. Not input (AD-005): no focus, no foreground. A
/// minimized window gives no frames.
/// </summary>
/// <remarks>
/// A monitor may be cropped (<see cref="RecordingTarget.Monitor.Crop"/>, in screen pixels): the monitor
/// without its taskbar, or the part of it an app is on. The whole monitor is captured and each frame cut
/// to the area, so menus, dialogs and windows of other processes inside it are in the picture. An area
/// with no monitor named (handle 0, the whole virtual screen) is the screen-region recorder's.
/// </remarks>
public sealed class WindowsCaptureRecorder : IScreenRecorder
{
    private readonly Func<string, Size, int, IFrameSink> _sink;

    /// <summary>Creates the recorder; frames are encoded by ffmpeg over a pipe.</summary>
    public WindowsCaptureRecorder()
        : this((path, size, fps) => new FfmpegFrameSink(path, size, fps))
    {
    }

    internal WindowsCaptureRecorder(Func<string, Size, int, IFrameSink> sink) => _sink = sink;

    /// <inheritdoc />
    public bool CanRecord(RecordingTarget target)
        => target is RecordingTarget.Window or RecordingTarget.Monitor { Crop: null } or RecordingTarget.Monitor { Handle: not 0 }
           && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362)
           && GraphicsCaptureSession.IsSupported();

    /// <inheritdoc />
    public async Task<IRecording> StartAsync(RecordingTarget target, RecordingOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!CanRecord(target))
        {
            throw new NotSupportedException($"{nameof(WindowsCaptureRecorder)} cannot record {target} here.");
        }

        var item = target switch
        {
            RecordingTarget.Window window => Direct3D.ForWindow(window.Handle),
            RecordingTarget.Monitor monitor => Direct3D.ForMonitor(monitor.Handle),
            _ => throw new NotSupportedException(target.ToString()),
        };
        var (source, cut) = target switch
        {
            RecordingTarget.Window shown => (TryWindowArea(shown.Handle), (Rectangle?)null),
            RecordingTarget.Monitor { Crop: { } crop } cropped => Cut(cropped.Handle, crop),
            RecordingTarget.Monitor whole => (TryMonitorArea(whole.Handle), null),
            _ => (null, null),
        };
        var scaled = target is RecordingTarget.Monitor screen ? ScalingWarning(DpiOf(screen.Handle)) : null;
        var recording = new Recording(item, options, _sink, source, cut, scaled);
        try
        {
            await recording.FirstFrame.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
            return recording;
        }
        catch (TimeoutException exception)
        {
            await recording.DisposeAsync().ConfigureAwait(false);
            throw new InvalidOperationException($"No frame came from {target} in 10 seconds: is the window minimized?", exception);
        }
        catch
        {
            await recording.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    // What a window's frames show: its visible frame (DWM's extended frame bounds), in physical
    // pixels whatever this process's DPI awareness, as the Windows driver reports its interactions.
    private static Rectangle? TryWindowArea(nint window)
        => DwmGetWindowAttribute(window, ExtendedFrameBounds, out var frame, Marshal.SizeOf<Rect>()) == 0
            ? Rectangle.FromLTRB(frame.Left, frame.Top, frame.Right, frame.Bottom)
            : null;

    // A cropped monitor: the area of the screen the frames show, and where that is in the monitor's
    // own frame. The area is kept inside the monitor; one that misses it altogether is a mistake.
    private static (Rectangle? Source, Rectangle? Cut) Cut(nint monitor, Rectangle crop)
    {
        var area = TryMonitorArea(monitor)
            ?? throw new InvalidOperationException($"The monitor 0x{monitor:X} could not be read, so its area {crop} cannot be cut out.");
        var shown = Rectangle.Intersect(area, crop);
        if (shown.Width < 2 || shown.Height < 2)
        {
            throw new ArgumentException($"The area {crop} is not on the monitor, which is {area}.", nameof(crop));
        }

        return (shown, new Rectangle(shown.X - area.X, shown.Y - area.Y, shown.Width, shown.Height));
    }

    // A monitor's place on the screen, in physical pixels whatever this process's DPI awareness: what its frames show.
    private static Rectangle? TryMonitorArea(nint monitor)
    {
        if (monitor == 0)
        {
            return null;
        }

        var previous = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        try
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            return GetMonitorInfo(monitor, ref info)
                ? Rectangle.FromLTRB(info.Monitor.Left, info.Monitor.Top, info.Monitor.Right, info.Monitor.Bottom)
                : null;
        }
        finally
        {
            if (previous != 0)
            {
                SetThreadDpiAwarenessContext(previous);
            }
        }
    }

    // A recording of the screen is the screen's pixels: on a scaled monitor everything in it is larger
    // than a viewer expects of a video its size. Said once, with the recording; null at 100%.
    internal static string? ScalingWarning(uint dpi)
        => dpi is 0 or UnscaledDpi
            ? null
            : $"The monitor is at {Math.Round(dpi * 100d / UnscaledDpi)}% scaling: text and controls are that much larger in the video than at 100%. Record on a monitor at 100% for the size a viewer expects.";

    private const uint UnscaledDpi = 96;

    // Asked as a process that sees real pixels: one that does not is told 96 whatever the monitor. 0 when it cannot be read.
    private static uint DpiOf(nint monitor)
    {
        var previous = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        try
        {
            return GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi : 0;
        }
        finally
        {
            if (previous != 0)
            {
                SetThreadDpiAwarenessContext(previous);
            }
        }
    }

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);

    // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2.
    private const nint PerMonitorAwareV2 = -4;

    private const int ExtendedFrameBounds = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint context);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out Rect value, int size);

    private sealed class Recording : IRecording
    {
        private const DirectXPixelFormat Format = DirectXPixelFormat.B8G8R8A8UIntNormalized;

        private readonly IDirect3DDevice _device;
        private readonly Direct3D11CaptureFramePool _pool;
        private readonly GraphicsCaptureSession _session;
        private readonly FrameVideo _video;
        private readonly string _path;
        private readonly Rectangle? _source;
        private readonly Rectangle? _cut;
        private readonly string? _warning;
        private SizeInt32 _poolSize;
        private byte[] _pixels = [];
        private bool _stopped;

        /// <param name="item">What is captured.</param>
        /// <param name="options">Where the video goes, and how.</param>
        /// <param name="sink">Makes the video's sink.</param>
        /// <param name="source">The area of the screen the video shows, when known.</param>
        /// <param name="cut">The part of each captured frame that is the video, in the frame's own pixels; the whole frame when null.</param>
        /// <param name="warning">What to say with the recording's result; null for nothing.</param>
        public Recording(GraphicsCaptureItem item, RecordingOptions options, Func<string, Size, int, IFrameSink> sink, Rectangle? source, Rectangle? cut, string? warning = null)
        {
            _warning = warning;
            _path = options.OutputPath;
            _source = source;
            _cut = cut;
            _device = Direct3D.CreateDevice();
            _poolSize = item.Size;
            var size = FfmpegProcess.Even(cut?.Size ?? new Size(item.Size.Width, item.Size.Height));
            _video = new FrameVideo(size, options.FramesPerSecond, sink(options.OutputPath, size, options.FramesPerSecond));
            _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(_device, Format, 2, _poolSize);
            _pool.FrameArrived += OnFrameArrived;
            _session = _pool.CreateCaptureSession(item);
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            {
                _session.IsCursorCaptureEnabled = options.Cursor;
            }

            _session.StartCapture();
        }

        public Task<long> FirstFrame => _video.FirstFrame;

        public long StartedAt => _video.FirstFrame.IsCompletedSuccessfully ? _video.FirstFrame.Result : 0;

        public async Task<RecordingResult> StopAsync(CancellationToken cancellationToken = default)
        {
            StopCapture();
            var result = await _video.StopAsync(_path, cancellationToken).ConfigureAwait(false) with { Source = _source };
            return _warning is null ? result : result with { Warnings = [.. result.Warnings, _warning] };
        }

        public async ValueTask DisposeAsync()
        {
            StopCapture();
            await _video.DisposeAsync().ConfigureAwait(false);
            _device.Dispose();
        }

        private void StopCapture()
        {
            lock (_pool)
            {
                if (_stopped)
                {
                    return;
                }

                _stopped = true;
                _pool.FrameArrived -= OnFrameArrived;
                _session.Dispose();
                _pool.Dispose();
            }
        }

        // On the pool's own thread: copy the frame to memory and hand it to the video.
        private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
        {
            lock (_pool)
            {
                if (_stopped)
                {
                    return;
                }

                using var frame = sender.TryGetNextFrame();
                if (frame is null)
                {
                    return;
                }

                var time = RecordingClock.FromSystemRelativeTime(frame.SystemRelativeTime);
                using (var bitmap = SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface, BitmapAlphaMode.Premultiplied).AsTask().GetAwaiter().GetResult())
                {
                    var length = bitmap.PixelWidth * bitmap.PixelHeight * 4;
                    if (_pixels.Length != length)
                    {
                        _pixels = new byte[length];
                    }

                    bitmap.CopyToBuffer(_pixels.AsBuffer());
                    var content = new Size(
                        Math.Min(frame.ContentSize.Width, bitmap.PixelWidth),
                        Math.Min(frame.ContentSize.Height, bitmap.PixelHeight));
                    var stride = bitmap.PixelWidth * 4;
                    if (_cut is { } cut)
                    {
                        // The same rows, read from the cut's corner on: no second copy of the frame.
                        var shown = Rectangle.Intersect(cut, new Rectangle(Point.Empty, content));
                        if (!shown.IsEmpty)
                        {
                            _video.Offer(time, _pixels.AsSpan((shown.Y * stride) + (shown.X * 4)), shown.Size, stride);
                        }
                    }
                    else
                    {
                        _video.Offer(time, _pixels, content, stride);
                    }
                }

                if (frame.ContentSize.Width != _poolSize.Width || frame.ContentSize.Height != _poolSize.Height)
                {
                    _poolSize = frame.ContentSize;
                    _pool.Recreate(_device, Format, 2, _poolSize);
                }
            }
        }
    }
}
