using System.Globalization;
using System.Resources;
using Aprint.Features.Settings;
using Aprint.Features.Welcome;

namespace Aprint.Tests.Welcome;

[Collection("Localization")]
public sealed class GettingStartedFormTests
{
    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    [InlineData("es")]
    public void SettingsButtonFitsLocalizedTextAndCloseButtonIsRemoved(string language)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            using var form = new GettingStartedForm(new AppSettings(), () => { });
            var settingsButton = Assert.IsType<Button>(form.Controls["btnSettings"]);
            var okButton = Assert.IsType<Button>(form.Controls["btnOk"]);
            var startupCheckBox = Assert.IsType<CheckBox>(form.Controls["chkStartWithWindows"]);

            Assert.Equal(AppLocalization.Translate("Tray.Settings"), settingsButton.Text);
            Assert.True(settingsButton.Width >= settingsButton.GetPreferredSize(Size.Empty).Width);
            Assert.Equal(AppLocalization.Translate("Welcome.Ok"), okButton.Text);
            Assert.Equal(AppLocalization.Translate("Settings.StartWithWindows"), startupCheckBox.Text);
            Assert.True(startupCheckBox.Checked);
            Assert.Equal(
                okButton.Top + (okButton.Height - startupCheckBox.Height) / 2,
                startupCheckBox.Top);
            Assert.Equal(2, form.Controls.OfType<Button>().Count());
            Assert.DoesNotContain(form.Controls.OfType<Button>(), control => control.Text == AppLocalization.Translate("Welcome.Close"));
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
    [InlineData("de")]
    [InlineData("fr")]
    [InlineData("ja")]
    [InlineData("zh-CN")]
    [InlineData("hi")]
    public void TextRecognitionAndConfiguredShortcutAreShownInEachLanguage(string language)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            var settings = new AppSettings
            {
                TextRecognitionHotkey = new HotkeySettings { Key = Keys.F8, Ctrl = true, Shift = true },
            };
            using var form = new GettingStartedForm(settings, () => { });
            var content = Assert.Single(form.Controls.OfType<FlowLayoutPanel>());
            var table = Assert.Single(content.Controls.OfType<TableLayoutPanel>());
            var resources = new ResourceManager("Aprint.Resources.Localization", typeof(AppLocalization).Assembly);
            var resourceCulture = language == "pt-BR" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(language);
            var localizedDescription = resources.GetResourceSet(resourceCulture, true, false)!
                .GetString("Welcome.CapabilityTextRecognition");

            Assert.False(string.IsNullOrWhiteSpace(localizedDescription));
            Assert.Contains(content.Controls.OfType<Label>(), label => label.Text == localizedDescription);
            Assert.Equal(AppLocalization.Translate("Ocr.Title"), table.GetControlFromPosition(0, 1)!.Text);
            Assert.Equal("Ctrl+Shift+F8", table.GetControlFromPosition(1, 1)!.Text);
            Assert.True(content.AutoScroll);
            Assert.True(content.Bottom <= form.Controls["btnOk"]!.Top);
            Assert.True(form.Height <= Screen.FromPoint(Cursor.Position).WorkingArea.Height);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void TextRecognitionShowsDefaultShortcut()
    {
        using var form = new GettingStartedForm(new AppSettings(), () => { });
        var content = Assert.Single(form.Controls.OfType<FlowLayoutPanel>());
        var table = Assert.Single(content.Controls.OfType<TableLayoutPanel>());

        Assert.Equal("Ctrl+Alt+T", table.GetControlFromPosition(1, 1)!.Text);
    }
}
