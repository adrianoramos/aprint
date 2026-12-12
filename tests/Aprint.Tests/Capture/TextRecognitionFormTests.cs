using System.Reflection;
using System.Runtime.InteropServices;
using Aprint.Features.Capture;
using Aprint.Features.Settings;

namespace Aprint.Tests.Capture;

[Collection("Localization")]
public sealed class TextRecognitionFormTests
{
    [Fact]
    public void EditingCopiedTextMarksItChangedUntilItIsCopiedAgain()
    {
        string? copied = null;
        using var form = new TextRecognitionForm(image: null, copyText: text => copied = text, closeAfterCopy: false);
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Original"));
        var text = form.Controls.OfType<TextBox>().Single();
        var status = form.Controls.OfType<Label>().Single();
        var copy = form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>()
            .Single(button => button.Text == AppLocalization.Translate("Ocr.Copy"));
        form.Show();
        copy.PerformClick();
        Assert.Equal("Original", copied);
        Assert.Equal(AppLocalization.Translate("Ocr.Copied"), status.Text);
        Assert.False(text.ReadOnly);

        text.Text = $"Corrigido{Environment.NewLine}Segunda linha";

        Assert.Equal("Original", copied);
        Assert.Equal(AppLocalization.Translate("Ocr.Modified"), status.Text);
        text.Text = "Original";
        Assert.Equal(AppLocalization.Translate("Ocr.Modified"), status.Text);
        text.Text = $"Corrigido{Environment.NewLine}Segunda linha";
        copy.PerformClick();
        Assert.Equal(text.Text, copied);
        Assert.Equal(AppLocalization.Translate("Ocr.Copied"), status.Text);
        Assert.True(form.Visible);
    }

