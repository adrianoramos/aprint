using Aprint.Features.Capture;
using System.Runtime.InteropServices;

namespace Aprint.Tests.Capture;

[Collection("Localization")]
public sealed class WindowCaptureServiceTests
{
    [Theory]
    [InlineData("Shell_TrayWnd", 0u, false)]
    [InlineData("Shell_SecondaryTrayWnd", 0x00040000u, false)]
    [InlineData("Progman", 0u, false)]
    [InlineData("WorkerW", 0u, false)]
    [InlineData("ApplicationFrameWindow", 0u, true)]
    [InlineData("#32770", 0u, true)]
    [InlineData("AppWindow", 0x00000080u, false)]
    [InlineData("AppWindow", 0x00040080u, true)]
    [InlineData("AppWindow", 0x08040000u, false)]
    public void OnlyOrdinaryApplicationWindowStylesAreSelectable(string className, uint extendedStyle, bool expected)
    {
        Assert.Equal(expected, WindowCaptureService.IsOrdinaryWindow(className, extendedStyle));
    }

    [Theory]
    [InlineData("Shell_TrayWnd")]
    [InlineData("Shell_SecondaryTrayWnd")]
    public void ExistingTaskbarsAreNotCaptureCandidates(string className)
    {
        var taskbar = FindWindow(className, null);
        if (taskbar == IntPtr.Zero)
        {
            return;
        }

        Assert.DoesNotContain(WindowCaptureService.Enumerate(IntPtr.Zero), item => item.Handle == taskbar);
        var threadId = GetWindowThreadProcessId(taskbar, out var processId);
        Assert.Throws<WindowCaptureException>(() =>
            WindowCaptureService.Capture(new CaptureWindow(taskbar, processId, threadId)));

        if (IsWindowVisible(taskbar) && GetWindowRect(taskbar, out var bounds))
        {
            var point = new Point(bounds.Left + (bounds.Right - bounds.Left) / 2, bounds.Top + (bounds.Bottom - bounds.Top) / 2);
            if (GetAncestor(WindowFromPoint(point), 2) == taskbar)
            {
                Assert.Null(WindowCaptureService.FindAt(point, IntPtr.Zero));
            }
        }
    }

    [Fact]
    public void BoundsMustFitWindowAndIntersectAnActualMonitor()
    {
        Rectangle[] monitors = [new(-1920, 0, 1920, 1080), new(0, 0, 1920, 1080)];
        Assert.True(WindowCaptureService.AreBoundsValid(
            new Rectangle(-100, -20, 300, 200), new Rectangle(-95, -15, 290, 190), monitors));
        Assert.True(WindowCaptureService.AreBoundsValid(
            new Rectangle(-1900, 0, 300, 200), new Rectangle(-1895, 5, 290, 190), monitors));
        Assert.False(WindowCaptureService.AreBoundsValid(
            new Rectangle(2000, 0, 300, 200), new Rectangle(2005, 5, 290, 190), monitors));
        Assert.False(WindowCaptureService.AreBoundsValid(
            new Rectangle(0, 0, 300, 200), new Rectangle(-1, 0, 300, 200), monitors));
        Assert.False(WindowCaptureService.AreBoundsValid(
            new Rectangle(0, 0, 0, 200), new Rectangle(0, 0, 0, 200), monitors));
        Assert.False(WindowCaptureService.AreBoundsValid(
            new Rectangle(0, 0, 20000, 20000), new Rectangle(0, 0, 20000, 20000), monitors));
        Assert.False(WindowCaptureService.AreBoundsValid(
            new Rectangle(200, 0, 100, 100), new Rectangle(200, 0, 100, 100),
            new[] { new Rectangle(0, 0, 100, 100), new Rectangle(400, 0, 100, 100) }));
    }

