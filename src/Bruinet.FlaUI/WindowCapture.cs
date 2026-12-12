using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Bruinet.FlaUI;

/// <summary>
/// Captures a window's own rendered content, including while it is behind other windows.
/// </summary>
internal static class WindowCapture
{
    /// <summary>Render the full window content, including DWM-composed areas.</summary>
    private const uint PwRenderFullContent = 0x00000002;

    /// <summary>Samples per axis taken by <see cref="LooksBlank"/>.</summary>
    private const int BlankSampleGrid = 16;

    private const int DwmwaExtendedFrameBounds = 9;

    private static readonly nint DpiAwarenessContextPerMonitorAwareV2 = -4;

    /// <summary>
    /// Captures the window's own content, or null when the window cannot render itself.
    /// </summary>
    /// <param name="windowHandle">The window to capture.</param>
    /// <returns>
    /// A bitmap the caller owns, or null when the handle is unusable, the window is minimized,
    /// or <c>PrintWindow</c> refused.
    /// </returns>
    internal static Bitmap? TryCapture(nint windowHandle)
    {
        if (windowHandle == 0 || !IsWindow(windowHandle) || IsIconic(windowHandle))
            return null;

        // A DPI-unaware test process gets scaled-down window bounds, while PrintWindow draws
        // physical pixels, so the capture lost the right and bottom of the window on a scaled
        // display. Per-monitor awareness for this thread makes both use physical pixels.
        var previousContext = SetThreadDpiAwarenessContext(DpiAwarenessContextPerMonitorAwareV2);
        try
        {
            return CaptureVisibleFrame(windowHandle);
        }
        finally
        {
            if (previousContext != 0)
                SetThreadDpiAwarenessContext(previousContext);
        }
    }

    private static Bitmap? CaptureVisibleFrame(nint windowHandle)
    {
        if (!GetWindowRect(windowHandle, out var bounds))
            return null;

        var width = bounds.Right - bounds.Left;
        var height = bounds.Bottom - bounds.Top;
        if (width <= 0 || height <= 0)
            return null;

        // Format32bppRgb rather than Argb: PrintWindow does not write an alpha channel, so an
        // Argb bitmap saves as a fully transparent PNG — an image that looks blank without
        // being blank, and which LooksBlank would then misreport as a capture failure.
        var bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb);

        bool printed;
        using (var graphics = Graphics.FromImage(bitmap))
        {
            var deviceContext = graphics.GetHdc();
            try
            {
                printed = PrintWindow(windowHandle, deviceContext, PwRenderFullContent);
            }
            finally
            {
                graphics.ReleaseHdc(deviceContext);
            }
        }

        if (!printed)
        {
            bitmap.Dispose();
            return null;
        }

        return CropToVisibleFrame(windowHandle, bounds, bitmap);
    }

    /// <summary>
    /// Cuts off the invisible resize border around the window, which PrintWindow paints black.
    /// </summary>
    private static Bitmap CropToVisibleFrame(nint windowHandle, CaptureRect bounds, Bitmap bitmap)
    {
        if (DwmGetWindowAttribute(windowHandle, DwmwaExtendedFrameBounds, out var frame, Marshal.SizeOf<CaptureRect>()) != 0)
            return bitmap;

        var left = Math.Clamp(frame.Left - bounds.Left, 0, bitmap.Width);
        var top = Math.Clamp(frame.Top - bounds.Top, 0, bitmap.Height);
        var right = Math.Clamp(frame.Right - bounds.Left, left, bitmap.Width);
        var bottom = Math.Clamp(frame.Bottom - bounds.Top, top, bitmap.Height);
        if (right - left <= 0 || bottom - top <= 0 || (left == 0 && top == 0 && right == bitmap.Width && bottom == bitmap.Height))
            return bitmap;

        var cropped = bitmap.Clone(Rectangle.FromLTRB(left, top, right, bottom), bitmap.PixelFormat);
        bitmap.Dispose();
        return cropped;
    }
    /// <summary>
    /// Reports whether a capture came back empty, meaning the window declined to render.
    /// </summary>
    internal static bool LooksBlank(Bitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);

        for (var row = 0; row < BlankSampleGrid; row++)
        {
            var y = bitmap.Height * row / BlankSampleGrid;

            for (var column = 0; column < BlankSampleGrid; column++)
            {
                var x = bitmap.Width * column / BlankSampleGrid;
                var pixel = bitmap.GetPixel(x, y);

                var isEmpty = pixel.A == 0 || (pixel.R == 0 && pixel.G == 0 && pixel.B == 0);
                if (!isEmpty)
                    return false;
            }
        }

        return true;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(nint hwnd, nint hdcBlt, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out CaptureRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint dpiContext);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out CaptureRect value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct CaptureRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
