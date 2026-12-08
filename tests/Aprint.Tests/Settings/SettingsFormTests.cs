using Aprint.Features.Capture;
using Aprint.Features.Settings;

namespace Aprint.Tests.Settings;

[Collection("Localization")]
public sealed class SettingsFormTests
{
    [Fact]
    public void CaptureDelayIsEditableWithoutChangingCurrentSettings()
    {
        var settings = new AppSettings { CaptureDelaySeconds = 5 };
        using var form = new SettingsForm(settings);
        var captureTab = Assert.Single(form.Controls.OfType<TabControl>()).TabPages[2];
        var delay = Assert.IsType<NumericUpDown>(captureTab.Controls["numCaptureDelay"]);
        var label = Assert.IsType<Label>(captureTab.Controls["lblCaptureDelay"]);

        Assert.Equal(5, delay.Value);
        Assert.Equal(0, delay.Minimum);
        Assert.Equal(AppSettings.MaximumCaptureDelaySeconds, delay.Maximum);
        var format = captureTab.Controls["cmbDefaultScreenshotFormat"]!;
        var formatLabel = captureTab.Controls["lblDefaultScreenshotFormat"]!;
        var previousFormatControl = captureTab.Controls["txtSaveFolder"]!;
        Assert.Equal(format.Left, label.Left);
        Assert.Equal(format.Left, delay.Left);
        Assert.Equal(format.Right, delay.Right);
        Assert.Equal(format.Top - formatLabel.Top, delay.Top - label.Top);
        Assert.Equal(formatLabel.Top - previousFormatControl.Bottom, label.Top - format.Bottom);
        Assert.True(delay.Bottom <= captureTab.ClientSize.Height - 15);
        delay.Value = 10;
        Assert.Equal(5, settings.CaptureDelaySeconds);
    }

    [Fact]
    public void ExternalDelaySelectionKeepsOtherUnsavedSettings()
    {
        var settings = new AppSettings { CaptureDelaySeconds = 5 };
        using var form = new SettingsForm(settings);
        var tabs = Assert.Single(form.Controls.OfType<TabControl>());
        var mode = Assert.IsType<ComboBox>(tabs.TabPages[2].Controls["cmbCaptureMode"]);
        var delay = Assert.IsType<NumericUpDown>(tabs.TabPages[2].Controls["numCaptureDelay"]);
        mode.SelectedIndex = (int)CaptureMode.AllScreens;
        delay.Value = 9;

        form.UpdateCaptureDelay(3);

        Assert.Equal(3, delay.Value);
        Assert.Equal((int)CaptureMode.AllScreens, mode.SelectedIndex);
        Assert.Equal(5, settings.CaptureDelaySeconds);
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
    public void CaptureDelayLabelFitsInEveryLanguage(string language)
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            using var form = new SettingsForm(new AppSettings());
            var tab = Assert.Single(form.Controls.OfType<TabControl>()).TabPages[2];
            tab.PerformLayout();
            var label = tab.Controls["lblCaptureDelay"]!;
            var delay = tab.Controls["numCaptureDelay"]!;
            Assert.True(label.Right <= tab.ClientSize.Width - 15);
            var formatLabel = tab.Controls["lblDefaultScreenshotFormat"]!;
            var format = tab.Controls["cmbDefaultScreenshotFormat"]!;
            Assert.Equal(formatLabel.Bottom - format.Top, label.Bottom - delay.Top);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void JapaneseLanguageIsSelectedFromSavedSettings()
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(AppLocalization.JapaneseCode);
            using var form = new SettingsForm(new AppSettings { Language = AppLocalization.JapaneseCode });
            var generalTab = Assert.Single(form.Controls.OfType<TabControl>()).TabPages[0];
            var language = Assert.IsType<ComboBox>(generalTab.Controls["cmbLanguage"]);

            Assert.Equal("日本語", language.SelectedItem?.ToString());
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Theory]
    [InlineData("pt-BR", true, "Exibir rótulos nos botões")]
    [InlineData("pt-BR", false, "Exibir rótulos nos botões")]
    [InlineData("en-US", true, "Show labels on buttons")]
    [InlineData("en-US", false, "Show labels on buttons")]
    public void ToolLabelsOptionIsInGeneralTabWithLocalizedText(string language, bool showToolLabels, string expectedText)
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            var settings = new AppSettings { ShowToolLabels = showToolLabels };
            using var form = new SettingsForm(settings);
            var tabControl = Assert.Single(form.Controls.OfType<TabControl>());
            var generalTab = tabControl.TabPages[0];
            var editorTab = tabControl.TabPages[3];
            var option = Assert.IsType<CheckBox>(generalTab.Controls["chkShowToolLabels"]);

            Assert.Null(editorTab.Controls["chkShowToolLabels"]);
            Assert.Equal(expectedText, option.Text);
            Assert.Equal(showToolLabels, option.Checked);
            Assert.Equal(28, option.Top - generalTab.Controls["chkPlaySound"]!.Top);
            Assert.Equal(28, generalTab.Controls["chkShowNotification"]!.Top - option.Top);
            var editorCheckboxes = editorTab.Controls.OfType<CheckBox>().OrderBy(control => control.Top).ToArray();
            for (var index = 1; index < editorCheckboxes.Length; index++)
            {
                Assert.True(editorCheckboxes[index].Top >= editorCheckboxes[index - 1].Bottom);
            }

