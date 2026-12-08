using System.ComponentModel;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace Aprint.Features.Capture;

internal sealed record CaptureWindow(IntPtr Handle, uint ProcessId, uint ThreadId);

internal sealed record WindowHit(CaptureWindow Window, Rectangle Bounds);

internal sealed class WindowCaptureException : Exception
{
    public WindowCaptureException() : base("The selected window is unavailable or cannot be captured.") { }
}

internal static class WindowCaptureService
{
    private const int DwmExtendedFrameBounds = 9;
    private const int DwmCloaked = 14;
    private const uint RenderFullContent = 2;
    private const uint GetOwner = 4;
    private const int ExtendedWindowStyle = -20;
    private const uint ToolWindow = 0x00000080;
    private const uint AppWindow = 0x00040000;
    private const uint NoActivate = 0x08000000;
    private static readonly IntPtr PerMonitorV2 = new(-4);
    private sealed record WindowCandidate(CaptureWindow Window, bool IsTaskbar);

    internal static IReadOnlyList<CaptureWindow> Enumerate(IntPtr excludedWindow) =>
        EnumerateCandidates(excludedWindow).Where(candidate => !candidate.IsTaskbar)
            .Select(candidate => candidate.Window).ToArray();

    private static IReadOnlyList<WindowCandidate> EnumerateCandidates(IntPtr excludedWindow)
    {
        var windows = new List<WindowCandidate>();
        EnumWindowsProc callback = (handle, _) =>
        {
            if (handle == excludedWindow || IsOwnedBy(handle, excludedWindow) ||
                handle == GetShellWindow() || !IsAvailable(handle) ||
                !TryGetWindowKind(handle, out var className, out var extendedStyle))
            {
                return true;
            }

            var isTaskbar = IsTaskbar(className);
            if (!isTaskbar && !IsOrdinaryWindow(className, extendedStyle))
            {
                return true;
            }

            var threadId = GetWindowThreadProcessId(handle, out var processId);
            if (threadId != 0 && processId != 0)
            {
                windows.Add(new WindowCandidate(new CaptureWindow(handle, processId, threadId), isTaskbar));
            }
            return true;
        };
        if (!EnumWindows(callback, IntPtr.Zero))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        return windows;
    }

    internal static bool IsOrdinaryWindow(string className, uint extendedStyle) =>
        !IsTaskbar(className) &&
        !className.Equals("Progman", StringComparison.OrdinalIgnoreCase) &&
        !className.Equals("WorkerW", StringComparison.OrdinalIgnoreCase) &&
        (extendedStyle & NoActivate) == 0 &&
        ((extendedStyle & ToolWindow) == 0 || (extendedStyle & AppWindow) != 0);