    [Fact]
    public void EmptyEditedTextCannotBeCopiedAndCanBeReentered()
    {
        var copies = 0;
        using var form = new TextRecognitionForm(image: null, copyText: _ => copies++, closeAfterCopy: false);
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));
        var text = form.Controls.OfType<TextBox>().Single();
        var copy = form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>()
            .Single(button => button.Text == AppLocalization.Translate("Ocr.Copy"));
        form.Show();

        text.Clear();
        Assert.False(copy.Enabled);
        Assert.Equal(AppLocalization.Translate("Ocr.Modified"), form.Controls.OfType<Label>().Single().Text);
        copy.PerformClick();
        form.ActiveControl = text;
        ProcessCopyShortcut(text);
        Assert.Equal(0, copies);

        text.Text = "Corrected";
        Assert.True(copy.Enabled);
        copy.PerformClick();
        Assert.Equal(1, copies);
    }

    [Fact]
    public void EnterInsertsLineBreakWithoutCopying()
    {
        string? copied = null;
        using var form = new TextRecognitionForm(image: null, copyText: text => copied = text);
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));
        var text = form.Controls.OfType<TextBox>().Single();
        form.Show();
        form.ActiveControl = text;
        text.SelectionStart = text.TextLength;
        var message = Message.Create(text.Handle, 0x0100, (IntPtr)Keys.Enter, IntPtr.Zero);

        var handled = text.PreProcessMessage(ref message);
        SendMessage(text.Handle, 0x0102, (IntPtr)'\r', IntPtr.Zero);

        Assert.Null(form.AcceptButton);
        Assert.True(text.AcceptsReturn);
        Assert.False(handled);
        Assert.Equal($"Text{Environment.NewLine}", text.Text);
        Assert.Equal(AppLocalization.Translate("Ocr.Modified"), form.Controls.OfType<Label>().Single().Text);
        Assert.Null(copied);
        Assert.True(form.Visible);
    }

    [Fact]
    public void CtrlCCopiesEntireResultWhenNoTextIsSelected()
    {
        string? copied = null;
        using var form = new TextRecognitionForm(image: null, copyText: text => copied = text, closeAfterCopy: false);
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Original"));
        var text = form.Controls.OfType<TextBox>().Single();
        form.Show();
        form.ActiveControl = text;
        text.Text = $"Corrected{Environment.NewLine}Second line";
        text.SelectionLength = 0;
        var handled = ProcessCopyShortcut(text);

        Assert.True(handled);
        Assert.Equal(text.Text, copied);
        Assert.Equal(AppLocalization.Translate("Ocr.Copied"), form.Controls.OfType<Label>().Single().Text);
        Assert.True(form.Visible);
    }

    [Fact]
    public void SelectedTextIsCopiedWithoutMarkingTheWholeResultCopied()
    {
        string? copied = null;
        using var form = new TextRecognitionForm(image: null, copyText: value => copied = value, closeAfterCopy: false);
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Original"));
        var text = form.Controls.OfType<TextBox>().Single();
        form.Show();
        form.ActiveControl = text;
        text.Text = "Corrected text";
        text.Select(0, 9);
        var handled = ProcessCopyShortcut(text);
        SendMessage(text.Handle, 0x0301, IntPtr.Zero, IntPtr.Zero);

        Assert.False(handled);
        Assert.Equal("Corrected", copied);
        Assert.Equal("Corrected", text.SelectedText);
        Assert.Equal(AppLocalization.Translate("Ocr.Modified"), form.Controls.OfType<Label>().Single().Text);
        Assert.True(form.Visible);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CopyButtonHonorsClosePreference(bool closeAfterCopy, bool remainsVisible)
    {
        string? copied = null;
        using var form = new TextRecognitionForm(image: null, copyText: value => copied = value, closeAfterCopy: closeAfterCopy);
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));
        form.Show();
        var copy = form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>()
            .Single(button => button.Text == AppLocalization.Translate("Ocr.Copy"));

        copy.PerformClick();

        Assert.Equal("Text", copied);
        Assert.Equal(remainsVisible, form.Visible);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopyShortcutClosesByDefaultForEntireTextAndSelection(bool selectPart)
    {
        string? copied = null;
        using var form = new TextRecognitionForm(image: null, copyText: value => copied = value);
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));
        var text = form.Controls.OfType<TextBox>().Single();
        form.Show();
        form.ActiveControl = text;
        text.Select(0, selectPart ? 2 : 0);

        var handled = ProcessCopyShortcut(text);
        if (selectPart)
        {
            Assert.False(handled);
            SendMessage(text.Handle, 0x0301, IntPtr.Zero, IntPtr.Zero);
        }
        else
        {
            Assert.True(handled);
        }

        Assert.Equal(selectPart ? "Te" : "Text", copied);
        Assert.False(form.Visible);
    }

    [Fact]
    public void FailedCopyOfSelectionKeepsWindowOpen()
    {
        using var form = new TextRecognitionForm(image: null, copyText: _ => throw new ExternalException());
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));
        var text = form.Controls.OfType<TextBox>().Single();
        form.Show();
        text.Select(0, 2);

        SendMessage(text.Handle, 0x0301, IntPtr.Zero, IntPtr.Zero);

        Assert.True(form.Visible);
        Assert.Equal(AppLocalization.Translate("Ocr.CopyError"), form.Controls.OfType<Label>().Single().Text);
    }

    [Fact]
    public void SuccessfulCopyClosesModalTextResultWithoutClosingItsOwner()
    {
        string? copied = null;
        using var owner = new Form();
        owner.Show();
        using var form = new TextRecognitionForm(image: null, copyText: value => copied = value);
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));
        var copy = form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>()
            .Single(button => button.Text == AppLocalization.Translate("Ocr.Copy"));
        using var timeout = new System.Windows.Forms.Timer { Interval = 5000 };
        var timedOut = false;
        timeout.Tick += (_, _) => { timedOut = true; form.Close(); };
        form.Shown += (_, _) => form.BeginInvoke(copy.PerformClick);

        timeout.Start();
        form.ShowDialog(owner);
        timeout.Stop();

        Assert.False(timedOut);
        Assert.Equal("Text", copied);
        Assert.False(form.Visible);
        Assert.True(owner.Visible);
    }

    [Fact]
    public void PreviouslyCopiedResultChangesStatusWhenEdited()
    {
        using var form = new TextRecognitionForm("Original");
        var text = form.Controls.OfType<TextBox>().Single();
        var status = form.Controls.OfType<Label>().Single();
        Assert.False(text.ReadOnly);
        Assert.Equal(AppLocalization.Translate("Ocr.Copied"), status.Text);

        text.Text = "Corrected";

        Assert.Equal(AppLocalization.Translate("Ocr.Modified"), status.Text);
    }

    [Fact]
    public void CopyFailureAfterEditingDoesNotReportSuccess()
    {
        using var form = new TextRecognitionForm(image: null, copyText: _ => throw new ExternalException());
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));
        var text = form.Controls.OfType<TextBox>().Single();
        var copy = form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>()
            .Single(button => button.Text == AppLocalization.Translate("Ocr.Copy"));
        form.Show();
        text.Text = "Corrected";

        form.ActiveControl = text;
        text.SelectionLength = 0;
        Assert.True(ProcessCopyShortcut(text));

        Assert.Equal(AppLocalization.Translate("Ocr.CopyError"), form.Controls.OfType<Label>().Single().Text);
        Assert.Equal("Corrected", text.Text);
        Assert.False(text.ReadOnly);
        Assert.True(copy.Enabled);
        Assert.True(form.Visible);
    }

    [Fact]
    public void TextRemainsReadOnlyUntilRecognitionSucceeds()
    {
        using var form = new TextRecognitionForm(image: null);
        var text = form.Controls.OfType<TextBox>().Single();
        Assert.True(text.ReadOnly);
        form.ApplyResult(new TextReadResult(TextReadStatus.Unavailable));
        Assert.True(text.ReadOnly);
        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));
        Assert.False(text.ReadOnly);
    }

    [Theory]
    [InlineData("pt-BR", "Aprint - Reconhecer texto")]
    [InlineData("en-US", "Aprint - Recognize text")]
    [InlineData("es", "Aprint - Reconocer texto")]
    [InlineData("ja", "Aprint - テキストを認識")]
    [InlineData("de", "Aprint - Text erkennen")]
    [InlineData("fr", "Aprint - Reconnaître le texte")]
    [InlineData("zh-CN", "Aprint - 识别文本")]
    [InlineData("hi", "Aprint - टेक्स्ट पहचानें")]
    public void ResultWindowUsesApplicationStyleWithoutClippingControls(string language, string title)
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            using var form = new TextRecognitionForm(new Bitmap(2, 2));
            form.ClientSize = new Size(420, 260);
            form.ApplyResult(new TextReadResult(TextReadStatus.Unavailable));
            form.PerformLayout();
            var status = form.Controls.OfType<Label>().Single();
            var text = form.Controls.OfType<TextBox>().Single();
            var buttons = form.Controls.OfType<FlowLayoutPanel>().Single();
            buttons.PerformLayout();
            var close = buttons.Controls.OfType<Button>().Single(button => button.Text == AppLocalization.Translate("Ocr.Close"));
            var copy = buttons.Controls.OfType<Button>().Single(button => button.Text == AppLocalization.Translate("Ocr.Copy"));

            Assert.Equal(title, form.Text);
            Assert.Equal(global::Aprint.Program.AppIcon.Handle, form.Icon!.Handle);
            Assert.Equal(SystemColors.Window, text.BackColor);
            Assert.Equal(ScrollBars.Both, text.ScrollBars);
            Assert.False(text.WordWrap);
            var statusSize = TextRenderer.MeasureText(status.Text, status.Font,
                new Size(status.ClientSize.Width, int.MaxValue), TextFormatFlags.WordBreak);
            Assert.True(status.Height >= statusSize.Height + status.Padding.Vertical);
            Assert.True(status.Bottom <= text.Top);
            Assert.True(text.Bottom <= buttons.Top);
            Assert.True(close.Top > 0);
            Assert.True(copy.Right < close.Left);
            foreach (var button in new[] { copy, close })
            {
                Assert.True(button.Width >= TextRenderer.MeasureText(button.Text, button.Font).Width);
                Assert.True(button.Height >= 28);
                Assert.True(buttons.ClientRectangle.Contains(button.Bounds));
            }
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void RegionRecognitionAutomaticallyCopiesResult()
    {
        string? copied = null;
        using var form = new TextRecognitionForm(new Bitmap(2, 2), copyAutomatically: true, text => copied = text);
        var text = $"First{Environment.NewLine}Second";

        form.ApplyResult(new TextReadResult(TextReadStatus.Success, text));

        Assert.Equal(text, copied);
        Assert.Equal(AppLocalization.Translate("Ocr.Copied"), form.Controls.OfType<Label>().Single().Text);
        Assert.Equal(text, form.Controls.OfType<TextBox>().Single().Text);
        Assert.Equal(DialogResult.OK, form.DialogResult);
    }

    [Fact]
    public void FailedRecognitionDoesNotOverwriteClipboard()
    {
        var copies = 0;
        using var form = new TextRecognitionForm(new Bitmap(2, 2), copyAutomatically: true, _ => copies++);

        foreach (var status in new[] { TextReadStatus.Unavailable, TextReadStatus.Cancelled, TextReadStatus.Error })
        {
            form.ApplyResult(new TextReadResult(status));
        }

        Assert.Equal(0, copies);
        Assert.Equal(DialogResult.None, form.DialogResult);
    }

    [Fact]
    public void EmptyRegionClosesWithoutCopyingButEditorKeepsResultOpen()
    {
        var copies = 0;
        using var region = new TextRecognitionForm(new Bitmap(2, 2), copyAutomatically: true, _ => copies++);
        using var editor = new TextRecognitionForm(new Bitmap(2, 2), copyText: _ => copies++);

        region.ApplyResult(new TextReadResult(TextReadStatus.Empty));
        editor.ApplyResult(new TextReadResult(TextReadStatus.Empty));

        Assert.Equal(0, copies);
        Assert.Equal(DialogResult.No, region.DialogResult);
        Assert.Equal(DialogResult.None, editor.DialogResult);
        Assert.Equal(AppLocalization.Translate("Ocr.Empty"), editor.Controls.OfType<Label>().Single().Text);
    }

    [Fact]
    public void ClipboardFailureIsReportedAndResultRemainsAvailable()
    {
        using var form = new TextRecognitionForm(new Bitmap(2, 2), copyAutomatically: true, _ => throw new ExternalException());

        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));

        Assert.Equal(AppLocalization.Translate("Ocr.CopyError"), form.Controls.OfType<Label>().Single().Text);
        Assert.Equal("Text", form.Controls.OfType<TextBox>().Single().Text);
        Assert.True(form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>()
            .Single(button => button.Text == AppLocalization.Translate("Ocr.Copy")).Enabled);
        Assert.Equal(DialogResult.None, form.DialogResult);
    }

    [Fact]
    public void EditorRecognitionDoesNotCopyAutomatically()
    {
        var copies = 0;
        using var form = new TextRecognitionForm(new Bitmap(2, 2), copyText: _ => copies++);

        form.ApplyResult(new TextReadResult(TextReadStatus.Success, "Text"));

        Assert.Equal(0, copies);
        Assert.Equal(AppLocalization.Translate("Ocr.Complete"), form.Controls.OfType<Label>().Single().Text);
        Assert.Equal(DialogResult.None, form.DialogResult);
    }

    [Fact]
    public void CopiedResultWindowShowsTextWithoutStartingRecognition()
    {
        var text = $"First{Environment.NewLine}Second";
        using var form = new TextRecognitionForm(text);

        form.Show();
        System.Windows.Forms.Application.DoEvents();

        Assert.Equal(text, form.Controls.OfType<TextBox>().Single().Text);
        Assert.Equal(AppLocalization.Translate("Ocr.Copied"), form.Controls.OfType<Label>().Single().Text);
        Assert.True(form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>()
            .Single(button => button.Text == AppLocalization.Translate("Ocr.Copy")).Enabled);
        Assert.True(form.Visible);
    }

    [Fact]
    public void CopiedResultWindowAppearsInFrontWithoutRemainingTopMost()
    {
        using var otherWindow = new Form();
        otherWindow.Show();
        otherWindow.TopMost = true;
        otherWindow.TopMost = false;
        using var form = new TextRecognitionForm("Recognized");

        form.ShowInFront();

        Assert.True(form.Visible);
        Assert.False(form.TopMost);
        const uint previousWindow = 3;
        var window = otherWindow.Handle;
        do
        {
            window = GetWindow(window, previousWindow);
        }
        while (window != IntPtr.Zero && window != form.Handle);
        Assert.Equal(form.Handle, window);
    }

    [Fact]
    public void ResultWindowReportsClipboardFailureAndKeepsTextAvailable()
    {
        using var form = new TextRecognitionForm("Recognized", copied: false);

        Assert.Equal("Recognized", form.Controls.OfType<TextBox>().Single().Text);
        Assert.Equal(AppLocalization.Translate("Ocr.CopyError"), form.Controls.OfType<Label>().Single().Text);
        Assert.True(form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>()
            .Single(button => button.Text == AppLocalization.Translate("Ocr.Copy")).Enabled);
    }

    private static bool ProcessCopyShortcut(TextBox text)
    {
        var message = Message.Create(text.Handle, 0x0100, (IntPtr)Keys.C, IntPtr.Zero);
        var arguments = new object[] { message, Keys.Control | Keys.C };
        return (bool)typeof(TextBox)
            .GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(text, arguments)!;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr handle, uint command);
}
