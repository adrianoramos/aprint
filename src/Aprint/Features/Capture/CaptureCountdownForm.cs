using System.Diagnostics;
using Aprint.Features.Editor;
using Aprint.Features.Settings;

namespace Aprint.Features.Capture;

internal sealed class CaptureCountdownForm : Form
{
    private readonly Label _remainingLabel;
    private readonly Panel _progressFill;
    private readonly Panel _progressTrack;
    private readonly Action _cancel;

    internal CaptureCountdownForm(Action cancel)
    {
        _cancel = cancel;
        Text = AppLocalization.Translate("Capture.CountdownTitle");
        Icon = Program.AppIcon;
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(270, 82);
        var workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(workingArea.Right - Width - 16, workingArea.Bottom - Height - 16);

        _remainingLabel = new Label
        {
            AutoSize = false,
            Bounds = new Rectangle(14, 8, 242, 25),
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = ToolStripColorPalette.ButtonForeground,
            Name = "lblRemaining",
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var footer = new Panel
        {
            BackColor = ToolStripColorPalette.BarBackground,
            Bounds = new Rectangle(0, 38, 270, 44),
            Name = "footer",
            Dock = DockStyle.Bottom,
        };
        var cancelButton = new Button
        {
            Text = AppLocalization.Translate("Settings.Cancel"),
            Name = "btnCancel",
            UseVisualStyleBackColor = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        var preferredSize = cancelButton.GetPreferredSize(Size.Empty);
        cancelButton.Size = new Size(Math.Max(84, preferredSize.Width), 30);
        cancelButton.Location = new Point(footer.Width - cancelButton.Width - 14, 7);
        cancelButton.Click += (_, _) => _cancel();
        CancelButton = cancelButton;
        _progressTrack = new Panel
        {
            BackColor = ToolStripColorPalette.ActiveBackground,
            Bounds = new Rectangle(14, 19, cancelButton.Left - 26, 6),
            Name = "progressTrack",
        };
        _progressFill = new Panel
        {
            BackColor = ToolStripColorPalette.PrimaryButtonBackground,
            Dock = DockStyle.Left,
            Name = "progressFill",
        };
        _progressTrack.Controls.Add(_progressFill);
        footer.Controls.Add(_progressTrack);
        footer.Controls.Add(cancelButton);
        Controls.Add(_remainingLabel);
        Controls.Add(footer);
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            _cancel();
        }

        base.OnFormClosing(e);
    }

    internal void UpdateCountdown(int seconds, TimeSpan elapsed)
    {
        var remaining = Math.Max(0, (int)Math.Ceiling(seconds - elapsed.TotalSeconds));
        _remainingLabel.Text = AppLocalization.Format("Capture.CountdownRemaining", remaining);
        _progressFill.Width = (int)Math.Round(_progressTrack.ClientSize.Width *
            Math.Clamp(1 - elapsed.TotalSeconds / seconds, 0, 1));
    }

    internal static async Task WaitAsync(int seconds, CancellationToken cancellationToken, Action cancel)
    {
        using var form = new CaptureCountdownForm(cancel);
        using var timer = new System.Windows.Forms.Timer { Interval = 100 };
        var stopwatch = Stopwatch.StartNew();
        form.UpdateCountdown(seconds, stopwatch.Elapsed);
        timer.Tick += (_, _) => form.UpdateCountdown(seconds, stopwatch.Elapsed);
        form.Show();
        timer.Start();
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds), cancellationToken);
        }
        finally
        {
            timer.Stop();
            form.Hide();
        }
    }
}