    private static bool IsTaskbar(string className) =>
        className.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
        className.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase);

    private static bool TryGetWindowKind(IntPtr handle, out string className, out uint extendedStyle)
    {
        var name = new StringBuilder(256);
        if (GetClassName(handle, name, name.Capacity) == 0)
        {
            className = string.Empty;
            extendedStyle = 0;
            return false;
        }

        Marshal.SetLastPInvokeError(0);
        var style = GetWindowLong(handle, ExtendedWindowStyle);
        className = name.ToString();
        extendedStyle = unchecked((uint)style);
        return style != 0 || Marshal.GetLastPInvokeError() == 0;
    }

    private static bool IsOwnedBy(IntPtr handle, IntPtr owner)
    {
        if (owner == IntPtr.Zero)
        {
            return false;
        }
        for (var current = GetWindow(handle, GetOwner); current != IntPtr.Zero; current = GetWindow(current, GetOwner))
        {
            if (current == owner)
            {
                return true;
            }
        }
        return false;
    }

    internal static WindowHit? FindAt(Point screenPoint, IntPtr excludedWindow)
    {
        foreach (var candidate in EnumerateCandidates(excludedWindow))
        {
            var window = candidate.Window;
            if (candidate.IsTaskbar)
            {
                if (GetWindowRect(window.Handle, out var taskbarBounds) && taskbarBounds.ToRectangle().Contains(screenPoint))
                {
                    return null;
                }
                continue;
            }
            try
            {
                var (_, frame) = GetValidatedBounds(window);
                if (frame.Contains(screenPoint))
                {
                    return new WindowHit(window, frame);
                }
            }
            catch (WindowCaptureException)
            {
                // A window can disappear while the z-order is being inspected.
            }
        }
        return null;
    }

    internal static Bitmap Capture(CaptureWindow window)
    {
        var previousDpi = SetThreadDpiAwarenessContext(PerMonitorV2);
        if (previousDpi == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        try
        {
            var (windowBounds, frameBounds) = GetValidatedBounds(window);
            using var wholeWindow = new Bitmap(windowBounds.Width, windowBounds.Height, PixelFormat.Format32bppRgb);
            using (var graphics = Graphics.FromImage(wholeWindow))
            {
                var hdc = graphics.GetHdc();
                try
                {
                    if (!PrintWindow(window.Handle, hdc, RenderFullContent))
                    {
                        throw new WindowCaptureException();
                    }
                }
                finally
                {
                    graphics.ReleaseHdc(hdc);
                }
            }

            var (currentWindow, currentFrame) = GetValidatedBounds(window);
            if (windowBounds != currentWindow || frameBounds != currentFrame)
            {
                throw new WindowCaptureException();
            }
            var crop = new Rectangle(frameBounds.X - windowBounds.X, frameBounds.Y - windowBounds.Y,
                frameBounds.Width, frameBounds.Height);
            return wholeWindow.Clone(crop, PixelFormat.Format32bppRgb);
        }
        finally
        {
            SetThreadDpiAwarenessContext(previousDpi);
        }
    }

    private static (Rectangle Window, Rectangle Frame) GetValidatedBounds(CaptureWindow window)
    {
        var threadId = GetWindowThreadProcessId(window.Handle, out var processId);
        if (threadId != window.ThreadId || processId != window.ProcessId || !IsAvailable(window.Handle) ||
            !TryGetWindowKind(window.Handle, out var className, out var extendedStyle) ||
            !IsOrdinaryWindow(className, extendedStyle) ||
            !GetWindowRect(window.Handle, out var windowRect) ||
            DwmGetWindowAttribute(window.Handle, DwmExtendedFrameBounds, out NativeRect frameRect, Marshal.SizeOf<NativeRect>()) != 0)
        {
            throw new WindowCaptureException();
        }

        var outer = windowRect.ToRectangle();
        var frame = frameRect.ToRectangle();
        if (!AreBoundsValid(outer, frame, Screen.AllScreens.Select(screen => screen.Bounds)))
        {
            throw new WindowCaptureException();
        }
        return (outer, frame);
    }

    internal static bool AreBoundsValid(Rectangle outer, Rectangle frame, IEnumerable<Rectangle> monitors)
    {
        const int maxDimension = 16384;
        const long maxPixels = 100_000_000;
        return outer.Width > 0 && outer.Height > 0 &&
            outer.Width <= maxDimension && outer.Height <= maxDimension &&
            (long)outer.Width * outer.Height <= maxPixels &&
            frame.Width > 0 && frame.Height > 0 &&
            (long)frame.Left >= outer.Left && (long)frame.Top >= outer.Top &&
            (long)frame.Left + frame.Width <= (long)outer.Left + outer.Width &&
            (long)frame.Top + frame.Height <= (long)outer.Top + outer.Height &&
            monitors.Any(monitor =>
                (long)frame.Left < (long)monitor.Left + monitor.Width &&
                (long)frame.Left + frame.Width > monitor.Left &&
                (long)frame.Top < (long)monitor.Top + monitor.Height &&
                (long)frame.Top + frame.Height > monitor.Top);
    }

    private static bool IsAvailable(IntPtr handle) =>
        IsWindow(handle) && IsWindowVisible(handle) && !IsIconic(handle) &&
        DwmGetWindowAttribute(handle, DwmCloaked, out int cloaked, sizeof(int)) == 0 && cloaked == 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
        public readonly Rectangle ToRectangle()
        {
            long width = (long)Right - Left, height = (long)Bottom - Top;
            return width is > 0 and <= int.MaxValue && height is > 0 and <= int.MaxValue
                ? new Rectangle(Left, Top, (int)width, (int)height)
                : Rectangle.Empty;
        }
    }

    private delegate bool EnumWindowsProc(IntPtr handle, IntPtr parameter);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr handle, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClassName(IntPtr handle, StringBuilder className, int maxCount);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr handle, int index);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr handle);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr handle);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr handle, out NativeRect rect);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(IntPtr handle, IntPtr hdc, uint flags);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr handle, int attribute, out NativeRect value, int size);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr handle, int attribute, out int value, int size);
}
