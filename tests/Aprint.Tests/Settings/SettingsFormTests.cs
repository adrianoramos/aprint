using Aprint.Features.Capture;
using Aprint.Features.Settings;

namespace Aprint.Tests.Settings;

[Collection("Localization")]
public sealed class SettingsFormTests
{
    [Theory]
    [InlineData("system", null)]
    [InlineData("fr-FR", "French (fr-FR)")]
    public void RecognitionLanguageSelectsAutomaticOrSavedInstalledLanguage(string code, string? expected)
    {
        using var form = new SettingsForm(new AppSettings { TextRecognitionLanguage = code }, () =>
            new[] { ("en-US", "English (en-US)"), ("fr-FR", "French (fr-FR)") });
        var tab = Assert.Single(form.Controls.OfType<TabControl>()).TabPages["tabTextRecognition"]!;
        var languages = Assert.IsType<ComboBox>(tab.Controls["cmbTextRecognitionLanguage"]);

        Assert.Equal(expected ?? AppLocalization.Translate("Settings.OcrLanguageAutomatic"), languages.SelectedItem!.ToString());
    }

    [Fact]
    public void RecognitionLanguageListsInstalledLanguagesAndPreservesUnavailableSelection()
    {
        var settings = new AppSettings { TextRecognitionLanguage = "ja-JP" };
        using var form = new SettingsForm(settings, () =>
            new[] { ("en-US", "English (en-US)"), ("fr-FR", "French (fr-FR)") });
        var tab = Assert.Single(form.Controls.OfType<TabControl>()).TabPages["tabTextRecognition"]!;
        var languages = Assert.IsType<ComboBox>(tab.Controls["cmbTextRecognitionLanguage"]);

        Assert.Equal(AppLocalization.Format("Settings.OcrLanguageUnavailable", "ja-JP"), languages.SelectedItem!.ToString());
        Assert.Contains(languages.Items.Cast<object>(), item => item.ToString() == "French (fr-FR)");
        languages.SelectedIndex = 0;
        Assert.Equal("ja-JP", settings.TextRecognitionLanguage);
    }

    [Fact]
    public void RecognitionLanguageListFailureKeepsThePreviousSettingAndShowsError()
    {
        var settings = new AppSettings { TextRecognitionLanguage = "fr-FR" };
        using var form = new SettingsForm(settings, () => throw new System.Runtime.InteropServices.COMException());
        var tab = Assert.Single(form.Controls.OfType<TabControl>()).TabPages["tabTextRecognition"]!;
        var languages = Assert.IsType<ComboBox>(tab.Controls["cmbTextRecognitionLanguage"]);
        var error = Assert.IsType<Label>(tab.Controls["lblTextRecognitionLanguagesError"]);

        Assert.False(languages.Enabled);
        Assert.Equal(AppLocalization.Format("Settings.OcrLanguageUnavailable", "fr-FR"), languages.SelectedItem!.ToString());
        Assert.Equal(AppLocalization.Translate("Settings.OcrLanguagesLoadFailed"), error.Text);
    }

    [Theory]
    [InlineData("pt-BR", true)]
    [InlineData("en-US", false)]
    [InlineData("es", true)]
    [InlineData("ja", true)]
    [InlineData("de", true)]
    [InlineData("fr", true)]
    [InlineData("zh-CN", true)]
    [InlineData("hi", true)]
    public void TextRecognitionOptionsAreLocalizedAndEditableInTheirOwnTab(string language, bool enabled)
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            var settings = new AppSettings { OpenTextResultAfterRecognition = enabled, CloseTextResultAfterCopy = !enabled };
            using var form = new SettingsForm(settings);
            var tabs = Assert.Single(form.Controls.OfType<TabControl>());
            _ = tabs.Handle;
            for (var index = 0; index < tabs.TabPages.Count; index++)
            {
                var header = tabs.GetTabRect(index);
                var textWidth = TextRenderer.MeasureText(tabs.TabPages[index].Text, tabs.Font).Width;
                Assert.True(header.Right <= tabs.ClientSize.Width);
                Assert.True(header.Width >= textWidth);
            }
            Assert.True(tabs.TabPages[2].Controls["numCaptureDelay"]!.Bottom <= tabs.TabPages[2].ClientSize.Height);
            var tab = tabs.TabPages["tabTextRecognition"]!;
            tab.PerformLayout();
            var option = Assert.IsType<CheckBox>(tab.Controls["chkOpenTextResultAfterRecognition"]);
            var close = Assert.IsType<CheckBox>(tab.Controls["chkCloseTextResultAfterCopy"]);
            var languageLabel = Assert.IsType<Label>(tab.Controls["lblTextRecognitionLanguage"]);
            var languageCombo = Assert.IsType<ComboBox>(tab.Controls["cmbTextRecognitionLanguage"]);
            Assert.Equal(AppLocalization.Translate("Settings.TextRecognitionGroup"), tab.Text);
            Assert.Equal(AppLocalization.Translate("Settings.OpenTextResultAfterRecognition"), option.Text);
            Assert.Equal(AppLocalization.Translate("Settings.CloseTextResultAfterCopy"), close.Text);
            Assert.Equal(enabled, option.Checked);
            Assert.Equal(!enabled, close.Checked);
            Assert.True(option.Right <= tab.ClientSize.Width - 15);
            Assert.True(close.Right <= tab.ClientSize.Width - 15);
            Assert.True(option.Bottom < close.Top);
            Assert.True(close.Bottom <= tab.ClientSize.Height);
            Assert.Equal(AppLocalization.Translate("Settings.OcrLanguage"), languageLabel.Text);
            Assert.True(close.Bottom < languageLabel.Top);
            Assert.True(languageLabel.Right <= tab.ClientSize.Width - 15);
            Assert.True(languageLabel.Bottom <= languageCombo.Top);
            Assert.True(languageCombo.Right <= tab.ClientSize.Width - 15);
            Assert.Null(tabs.TabPages[0].Controls["chkOpenTextResultAfterRecognition"]);
            option.Checked = !enabled;
            close.Checked = enabled;
            Assert.Equal(enabled, settings.OpenTextResultAfterRecognition);
            Assert.Equal(!enabled, settings.CloseTextResultAfterCopy);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

