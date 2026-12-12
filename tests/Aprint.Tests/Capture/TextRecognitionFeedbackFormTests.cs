using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Aprint.Features.Capture;
using Aprint.Features.Settings;

namespace Aprint.Tests.Capture;

[Collection("Localization")]
public sealed class TextRecognitionFeedbackFormTests
{
    [Theory]
    [InlineData((int)TextReadStatus.Success, false, true, false)]
    [InlineData((int)TextReadStatus.Success, false, false, true)]
    [InlineData((int)TextReadStatus.Success, true, true, true)]
    [InlineData((int)TextReadStatus.Success, true, false, true)]
    [InlineData((int)TextReadStatus.Empty, false, false, true)]
    [InlineData((int)TextReadStatus.Unavailable, false, false, true)]
    [InlineData((int)TextReadStatus.Cancelled, false, false, true)]
    [InlineData((int)TextReadStatus.Error, false, false, true)]
    public void FeedbackIsSuppressedOnlyWhenCopiedResultWillOpen(
        int status, bool copyFailed, bool openingResult, bool expected)
    {
        Assert.Equal(expected, TextRecognitionFeedbackForm.ShouldShow((TextReadStatus)status, copyFailed, openingResult));
    }

    [Theory]
    [InlineData((int)TextReadStatus.Unavailable, false, "Ocr.Unavailable")]
    [InlineData((int)TextReadStatus.Cancelled, false, "Ocr.Cancelled")]
    [InlineData((int)TextReadStatus.Error, false, "Ocr.Error")]
    [InlineData((int)TextReadStatus.Success, true, "Ocr.CopyError")]
    public void RecognitionFailuresHaveDistinctMessages(int status, bool copyFailed, string key)
    {
        using var form = new TextRecognitionFeedbackForm(new Rectangle(0, 0, 800, 600), (TextReadStatus)status, copyFailed);

        Assert.Equal(AppLocalization.Translate(key), form.Controls.OfType<Label>().Single().Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FeedbackDoesNotActivateAndClosesAutomatically(bool recognized)
    {
        var screenBounds = new Rectangle(-800, -100, 800, 600);
        var status = recognized ? TextReadStatus.Success : TextReadStatus.Empty;
        using var form = new TextRecognitionFeedbackForm(screenBounds, status);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var noActivation = (bool)typeof(TextRecognitionFeedbackForm).GetProperty("ShowWithoutActivation", flags)!.GetValue(form)!;
        var createParams = (CreateParams)typeof(TextRecognitionFeedbackForm).GetProperty("CreateParams", flags)!.GetValue(form)!;

        Assert.True(noActivation);
        Assert.NotEqual(0, createParams.ExStyle & 0x08000000);
        Assert.False(form.ShowInTaskbar);
        Assert.Equal(AppLocalization.Translate(recognized ? "Ocr.RecognizedAndCopied" : "Ocr.Empty"),
            form.Controls.OfType<Label>().Single().Text);
        Assert.Equal(new Point(screenBounds.Left + (screenBounds.Width - form.Width) / 2, -88), form.Location);
        Assert.True(screenBounds.Contains(form.Bounds));
        Assert.NotNull(form.Region);
        Assert.False(form.Region.IsVisible(0, 0));
        Assert.True(form.Region.IsVisible(form.Width / 2, form.Height / 2));

        form.Show();
        var timer = (System.Windows.Forms.Timer)typeof(TextRecognitionFeedbackForm).GetField("_timer", flags)!.GetValue(form)!;
        System.Windows.Forms.Application.DoEvents();
        Assert.True(timer.Enabled);
        timer.Interval = 50;
        var timeout = Stopwatch.StartNew();
        while (!form.IsDisposed && timeout.Elapsed < TimeSpan.FromSeconds(2))
        {
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(10);
        }

        Assert.True(form.IsDisposed);
    }

    [Fact]
    public void FeedbackFitsNarrowScreenAndKeepsRoundedCornersAfterResize()
    {
        var screenBounds = new Rectangle(100, 50, 100, 300);
        using var form = new TextRecognitionFeedbackForm(screenBounds, TextReadStatus.Empty);

        Assert.Equal(new Point(100, 62), form.Location);
        Assert.Equal(100, form.Width);
        Assert.True(form.Height > 52);
        form.Size = new Size(180, 60);
        Assert.NotNull(form.Region);
        Assert.False(form.Region.IsVisible(0, 0));
        Assert.True(form.Region.IsVisible(90, 30));
    }

    [Fact]
    public void FeedbackWidthTracksLocalizedTextWithSideMargins()
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture("en-US");
            var screenBounds = new Rectangle(0, 0, 1600, 900);
            using var success = new TextRecognitionFeedbackForm(screenBounds, TextReadStatus.Success);
            using var empty = new TextRecognitionFeedbackForm(screenBounds, TextReadStatus.Empty);

            foreach (var form in new[] { success, empty })
            {
                var label = form.Controls.OfType<Label>().Single();
                var textWidth = TextRenderer.MeasureText(label.Text, form.Font, Size.Empty,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
                Assert.True(label.Padding.Left > 0);
                Assert.Equal(label.Padding.Left, label.Padding.Right);
                Assert.Equal(textWidth + label.Padding.Horizontal, form.ClientSize.Width);
                Assert.Equal((screenBounds.Width - form.Width) / 2, form.Left);
            }

            Assert.True(empty.Width > success.Width);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }
}