            option.Checked = !showToolLabels;
            Assert.Equal(showToolLabels, settings.ShowToolLabels);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Theory]
    [InlineData(CaptureMode.AllScreens, false)]
    [InlineData(CaptureMode.ScreenWithCursor, false)]
    [InlineData(CaptureMode.SelectArea, true)]
    [InlineData(CaptureMode.SelectWindow, false)]
    public void OutsideClickActionIsEnabledOnlyForAreaSelection(CaptureMode initialMode, bool expectedEnabled)
    {
        using var form = new SettingsForm(new AppSettings
        {
            CaptureMode = initialMode,
            OutsideCaptureClickAction = OutsideCaptureClickAction.ExitCaptureMode,
        });
        var tabControl = Assert.Single(form.Controls.OfType<TabControl>());
        var captureTab = tabControl.TabPages[2];
        var captureMode = Assert.IsType<ComboBox>(captureTab.Controls["cmbCaptureMode"]);
        var outsideAction = Assert.IsType<ComboBox>(captureTab.Controls["cmbOutsideCaptureClickAction"]);

        Assert.Equal(expectedEnabled, outsideAction.Enabled);

        foreach (var mode in new[] { CaptureMode.SelectArea, CaptureMode.AllScreens, CaptureMode.ScreenWithCursor, CaptureMode.SelectArea })
        {
            captureMode.SelectedIndex = (int)mode;

            Assert.Equal(mode == CaptureMode.SelectArea, outsideAction.Enabled);
            Assert.Equal((int)OutsideCaptureClickAction.ExitCaptureMode, outsideAction.SelectedIndex);
        }
    }

    [Fact]
    public void SettingsAreOrganizedInTabsInACompactWindow()
    {
        using var form = new SettingsForm(new AppSettings());
        var tabControl = Assert.Single(form.Controls.OfType<TabControl>());

        Assert.Equal(5, tabControl.TabPages.Count);
        Assert.Equal(
            [
                AppLocalization.Translate("Settings.GeneralGroup"),
                AppLocalization.Translate("Settings.HotkeyGroup"),
                AppLocalization.Translate("Settings.CaptureGroup"),
                AppLocalization.Translate("Settings.EditorGroup"),
                AppLocalization.Translate("Settings.SessionGroup"),
            ],
            tabControl.TabPages.Cast<TabPage>().Select(page => page.Text));
        Assert.Contains("chkForcePrintScreen", tabControl.TabPages[1].Controls.Cast<Control>().Select(control => control.Name));
        Assert.Contains("lblCaptureHotkey", tabControl.TabPages[1].Controls.Cast<Control>().Select(control => control.Name));
        Assert.Contains("chkStartSessionCtrl", tabControl.TabPages[1].Controls.Cast<Control>().Select(control => control.Name));
        Assert.Contains("cmbStartSessionKey", tabControl.TabPages[1].Controls.Cast<Control>().Select(control => control.Name));
        Assert.Contains("chkEndSessionCtrl", tabControl.TabPages[1].Controls.Cast<Control>().Select(control => control.Name));
        Assert.Contains("cmbEndSessionKey", tabControl.TabPages[1].Controls.Cast<Control>().Select(control => control.Name));
        Assert.Contains("lblCaptureMode", tabControl.TabPages[2].Controls.Cast<Control>().Select(control => control.Name));
        var captureTab = tabControl.TabPages[2];
        var captureMode = captureTab.Controls["cmbCaptureMode"]!;
        var captureAction = captureTab.Controls["cmbCaptureAction"]!;
        var outsideAction = captureTab.Controls["cmbOutsideCaptureClickAction"]!;
        var saveFolder = captureTab.Controls["txtSaveFolder"]!;
        var browseButton = captureTab.Controls["btnBrowse"]!;
        Assert.Equal(captureMode.Right, captureAction.Right);
        Assert.Equal(captureMode.Right, outsideAction.Right);
        Assert.Equal(captureMode.Right, browseButton.Right);
        Assert.Equal(8, browseButton.Left - saveFolder.Right);
        var hotkeyTab = tabControl.TabPages[1];
        var editorTab = tabControl.TabPages[3];
        var generalTab = tabControl.TabPages[0];
        var sessionTab = tabControl.TabPages[4];
        Assert.Equal(captureMode.Right, hotkeyTab.Controls["cmbKey"]!.Right);
        Assert.Equal(captureMode.Right, hotkeyTab.Controls["cmbStartSessionKey"]!.Right);
        Assert.Equal(captureMode.Right, hotkeyTab.Controls["cmbEndSessionKey"]!.Right);
        Assert.Equal(captureMode.Right, editorTab.Controls["cmbEditorStartState"]!.Right);
        Assert.Equal(captureMode.Right, editorTab.Controls["cmbDefaultEditorTool"]!.Right);
        Assert.Equal(captureMode.Right, editorTab.Controls["cmbEditorInactivityTimeout"]!.Right);
        Assert.Equal(captureMode.Right, generalTab.Controls["cmbNotificationClick"]!.Right);
        Assert.Equal(captureMode.Right, generalTab.Controls["cmbLanguage"]!.Right);
        Assert.Contains("txtDocumentTemplatePath", sessionTab.Controls.Cast<Control>().Select(control => control.Name));
        Assert.Contains("txtDocumentOutputFolder", sessionTab.Controls.Cast<Control>().Select(control => control.Name));
        Assert.Contains("btnBrowseDocumentOutputFolder", sessionTab.Controls.Cast<Control>().Select(control => control.Name));
        Assert.False(Assert.IsType<CheckBox>(sessionTab.Controls["chkSaveDocumentWithoutPrompt"]).Checked);
        Assert.Contains("chkCloseAllEditorsOnSessionEnd", sessionTab.Controls.Cast<Control>().Select(control => control.Name));
        Assert.Empty(form.Controls.OfType<GroupBox>());
        Assert.Equal(435, form.ClientSize.Height);
    }

    [Theory]
    [InlineData("pt-BR", "Formato padrão da imagem:", "Imagem JPEG")]
    [InlineData("en-US", "Default image format:", "JPEG image")]
    [InlineData("es", "Formato de imagen predeterminado:", "Imagen JPEG")]
    [InlineData("ja", "既定の画像形式:", "JPEG 画像")]
    public void DefaultScreenshotFormatIsLocalizedAndSelectedOnCaptureTab(
        string language,
        string expectedLabel,
        string expectedSelection)
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            using var form = new SettingsForm(new AppSettings { DefaultScreenshotFormat = ScreenshotFileFormat.Jpeg });
            var tabControl = Assert.Single(form.Controls.OfType<TabControl>());
            var captureTab = tabControl.TabPages[2];
            var label = Assert.IsType<Label>(captureTab.Controls["lblDefaultScreenshotFormat"]);
            var format = Assert.IsType<ComboBox>(captureTab.Controls["cmbDefaultScreenshotFormat"]);

            Assert.Equal(expectedLabel, label.Text);
            Assert.Equal(3, format.Items.Count);
            Assert.Equal(1, format.SelectedIndex);
            Assert.Equal(expectedSelection, format.SelectedItem);
            Assert.Equal(format.Right, captureTab.Controls["cmbCaptureMode"]!.Right);
            Assert.True(format.Bottom <= captureTab.ClientSize.Height - 15);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en-US")]
    [InlineData("ja")]
    public void EditorOptionsDoNotOverlapLocalizedLabels(string language)
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            using var form = new SettingsForm(new AppSettings());
            var tabControl = Assert.Single(form.Controls.OfType<TabControl>());
            var editorTab = tabControl.TabPages[3];
            var openEditor = Assert.IsType<CheckBox>(editorTab.Controls["chkOpenEditor"]);
            var closeEditor = Assert.IsType<CheckBox>(editorTab.Controls["chkCloseEditorOnCopyOrSave"]);
            var editorStartState = Assert.IsType<ComboBox>(editorTab.Controls["cmbEditorStartState"]);
            var autoClose = Assert.IsType<CheckBox>(editorTab.Controls["chkAutoCloseEditorWhenInactive"]);
            var inactivityTimeout = Assert.IsType<ComboBox>(editorTab.Controls["cmbEditorInactivityTimeout"]);
            var rememberLastTool = Assert.IsType<CheckBox>(editorTab.Controls["chkRememberLastTool"]);
            var defaultToolLabel = Assert.IsType<Label>(editorTab.Controls["lblDefaultEditorTool"]);
            var defaultTool = Assert.IsType<ComboBox>(editorTab.Controls["cmbDefaultEditorTool"]);
            var captureTab = tabControl.TabPages[2];
            var captureModeLabel = Assert.IsType<Label>(captureTab.Controls["lblCaptureMode"]);
            var captureMode = Assert.IsType<ComboBox>(captureTab.Controls["cmbCaptureMode"]);
            var nextCaptureLabel = Assert.IsType<Label>(captureTab.Controls["lblOutsideCaptureClickAction"]);

            Assert.True(editorStartState.Top >= openEditor.Bottom);
            Assert.True(inactivityTimeout.Top >= autoClose.Bottom);
            Assert.Equal(captureMode.Top - captureModeLabel.Top, defaultTool.Top - defaultToolLabel.Top);
            Assert.Equal(nextCaptureLabel.Top - captureMode.Bottom, closeEditor.Top - editorStartState.Bottom);
            Assert.Equal(nextCaptureLabel.Top - captureMode.Bottom, rememberLastTool.Top - inactivityTimeout.Bottom);
            Assert.All(
                editorTab.Controls.OfType<CheckBox>(),
                checkBox => Assert.True(checkBox.Right <= editorTab.ClientSize.Width - 15));
            Assert.All(
                new[] { editorStartState, inactivityTimeout, defaultTool },
                comboBox => Assert.Equal(editorTab.ClientSize.Width - 15, comboBox.Right));
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }
}