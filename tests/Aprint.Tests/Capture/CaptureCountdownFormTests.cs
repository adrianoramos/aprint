using System.Globalization;
using System.Reflection;
using Aprint.Features.Capture;
using Aprint.Features.Settings;

namespace Aprint.Tests.Capture;

[Collection("Localization")]
public sealed class CaptureCountdownFormTests
{
    [Theory]
    [InlineData("pt-BR", "Contagem para captura")]
    [InlineData("en-US", "Capture countdown")]
    public void CountdownTitleDescribesCountdown(string language, string expectedTitle)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            using var form = new CaptureCountdownForm(() => { });
            Assert.Equal(expectedTitle, form.Text);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    [InlineData("es")]
    [InlineData("ja")]
    [InlineData("de")]
    [InlineData("fr")]
    [InlineData("zh-CN")]
    [InlineData("hi")]
    public void CountdownContentFitsAndCancelRemainsAvailable(string language)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            var cancelled = false;
            using var form = new CaptureCountdownForm(() => cancelled = true);
            form.UpdateCountdown(60, TimeSpan.Zero);
            var remaining = Assert.IsType<Label>(form.Controls["lblRemaining"]);
            var button = Assert.IsType<Button>(form.Controls.Find("btnCancel", true).Single());
            var footer = Assert.IsType<Panel>(form.Controls["footer"]);
            var track = Assert.IsType<Panel>(footer.Controls["progressTrack"]);

            Assert.True(TextRenderer.MeasureText(remaining.Text, remaining.Font).Width <= remaining.Width);
            Assert.True(button.GetPreferredSize(Size.Empty).Width <= button.Width);
            Assert.True(remaining.Bottom <= footer.Top);
            Assert.True(track.Right < button.Left);
            Assert.True(button.Bottom <= footer.ClientSize.Height);
            Assert.Equal(AppLocalization.Format("Capture.CountdownRemaining", 60), remaining.Text);

            typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(button, [EventArgs.Empty]);
            Assert.True(cancelled);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void CountdownProgressFollowsRemainingTime()
    {
        using var form = new CaptureCountdownForm(() => { });
        var remaining = Assert.IsType<Label>(form.Controls["lblRemaining"]);
        var track = Assert.IsType<Panel>(form.Controls.Find("progressTrack", true).Single());
        var fill = Assert.IsType<Panel>(track.Controls["progressFill"]);

        form.UpdateCountdown(10, TimeSpan.Zero);
        Assert.Equal(track.ClientSize.Width, fill.Width);

        form.UpdateCountdown(10, TimeSpan.FromSeconds(5.1));
        Assert.Equal(AppLocalization.Format("Capture.CountdownRemaining", 5), remaining.Text);
        Assert.InRange(fill.Width, track.Width * 0.48, track.Width * 0.50);

        form.UpdateCountdown(10, TimeSpan.FromSeconds(11));
        Assert.Equal(0, fill.Width);
    }
}
