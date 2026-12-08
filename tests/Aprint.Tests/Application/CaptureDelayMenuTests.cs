using Aprint.Application;
using Aprint.Features.Settings;

namespace Aprint.Tests.Application;

[Collection("Localization")]
public sealed class CaptureDelayMenuTests
{
    [Theory]
    [InlineData("pt-BR", "Sem atraso na captura", "Personalizado: 1 s")]
    [InlineData("en-US", "No capture delay", "Custom: 1 s")]
    public void MenuLocalizesNoDelayAndCustomValue(string language, string noDelay, string customDelay)
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            using var menu = new CaptureDelayMenu(_ => { });
            menu.UpdateSelection(1);

            var zero = Assert.Single(menu.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag is int value && value == 0);
            var custom = Assert.Single(menu.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag is null);
            Assert.Equal(noDelay, zero.Text);
            Assert.Equal(customDelay, custom.Text);
            Assert.True(custom.Checked);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void PresetAndNoDelaySelectionsAreSavedAndReflectedInSettings()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Aprint.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(Path.Combine(folder, "settings.json"));
            var settings = new AppSettings { CaptureDelaySeconds = 7 };
            using var form = new SettingsForm(settings);
            CaptureDelayMenu? menu = null;
            using var delayMenu = menu = new CaptureDelayMenu(seconds =>
            {
                settings.CaptureDelaySeconds = seconds;
                store.Save(settings);
                form.UpdateCaptureDelay(seconds);
                menu!.UpdateSelection(seconds);
            });
            delayMenu.UpdateSelection(settings.CaptureDelaySeconds);
            var delayControl = Assert.IsType<NumericUpDown>(
                Assert.Single(form.Controls.OfType<TabControl>()).TabPages[2].Controls["numCaptureDelay"]);

            var custom = Assert.Single(delayMenu.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag is null);
            Assert.True(custom.Available);
            Assert.True(custom.Checked);
            Assert.Contains("7", custom.Text);

            foreach (var seconds in new[] { 5, 0 })
            {
                var item = Assert.Single(delayMenu.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag is int value && value == seconds);
                item.PerformClick();

                Assert.Equal(seconds, store.Load().CaptureDelaySeconds);
                Assert.Equal(seconds, delayControl.Value);
                Assert.True(item.Checked);
                Assert.False(custom.Available);
                Assert.Single(delayMenu.DropDownItems.OfType<ToolStripMenuItem>(), entry => entry.Checked);
            }
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void MenuReflectsCustomAndPresetValuesFromSettings()
    {
        using var menu = new CaptureDelayMenu(_ => throw new InvalidOperationException("Updating the menu must not select a delay."));

        menu.UpdateSelection(17);
        var custom = Assert.Single(menu.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Tag is null);
        Assert.True(custom.Available);
        Assert.True(custom.Checked);
        Assert.Contains("17", custom.Text);

        menu.UpdateSelection(30);
        Assert.False(custom.Available);
        var selected = Assert.Single(menu.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Checked);
        Assert.Equal(30, selected.Tag);
    }
}
