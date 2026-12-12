using System.Reflection;
using System.Runtime.InteropServices;
using Aprint.Features.Capture;
using Aprint.Features.Editor;
using Aprint.Features.Settings;

namespace Aprint.Tests.Capture;

[Collection("Localization")]
public sealed class RegionSelectorFormTests
{
    [Fact]
    public void CaptureShortcutSwitchesIdleRecognitionToAreaSelectionAndRestoresFocus()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        selector.StartTextRecognition(direct: true);
        selector.Show();
        using var otherWindow = new Form();
        otherWindow.Show();
        otherWindow.Activate();
        Assert.True(otherWindow.Focus());
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var bar = (ToolStrip)typeof(RegionSelectorForm).GetField("_screenSelectionBar", flags)!.GetValue(selector)!;

        Assert.True(selector.TryStartCaptureSelectionFromShortcut());
        Assert.False(selector.TryStartCaptureSelectionFromShortcut());
        Assert.True(bar.Visible);
        Assert.Equal(Cursors.Default, selector.Cursor);
        var focus = GetFocus();
        Assert.Equal(selector, Control.FromHandle(focus)?.FindForm());
        Assert.True(PostMessage(focus, 0x0100, (IntPtr)Keys.Escape, IntPtr.Zero));
        System.Windows.Forms.Application.DoEvents();
        Assert.False(selector.Visible);
        Assert.Null(selector.SelectedRegion);
        Assert.Null(selector.TextRecognitionFeedback);
    }

    [Fact]
    public void CaptureShortcutDoesNotInterruptTextSelectionOrRecognition()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        var completion = new TaskCompletionSource<TextReadResult>();
        var reads = 0;
        selector.ReadText = (_, _) => { reads++; return completion.Task; };
        selector.StartTextRecognition(direct: true);
        selector.Show();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var down = typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!;
        var move = typeof(RegionSelectorForm).GetMethod("OnMouseMove", flags)!;
        var up = typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!;
        var selectionField = typeof(RegionSelectorForm).GetField("_selection", flags)!;
        down.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
        move.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 0, 40, 35, 0)]);
        var selection = (Rectangle)selectionField.GetValue(selector)!;

        Assert.False(selector.TryStartCaptureSelectionFromShortcut());
        Assert.Equal(selection, selectionField.GetValue(selector));
        up.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
        Assert.Equal(1, reads);
        Assert.False(selector.TryStartCaptureSelectionFromShortcut());
        Assert.Equal(selection, selectionField.GetValue(selector));

        completion.SetResult(new TextReadResult(TextReadStatus.Empty));
        System.Windows.Forms.Application.DoEvents();
    }

    [Fact]
    public void SwitchingFromWindowCaptureToTextAndBackResetsWindowButton()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var bar = (ToolStrip)typeof(RegionSelectorForm).GetField("_screenSelectionBar", flags)!.GetValue(selector)!;
        var windowButton = bar.Items.OfType<ToolStripButton>()
            .Single(button => button.Text == AppLocalization.Translate("Settings.CaptureSelectWindow"));
        windowButton.PerformClick();
        Assert.True(windowButton.Checked);

        Assert.True(selector.TryStartTextRecognitionFromShortcut());
        Assert.True(selector.TryStartCaptureSelectionFromShortcut());

        Assert.True(bar.Visible);
        Assert.False(windowButton.Checked);
        Assert.False((bool)typeof(RegionSelectorForm).GetField("_windowSelectionMode", flags)!.GetValue(selector)!);
    }

    [Fact]
    public void RecognitionShortcutRestoresFocusWithoutMouseClick()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        using var otherWindow = new Form();
        otherWindow.Show();
        otherWindow.Activate();
        Assert.True(otherWindow.Focus());

        Assert.True(selector.TryStartTextRecognitionFromShortcut());
        var focus = GetFocus();
        Assert.Equal(selector, Control.FromHandle(focus)?.FindForm());
        Assert.True(PostMessage(focus, 0x0100, (IntPtr)Keys.Escape, IntPtr.Zero));
        System.Windows.Forms.Application.DoEvents();

        Assert.False(selector.Visible);
        Assert.Null(selector.SelectedRegion);
        Assert.Null(selector.TextRecognitionFeedback);
    }

    [Fact]
    public void RecognitionShortcutKeepsKeyboardFocusForImmediateEscape()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var bar = (ToolStrip)typeof(RegionSelectorForm).GetField("_screenSelectionBar", flags)!.GetValue(selector)!;
        var switched = false;
        var barFocused = false;
        var focusOnSelector = false;
        var posted = false;
        var timedOut = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 3000 };
        timer.Tick += (_, _) => { timedOut = true; timer.Stop(); selector.Close(); };
        selector.Shown += (_, _) => selector.BeginInvoke(() =>
        {
            selector.Activate();
            barFocused = bar.Focus();
            switched = selector.TryStartTextRecognitionFromShortcut();
            var focus = GetFocus();
            focusOnSelector = Control.FromHandle(focus)?.FindForm() == selector;
            if (!focusOnSelector)
            {
                selector.Close();
                return;
            }
            posted = PostMessage(focus, 0x0100, (IntPtr)Keys.Escape, IntPtr.Zero);
            if (!posted)
            {
                selector.Close();
            }
        });

        timer.Start();
        selector.ShowDialog();
        timer.Stop();

        Assert.False(timedOut);
        Assert.True(barFocused);
        Assert.True(switched);
        Assert.True(focusOnSelector);
        Assert.True(posted);
        Assert.Null(selector.SelectedRegion);
        Assert.Null(selector.TextRecognitionFeedback);
    }

    [Fact]
    public void DirectRecognitionHasKeyboardFocusForImmediateEscape()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        selector.StartTextRecognition(direct: true);
        var posted = false;
        var focused = false;
        var timedOut = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 3000 };
        timer.Tick += (_, _) => { timedOut = true; timer.Stop(); selector.Close(); };
        selector.Shown += (_, _) => selector.BeginInvoke(() =>
        {
            var focus = GetFocus();
            focused = Control.FromHandle(focus)?.FindForm() == selector;
            if (focused)
            {
                posted = PostMessage(focus, 0x0100, (IntPtr)Keys.Escape, IntPtr.Zero);
            }
            if (!posted)
            {
                selector.Close();
            }
        });

        timer.Start();
        selector.ShowDialog();
        timer.Stop();

        Assert.False(timedOut);
        Assert.True(focused);
        Assert.True(posted);
        Assert.Null(selector.SelectedRegion);
        Assert.Null(selector.TextRecognitionFeedback);
    }

    [Fact]
    public void RecognitionShortcutSwitchesEmptyCaptureAndEscapeCancels()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var bar = (ToolStrip)typeof(RegionSelectorForm).GetField("_screenSelectionBar", flags)!.GetValue(selector)!;

        Assert.True(selector.TryStartTextRecognitionFromShortcut());
        Assert.False(bar.Visible);
        Assert.Equal(Cursors.Cross, selector.Cursor);
        Assert.False(selector.TryStartTextRecognitionFromShortcut());

        var args = new object[] { new Message(), Keys.Escape };
        Assert.True((bool)typeof(RegionSelectorForm).GetMethod("ProcessCmdKey", flags)!.Invoke(selector, args)!);
        Assert.False(selector.Visible);
        Assert.Null(selector.SelectedRegion);
        Assert.Null(selector.TextRecognitionFeedback);
    }

    [Fact]
    public void RecognitionShortcutDoesNotDiscardActiveOrCompletedSelection()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var down = typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!;
        var move = typeof(RegionSelectorForm).GetMethod("OnMouseMove", flags)!;
        var up = typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!;
        var selectionField = typeof(RegionSelectorForm).GetField("_selection", flags)!;
        down.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
        move.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 0, 40, 35, 0)]);
        var selection = (Rectangle)selectionField.GetValue(selector)!;

        Assert.False(selector.TryStartTextRecognitionFromShortcut());
        Assert.Equal(selection, selectionField.GetValue(selector));

        up.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
        Assert.False(selector.TryStartTextRecognitionFromShortcut());
        Assert.Equal(selection, selectionField.GetValue(selector));
    }

    [Fact]
    public void RecognitionShortcutCancelsFromWindowSelection()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var bar = (ToolStrip)typeof(RegionSelectorForm).GetField("_screenSelectionBar", flags)!.GetValue(selector)!;
        var windowButton = bar.Items.OfType<ToolStripButton>()
            .Single(button => button.Text == AppLocalization.Translate("Settings.CaptureSelectWindow"));
        windowButton.PerformClick();
        Assert.True(windowButton.Checked);

        typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
            .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
        Assert.False(selector.TryStartTextRecognitionFromShortcut());
        typeof(RegionSelectorForm).GetField("_windowMouseDown", flags)!.SetValue(selector, false);
        selector.Capture = false;
        Assert.True(selector.TryStartTextRecognitionFromShortcut());
        var args = new object[] { new Message(), Keys.Escape };
        Assert.True((bool)typeof(RegionSelectorForm).GetMethod("ProcessCmdKey", flags)!.Invoke(selector, args)!);

        Assert.False(selector.Visible);
        Assert.Null(selector.SelectedRegion);
        Assert.Null(selector.TextRecognitionFeedback);
    }

    [Fact]
    public void EscapeCancelsTextRegionSelectionWithoutClosingCapture()
    {
        using var bitmap = new Bitmap(40, 40);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var selecting = typeof(RegionSelectorForm).GetField("_selectingTextRecognitionRegion", flags)!;
        var bar = (ToolStrip)typeof(RegionSelectorForm).GetField("_screenSelectionBar", flags)!.GetValue(selector)!;
        var recognizeButton = bar.Items.OfType<ToolStripButton>()
            .Single(button => button.AccessibleName == AppLocalization.Translate("Ocr.Title"));

        recognizeButton.PerformClick();

        Assert.True((bool)selecting.GetValue(selector)!);
        Assert.False(bar.Visible);
        Assert.Equal(Cursors.Cross, selector.Cursor);
        typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
            .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0)]);
        Assert.True((bool)typeof(RegionSelectorForm).GetField("_isSelecting", flags)!.GetValue(selector)!);
        var arguments = new object[] { new Message(), Keys.Escape };

        var handled = (bool)typeof(RegionSelectorForm).GetMethod("ProcessCmdKey", flags)!.Invoke(selector, arguments)!;

        Assert.True(handled);
        Assert.False((bool)selecting.GetValue(selector)!);
        Assert.True(bar.Visible);
        Assert.True(selector.Visible);
    }

    [Fact]
    public void TextRecognitionUsesCrossCursorAndStartsWhenSelectionIsReleased()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var bar = (ToolStrip)typeof(RegionSelectorForm).GetField("_screenSelectionBar", flags)!.GetValue(selector)!;
        var button = bar.Items.OfType<ToolStripButton>()
            .Single(item => item.AccessibleName == AppLocalization.Translate("Ocr.Title"));
        var calls = new List<Size>();
        var completion = new TaskCompletionSource<TextReadResult>();
        selector.ReadText = (image, _) => { calls.Add(image.Size); return completion.Task; };
        var down = typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!;
        var move = typeof(RegionSelectorForm).GetMethod("OnMouseMove", flags)!;
        var up = typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!;

        button.PerformClick();
        move.Invoke(selector, [new MouseEventArgs(MouseButtons.None, 0, 10, 10, 0)]);
        Assert.Equal(Cursors.Cross, selector.Cursor);

        down.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
        up.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 11, 11, 0)]);
        Assert.Empty(calls);
        Assert.Equal(Cursors.Cross, selector.Cursor);

        down.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
        move.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 0, 40, 35, 0)]);
        Assert.Empty(calls);
        Assert.Equal(Cursors.Cross, selector.Cursor);
        using var rendered = new Bitmap(100, 100);
        using (var graphics = Graphics.FromImage(rendered))
        using (var paint = new PaintEventArgs(graphics, new Rectangle(0, 0, 100, 100)))
        {
            typeof(RegionSelectorForm).GetMethod("OnPaint", flags)!.Invoke(selector, [paint]);
        }
        Assert.NotEqual(Color.White.ToArgb(), rendered.GetPixel(25, 7).ToArgb());
        up.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);

        Assert.Equal(new Size(30, 25), Assert.Single(calls));
        Assert.Equal(new Rectangle(10, 10, 30, 25), (Rectangle)typeof(RegionSelectorForm).GetField("_selection", flags)!.GetValue(selector)!);
        Assert.False(bar.Visible);
        Assert.Equal(Cursors.WaitCursor, selector.Cursor);
        Assert.False(selector.TryStartTextRecognitionFromShortcut());
        Assert.False(((ToolStrip)typeof(RegionSelectorForm).GetField("_actionBar", flags)!.GetValue(selector)!).Visible);
        Assert.Null(selector.TextRecognitionFeedback);
        using (var flashImage = new Bitmap(100, 100))
        using (var graphics = Graphics.FromImage(flashImage))
        using (var paint = new PaintEventArgs(graphics, new Rectangle(0, 0, 100, 100)))
        {
            typeof(RegionSelectorForm).GetMethod("OnPaint", flags)!.Invoke(selector, [paint]);
            Assert.Equal(Color.FromArgb(0, 210, 170).ToArgb(), flashImage.GetPixel(9, 20).ToArgb());
        }
        var timer = (System.Windows.Forms.Timer)typeof(RegionSelectorForm).GetField("_sendToEditorFlashTimer", flags)!.GetValue(selector)!;
        Assert.True(timer.Enabled);
        var flashVisible = (bool)typeof(RegionSelectorForm).GetField("_sendToEditorFlashVisible", flags)!.GetValue(selector)!;
        typeof(System.Windows.Forms.Timer).GetMethod("OnTick", flags)!.Invoke(timer, [EventArgs.Empty]);
        Assert.NotEqual(flashVisible, (bool)typeof(RegionSelectorForm).GetField("_sendToEditorFlashVisible", flags)!.GetValue(selector)!);
        down.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 50, 50, 0)]);
        Assert.Equal(new Rectangle(10, 10, 30, 25), (Rectangle)typeof(RegionSelectorForm).GetField("_selection", flags)!.GetValue(selector)!);
        Assert.DoesNotContain(System.Windows.Forms.Application.OpenForms.Cast<Form>(), form => form is TextRecognitionForm);
        completion.SetResult(new TextReadResult(TextReadStatus.Empty));
        System.Windows.Forms.Application.DoEvents();
    }

    [Fact]
    public void TextRecognitionStartsOnNativeMouseRelease()
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        var bar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_screenSelectionBar", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(selector)!;
        var button = bar.Items.OfType<ToolStripButton>()
            .Single(item => item.AccessibleName == AppLocalization.Translate("Ocr.Title"));
        var calls = new List<Size>();
        var completion = new TaskCompletionSource<TextReadResult>();
        selector.ReadText = (image, _) => { calls.Add(image.Size); return completion.Task; };
        button.PerformClick();

        SendMessage(selector.Handle, 0x0201, new IntPtr(1), MousePoint(10, 10));
        SendMessage(selector.Handle, 0x0200, new IntPtr(1), MousePoint(40, 35));
        Assert.Empty(calls);
        SendMessage(selector.Handle, 0x0202, IntPtr.Zero, MousePoint(40, 35));

        Assert.Equal(new Size(30, 25), Assert.Single(calls));
        completion.SetResult(new TextReadResult(TextReadStatus.Empty));
        System.Windows.Forms.Application.DoEvents();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TextSelectionClosesModalCaptureWithResultOnRelease(bool recognized)
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        var barScreen = (Rectangle)typeof(RegionSelectorForm)
            .GetField("_screenUnderCursorAtStart", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(selector)!;
        var bar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_screenSelectionBar", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(selector)!;
        var button = bar.Items.OfType<ToolStripButton>()
            .Single(item => item.AccessibleName == AppLocalization.Translate("Ocr.Title"));
        string? copied = null;
        Size? sourceSize = null;
        selector.CopyRecognizedText = text => copied = text;
        selector.ReadText = (source, _) =>
        {
            sourceSize = source.Size;
            return Task.FromResult(recognized
                ? new TextReadResult(TextReadStatus.Success, "Recognized")
                : new TextReadResult(TextReadStatus.Empty));
        };
        var timedOut = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 5000 };
        timer.Tick += (_, _) =>
        {
            timedOut = true;
            timer.Stop();
            System.Windows.Forms.Application.OpenForms.OfType<TextRecognitionForm>().SingleOrDefault()?.Close();
            selector.Close();
        };
        selector.Shown += (_, _) => selector.BeginInvoke(() =>
        {
            var buttonPoint = new Point(button.Bounds.Left + button.Bounds.Width / 2, button.Bounds.Top + button.Bounds.Height / 2);
            SendMessage(bar.Handle, 0x0201, new IntPtr(1), MousePoint(buttonPoint.X, buttonPoint.Y));
            SendMessage(bar.Handle, 0x0202, IntPtr.Zero, MousePoint(buttonPoint.X, buttonPoint.Y));
            SendMessage(selector.Handle, 0x0201, new IntPtr(1), MousePoint(10, 10));
            SendMessage(selector.Handle, 0x0200, new IntPtr(1), MousePoint(40, 35));
            SendMessage(selector.Handle, 0x0202, IntPtr.Zero, MousePoint(40, 35));
        });
        timer.Start();
        var result = selector.ShowDialog();
        timer.Stop();

        Assert.False(timedOut);
        Assert.Equal(DialogResult.Cancel, result);
        Assert.False(selector.Visible);
        Assert.Equal(new Size(30, 25), sourceSize);
        Assert.Equal(recognized ? "Recognized" : null, copied);
        Assert.Equal((barScreen, recognized ? TextReadStatus.Success : TextReadStatus.Empty),
            selector.TextRecognitionFeedback);
    }

    [Fact]
    public void TextResultIsCenteredWithinSelectedMonitor()
    {
        var area = new Rectangle(-1920, 100, 1920, 1040);
        Assert.Equal(new Point(-1285, 395),
            RegionSelectorForm.CenterDialogInWorkingArea(area, new Size(650, 450)));
        Assert.Equal(area.Location, RegionSelectorForm.CenterDialogInWorkingArea(area, new Size(2500, 1200)));
    }

    private static IntPtr MousePoint(int x, int y) => new(x | (y << 16));

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    [Fact]
    public void WindowModeHighlightsTheWindowUnderThePointerAndClearsPreviousHighlight()
    {
        using var background = new Bitmap(100, 100);
        using (var graphics = Graphics.FromImage(background))
        {
            graphics.Clear(Color.White);
        }
        using var selector = new RegionSelectorForm(background, selectWindowInitially: true);
        var virtualBounds = SystemInformation.VirtualScreen;
        var window = new CaptureWindow(new IntPtr(123), 1, 2);
        selector.FindWindowAt = (point, _) => point.X < virtualBounds.X + 50
            ? new WindowHit(window, new Rectangle(virtualBounds.X + 10, virtualBounds.Y + 10, 25, 25))
            : new WindowHit(window, new Rectangle(virtualBounds.X + 60, virtualBounds.Y + 10, 25, 25));
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var move = typeof(RegionSelectorForm).GetMethod("OnMouseMove", flags)!;
        var paint = typeof(RegionSelectorForm).GetMethod("OnPaint", flags)!;
        using var rendered = new Bitmap(100, 100);
        using var canvas = Graphics.FromImage(rendered);

        move.Invoke(selector, [new MouseEventArgs(MouseButtons.None, 0, 20, 20, 0)]);
        paint.Invoke(selector, [new PaintEventArgs(canvas, new Rectangle(0, 0, 100, 100))]);
        Assert.Equal(Color.White.ToArgb(), rendered.GetPixel(20, 20).ToArgb());
        Assert.True(rendered.GetPixel(70, 20).R < 200);

        move.Invoke(selector, [new MouseEventArgs(MouseButtons.None, 0, 70, 20, 0)]);
        paint.Invoke(selector, [new PaintEventArgs(canvas, new Rectangle(0, 0, 100, 100))]);
        Assert.True(rendered.GetPixel(20, 20).R < 200);
        Assert.Equal(Color.White.ToArgb(), rendered.GetPixel(70, 20).ToArgb());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WindowSelectionReportsUnavailableAndAllowsRetry(bool disappearsBeforeClick)
    {
        using var background = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(background, selectWindowInitially: true);
        var virtualBounds = SystemInformation.VirtualScreen;
        var window = new CaptureWindow(new IntPtr(123), 1, 2);
        var hit = new WindowHit(window, new Rectangle(virtualBounds.X + 10, virtualBounds.Y + 10, 25, 25));
        var available = true;
        selector.FindWindowAt = (_, _) => available ? hit : null;
        var captureAttempts = 0;
        selector.CaptureWindow = _ =>
        {
            captureAttempts++;
            throw new WindowCaptureException();
        };
        var failures = 0;
        selector.WindowUnavailable = () => failures++;
        selector.Show();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var mouse = new MouseEventArgs(MouseButtons.Left, 1, 20, 20, 0);
        typeof(RegionSelectorForm).GetMethod("OnMouseMove", flags)!.Invoke(selector, [mouse]);
        typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!.Invoke(selector, [mouse]);
        available = !disappearsBeforeClick;
        typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!.Invoke(selector, [mouse]);

        Assert.Equal(1, failures);
        Assert.Equal(disappearsBeforeClick ? 0 : 1, captureAttempts);
        Assert.True(selector.Visible);
        Assert.Null(selector.TakeWindowBitmap());
    }

    [Fact]
    public void ActiveDocumentSessionUsesDocumentSessionCaptureIcon()
    {
        using var background = new Bitmap(140, 100);
        using var selector = new RegionSelectorForm(background, documentSessionActive: true);
        var actionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_actionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var sendButton = Assert.Single(actionBar.Items.OfType<ToolStripButton>(), button =>
            (button.ToolTipText ?? string.Empty).StartsWith(
                AppLocalization.Translate("Capture.Region.SendToDocument"),
                StringComparison.Ordinal));

        Assert.NotNull(sendButton.Image);
    }

    [Fact]
    public void BufferedSelectionPaintPreservesNativeUpdateRegion()
    {
        using var background = new Bitmap(140, 100);
        using (var graphics = Graphics.FromImage(background))
        {
            graphics.Clear(Color.White);
        }

        using var selector = new RegionSelectorForm(background);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var selectionField = typeof(RegionSelectorForm).GetField("_selection", flags)!;
        var paintRegionField = typeof(RegionSelectorForm).GetField("_paintUpdateRegion", flags)!;
        var paint = typeof(RegionSelectorForm).GetMethod("OnPaint", flags)!;
        var previous = new Rectangle(20, 20, 60, 35);
        var next = new Rectangle(20, 20, 70, 40);
        using var rendered = new Bitmap(background.Width, background.Height);
        selectionField.SetValue(selector, previous);
        using (var graphics = Graphics.FromImage(rendered))
        using (var args = new PaintEventArgs(graphics, new Rectangle(Point.Empty, rendered.Size)))
        {
            paint.Invoke(selector, [args]);
        }

        background.SetPixel(50, 38, Color.Magenta);
        using var dirtyRegion = (Region)typeof(RegionSelectorForm)
            .GetMethod("CreateSelectionDirtyRegion", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [previous, next])!;
        selectionField.SetValue(selector, next);
        paintRegionField.SetValue(selector, dirtyRegion);
        try
        {
            using var graphics = Graphics.FromImage(rendered);
            var boundingClip = Rectangle.Ceiling(dirtyRegion.GetBounds(graphics));
            graphics.SetClip(boundingClip);
            using var args = new PaintEventArgs(graphics, boundingClip);
            paint.Invoke(selector, [args]);
            Assert.Equal(Color.White.ToArgb(), rendered.GetPixel(50, 38).ToArgb());
        }
        finally
        {
            paintRegionField.SetValue(selector, null);
        }
    }

    [Theory]
    [InlineData(512)]
    [InlineData(4096)]
    [InlineData(6000)]
    public void GrowingLargeSelectionDoesNotInvalidateUnchangedInterior(int width)
    {
        var previous = new Rectangle(20, 20, width, 800);
        var next = new Rectangle(20, 20, width + 12, 805);
        var createRegion = typeof(RegionSelectorForm).GetMethod("CreateSelectionDirtyRegion", BindingFlags.Static | BindingFlags.NonPublic)!;
        using var dirtyRegion = (Region)createRegion.Invoke(null, [previous, next])!;
        using var transform = new System.Drawing.Drawing2D.Matrix();

        Assert.False(dirtyRegion.IsVisible(previous.Left + (width / 2), previous.Top + 400));
        Assert.True(dirtyRegion.IsVisible(previous.Right + 8, previous.Top + 400));
        Assert.True(dirtyRegion.IsVisible(previous.Left, previous.Top));
        Assert.True(dirtyRegion.IsVisible(next.Right, next.Bottom));
        var repaintedArea = dirtyRegion.GetRegionScans(transform).Sum(bounds => bounds.Width * bounds.Height);
        Assert.True(repaintedArea < (long)previous.Width * previous.Height / 4);
    }

    [Theory]
    [InlineData(20, 20, 90, 50)]
    [InlineData(20, 20, 30, 20)]
    [InlineData(45, 30, 60, 35)]
    public void IncrementalSelectionPaintMatchesFullPaint(int left, int top, int width, int height)
    {
        using var background = new Bitmap(140, 100);
        using (var graphics = Graphics.FromImage(background))
        {
            graphics.Clear(Color.White);
        }

        using var selector = new RegionSelectorForm(background);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var selectionField = typeof(RegionSelectorForm).GetField("_selection", flags)!;
        var paint = typeof(RegionSelectorForm).GetMethod("OnPaint", flags)!;
        var imageBounds = new Rectangle(Point.Empty, background.Size);
        var previous = new Rectangle(20, 20, 60, 35);
        var next = new Rectangle(left, top, width, height);
        using var incremental = new Bitmap(background.Width, background.Height);
        selectionField.SetValue(selector, previous);
        using (var graphics = Graphics.FromImage(incremental))
        using (var args = new PaintEventArgs(graphics, imageBounds))
        {
            paint.Invoke(selector, [args]);
        }

        using var dirtyRegion = (Region)typeof(RegionSelectorForm)
            .GetMethod("CreateSelectionDirtyRegion", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [previous, next])!;
        selectionField.SetValue(selector, next);
        using (var graphics = Graphics.FromImage(incremental))
        {
            graphics.SetClip(dirtyRegion, System.Drawing.Drawing2D.CombineMode.Replace);
            using var args = new PaintEventArgs(graphics, Rectangle.Ceiling(dirtyRegion.GetBounds(graphics)));
            paint.Invoke(selector, [args]);
        }

        using var complete = new Bitmap(background.Width, background.Height);
        using (var graphics = Graphics.FromImage(complete))
        using (var args = new PaintEventArgs(graphics, imageBounds))
        {
            paint.Invoke(selector, [args]);
        }

        for (var row = 0; row < background.Height; row++)
        {
            for (var column = 0; column < background.Width; column++)
            {
                Assert.Equal(complete.GetPixel(column, row).ToArgb(), incremental.GetPixel(column, row).ToArgb());
            }
        }
    }

    [Theory]
    [InlineData("_screenSelectionBar")]
    [InlineData("_actionBar")]
    public void FloatingBarCornersAreSymmetric(string fieldName)
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap);
        var bar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        using var host = new Form
        {
            BackColor = Color.Magenta,
            ClientSize = new Size(1000, 100),
            FormBorderStyle = FormBorderStyle.None,
            ShowInTaskbar = false,
        };
        host.Controls.Add(bar);
        bar.Visible = true;
        bar.Location = new Point(10, 10);
        host.Show();
        using var rendered = new Bitmap(host.ClientSize.Width, host.ClientSize.Height);
        host.DrawToBitmap(rendered, host.ClientRectangle);
        Assert.NotNull(bar.Region);

        for (var cornerOffset = 0; cornerOffset < 4; cornerOffset++)
        {
            for (var row = 0; row < bar.Height; row++)
            {
                var leftPixel = rendered.GetPixel(bar.Left + cornerOffset, bar.Top + row);
                var rightPixel = rendered.GetPixel(bar.Right - 1 - cornerOffset, bar.Top + row);
                Assert.Equal(leftPixel, rightPixel);
                Assert.Equal(leftPixel, rendered.GetPixel(bar.Left + cornerOffset, bar.Bottom - 1 - row));
                Assert.Equal(bar.Region.IsVisible(cornerOffset, row),
                    bar.Region.IsVisible(bar.Width - 1 - cornerOffset, row));
                Assert.Equal(bar.Region.IsVisible(cornerOffset, row),
                    bar.Region.IsVisible(cornerOffset, bar.Height - 1 - row));
            }
        }

        Assert.False(bar.Region.IsVisible(0, 0));
        Assert.True(bar.Region.IsVisible(0, bar.Height / 2));
            Assert.Equal(bar.BackColor.ToArgb(), rendered.GetPixel(bar.Left, bar.Top + bar.Height / 2).ToArgb());
    }

    [Theory]
    [InlineData(EditTool.Freehand)]
    [InlineData(EditTool.Counter)]
    [InlineData(EditTool.Highlight)]
    [InlineData(EditTool.Blur)]
    [InlineData(EditTool.Pixelated)]
    [InlineData(EditTool.Text)]
    public void FloatingBarsKeepDefaultCursorWhenRestoredToolChangesSelectionCursor(EditTool lastCaptureTool)
    {
        using var bitmap = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(bitmap, lastCaptureTool: lastCaptureTool);
        typeof(RegionSelectorForm).GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, new Rectangle(0, 0, 100, 100));
        selector.Cursor = (Cursor)typeof(RegionSelectorForm)
            .GetMethod("GetCursorForLocation", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(selector, [new Point(50, 50)])!;

        Assert.Equal(lastCaptureTool == EditTool.Text ? Cursors.IBeam : Cursors.Cross, selector.Cursor);
        foreach (var fieldName in new[] { "_actionBar", "_screenSelectionBar" })
        {
            var bar = (ToolStrip)typeof(RegionSelectorForm)
                .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(selector)!;

            Assert.Equal(Cursors.Default, bar.Cursor);
        }
    }

    [Fact]
    public void DrawingButtonSelectsFreehandWhenLastToolWasNotADrawingTool()
    {
        using var bitmap = new Bitmap(4, 4);
        using var selector = new RegionSelectorForm(bitmap, lastCaptureTool: EditTool.Counter);
        var drawingButton = (ToolStripButton)typeof(RegionSelectorForm)
            .GetField("_drawingButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;

        drawingButton.PerformClick();

        Assert.Equal(EditTool.Freehand, selector.LastUsedTool);
    }

    [Theory]
    [InlineData(EditTool.Circle, "_drawingButton", "Circle")]
    [InlineData(EditTool.Highlight, "_highlightButton", "Highlight")]
    [InlineData(EditTool.Counter, "_counterButton", "Counter")]
    [InlineData(EditTool.Text, "_textButton", "Text")]
    public void ClickingActiveToolButtonKeepsToolActive(EditTool tool, string buttonFieldName, string expectedActiveTool)
    {
        using var bitmap = new Bitmap(4, 4);
        using var selector = new RegionSelectorForm(bitmap, lastCaptureTool: tool);
        var button = (ToolStripButton)typeof(RegionSelectorForm)
            .GetField(buttonFieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var activeToolField = typeof(RegionSelectorForm)
            .GetField("_annotationTool", BindingFlags.Instance | BindingFlags.NonPublic)!;

        button.PerformClick();

        Assert.Equal(expectedActiveTool, activeToolField.GetValue(selector)!.ToString());
    }

    [Fact]
    public void SelectingActiveDrawingMenuItemKeepsToolActive()
    {
        using var bitmap = new Bitmap(4, 4);
        using var selector = new RegionSelectorForm(bitmap, lastCaptureTool: EditTool.Circle);
        var drawingDropdown = (ToolStripDropDownButton)typeof(RegionSelectorForm)
            .GetField("_drawingDropdownButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var circleMenuItem = Assert.Single(
            drawingDropdown.DropDownItems.OfType<ToolStripMenuItem>(),
            item => item.Tag?.ToString() == "Circle");

        circleMenuItem.PerformClick();

        Assert.Equal("Circle", typeof(RegionSelectorForm)
            .GetField("_annotationTool", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!.ToString());
    }

    [Fact]
    public void SelectionDrawingEndpointUsesShiftConstraintOnlyWhenPressed()
    {
        var constrainEndpoint = typeof(RegionSelectorForm).GetMethod(
            "ConstrainEndpointForShift",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var start = new Point(10, 10);
        var end = new Point(18, 16);

        var constrainedEnd = (Point)constrainEndpoint.Invoke(null, [start, end, EditTool.Line, true])!;
        var unchangedEnd = (Point)constrainEndpoint.Invoke(null, [start, end, EditTool.Line, false])!;

        Assert.Equal(new Point(17, 17), constrainedEnd);
        Assert.Equal(end, unchangedEnd);
    }

    [Fact]
    public void HighlightStrokesUseTheirOwnConfiguredColor()
    {
        using var bitmap = new Bitmap(40, 40);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
        }

        using var selector = new RegionSelectorForm(
            bitmap,
            lineColorArgb: Color.Red.ToArgb(),
            highlightColorArgb: Color.Blue.ToArgb(),
            highlightWidth: 12);
        typeof(RegionSelectorForm)
            .GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
        var highlightStrokes = (List<List<Point>>)typeof(RegionSelectorForm)
            .GetField("_highlightStrokes", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        highlightStrokes.Add([new Point(4, 20), new Point(36, 20)]);

        using (var graphics = Graphics.FromImage(bitmap))
        {
            typeof(RegionSelectorForm)
                .GetMethod("DrawHighlightStrokes", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(selector, [graphics]);
        }

        var highlightedPixel = bitmap.GetPixel(20, 20);
        Assert.True(highlightedPixel.B > highlightedPixel.R);
        Assert.True(highlightedPixel.B > highlightedPixel.G);
        Assert.Equal(Color.Red.ToArgb(), ((Color)typeof(RegionSelectorForm)
            .GetField("_lineColor", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!).ToArgb());
    }

    [Fact]
    public void CounterUsesConfiguredSizeAndIndependentTextAndCircleColors()
    {
        using var bitmap = new Bitmap(100, 100);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
        }

        using var selector = new RegionSelectorForm(
            bitmap,
            counterSize: 64,
            counterTextColorArgb: Color.Lime.ToArgb(),
            counterCircleColorArgb: Color.Blue.ToArgb());
        typeof(RegionSelectorForm).GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, new Rectangle(0, 0, 100, 100));
        typeof(RegionSelectorForm).GetMethod("AddCounterMarker", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(selector, [new Point(50, 50)]);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            typeof(RegionSelectorForm).GetMethod("DrawCounterMarkers", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(selector, [graphics]);
        }

        var markers = (List<ImageEditingService.CounterMarker>)typeof(RegionSelectorForm)
            .GetField("_counterMarkers", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        Assert.Equal(64, Assert.Single(markers).Diameter);
        var hasBlueCirclePixels = false;
        var hasGreenTextPixels = false;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                hasBlueCirclePixels |= pixel.B > pixel.R && pixel.B > pixel.G;
                hasGreenTextPixels |= pixel.G > pixel.R && pixel.G > pixel.B;
            }
        }

        Assert.True(hasBlueCirclePixels);
        Assert.True(hasGreenTextPixels);
    }

    [Fact]
    public void CoverMaskUsesItsOwnConfiguredColor()
    {
        using var bitmap = new Bitmap(8, 8);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
        }

        using var selector = new RegionSelectorForm(
            bitmap,
            maskMode: MaskMode.Solid,
            lineColorArgb: Color.Red.ToArgb(),
            maskColorArgb: Color.Blue.ToArgb());
        typeof(RegionSelectorForm).GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, new Rectangle(0, 0, 8, 8));
        typeof(RegionSelectorForm).GetField("_maskStart", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, new Point(1, 1));
        typeof(RegionSelectorForm).GetField("_maskEnd", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, new Point(5, 5));
        typeof(RegionSelectorForm).GetField("_isDrawingMaskRegion", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, true);

        typeof(RegionSelectorForm).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0)]);

        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(2, 2).ToArgb());
        Assert.Equal(Color.Red.ToArgb(), ((Color)typeof(RegionSelectorForm)
            .GetField("_lineColor", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!).ToArgb());
    }

    [Theory]
    [InlineData(EditTool.Blur, MaskMode.Solid)]
    [InlineData(EditTool.Pixelated, MaskMode.Pixelate)]
    public void LastMaskToolIsRestoredAsActive(EditTool lastCaptureTool, MaskMode expectedMode)
    {
        using var bitmap = new Bitmap(4, 4);
        using var selector = new RegionSelectorForm(bitmap, lastCaptureTool: lastCaptureTool);
        var isMaskModeActive = (bool)typeof(RegionSelectorForm)
            .GetField("_isMaskModeActive", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var maskDropdownButton = (ToolStripDropDownButton)typeof(RegionSelectorForm)
            .GetField("_maskDropdownButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var checkedMenuItem = Assert.Single(
            maskDropdownButton.DropDownItems.OfType<ToolStripMenuItem>(),
            item => item.Checked);

        Assert.True(isMaskModeActive);
        Assert.Equal(expectedMode, (MaskMode)checkedMenuItem.Tag!);
    }

    [Fact]
    public void InitialScreenSelectionBarOffersFullScreenCurrentScreenAndEachDisplay()
    {
        var cursorScreenBounds = Screen.FromPoint(Cursor.Position).Bounds;
        var virtualBounds = SystemInformation.VirtualScreen;
        using var bitmap = new Bitmap(4, 4);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        var screenSelectionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_screenSelectionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var buttons = screenSelectionBar.Items.OfType<ToolStripButton>().ToArray();
        var itemsWidth = screenSelectionBar.Items
            .Cast<ToolStripItem>()
            .Sum(item => item.GetPreferredSize(Size.Empty).Width + item.Margin.Horizontal)
            + screenSelectionBar.Padding.Horizontal;

        Assert.True(screenSelectionBar.Visible);
        Assert.Equal(DockStyle.None, screenSelectionBar.Dock);
        Assert.Equal(52, screenSelectionBar.MinimumSize.Height);
        Assert.Equal(itemsWidth, screenSelectionBar.MinimumSize.Width);
        Assert.True(screenSelectionBar.Width >= screenSelectionBar.MinimumSize.Width);
        var expectedScreenCenter = cursorScreenBounds.Left - virtualBounds.Left + (cursorScreenBounds.Width / 2);
        var actualBarCenter = screenSelectionBar.Left + (screenSelectionBar.Width / 2);
        Assert.InRange(
            Math.Abs(actualBarCenter - expectedScreenCenter),
            0,
            1);
        Assert.Equal(cursorScreenBounds.Top - virtualBounds.Top + 12, screenSelectionBar.Top);
        var hasMultipleScreens = Screen.AllScreens.Length > 1;
        Assert.Equal(hasMultipleScreens ? Screen.AllScreens.Length + 3 : 3, buttons.Length);
        var fullScreenButton = Assert.Single(buttons, button => button.Text == AppLocalization.Translate("Capture.Region.FullScreen"));
        Assert.NotNull(fullScreenButton.Image);
        Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, fullScreenButton.DisplayStyle);
        if (hasMultipleScreens)
        {
            var currentScreenButton = Assert.Single(buttons, button => button.Text == AppLocalization.Translate("Capture.Region.CurrentScreen"));
            Assert.NotNull(currentScreenButton.Image);
            Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, currentScreenButton.DisplayStyle);
            for (var index = 1; index <= Screen.AllScreens.Length; index++)
            {
                var label = $"{AppLocalization.Translate("Capture.Region.Screen")} {index}";
                if (Screen.AllScreens[index - 1].Bounds == cursorScreenBounds)
                {
                    Assert.DoesNotContain(buttons, button => button.Text == label);
                }
                else
                {
                    Assert.Contains(buttons, button => button.Text == label);
                }
            }
        }

        buttons.Single(button => button.Text == AppLocalization.Translate("Capture.Region.FullScreen")).PerformClick();

        Assert.Equal(new Rectangle(Point.Empty, bitmap.Size), selector.SelectedRegion);
        Assert.Equal(RegionSelectionAction.Capture, selector.SelectedAction);
    }

    [Fact]
    public void NumberedScreenButtonSelectsTheScreenBoundsInsideTheVirtualDesktop()
    {
        var virtualBounds = SystemInformation.VirtualScreen;
        using var bitmap = new Bitmap(Math.Max(4, virtualBounds.Width), Math.Max(4, virtualBounds.Height));
        using var selector = new RegionSelectorForm(bitmap);
        var screenSelectionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_screenSelectionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        if (Screen.AllScreens.Length == 1)
        {
            Assert.Equal(3, screenSelectionBar.Items.OfType<ToolStripButton>().Count());
            return;
        }
        var cursorScreenBounds = (Rectangle)typeof(RegionSelectorForm)
            .GetField("_screenUnderCursorAtStart", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var screenIndex = Array.FindIndex(Screen.AllScreens, screen => screen.Bounds != cursorScreenBounds);
        var firstScreenButton = screenSelectionBar.Items
            .OfType<ToolStripButton>()
            .Single(button => button.Text == $"{AppLocalization.Translate("Capture.Region.Screen")} {screenIndex + 1}");

        firstScreenButton.PerformClick();

        var screenBounds = Screen.AllScreens[screenIndex].Bounds;
        var expectedSelection = Rectangle.Intersect(
            new Rectangle(
                screenBounds.X - virtualBounds.X,
                screenBounds.Y - virtualBounds.Y,
                screenBounds.Width,
                screenBounds.Height),
            new Rectangle(Point.Empty, bitmap.Size));
        Assert.Equal(expectedSelection, selector.SelectedRegion);
        Assert.Equal(RegionSelectionAction.Capture, selector.SelectedAction);
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(1, 0, false)]
    [InlineData(2, 0, true)]
    [InlineData(2, 0, false)]
    [InlineData(2, 1, true)]
    [InlineData(2, 1, false)]
    [InlineData(3, 0, true)]
    [InlineData(3, 0, false)]
    [InlineData(3, 1, true)]
    [InlineData(3, 1, false)]
    [InlineData(3, 2, true)]
    [InlineData(3, 2, false)]
    public void ScreenSelectionBarOffersMonitorChoicesOnlyForMultipleScreens(int screenCount, int currentScreenIndex, bool showToolLabels)
    {
        using var bitmap = new Bitmap(4, 4);
        using var selector = new RegionSelectorForm(bitmap, showToolLabels: showToolLabels);
        var cursorScreenBounds = (Rectangle)typeof(RegionSelectorForm)
            .GetField("_screenUnderCursorAtStart", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var screens = Enumerable.Range(0, screenCount)
            .Select(index => new Rectangle(cursorScreenBounds.Right + (index + 1) * 100, cursorScreenBounds.Top, 100, 100))
            .ToArray();
        screens[currentScreenIndex] = cursorScreenBounds;
        using var screenSelectionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetMethod("CreateScreenSelectionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(selector, new object[] { screens })!;
        var expectedLabels = new List<string> { AppLocalization.Translate("Capture.Region.FullScreen"), AppLocalization.Translate("Settings.CaptureSelectWindow") };
        if (screenCount > 1)
        {
            expectedLabels.Add(AppLocalization.Translate("Capture.Region.CurrentScreen"));
            expectedLabels.AddRange(Enumerable.Range(1, screenCount)
                .Where(index => index != currentScreenIndex + 1)
                .Select(index => $"{AppLocalization.Translate("Capture.Region.Screen")} {index}"));
        }
        expectedLabels.Add(AppLocalization.Translate("Ocr.Title"));

        var buttons = screenSelectionBar.Items.OfType<ToolStripButton>().ToArray();
        var expectedTooltips = new List<string> { AppLocalization.Translate("Capture.Region.FullScreenTooltip"), AppLocalization.Translate("Capture.Window.Title") };
        if (screenCount > 1)
        {
            expectedTooltips.Add(AppLocalization.Translate("Capture.Region.CurrentScreenTooltip"));
            expectedTooltips.AddRange(Enumerable.Range(1, screenCount)
                .Where(index => index != currentScreenIndex + 1)
                .Select(index => AppLocalization.Format("Capture.Region.ScreenTooltip", index)));
        }
        expectedTooltips.Add(AppLocalization.Translate("Ocr.Title"));
        Assert.Equal(expectedTooltips, buttons.Select(button => button.ToolTipText));
        Assert.Equal(expectedLabels, buttons.Select(button => button.AccessibleName));
        var expectedTexts = expectedLabels.Take(screenCount > 1 ? 3 : 2).Concat(Enumerable.Range(1, screenCount)
            .Where(index => screenCount > 1 && index != currentScreenIndex + 1)
            .Select(index => showToolLabels ? $"{AppLocalization.Translate("Capture.Region.Screen")} {index}" : $"{index}"))
            .Append(AppLocalization.Translate("Ocr.Title"));
        Assert.Equal(expectedTexts, buttons.Select(button => button.Text));
        Assert.Equal(screenCount > 1 ? 2 : 1, screenSelectionBar.Items.OfType<ToolStripSeparator>().Count());
        Assert.Same(buttons[^1], screenSelectionBar.Items[screenSelectionBar.Items.Count - 1]);
        for (var index = 0; index < buttons.Length; index++)
        {
            var button = buttons[index];
            Assert.True(button.AutoSize);
            var isNumberedScreen = index >= 3 && index < buttons.Length - 1;
            Assert.Equal(isNumberedScreen ? new Padding(3, 3, 3, 3) : new Padding(8, 3, 8, 3), button.Padding);
            Assert.NotNull(button.Image);
            Assert.Equal(showToolLabels || isNumberedScreen ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Image, button.DisplayStyle);
            Assert.Equal(ContentAlignment.MiddleCenter, button.ImageAlign);
            Assert.Equal(ContentAlignment.MiddleCenter, button.TextAlign);
            Assert.Equal(TextImageRelation.ImageBeforeText, button.TextImageRelation);
            Assert.Equal(ToolStripItemImageScaling.None, button.ImageScaling);
        }
    }

    [Fact]
    public void CurrentScreenButtonSelectsTheMonitorUnderTheCursor()
    {
        var virtualBounds = SystemInformation.VirtualScreen;
        using var bitmap = new Bitmap(Math.Max(4, virtualBounds.Width), Math.Max(4, virtualBounds.Height));
        var cursorScreenBounds = Screen.FromPoint(Cursor.Position).Bounds;
        using var selector = new RegionSelectorForm(bitmap);
        var screenSelectionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_screenSelectionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        if (Screen.AllScreens.Length == 1)
        {
            Assert.Equal(3, screenSelectionBar.Items.OfType<ToolStripButton>().Count());
            return;
        }
        var currentScreenButton = screenSelectionBar.Items
            .OfType<ToolStripButton>()
            .Single(button => button.Text == AppLocalization.Translate("Capture.Region.CurrentScreen"));

        currentScreenButton.PerformClick();

        var expectedSelection = Rectangle.Intersect(
            new Rectangle(
                cursorScreenBounds.X - virtualBounds.X,
                cursorScreenBounds.Y - virtualBounds.Y,
                cursorScreenBounds.Width,
                cursorScreenBounds.Height),
            new Rectangle(Point.Empty, bitmap.Size));
        Assert.Equal(expectedSelection, selector.SelectedRegion);
        Assert.Equal(RegionSelectionAction.Capture, selector.SelectedAction);
    }

    [Theory]
    [InlineData("pt-BR", true, "Capturar tela inteira", "Capturar tela atual", "Capturar tela 1")]
    [InlineData("pt-BR", false, "Capturar tela inteira", "Capturar tela atual", "Capturar tela 1")]
    [InlineData("en-US", true, "Capture full screen", "Capture current screen", "Capture screen 1")]
    [InlineData("en-US", false, "Capture full screen", "Capture current screen", "Capture screen 1")]
    public void ScreenSelectionTooltipsAreLocalizedRegardlessOfLabels(string language, bool showToolLabels, string fullScreenTooltip, string currentScreenTooltip, string numberedScreenTooltip)
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            using var bitmap = new Bitmap(4, 4);
            using var selector = new RegionSelectorForm(bitmap, showToolLabels: showToolLabels);
            var cursorScreenBounds = (Rectangle)typeof(RegionSelectorForm)
                .GetField("_screenUnderCursorAtStart", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(selector)!;
            var screens = new[] { new Rectangle(cursorScreenBounds.Right + 100, cursorScreenBounds.Top, 100, 100), cursorScreenBounds };
            using var bar = (ToolStrip)typeof(RegionSelectorForm)
                .GetMethod("CreateScreenSelectionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(selector, new object[] { screens })!;

            Assert.Equal(new[] { fullScreenTooltip, AppLocalization.Translate("Capture.Window.Title"), currentScreenTooltip, numberedScreenTooltip, AppLocalization.Translate("Ocr.Title") },
                bar.Items.OfType<ToolStripButton>().Select(button => button.ToolTipText));
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NumberedScreenButtonsRenderIconAndTextAsACenteredGroup(bool showToolLabels)
    {
        using var bitmap = new Bitmap(4, 4);
        using var selector = new RegionSelectorForm(bitmap, showToolLabels: showToolLabels);
        var screens = new[] { new Rectangle(100000, 0, 100, 100), new Rectangle(100100, 0, 100, 100) };
        using var bar = (ToolStrip)typeof(RegionSelectorForm)
            .GetMethod("CreateScreenSelectionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(selector, new object[] { screens })!;
        selector.Controls.Add(bar);
        selector.Show();
        var imageBounds = new Dictionary<ToolStripItem, Rectangle>();
        var textBounds = new Dictionary<ToolStripItem, Rectangle>();
        bar.Renderer.RenderItemImage += (_, args) => imageBounds[args.Item] = args.ImageRectangle;
        bar.Renderer.RenderItemText += (_, args) =>
        {
            textBounds[args.Item] = args.TextRectangle;
            Assert.True(args.TextFormat.HasFlag(TextFormatFlags.NoPadding));
        };
        using var rendered = new Bitmap(bar.Width, bar.Height);
        bar.DrawToBitmap(rendered, new Rectangle(Point.Empty, rendered.Size));

        foreach (var button in bar.Items.OfType<ToolStripButton>().Skip(3).SkipLast(1))
        {
            Assert.True(imageBounds.ContainsKey(button));
            Assert.True(textBounds.ContainsKey(button));
            var content = Rectangle.Union(imageBounds[button], textBounds[button]);
            Assert.InRange(Math.Abs(content.Left - (button.Width - content.Right)), 0, 1);
            Assert.InRange(Math.Abs(imageBounds[button].Top - (button.Height - imageBounds[button].Bottom)), 0, 1);
            Assert.InRange(Math.Abs(textBounds[button].Top - (button.Height - textBounds[button].Bottom)), 0, 1);
            Assert.True(textBounds[button].Left > imageBounds[button].Right);
        }
    }

    [Fact]
    public void MaskButtonLabelRemainsStableWhenMaskModeChanges()
    {
        using var bitmap = new Bitmap(4, 4);
        using var selector = new RegionSelectorForm(bitmap, showToolLabels: true);
        var maskButton = (ToolStripButton)typeof(RegionSelectorForm)
            .GetField("_maskButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var maskDropdownButton = (ToolStripDropDownButton)typeof(RegionSelectorForm)
            .GetField("_maskDropdownButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var expectedLabel = AppLocalization.Translate("Editor.Mask");

        foreach (var menuItem in maskDropdownButton.DropDownItems
            .OfType<ToolStripMenuItem>()
            .Where(item => item.Tag is MaskMode))
        {
            menuItem.PerformClick();
            Assert.Equal(expectedLabel, maskButton.Text);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DropdownButtonsKeepCompactWidthWhenLabelsAreEnabled(bool showLabels)
    {
        using var bitmap = new Bitmap(4, 4);
        using var selector = new RegionSelectorForm(bitmap, showToolLabels: showLabels);
        var actionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_actionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var dropdownButtons = actionBar.Items.OfType<ToolStripDropDownButton>().ToArray();

        Assert.Equal(6, dropdownButtons.Length);
        Assert.All(dropdownButtons, button => Assert.Equal(14, button.Width));
        Assert.All(dropdownButtons, button => Assert.Equal(34, button.Height));
        var splitButtons = dropdownButtons
            .Select(button => (ToolStripButton)actionBar.Items[actionBar.Items.IndexOf(button) - 1]);
        Assert.All(splitButtons, button => Assert.Equal(34, button.Height));
        Assert.All(splitButtons, button => Assert.False(button.AutoSize));
    }

    [Fact]
    public void FloatingToolbarOffersEditorConfigurationsForAllAnnotationTools()
    {
        using var bitmap = new Bitmap(20, 20);
        using var selector = new RegionSelectorForm(bitmap);
        var drawingDropdown = GetField<ToolStripDropDownButton>(selector, "_drawingDropdownButton");
        var highlightDropdown = GetField<ToolStripDropDownButton>(selector, "_highlightDropdownButton");
        var maskDropdown = GetField<ToolStripDropDownButton>(selector, "_maskDropdownButton");
        var counterDropdown = GetField<ToolStripDropDownButton>(selector, "_counterDropdownButton");
        var textDropdown = GetField<ToolStripDropDownButton>(selector, "_textDropdownButton");

        Assert.Contains(drawingDropdown.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Text == AppLocalization.Translate("Editor.LineColor"));
        Assert.Contains(drawingDropdown.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Text == AppLocalization.Translate("Editor.FillColor"));
        Assert.Contains(drawingDropdown.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Text == AppLocalization.Translate("Editor.NoFill"));
        var drawingWidthMenu = GetField<ToolStripMenuItem>(selector, "_drawingLineWidthMenuItem");
        Assert.Equal(new[] { 1, 2, 3, 4, 6, 8, 12, 16 }, drawingWidthMenu.DropDownItems.OfType<ToolStripMenuItem>()
            .Where(item => item.Tag is int)
            .Select(item => (int)item.Tag!));
        Assert.Contains(drawingWidthMenu.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag?.ToString() == "custom-size");
        Assert.Contains(drawingDropdown.DropDownItems.OfType<ToolStripMenuItem>(), item => item == drawingWidthMenu);
        Assert.Single(drawingWidthMenu.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag is int width && width == 8).PerformClick();
        Assert.Equal(8, GetField<int>(selector, "_lineWidth"));

        Assert.Equal(new[] { 4, 8, 16, 32 }, highlightDropdown.DropDownItems.OfType<ToolStripMenuItem>()
            .Where(item => item.Tag is int)
            .Select(item => (int)item.Tag!));
        Assert.Contains(highlightDropdown.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag?.ToString() == "custom-size");
        Assert.NotNull(GetField<ToolStripMenuItem>(selector, "_highlightColorMenuItem").Image);
        Assert.Equal(2, maskDropdown.DropDownItems.OfType<ToolStripMenuItem>().Count(item => item.Tag is MaskMode));
        Assert.Equal(new[] { 4, 6, 8, 12, 16, 24, 32 }, GetField<ToolStripMenuItem>(selector, "_maskPixelSizeMenuItem")
            .DropDownItems.OfType<ToolStripMenuItem>()
            .Where(item => item.Tag is int)
            .Select(item => (int)item.Tag!));
        Assert.NotNull(GetField<ToolStripMenuItem>(selector, "_maskColorMenuItem").Image);
        var automaticMaskMenuItem = Assert.Single(
            maskDropdown.DropDownItems.OfType<ToolStripMenuItem>(),
            item => item.Tag?.ToString() == "automatic-mask");
        Assert.Equal("Ctrl+F8", automaticMaskMenuItem.ShortcutKeyDisplayString);

        var counterSizeMenu = GetField<ToolStripMenuItem>(selector, "_counterSizeMenuItem");
        Assert.Equal(new[] { 24, 32, 40, 48, 64, 80 }, counterSizeMenu.DropDownItems.OfType<ToolStripMenuItem>()
            .Where(item => item.Tag is int)
            .Select(item => (int)item.Tag!));
        Assert.NotNull(GetField<ToolStripMenuItem>(selector, "_counterTextColorMenuItem").Image);
        Assert.NotNull(GetField<ToolStripMenuItem>(selector, "_counterCircleColorMenuItem").Image);
        Assert.Contains(counterDropdown.DropDownItems.OfType<ToolStripMenuItem>(), item => item == counterSizeMenu);

        var textFontSizeMenu = GetField<ToolStripMenuItem>(selector, "_textFontSizeMenuItem");
        Assert.Equal(new[] { 8F, 10F, 12F, 14F, 16F, 18F, 24F, 32F, 48F, 72F }, textFontSizeMenu.DropDownItems.OfType<ToolStripMenuItem>()
            .Where(item => item.Tag is float)
            .Select(item => (float)item.Tag!));
        Assert.DoesNotContain(textFontSizeMenu.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag?.ToString() == "custom-size");
        Assert.Contains(textDropdown.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Text == AppLocalization.Translate("Editor.Font"));
        Assert.NotNull(GetField<ToolStripMenuItem>(selector, "_textColorMenuItem").Image);
        Assert.Equal(4, textDropdown.DropDownItems.OfType<ToolStripMenuItem>().Count(item => item.Tag is FontStyle));

        var maskSizeSeparator = GetField<ToolStripSeparator>(selector, "_maskPixelSizeSeparator");
        var maskColorSeparator = GetField<ToolStripSeparator>(selector, "_maskColorSeparator");
        var actionBar = GetField<ToolStrip>(selector, "_actionBar");
        selector.Show();
        actionBar.Visible = true;
        System.Windows.Forms.Application.DoEvents();
        maskDropdown.DropDown.Show(
            maskDropdown.Owner!,
            new Point(maskDropdown.Bounds.Left, maskDropdown.Bounds.Bottom));
        System.Windows.Forms.Application.DoEvents();
        Assert.True(maskSizeSeparator.Visible);
        Assert.False(maskColorSeparator.Visible);
        maskDropdown.DropDown.Close();

        var solidMaskMode = Assert.Single(maskDropdown.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag is MaskMode mode && mode == MaskMode.Solid);
        solidMaskMode.PerformClick();
        maskDropdown.DropDown.Show(
            maskDropdown.Owner!,
            new Point(maskDropdown.Bounds.Left, maskDropdown.Bounds.Bottom));
        System.Windows.Forms.Application.DoEvents();
        Assert.False(maskSizeSeparator.Visible);
        Assert.True(maskColorSeparator.Visible);
        maskDropdown.DropDown.Close();

        static T GetField<T>(RegionSelectorForm form, string fieldName) =>
            (T)typeof(RegionSelectorForm)
                .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(form)!;
    }

    [Fact]
    public void AutomaticMaskHidesToolsAndLocksSelectionUntilCancelled()
    {
        using var bitmap = new Bitmap(80, 80);
        using var cancellation = new CancellationTokenSource();
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        System.Windows.Forms.Application.DoEvents();
        var selection = new Rectangle(10, 10, 50, 50);
        var selectionField = typeof(RegionSelectorForm).GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!;
        selectionField.SetValue(selector, selection);
        var selectionInvalidated = false;
        selector.Invalidated += (_, eventArgs) =>
            selectionInvalidated |= eventArgs.InvalidRect.IntersectsWith(selection);
        typeof(RegionSelectorForm).GetField("_isAutomaticMaskDetectionReady", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, true);
        typeof(RegionSelectorForm).GetMethod("SetAutomaticMaskSelectionActive", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(selector, [true]);
        typeof(RegionSelectorForm).GetField("_automaticMaskDetectionCancellation", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, cancellation);
        Assert.True(selectionInvalidated);

        var actionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_actionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var applyButton = (ToolStripButton)typeof(RegionSelectorForm)
            .GetField("_automaticMaskApplyButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var cancelButton = (ToolStripButton)typeof(RegionSelectorForm)
            .GetField("_automaticMaskCancelButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var visibleActions = new ToolStripItem[] { applyButton, cancelButton };
        Assert.Equal(visibleActions,
            actionBar.Items.Cast<ToolStripItem>().Where(item => item.Visible));
        var expectedCompactWidth = visibleActions.Sum(item => item.Width + item.Margin.Horizontal) + actionBar.Padding.Horizontal;
        Assert.InRange(actionBar.Width, expectedCompactWidth, expectedCompactWidth + 2);
        Assert.True(applyButton.Enabled);

        var mouseDown = typeof(RegionSelectorForm).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var mouseMove = typeof(RegionSelectorForm).GetMethod("OnMouseMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var mouseUp = typeof(RegionSelectorForm).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic)!;
        mouseMove.Invoke(selector, [new MouseEventArgs(MouseButtons.None, 0, selection.Left + 20, selection.Top + 20, 0)]);
        Assert.Equal(Cursors.Cross, selector.Cursor);
        mouseMove.Invoke(selector, [new MouseEventArgs(MouseButtons.None, 0, selection.Right + 20, selection.Bottom + 20, 0)]);
        Assert.Equal(Cursors.Default, selector.Cursor);
        mouseDown.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, selection.Right - 1, selection.Top + 20, 0)]);
        mouseMove.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 0, selection.Right + 20, selection.Top + 20, 0)]);
        mouseUp.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, selection.Right + 20, selection.Top + 20, 0)]);
        mouseDown.Invoke(selector, [new MouseEventArgs(MouseButtons.Right, 1, selection.Left + 20, selection.Top + 20, 0)]);
        mouseMove.Invoke(selector, [new MouseEventArgs(MouseButtons.Right, 0, selection.Left + 35, selection.Top + 35, 0)]);
        mouseUp.Invoke(selector, [new MouseEventArgs(MouseButtons.Right, 1, selection.Left + 35, selection.Top + 35, 0)]);

        Assert.Equal(selection, (Rectangle)selectionField.GetValue(selector)!);
        Assert.False((bool)typeof(RegionSelectorForm).GetField("_isMoving", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(selector)!);
        Assert.False((bool)typeof(RegionSelectorForm).GetField("_isResizing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(selector)!);

        cancelButton.PerformClick();

        Assert.False((bool)typeof(RegionSelectorForm).GetField("_isAutomaticMaskSelectionActive", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(selector)!);
        Assert.True(cancellation.IsCancellationRequested);
        Assert.Equal(selection, (Rectangle)selectionField.GetValue(selector)!);
        mouseMove.Invoke(selector, [new MouseEventArgs(MouseButtons.None, 0, selection.Right + 20, selection.Bottom + 20, 0)]);
        Assert.Equal(Cursors.Default, selector.Cursor);
        Assert.Contains(actionBar.Items.OfType<ToolStripButton>(), button => button.Visible && button != applyButton && button != cancelButton);
    }

    [Fact]
    public void ConfirmingAutomaticMaskAppliesRegionsAndRestoresToolbar()
    {
        using var bitmap = new Bitmap(80, 80);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
        }

        using var selector = new RegionSelectorForm(bitmap);
    selector.Show();
    System.Windows.Forms.Application.DoEvents();
        var selection = new Rectangle(10, 10, 50, 50);
        typeof(RegionSelectorForm).GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, selection);
        typeof(RegionSelectorForm).GetField("_maskMode", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, MaskMode.Solid);
        typeof(RegionSelectorForm).GetField("_maskColor", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, Color.Blue);
        typeof(RegionSelectorForm).GetField("_isAutomaticMaskDetectionReady", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, true);
        typeof(RegionSelectorForm).GetMethod("SetAutomaticMaskSelectionActive", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(selector, [true]);

        var mouseDown = typeof(RegionSelectorForm).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var mouseMove = typeof(RegionSelectorForm).GetMethod("OnMouseMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var mouseUp = typeof(RegionSelectorForm).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic)!;
        mouseDown.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 20, 20, 0)]);
        mouseMove.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 0, 30, 30, 0)]);
        mouseUp.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 30, 30, 0)]);

        var regions = (System.Collections.IList)typeof(RegionSelectorForm)
            .GetField("_automaticMaskRegions", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var region = Assert.Single(regions.Cast<object>());
        var preview = (Bitmap)region.GetType().GetProperty("Preview")!.GetValue(region)!;
        var drawPreview = typeof(RegionSelectorForm).GetMethod("DrawAutomaticMaskPreview", BindingFlags.Instance | BindingFlags.NonPublic)!;
        using var previewCanvas = new Bitmap(80, 80);
        using (var graphics = Graphics.FromImage(previewCanvas))
        {
            drawPreview.Invoke(selector, [graphics, selection]);
            drawPreview.Invoke(selector, [graphics, selection]);
        }

        Assert.Same(preview, region.GetType().GetProperty("Preview")!.GetValue(region));
        Assert.Equal(Color.Blue.ToArgb(), preview.GetPixel(5, 5).ToArgb());

        var applyButton = (ToolStripButton)typeof(RegionSelectorForm)
            .GetField("_automaticMaskApplyButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        applyButton.PerformClick();

        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(25, 25).ToArgb());
        Assert.False((bool)typeof(RegionSelectorForm).GetField("_isAutomaticMaskSelectionActive", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(selector)!);
        var actionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_actionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        Assert.Contains(actionBar.Items.OfType<ToolStripButton>(), button => button.Visible && button != applyButton);
    }

    [Fact]
    public void FloatingHighlightCustomizeDialogAppliesSizeWithoutManualInteraction()
    {
        using var bitmap = new Bitmap(20, 20);
        using var selector = new RegionSelectorForm(bitmap);
        selector.Show();
        System.Windows.Forms.Application.DoEvents();
        var highlightDropdown = (ToolStripDropDownButton)typeof(RegionSelectorForm)
            .GetField("_highlightDropdownButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var customizeItem = Assert.Single(
            highlightDropdown.DropDownItems.OfType<ToolStripMenuItem>(),
            item => item.Tag?.ToString() == "custom-size");
        var dialogWasShown = false;
        var dialogWasTopMost = false;
        var dialogWasOnScreen = false;
        using var dialogDriver = new System.Windows.Forms.Timer { Interval = 50 };
        dialogDriver.Tick += (_, _) =>
        {
            var dialog = System.Windows.Forms.Application.OpenForms
                .Cast<Form>()
                .FirstOrDefault(form => !ReferenceEquals(form, selector) && form.Visible);
            if (dialog is null)
            {
                return;
            }

            dialogDriver.Stop();
            dialogWasShown = true;
            dialogWasTopMost = dialog.TopMost;
            dialogWasOnScreen = Screen.FromRectangle(dialog.Bounds).WorkingArea.Contains(dialog.Bounds);
            var valueInput = FindDescendants(dialog).OfType<NumericUpDown>().Single();
            valueInput.Value = 24;
            FindDescendants(dialog)
                .OfType<Button>()
                .Single(button => button.DialogResult == DialogResult.OK)
                .PerformClick();
        };

        dialogDriver.Start();
        customizeItem.PerformClick();

        Assert.True(dialogWasShown);
        Assert.True(dialogWasTopMost);
        Assert.True(dialogWasOnScreen);
        Assert.Equal(24, typeof(RegionSelectorForm)
            .GetField("_highlightWidth", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector));

        static IEnumerable<Control> FindDescendants(Control root)
        {
            foreach (Control child in root.Controls)
            {
                yield return child;
                foreach (var descendant in FindDescendants(child))
                {
                    yield return descendant;
                }
            }
        }
    }

    [Fact]
    public void SendingSelectionToEditorKeepsSelectorOpenForRepeatedCaptures()
    {
        using var background = new Bitmap(8, 8);
        using var selector = new RegionSelectorForm(background);
        var selection = new Rectangle(1, 1, 4, 4);
        typeof(RegionSelectorForm)
            .GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, selection);
        var sentImages = 0;
        selector.SendToEditorRequested += bitmap =>
        {
            sentImages++;
            Assert.Equal(new Size(4, 4), bitmap.Size);
        };
        var sendSelection = typeof(RegionSelectorForm)
            .GetMethod("SendSelectionToEditor", BindingFlags.Instance | BindingFlags.NonPublic)!;

        sendSelection.Invoke(selector, null);
        sendSelection.Invoke(selector, null);

        Assert.Equal(2, sentImages);
        Assert.Equal(selection, (Rectangle)typeof(RegionSelectorForm)
            .GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!);
        Assert.True((bool)typeof(RegionSelectorForm)
            .GetField("_sendToEditorFlashVisible", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!);
        Assert.False(selector.IsDisposed);
        Assert.Equal(DialogResult.None, selector.DialogResult);
    }

    [Fact]
    public void SendingSelectionTransfersBitmapOwnershipWhenAccepted()
    {
        using var background = new Bitmap(8, 8);
        using var selector = new RegionSelectorForm(background);
        typeof(RegionSelectorForm)
            .GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, new Rectangle(1, 1, 4, 4));
        Bitmap? transferredBitmap = null;
        selector.SendToEditorOwnershipRequested += bitmap =>
        {
            transferredBitmap = bitmap;
            return true;
        };

        typeof(RegionSelectorForm)
            .GetMethod("SendSelectionToEditor", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(selector, null);

        using var ownedBitmap = Assert.IsType<Bitmap>(transferredBitmap);
        Assert.Equal(new Size(4, 4), ownedBitmap.Size);
        Assert.Equal(Color.Empty.ToArgb(), ownedBitmap.GetPixel(0, 0).ToArgb());
    }

    [Fact]
    public void MovingSelectionHidesActionBarUntilDragEnds()
    {
        using var background = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(background);
        selector.Show();
        var annotationToolField = typeof(RegionSelectorForm)
            .GetField("_annotationTool", BindingFlags.Instance | BindingFlags.NonPublic)!;
        annotationToolField.SetValue(selector, Enum.Parse(annotationToolField.FieldType, "None"));
        typeof(RegionSelectorForm)
            .GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, new Rectangle(20, 20, 40, 40));
        var actionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_actionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        actionBar.Visible = true;
        var mouseDown = typeof(RegionSelectorForm).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var mouseMove = typeof(RegionSelectorForm).GetMethod("OnMouseMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var mouseUp = typeof(RegionSelectorForm).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic)!;

        mouseDown.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 40, 0)]);

        Assert.True((bool)typeof(RegionSelectorForm)
            .GetField("_isMoving", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!);
        Assert.False(actionBar.Visible);

        mouseMove.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 50, 50, 0)]);
        mouseUp.Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 50, 50, 0)]);

        Assert.True(actionBar.Visible);
    }

    [Fact]
    public void ActionBarStaysInsideMonitorBoundsNearBottomEdge()
    {
        using var background = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(background);
        selector.Show();
        var screenBounds = selector.RectangleToClient(Screen.FromPoint(Cursor.Position).Bounds);
        var selection = new Rectangle(screenBounds.Left + 20, screenBounds.Bottom - 30, 40, 30);
        typeof(RegionSelectorForm)
            .GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, selection);
        var actionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_actionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;

        typeof(RegionSelectorForm)
            .GetMethod("UpdateActionBarLocation", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(selector, null);

        Assert.True(actionBar.Left >= screenBounds.Left);
        Assert.True(actionBar.Right <= screenBounds.Right);
        Assert.True(actionBar.Top >= screenBounds.Top);
        Assert.True(actionBar.Bottom <= screenBounds.Bottom);
        Assert.True(actionBar.Bottom <= selection.Top);
    }

    [Fact]
    public void RightButtonDragMovesSelectionAndRestoresActionBar()
    {
        using var background = new Bitmap(100, 100);
        using var selector = new RegionSelectorForm(background);
        selector.Show();
        var annotationToolField = typeof(RegionSelectorForm)
            .GetField("_annotationTool", BindingFlags.Instance | BindingFlags.NonPublic)!;
        annotationToolField.SetValue(selector, Enum.Parse(annotationToolField.FieldType, "None"));
        var selectionField = typeof(RegionSelectorForm)
            .GetField("_selection", BindingFlags.Instance | BindingFlags.NonPublic)!;
        selectionField.SetValue(selector, new Rectangle(20, 20, 40, 40));
        var actionBar = (ToolStrip)typeof(RegionSelectorForm)
            .GetField("_actionBar", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        actionBar.Visible = true;
        var mouseDown = typeof(RegionSelectorForm).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var mouseMove = typeof(RegionSelectorForm).GetMethod("OnMouseMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var mouseUp = typeof(RegionSelectorForm).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic)!;

        mouseDown.Invoke(selector, [new MouseEventArgs(MouseButtons.Right, 1, 40, 40, 0)]);
        Assert.True((bool)typeof(RegionSelectorForm)
            .GetField("_isMoving", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!);
        Assert.False(actionBar.Visible);

        mouseMove.Invoke(selector, [new MouseEventArgs(MouseButtons.Right, 1, 50, 50, 0)]);
        Assert.Equal(new Rectangle(30, 30, 40, 40), (Rectangle)selectionField.GetValue(selector)!);

        mouseUp.Invoke(selector, [new MouseEventArgs(MouseButtons.Right, 1, 50, 50, 0)]);

        Assert.False((bool)typeof(RegionSelectorForm)
            .GetField("_isMoving", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!);
        Assert.True(actionBar.Visible);
    }
}