    [Fact]
    public void TextRecognitionHotkeyCanBeEditedWithoutChangingCurrentSettings()
    {
        var settings = new AppSettings();
        using var form = new SettingsForm(settings);
        var tab = Assert.Single(form.Controls.OfType<TabControl>()).TabPages[1];
        var key = Assert.IsType<ComboBox>(tab.Controls["cmbTextRecognitionKey"]);
        var ctrl = Assert.IsType<CheckBox>(tab.Controls["chkTextRecognitionCtrl"]);
        var alt = Assert.IsType<CheckBox>(tab.Controls["chkTextRecognitionAlt"]);

        Assert.Equal(Keys.T, key.SelectedItem);
        Assert.True(ctrl.Checked);
        Assert.True(alt.Checked);
        Assert.Equal(AppLocalization.Translate("Ocr.Title"), tab.Controls["lblTextRecognitionHotkey"]!.Text);
        Assert.Equal(tab.Controls["cmbKey"]!.Right, key.Right);
        Assert.True(key.Bottom < tab.ClientSize.Height);
        key.SelectedItem = Keys.F10;
        ctrl.Checked = false;
        Assert.Equal(Keys.T, settings.TextRecognitionHotkey.Key);
        Assert.True(settings.TextRecognitionHotkey.Ctrl);
    }

    [Theory]
    [InlineData(Keys.P)]
    [InlineData(Keys.S)]
    [InlineData(Keys.E)]
    public void TextRecognitionHotkeyCannotDuplicateExistingShortcut(Keys conflictingKey)
    {
        var hotkeys = new[]
        {
            new HotkeySettings { Key = Keys.P, Ctrl = true, Alt = true },
            new HotkeySettings { Key = Keys.S, Ctrl = true, Alt = true },
            new HotkeySettings { Key = Keys.E, Ctrl = true, Alt = true },
            new HotkeySettings { Key = conflictingKey, Ctrl = true, Alt = true },
        };
        Assert.True(SettingsForm.HasDuplicateHotkeys(hotkeys));
        hotkeys[3].Shift = true;
        Assert.False(SettingsForm.HasDuplicateHotkeys(hotkeys));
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
    public void TextRecognitionHotkeyLabelFitsInEveryLanguage(string language)
    {
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            AppLocalization.ApplyCulture(language);
            using var form = new SettingsForm(new AppSettings());
            var tab = Assert.Single(form.Controls.OfType<TabControl>()).TabPages[1];
            tab.PerformLayout();
            var label = tab.Controls["lblTextRecognitionHotkey"]!;
            var key = tab.Controls["cmbTextRecognitionKey"]!;
            Assert.True(label.Right <= tab.ClientSize.Width - 15);
            Assert.True(label.Bottom <= key.Top);
        }
        finally
        {
            AppLocalization.ApplyCulture(previousCulture.Name);
        }
    }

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

        Assert.Equal(6, tabControl.TabPages.Count);
        Assert.True(Assert.IsType<CheckBox>(
            tabControl.TabPages["tabTextRecognition"]!.Controls["chkCloseTextResultAfterCopy"]).Checked);
        Assert.Equal(
            [
                AppLocalization.Translate("Settings.GeneralGroup"),
                AppLocalization.Translate("Settings.HotkeyGroup"),
                AppLocalization.Translate("Settings.CaptureGroup"),
                AppLocalization.Translate("Settings.EditorGroup"),
                AppLocalization.Translate("Settings.SessionGroup"),
                AppLocalization.Translate("Settings.TextRecognitionGroup"),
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
        Assert.Equal(459, form.ClientSize.Height);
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