    [Fact]
    public async Task Win32SelectionCaptureAndUnavailableWindows()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                Assert.NotEqual(IntPtr.Zero, SetThreadDpiAwarenessContext(new IntPtr(-4)));
                using var target = new Form
                {
                    Text = "Aprint test " + Guid.NewGuid(),
                    BackColor = Color.Lime,
                    TopMost = true,
                    StartPosition = FormStartPosition.Manual,
                    Bounds = new Rectangle(Screen.PrimaryScreen!.WorkingArea.Location + new Size(40, 40), new Size(240, 180)),
                };
                target.Show();
                target.Refresh();
                var window = Assert.Single(WindowCaptureService.Enumerate(IntPtr.Zero), item => item.Handle == target.Handle);
                Assert.DoesNotContain(WindowCaptureService.Enumerate(target.Handle), item => item.Handle == target.Handle);
                Assert.Throws<WindowCaptureException>(() => WindowCaptureService.Capture(window with { ProcessId = 0 }));
                using var cover = new Form
                {
                    Text = "Aprint cover " + Guid.NewGuid(),
                    BackColor = Color.Red,
                    StartPosition = FormStartPosition.Manual,
                    Bounds = target.Bounds,
                    TopMost = true,
                };
                cover.Show();
                cover.Refresh();
                var point = target.PointToScreen(new Point(target.ClientSize.Width / 2, target.ClientSize.Height / 2));
                Assert.Equal(0, DwmGetWindowAttribute(target.Handle, 9, out var targetFrame, Marshal.SizeOf<NativeRect>()));
                Assert.True(point.X >= targetFrame.Left && point.X < targetFrame.Right && point.Y >= targetFrame.Top && point.Y < targetFrame.Bottom,
                    $"Point {point} is outside frame {targetFrame.Left},{targetFrame.Top},{targetFrame.Right},{targetFrame.Bottom}.");
                using (var probe = WindowCaptureService.Capture(window))
                {
                    AssertFrameSize(target.Handle, probe);
                }
                Assert.Equal(cover.Handle, WindowCaptureService.FindAt(point, IntPtr.Zero)?.Window.Handle);
                Assert.Contains(WindowCaptureService.Enumerate(cover.Handle), item => item.Handle == target.Handle);
                Assert.NotEqual(cover.Handle, WindowCaptureService.FindAt(point, cover.Handle)?.Window.Handle);
                using (var popup = new Form { Bounds = cover.Bounds, StartPosition = FormStartPosition.Manual })
                {
                    popup.Show(cover);
                    Assert.Contains(WindowCaptureService.Enumerate(IntPtr.Zero), item => item.Handle == popup.Handle);
                    Assert.DoesNotContain(WindowCaptureService.Enumerate(cover.Handle), item => item.Handle == popup.Handle);
                    Assert.NotEqual(popup.Handle, WindowCaptureService.FindAt(point, cover.Handle)?.Window.Handle);
                }
                using (var palette = new Form { FormBorderStyle = FormBorderStyle.FixedToolWindow, ShowInTaskbar = false, TopMost = true })
                {
                    palette.Show();
                    Assert.DoesNotContain(WindowCaptureService.Enumerate(IntPtr.Zero), item => item.Handle == palette.Handle);
                }
                using (var bitmap = WindowCaptureService.Capture(window))
                {
                    AssertFrameSize(target.Handle, bitmap);
                    var center = bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2);
                    Assert.True(center.G > 200 && center.R < 50, $"Unexpected pixel: {center}");
                }

                cover.Hide();
                target.Text = string.Empty;
                target.BringToFront();
                Assert.Contains(WindowCaptureService.Enumerate(IntPtr.Zero), item => item.Handle == target.Handle);
                if (GetAncestor(WindowFromPoint(point), 2) == target.Handle)
                {
                    Assert.Equal(target.Handle, WindowCaptureService.FindAt(point, IntPtr.Zero)?.Window.Handle);
                }
                foreach (var screen in Screen.AllScreens)
                {
                    target.Location = screen.WorkingArea.Location + new Size(20, 20);
                    target.Refresh();
                    using var bitmap = WindowCaptureService.Capture(window);
                    AssertFrameSize(target.Handle, bitmap);
                }

                target.Hide();
                Assert.DoesNotContain(WindowCaptureService.Enumerate(IntPtr.Zero), item => item.Handle == target.Handle);
                Assert.Throws<WindowCaptureException>(() => WindowCaptureService.Capture(window));
                target.Show();
                target.WindowState = FormWindowState.Minimized;
                Assert.DoesNotContain(WindowCaptureService.Enumerate(IntPtr.Zero), item => item.Handle == target.Handle);
                Assert.Throws<WindowCaptureException>(() => WindowCaptureService.Capture(window));
                target.Close();
                Assert.Throws<WindowCaptureException>(() => WindowCaptureService.Capture(window));
                completion.SetResult();
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completion.Task;
        thread.Join();
    }

    private static void AssertFrameSize(IntPtr handle, Bitmap bitmap)
    {
        Assert.Equal(0, DwmGetWindowAttribute(handle, 9, out var rect, Marshal.SizeOf<NativeRect>()));
        Assert.Equal(rect.Right - rect.Left, bitmap.Width);
        Assert.Equal(rect.Bottom - rect.Top, bitmap.Height);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr handle, int attribute, out NativeRect rect, int size);
    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? windowName);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr handle, out NativeRect rect);
    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr handle, uint flags);
}
