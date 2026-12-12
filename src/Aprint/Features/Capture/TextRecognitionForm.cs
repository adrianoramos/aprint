using System.Runtime.InteropServices;
using Aprint.Features.Settings;

namespace Aprint.Features.Capture;

internal sealed class TextRecognitionForm : Form
{
    private sealed class ResultTextBox : TextBox
    {
        internal Action? CopySelection;

        protected override void WndProc(ref Message message)
        {
            const int copyMessage = 0x0301;
            if (message.Msg == copyMessage && SelectionLength > 0)
            {
                CopySelection?.Invoke();
                return;
            }

            base.WndProc(ref message);
        }
    }

    private readonly Bitmap? _image;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Label _status;
    private readonly ResultTextBox _text;
    private readonly Button _copy;
    private readonly Button _cancel;
    private readonly bool _copyAutomatically;
    private readonly bool _closeAfterCopy;
    private readonly Action<string> _copyText;
    private readonly Func<Bitmap, CancellationToken, Task<TextReadResult>> _readText;
    private bool _running;
    private bool _resultReady;

    internal string? CopiedText { get; private set; }

    internal TextRecognitionForm(Bitmap? image, bool copyAutomatically = false, Action<string>? copyText = null,
        Func<Bitmap, CancellationToken, Task<TextReadResult>>? readText = null, bool closeAfterCopy = true)
    {
        _image = image;
        _copyAutomatically = copyAutomatically;
        _closeAfterCopy = closeAfterCopy;
        _copyText = copyText ?? Clipboard.SetText;
        _readText = readText ?? WindowsTextReader.ReadAsync;
        Text = $"{AppLocalization.Translate("App.Name")} - {AppLocalization.Translate("Ocr.Title")}";
        Icon = Program.AppIcon;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(420, 260);
        Size = new Size(650, 450);
        Font = new Font("Segoe UI", 9F);
        Padding = new Padding(12);
        _status = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 8),
            Text = AppLocalization.Translate("Ocr.Scanning"),
        };
        _text = new ResultTextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            AcceptsReturn = true,
            BackColor = SystemColors.Window,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
        };
        _text.CopySelection = () => CopyText(_text.SelectedText);
        _copy = new Button
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(80, 28),
            Margin = new Padding(0, 0, 8, 0),
            Text = AppLocalization.Translate("Ocr.Copy"),
            UseVisualStyleBackColor = true,
            Enabled = false,
        };
        _cancel = new Button
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(80, 28),
            Margin = Padding.Empty,
            Text = AppLocalization.Translate("Ocr.Cancel"),
            UseVisualStyleBackColor = true,
        };
        CancelButton = _cancel;
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0),
        };
        buttons.Controls.Add(_cancel);
        buttons.Controls.Add(_copy);
        Controls.Add(_text);
        Controls.Add(_status);
        Controls.Add(buttons);
        ClientSizeChanged += (_, _) => UpdateStatusWidth();
        UpdateStatusWidth();
        _text.TextChanged += (_, _) =>
        {
            if (_resultReady)
            {
                _copy.Enabled = _text.TextLength > 0;
                _status.Text = AppLocalization.Translate("Ocr.Modified");
            }
        };
        _copy.Click += (_, _) => CopyText();
        _cancel.Click += (_, _) =>
        {
            if (_running)
            {
                _cancellation.Cancel();
                _cancel.Enabled = false;
                _status.Text = AppLocalization.Translate("Ocr.Cancelling");
            }
            else
            {
                Close();
            }
        };
        if (image is not null)
        {
            Shown += async (_, _) => await RunAsync(image);
        }
        FormClosing += (_, e) =>
        {
            if (_running)
            {
                e.Cancel = true;
                _cancellation.Cancel();
                _cancel.Enabled = false;
                _status.Text = AppLocalization.Translate("Ocr.Cancelling");
            }
        };
    }

    private void UpdateStatusWidth()
    {
        _status.MaximumSize = new Size(Math.Max(1, ClientSize.Width - Padding.Horizontal), 0);
    }

    internal TextRecognitionForm(string recognizedText, bool copied = true, bool closeAfterCopy = true)
        : this(image: null, closeAfterCopy: closeAfterCopy)
    {
        ApplyResult(new TextReadResult(TextReadStatus.Success, recognizedText));
        _status.Text = AppLocalization.Translate(copied ? "Ocr.Copied" : "Ocr.CopyError");
    }

    internal void ShowInFront()
    {
        TopMost = true;
        Show();
        Activate();
        TopMost = false;
    }

    private async Task RunAsync(Bitmap image)
    {
        _running = true;
        var result = await _readText(image, _cancellation.Token);
        _running = false;
        ApplyResult(result);
    }

    internal void ApplyResult(TextReadResult result)
    {
        _resultReady = false;
        CopiedText = null;
        _text.ReadOnly = true;
        _text.Text = result.Text;
        _resultReady = result.Status == TextReadStatus.Success;
        _text.ReadOnly = !_resultReady;
        _copy.Enabled = _resultReady && _text.TextLength > 0;
        _status.Text = AppLocalization.Translate(result.Status switch
        {
            TextReadStatus.Success => "Ocr.Complete",
            TextReadStatus.Empty => "Ocr.Empty",
            TextReadStatus.Unavailable => "Ocr.Unavailable",
            TextReadStatus.Cancelled => "Ocr.Cancelled",
            _ => "Ocr.Error",
        });
        _cancel.Text = AppLocalization.Translate("Ocr.Close");
        _cancel.Enabled = true;
        if (_copyAutomatically && result.Status == TextReadStatus.Empty)
        {
            DialogResult = DialogResult.No;
        }
        else if (_copyAutomatically && result.Status == TextReadStatus.Success)
        {
            CopyText();
        }
    }

    private void CopyText(string? selectedText = null)
    {
        try
        {
            var textToCopy = selectedText ?? _text.Text;
            _copyText(textToCopy);
            if (textToCopy == _text.Text)
            {
                CopiedText = textToCopy;
                _status.Text = AppLocalization.Translate("Ocr.Copied");
            }
            if (_copyAutomatically)
            {
                DialogResult = DialogResult.OK;
            }
            else if (_closeAfterCopy)
            {
                Close();
            }
        }
        catch (ExternalException)
        {
            _status.Text = AppLocalization.Translate("Ocr.CopyError");
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.C) && _copy.Enabled &&
            !(ActiveControl == _text && _text.SelectionLength > 0))
        {
            CopyText();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            _cancellation.Cancel();
            _cancellation.Dispose();
            _image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
