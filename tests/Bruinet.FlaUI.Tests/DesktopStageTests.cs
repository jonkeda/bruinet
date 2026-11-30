using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Bruinet.FlaUI.Windowing;

namespace Bruinet.FlaUI.Tests;

/// <summary>
/// The stage of a monitor recording, on a window of this process: which windows the desktop has, what
/// to record, maximizing and closing. Bringing a window to the front is not tried here: it would tap
/// a key on the machine the tests run on.
/// </summary>
public class DesktopStageTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public void TheDesktopsWindows_HaveTheirTitleAndProcess()
    {
        using var window = new TestWindow();

        var found = Assert.Single(DesktopStage.Windows(), listed => listed.Handle == window.Handle);

        Assert.Equal(window.Title, found.Title);
        Assert.Equal(Environment.ProcessId, found.ProcessId);
    }

    [Fact]
    public void TheWindowsOfOtherApps_LeaveTheAppsOwnOut()
    {
        using var window = new TestWindow();
        var stage = new DesktopStage(() => window.Handle);

        Assert.Equal(Environment.ProcessId, stage.ProcessId);
        Assert.DoesNotContain(stage.WindowsOfOtherApps(), listed => listed.ProcessId == Environment.ProcessId);
        Assert.Contains(DesktopStage.Windows(), listed => listed.ProcessId == Environment.ProcessId);
    }

    [Fact]
    public void AStage_ReadsItsWindowEachTime_AlsoFromADriversText()
    {
        using var first = new TestWindow();
        using var second = new TestWindow();
        var now = first.Handle;
        var stage = DesktopStage.ForWindow(() => now.ToString(CultureInfo.InvariantCulture));

        Assert.Equal(first.Handle, stage.Window);
        now = second.Handle;
        Assert.Equal(second.Handle, stage.Window);
    }

    [Fact]
    public void WhatToRecord_IsTheWindowsMonitor_WithoutItsTaskbar()
    {
        using var window = new TestWindow();

        var target = new DesktopStage(() => window.Handle).WorkArea();

        Assert.NotEqual(0, target.Handle);
        var area = Assert.NotNull(target.Crop);
        Assert.True(area.Width >= 640 && area.Height >= 400, $"The work area is {area}.");

        // In screen pixels: never smaller than what a process that is not DPI aware is told.
        var told = Screen.FromHandle(window.Handle).WorkingArea;
        Assert.True(area.Width >= told.Width && area.Height >= told.Height, $"The work area {area} is smaller than {told}.");
    }

    [Fact]
    public void Maximize_MaximizesTheWindow()
    {
        using var window = new TestWindow();

        new DesktopStage(() => window.Handle).Maximize();

        Assert.True(SpinWait.SpinUntil(() => window.State == FormWindowState.Maximized, Wait), "The window was not maximized.");
    }

    [Fact]
    public void Close_AsksTheWindowToClose()
    {
        using var window = new TestWindow();
        var listed = Assert.Single(DesktopStage.Windows(), found => found.Handle == window.Handle);

        DesktopStage.Close(listed);

        Assert.True(window.Closed.Wait(Wait), "The window did not close.");
        // The window leaves the desktop a moment after it says it is closed.
        Assert.True(SpinWait.SpinUntil(() => DesktopStage.Windows().All(found => found.Handle != window.Handle), Wait), "The closed window is still listed.");
    }

    [Fact]
    public void AStageWhoseWindowHasGone_SaysSo()
    {
        var stage = new DesktopStage(() => 0);

        Assert.Throws<InvalidOperationException>(() => stage.ProcessId);
    }

    // A small window of this process, on a UI thread of its own, behind the person's windows.
    private sealed class TestWindow : IDisposable
    {
        private readonly Thread _thread;
        private readonly ManualResetEventSlim _shown = new();
        private Form? _form;

        public TestWindow()
        {
            _thread = new Thread(Run) { IsBackground = true };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            Assert.True(_shown.Wait(Wait), "The test window did not open.");
        }

        public string Title { get; } = $"Bruinet stage {Guid.NewGuid():N}";

        public nint Handle { get; private set; }

        public ManualResetEventSlim Closed { get; } = new();

        public FormWindowState State => _form is { IsDisposed: false } form ? (FormWindowState)form.Invoke(() => form.WindowState) : FormWindowState.Normal;

        public void Dispose()
        {
            if (!Closed.IsSet)
            {
                _form?.BeginInvoke(Application.ExitThread);
            }

            _thread.Join(TimeSpan.FromSeconds(5));
            _shown.Dispose();
        }

        private void Run()
        {
            _form = new Form { Text = Title, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(80, 80, 320, 200), ShowInTaskbar = false };
            _form.Shown += (_, _) =>
            {
                Handle = _form.Handle;
                _shown.Set();
            };
            _form.FormClosed += (_, _) => Closed.Set();
            Application.Run(_form);
        }
    }
}
