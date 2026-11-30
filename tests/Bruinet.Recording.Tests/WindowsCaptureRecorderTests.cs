using System.Drawing;
using System.Windows.Forms;
using Bruinet.Core.Recording;
using Bruinet.Recording.Windows;
using Xunit;

namespace Bruinet.Recording.Tests;

public sealed class WindowsCaptureRecorderTests
{
    [Fact]
    public async Task A_covered_window_records_as_it_looks()
    {
        using var windows = new TestWindows();
        var sink = new CountingSink();
        var recorder = new WindowsCaptureRecorder((_, _, _) => sink);
        var target = new RecordingTarget.Window(windows.RecordedHandle);

        Assert.True(recorder.CanRecord(target));
        await using var recording = await recorder.StartAsync(target, new RecordingOptions("video.mp4", FramesPerSecond: 10));
        await Task.Delay(500);
        var result = await recording.StopAsync();

        Assert.True(sink.Frames >= 3, $"{sink.Frames} frames");
        Assert.Equal(result.StartedAt, recording.StartedAt);
        var (blue, green, red) = Middle(sink.Last, result.Size);
        Assert.True(red > 200 && green < 60 && blue < 60, $"The middle is B{blue} G{green} R{red}, not the covered window's red.");
    }

    [Fact]
    public void A_region_is_for_the_region_recorder()
    {
        Assert.False(new WindowsCaptureRecorder().CanRecord(new RecordingTarget.Monitor(0, new Rectangle(0, 0, 10, 10))));
        Assert.False(new WindowsCaptureRecorder().CanRecord(new RecordingTarget.AndroidDevice("emulator-5554")));
    }

    [FfmpegFact]
    public async Task A_window_records_to_an_mp4()
    {
        using var windows = new TestWindows();
        var path = Path.Combine(Path.GetTempPath(), $"bruinet-window-{Guid.NewGuid():N}.mp4");
        try
        {
            await using var recording = await new WindowsCaptureRecorder().StartAsync(new RecordingTarget.Window(windows.RecordedHandle), new RecordingOptions(path));
            await Task.Delay(2000);
            var result = await recording.StopAsync();

            Assert.True(new FileInfo(path).Length > 0);
            Assert.InRange(result.Duration.TotalSeconds, 1.8, 2.5);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [FfmpegFact]
    public async Task A_region_records_to_an_mp4()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bruinet-region-{Guid.NewGuid():N}.mp4");
        try
        {
            await using var recording = await new FfmpegRegionRecorder().StartAsync(new RecordingTarget.Monitor(0, new Rectangle(0, 0, 320, 240)), new RecordingOptions(path));
            await Task.Delay(2000);
            var result = await recording.StopAsync();

            Assert.True(new FileInfo(path).Length > 0);
            Assert.InRange(result.Duration.TotalSeconds, 1.8, 2.5);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task A_cropped_monitor_records_only_its_area()
    {
        using var windows = new TestWindows();
        var sink = new CountingSink();
        var recorder = new WindowsCaptureRecorder((_, _, _) => sink);

        // Inside the blue window that is on top, whichever way this process counts pixels.
        var area = new Rectangle(150, 150, 200, 150);
        var target = new RecordingTarget.Monitor(MonitorFromWindow(windows.RecordedHandle, NearestMonitor), area);

        Assert.True(recorder.CanRecord(target));
        await using var recording = await recorder.StartAsync(target, new RecordingOptions("video.mp4", FramesPerSecond: 10));
        await Task.Delay(500);
        var result = await recording.StopAsync();

        Assert.Equal(area.Size, result.Size);
        Assert.Equal(area, result.Source);
        Assert.Equal(area.Width * area.Height * 4, sink.Last.Length);
        var (blue, green, red) = Middle(sink.Last, result.Size);
        Assert.True(blue > 200 && green < 60 && red < 60, $"The middle is B{blue} G{green} R{red}, not the blue of the window on top.");
    }

    [Fact]
    public async Task A_whole_monitor_says_which_area_of_the_screen_it_shows()
    {
        using var windows = new TestWindows();
        var recorder = new WindowsCaptureRecorder((_, _, _) => new CountingSink());
        var target = new RecordingTarget.Monitor(MonitorFromWindow(windows.RecordedHandle, NearestMonitor), null);

        await using var recording = await recorder.StartAsync(target, new RecordingOptions("video.mp4", FramesPerSecond: 10));
        await Task.Delay(300);
        var result = await recording.StopAsync();

        Assert.NotNull(result.Source);
        Assert.Equal(FfmpegProcess.Even(result.Source.Value.Size), result.Size);
    }

    [Fact]
    public async Task An_area_that_is_not_on_the_monitor_is_refused()
    {
        using var windows = new TestWindows();
        var recorder = new WindowsCaptureRecorder((_, _, _) => new CountingSink());
        var target = new RecordingTarget.Monitor(MonitorFromWindow(windows.RecordedHandle, NearestMonitor), new Rectangle(-90000, -90000, 100, 100));

        await Assert.ThrowsAsync<ArgumentException>(() => recorder.StartAsync(target, new RecordingOptions("video.mp4")));
    }

    [Fact]
    public void A_scaled_monitor_is_said_with_the_recording_and_one_at_100_percent_is_not()
    {
        Assert.Null(WindowsCaptureRecorder.ScalingWarning(96));
        Assert.Null(WindowsCaptureRecorder.ScalingWarning(0));
        Assert.Contains("125% scaling", WindowsCaptureRecorder.ScalingWarning(120), StringComparison.Ordinal);
        Assert.Contains("150% scaling", WindowsCaptureRecorder.ScalingWarning(144), StringComparison.Ordinal);
    }

    // MONITOR_DEFAULTTONEAREST.
    private const uint NearestMonitor = 2;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    private static (byte Blue, byte Green, byte Red) Middle(byte[] bgra, Size size)
    {
        var offset = ((size.Height / 2 * size.Width) + (size.Width / 2)) * 4;
        return (bgra[offset], bgra[offset + 1], bgra[offset + 2]);
    }

    // A red window, and a blue always-on-top window over all of it, on their own UI thread.
    private sealed class TestWindows : IDisposable
    {
        private readonly Thread _thread;
        private readonly ManualResetEventSlim _shown = new();
        private Form? _recorded;

        public TestWindows()
        {
            _thread = new Thread(Run) { IsBackground = true };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            Assert.True(_shown.Wait(TimeSpan.FromSeconds(10)), "The test windows did not open.");
        }

        public nint RecordedHandle { get; private set; }

        public void Dispose()
        {
            _recorded?.BeginInvoke(Application.ExitThread);
            _thread.Join(TimeSpan.FromSeconds(5));
            _shown.Dispose();
        }

        private void Run()
        {
            _recorded = new Form { Text = "Bruinet recorded", BackColor = Color.Red, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(100, 100, 400, 300), ShowInTaskbar = false };
            var cover = new Form { Text = "Bruinet cover", BackColor = Color.Blue, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(50, 50, 500, 400), TopMost = true, ShowInTaskbar = false };
            _recorded.Shown += (_, _) =>
            {
                cover.Show();
                RecordedHandle = _recorded.Handle;
                _shown.Set();
            };
            Application.Run(_recorded);
            cover.Dispose();
        }
    }
}
