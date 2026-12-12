using Aprint.Features.Editor;
using Aprint.Features.Settings;

namespace Aprint.Features.Capture;

internal sealed class TextRecognitionFeedbackForm : Form
{
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly Rectangle _screenBounds;
    private readonly Label _message;

    internal static bool ShouldShow(TextReadStatus status, bool copyFailed, bool openingResult) =>
        status != TextReadStatus.Success || copyFailed || !openingResult;

    internal TextRecognitionFeedbackForm(Rectangle screenBounds, TextReadStatus status, bool copyFailed = false)
    {
        _screenBounds = screenBounds;
        var messageKey = (status, copyFailed) switch
        {
            (TextReadStatus.Success, true) => "Ocr.CopyError",
            (TextReadStatus.Success, false) => "Ocr.RecognizedAndCopied",
            (TextReadStatus.Empty, false) => "Ocr.Empty",
            (TextReadStatus.Unavailable, false) => "Ocr.Unavailable",
            (TextReadStatus.Cancelled, false) => "Ocr.Cancelled",
            (TextReadStatus.Error, false) => "Ocr.Error",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
        _timer.Interval = status == TextReadStatus.Success && !copyFailed ? 2500 :
            status == TextReadStatus.Empty ? 4000 : 7000;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = ToolStripColorPalette.BarBackground;
        ForeColor = ToolStripColorPalette.ButtonForeground;
        Font = new Font("Segoe UI", 10F);
        _message = new Label
        {
            Dock = DockStyle.Fill,
            Text = AppLocalization.Translate(messageKey),
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false,
        };
        Controls.Add(_message);
        UpdateLayout();
        _timer.Tick += (_, _) => Close();
        Shown += (_, _) => _timer.Start();
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FloatingBarStyle.UpdateRoundedRegion(this, LogicalToDeviceUnits(4));
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (_message is not null && _screenBounds.Width > 0)
        {
            UpdateLayout();
        }
        FloatingBarStyle.UpdateRoundedRegion(this, LogicalToDeviceUnits(4));
    }

    private void UpdateLayout()
    {
        var horizontalMargin = LogicalToDeviceUnits(16);
        var verticalMargin = LogicalToDeviceUnits(8);
        _message.Padding = new Padding(horizontalMargin, verticalMargin, horizontalMargin, verticalMargin);
        var flags = TextFormatFlags.NoPrefix;
        var textWidth = TextRenderer.MeasureText(_message.Text, Font, Size.Empty, flags | TextFormatFlags.SingleLine).Width;
        var width = Math.Min(_screenBounds.Width, textWidth + _message.Padding.Horizontal);
        var textSize = TextRenderer.MeasureText(_message.Text, Font,
            new Size(Math.Max(1, width - _message.Padding.Horizontal), int.MaxValue), flags | TextFormatFlags.WordBreak);
        ClientSize = new Size(width, Math.Max(LogicalToDeviceUnits(52), textSize.Height + _message.Padding.Vertical));
        Location = FloatingBarStyle.LocationForScreen(_screenBounds, Width);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x08000000;
            return parameters;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Stop();
            _timer.Dispose();
        }
        base.Dispose(disposing);
    }
}
