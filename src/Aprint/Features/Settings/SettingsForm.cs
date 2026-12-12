using Aprint.Features.Capture;
using Aprint.Features.Editor;
using Aprint.Infrastructure.Windows;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Media.Ocr;

namespace Aprint.Features.Settings;

public sealed partial class SettingsForm : Form
{
    private sealed record LanguageItem(string Code, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private readonly AppSettings _workingSettings;
    private Keys _previousHotkeyKey;
    private bool _previousHotkeyCtrl;
    private bool _previousHotkeyShift;
    private bool _previousHotkeyAlt;
    private bool _previousHotkeyWin;

    public event Action<AppSettings>? SettingsSaved;

    public SettingsForm(AppSettings currentSettings) : this(currentSettings, GetOcrLanguages)
    {
    }

    internal SettingsForm(AppSettings currentSettings, Func<IReadOnlyList<(string Code, string DisplayName)>> getOcrLanguages)
    {
        InitializeComponent();
        Icon = Program.AppIcon;

        // Trabalha em uma cópia para permitir cancelar sem afetar as configurações atuais.
        _workingSettings = new AppSettings
        {
            SaveFolder = currentSettings.SaveFolder,
            ShowNotificationAfterCapture = currentSettings.ShowNotificationAfterCapture,
            OpenTextResultAfterRecognition = currentSettings.OpenTextResultAfterRecognition,
            CloseTextResultAfterCopy = currentSettings.CloseTextResultAfterCopy,
            TextRecognitionLanguage = currentSettings.TextRecognitionLanguage,
            CaptureAction = currentSettings.CaptureAction,
            DefaultScreenshotFormat = ScreenshotFileFormats.Normalize(currentSettings.DefaultScreenshotFormat),
            NotificationClickAction = currentSettings.NotificationClickAction,
            CaptureMode = currentSettings.CaptureMode,
            CaptureDelaySeconds = currentSettings.CaptureDelaySeconds,
            OutsideCaptureClickAction = currentSettings.OutsideCaptureClickAction,
            OpenEditorAfterCapture = currentSettings.OpenEditorAfterCapture,
            PlaySoundOnCapture = currentSettings.PlaySoundOnCapture,
            EditorStartState = currentSettings.EditorStartState,
            MaskMode = currentSettings.MaskMode,
            LastCaptureTool = currentSettings.LastCaptureTool,
            ShowToolLabels = currentSettings.ShowToolLabels,
            SaveEditorImageWithoutPrompt = currentSettings.SaveEditorImageWithoutPrompt,
            CloseEditorOnCopyOrSave = currentSettings.CloseEditorOnCopyOrSave,
            DocumentTemplatePath = currentSettings.DocumentTemplatePath,
            DocumentOutputFolder = currentSettings.DocumentOutputFolder,
            SaveDocumentWithoutPrompt = currentSettings.SaveDocumentWithoutPrompt,
            CloseEditorAfterDocumentSend = currentSettings.CloseEditorAfterDocumentSend,
            CloseAllEditorsOnSessionEnd = currentSettings.CloseAllEditorsOnSessionEnd,
            StartSessionHotkey = currentSettings.StartSessionHotkey.Clone(),
            EndSessionHotkey = currentSettings.EndSessionHotkey.Clone(),
            TextRecognitionHotkey = currentSettings.TextRecognitionHotkey.Clone(),
            AutoCloseEditorWhenInactive = currentSettings.AutoCloseEditorWhenInactive,
            EditorInactivityTimeoutSeconds = currentSettings.EditorInactivityTimeoutSeconds,
            RememberLastEditorTool = currentSettings.RememberLastEditorTool,
            LastEditorTool = currentSettings.LastEditorTool,
            DefaultEditorTool = currentSettings.DefaultEditorTool,
            HotkeyKey = currentSettings.HotkeyKey,
            HotkeyCtrl = currentSettings.HotkeyCtrl,
            HotkeyShift = currentSettings.HotkeyShift,
            HotkeyAlt = currentSettings.HotkeyAlt,
            HotkeyWin = currentSettings.HotkeyWin,
            ForcePrintScreen = currentSettings.ForcePrintScreen,
            Language = currentSettings.Language,
        };

        _previousHotkeyKey = currentSettings.HotkeyKey;
        _previousHotkeyCtrl = currentSettings.HotkeyCtrl;
        _previousHotkeyShift = currentSettings.HotkeyShift;
        _previousHotkeyAlt = currentSettings.HotkeyAlt;
        _previousHotkeyWin = currentSettings.HotkeyWin;

        ApplyLocalizedTexts();
        LoadValuesIntoControls();
        PopulateTextRecognitionLanguages(getOcrLanguages);
        btnSave.Enabled = false;
        chkStartWithWindows.Enabled = false;
        Shown += SettingsForm_Shown;
    }

    private async void SettingsForm_Shown(object? sender, EventArgs e)
    {
        try
        {
            var enabled = await StartupManager.IsEnabledAsync();
            if (!IsDisposed)
            {
                chkStartWithWindows.Checked = enabled;
                chkStartWithWindows.Enabled = true;
                btnSave.Enabled = true;
            }
        }
        catch (Exception ex) when (ex is Win32Exception or COMException or UnauthorizedAccessException or IOException or InvalidOperationException)
        {
            if (!IsDisposed)
            {
                MessageBox.Show(this, AppLocalization.Format("Settings.StartupError", ex.Message),
                    AppLocalization.Translate("Settings.WarningTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
            }
        }
    }

    private void ApplyHotkeyUiState(Keys key, bool ctrl, bool shift, bool alt, bool win)
    {
        chkCtrl.Checked = ctrl;
        chkShift.Checked = shift;
        chkAlt.Checked = alt;
        chkWin.Checked = win;

        if (cmbKey.Items.Contains(key))
        {
            cmbKey.SelectedItem = key;
            return;
        }

        if (cmbKey.Items.Count > 0)
        {
            cmbKey.SelectedIndex = 0;
        }
    }

    private void chkRememberLastTool_CheckedChanged(object? sender, EventArgs e)
    {
        cmbDefaultEditorTool.Enabled = !chkRememberLastTool.Checked;
    }

    private void UpdateHotkeyControlsEnabled(bool forcePrintScreen)
    {
        chkCtrl.Enabled = !forcePrintScreen;
        chkShift.Enabled = !forcePrintScreen;
        chkAlt.Enabled = !forcePrintScreen;
        chkWin.Enabled = !forcePrintScreen;
        cmbKey.Enabled = !forcePrintScreen;
    }

    private void UpdateEditorStartStateEnabled()
    {
        cmbEditorStartState.Enabled = chkOpenEditor.Checked;
    }

    private void UpdateNotificationComboEnabled()
    {
        cmbNotificationClick.Enabled = chkShowNotification.Checked;
    }

    private void cmbCaptureMode_SelectedIndexChanged(object? sender, EventArgs e)
    {
        cmbOutsideCaptureClickAction.Enabled = cmbCaptureMode.SelectedIndex == (int)CaptureMode.SelectArea;
    }

    internal void UpdateCaptureDelay(int seconds)
    {
        numCaptureDelay.Value = seconds;
    }

    private void LoadValuesIntoControls()
    {
        txtDocumentTemplatePath.Text = _workingSettings.DocumentTemplatePath;
        txtDocumentOutputFolder.Text = _workingSettings.DocumentOutputFolder;
        chkCloseEditorAfterDocumentSend.Checked = _workingSettings.CloseEditorAfterDocumentSend;
        chkCloseAllEditorsOnSessionEnd.Checked = _workingSettings.CloseAllEditorsOnSessionEnd;
        chkSaveDocumentWithoutPrompt.Checked = _workingSettings.SaveDocumentWithoutPrompt;
        txtSaveFolder.Text = _workingSettings.SaveFolder;
        chkShowNotification.Checked = _workingSettings.ShowNotificationAfterCapture;
        chkOpenTextResultAfterRecognition.Checked = _workingSettings.OpenTextResultAfterRecognition;
        chkCloseTextResultAfterCopy.Checked = _workingSettings.CloseTextResultAfterCopy;
        chkOpenEditor.Checked = _workingSettings.OpenEditorAfterCapture;
        chkPlaySound.Checked = _workingSettings.PlaySoundOnCapture;
        chkShowToolLabels.Checked = _workingSettings.ShowToolLabels;
        chkSaveEditorImageWithoutPrompt.Checked = _workingSettings.SaveEditorImageWithoutPrompt;
        chkCloseEditorOnCopyOrSave.Checked = _workingSettings.CloseEditorOnCopyOrSave;
        chkAutoCloseEditorWhenInactive.Checked = _workingSettings.AutoCloseEditorWhenInactive;
        cmbEditorInactivityTimeout.Items.Clear();
        cmbEditorInactivityTimeout.Items.AddRange(new object[]
        {
            AppLocalization.Translate("Settings.Inactivity30Seconds"),
            AppLocalization.Translate("Settings.Inactivity1Minute"),
            AppLocalization.Translate("Settings.Inactivity3Minutes"),
            AppLocalization.Translate("Settings.Inactivity5Minutes"),
        });
        cmbEditorInactivityTimeout.SelectedIndex = _workingSettings.EditorInactivityTimeoutSeconds switch
        {
            60 => 1,
            180 => 2,
            300 => 3,
            _ => 0,
        };
        cmbEditorInactivityTimeout.Enabled = chkAutoCloseEditorWhenInactive.Checked;
        
        cmbEditorStartState.Items.Clear();
        cmbEditorStartState.Items.AddRange(new object[]
        {
            AppLocalization.Translate("Settings.EditorStartDefault"),
            AppLocalization.Translate("Settings.EditorStartMaximized"),
            AppLocalization.Translate("Settings.EditorStartMinimized"),
        });

        cmbEditorStartState.SelectedIndex = (int)_workingSettings.EditorStartState;
        UpdateEditorStartStateEnabled();
        chkRememberLastTool.Checked = _workingSettings.RememberLastEditorTool;

        cmbDefaultEditorTool.Items.Clear();
        cmbDefaultEditorTool.Items.AddRange(new object[]
        {
            AppLocalization.Translate("Editor.Freehand"),
            AppLocalization.Translate("Editor.Line"),
            AppLocalization.Translate("Editor.Arrow"),
            AppLocalization.Translate("Editor.Rectangle"),
            AppLocalization.Translate("Editor.Circle"),
            AppLocalization.Translate("Editor.Counter"),
            AppLocalization.Translate("Editor.Filled"),
            AppLocalization.Translate("Editor.Highlight"),
            AppLocalization.Translate("Editor.Text"),
            AppLocalization.Translate("Editor.Crop"),
            AppLocalization.Translate("Editor.Pixelated"),
        });

        cmbDefaultEditorTool.SelectedIndex = (int)_workingSettings.DefaultEditorTool;
        cmbDefaultEditorTool.Enabled = !_workingSettings.RememberLastEditorTool;

        cmbCaptureMode.Items.Clear();
        cmbCaptureMode.Items.AddRange(new object[]
        {
            AppLocalization.Translate("Settings.CaptureAllScreens"),
            AppLocalization.Translate("Settings.CaptureCursorScreen"),
            AppLocalization.Translate("Settings.CaptureSelectArea"),
            AppLocalization.Translate("Settings.CaptureSelectWindow"),
        });
        cmbCaptureMode.SelectedIndex = (int)_workingSettings.CaptureMode;
        numCaptureDelay.Value = Math.Clamp(_workingSettings.CaptureDelaySeconds, 0, AppSettings.MaximumCaptureDelaySeconds);

        cmbCaptureAction.Items.Clear();
        cmbCaptureAction.Items.AddRange(new object[]
        {
            AppLocalization.Translate("Settings.ClipboardOnly"),
            AppLocalization.Translate("Settings.SaveToDiskOnly"),
            AppLocalization.Translate("Settings.CopyAndSave"),
        });
        cmbCaptureAction.SelectedIndex = (int)_workingSettings.CaptureAction;

        cmbDefaultScreenshotFormat.Items.Clear();
        cmbDefaultScreenshotFormat.Items.AddRange(new object[]
        {
            AppLocalization.Translate("Settings.ScreenshotFormatPng"),
            AppLocalization.Translate("Settings.ScreenshotFormatJpeg"),
            AppLocalization.Translate("Settings.ScreenshotFormatBmp"),
        });
        cmbDefaultScreenshotFormat.SelectedIndex = (int)_workingSettings.DefaultScreenshotFormat;

        cmbOutsideCaptureClickAction.Items.Clear();
        cmbOutsideCaptureClickAction.Items.AddRange(new object[]
        {
            AppLocalization.Translate("Settings.OutsideClickSelectNewArea"),
            AppLocalization.Translate("Settings.OutsideClickExit"),
            AppLocalization.Translate("Settings.OutsideClickNone"),
        });
        var outsideClickActionIndex = (int)_workingSettings.OutsideCaptureClickAction;
        cmbOutsideCaptureClickAction.SelectedIndex = Enum.IsDefined(_workingSettings.OutsideCaptureClickAction)
            ? outsideClickActionIndex
            : (int)OutsideCaptureClickAction.SelectNewArea;

        cmbNotificationClick.Items.Clear();
        cmbNotificationClick.Items.AddRange(new object[]
        {
            AppLocalization.Translate("Settings.ClickNone"),
            AppLocalization.Translate("Settings.ClickOpenFolder"),
            AppLocalization.Translate("Settings.ClickOpenFile"),
            AppLocalization.Translate("Settings.ClickOpenEditor"),
        });
        cmbNotificationClick.SelectedIndex = (int)_workingSettings.NotificationClickAction;
        UpdateNotificationComboEnabled();
        UpdateSaveFolderUi();

        PopulateLanguageOptions();

        PopulateHotkeyKeyOptions(cmbKey);
        PopulateHotkeyKeyOptions(cmbStartSessionKey);
        PopulateHotkeyKeyOptions(cmbEndSessionKey);
        PopulateHotkeyKeyOptions(cmbTextRecognitionKey);

        ApplyHotkeyUiState(_workingSettings.HotkeyKey, _workingSettings.HotkeyCtrl, _workingSettings.HotkeyShift, _workingSettings.HotkeyAlt, _workingSettings.HotkeyWin);
        ApplyHotkeyUiState(_workingSettings.StartSessionHotkey,
            chkStartSessionCtrl, chkStartSessionShift, chkStartSessionAlt, chkStartSessionWin, cmbStartSessionKey);
        ApplyHotkeyUiState(_workingSettings.EndSessionHotkey,
            chkEndSessionCtrl, chkEndSessionShift, chkEndSessionAlt, chkEndSessionWin, cmbEndSessionKey);
        ApplyHotkeyUiState(_workingSettings.TextRecognitionHotkey,
            chkTextRecognitionCtrl, chkTextRecognitionShift, chkTextRecognitionAlt, chkTextRecognitionWin, cmbTextRecognitionKey);
        chkForcePrintScreen.Checked = _workingSettings.ForcePrintScreen;
        UpdateHotkeyControlsEnabled(chkForcePrintScreen.Checked);

        cmbKey.SelectedItem = _workingSettings.HotkeyKey;
        if (cmbKey.SelectedItem is null && cmbKey.Items.Count > 0)
        {
            cmbKey.SelectedIndex = 0;
        }
    }

    private void PopulateLanguageOptions()
    {
        cmbLanguage.Items.Clear();

        foreach (var option in AppLocalization.GetLanguageOptions())
        {
            cmbLanguage.Items.Add(new LanguageItem(option.Code, option.DisplayName));
        }

        var selectedLanguageCode = string.IsNullOrWhiteSpace(_workingSettings.Language)
            ? AppLocalization.SystemLanguageCode
            : _workingSettings.Language;

        var selectedItem = cmbLanguage.Items
            .OfType<LanguageItem>()
            .FirstOrDefault(item => string.Equals(item.Code, selectedLanguageCode, StringComparison.OrdinalIgnoreCase));

        if (selectedItem is not null)
        {
            cmbLanguage.SelectedItem = selectedItem;
        }
        else if (cmbLanguage.Items.Count > 0)
        {
            cmbLanguage.SelectedIndex = 0;
        }
    }

    private static IReadOnlyList<(string Code, string DisplayName)> GetOcrLanguages() =>
        OcrEngine.AvailableRecognizerLanguages
            .Select(language => (language.LanguageTag, $"{language.DisplayName} ({language.LanguageTag})"))
            .ToArray();

    private void PopulateTextRecognitionLanguages(Func<IReadOnlyList<(string Code, string DisplayName)>> getLanguages)
    {
        cmbTextRecognitionLanguage.Items.Add(new LanguageItem(
            AppLocalization.SystemLanguageCode, AppLocalization.Translate("Settings.OcrLanguageAutomatic")));
        try
        {
            foreach (var language in getLanguages().OrderBy(language => language.DisplayName))
            {
                cmbTextRecognitionLanguage.Items.Add(new LanguageItem(language.Code, language.DisplayName));
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            Trace.TraceWarning("Could not enumerate Windows OCR languages: {0}", ex);
            lblTextRecognitionLanguagesError.Text = AppLocalization.Translate("Settings.OcrLanguagesLoadFailed");
            cmbTextRecognitionLanguage.Enabled = false;
        }

        var selected = cmbTextRecognitionLanguage.Items.OfType<LanguageItem>().FirstOrDefault(
            item => string.Equals(item.Code, _workingSettings.TextRecognitionLanguage, StringComparison.OrdinalIgnoreCase));
        if (selected is null)
        {
            selected = new LanguageItem(_workingSettings.TextRecognitionLanguage,
                AppLocalization.Format("Settings.OcrLanguageUnavailable", _workingSettings.TextRecognitionLanguage));
            cmbTextRecognitionLanguage.Items.Add(selected);
        }
        cmbTextRecognitionLanguage.SelectedItem = selected;
    }

    private void ApplyLocalizedTexts()
    {
        Text = AppLocalization.Translate("Settings.FormTitle");
        tabHotkey.Text = AppLocalization.Translate("Settings.HotkeyGroup");
        chkForcePrintScreen.Text = AppLocalization.Translate("Settings.ForcePrintScreen");
        lblCaptureHotkey.Text = AppLocalization.Translate("Settings.CaptureHotkeyLabel");
        lblStartSessionHotkey.Text = AppLocalization.Translate("Settings.StartSessionHotkeyLabel");
        lblEndSessionHotkey.Text = AppLocalization.Translate("Settings.EndSessionHotkeyLabel");
        lblTextRecognitionHotkey.Text = AppLocalization.Translate("Ocr.Title");
        tabCapture.Text = AppLocalization.Translate("Settings.CaptureGroup");
        lblCaptureMode.Text = AppLocalization.Translate("Settings.CaptureModeLabel");
        lblCaptureDelay.Text = AppLocalization.Translate("Settings.CaptureDelay");
        lblCaptureAction.Text = AppLocalization.Translate("Settings.ActionGroup");
        lblOutsideCaptureClickAction.Text = AppLocalization.Translate("Settings.OutsideCaptureClickActionLabel");
        lblSavePath.Text = AppLocalization.Translate("Settings.SavePathLabel");
        lblDefaultScreenshotFormat.Text = AppLocalization.Translate("Settings.DefaultScreenshotFormat");
        btnBrowse.Text = AppLocalization.Translate("Settings.Browse");
        lblNotificationClick.Text = AppLocalization.Translate("Settings.NotificationClickLabel");
        tabEditor.Text = AppLocalization.Translate("Settings.EditorGroup");
        tabGeneral.Text = AppLocalization.Translate("Settings.GeneralGroup");
        tabSession.Text = AppLocalization.Translate("Settings.SessionGroup");
        tabTextRecognition.Text = AppLocalization.Translate("Settings.TextRecognitionGroup");
        lblDocumentTemplatePath.Text = AppLocalization.Translate("Settings.DocumentTemplateLabel");
        lblDocumentOutputFolder.Text = AppLocalization.Translate("Settings.DocumentOutputFolderLabel");
        btnBrowseDocumentTemplate.Text = AppLocalization.Translate("Settings.Browse");
        btnBrowseDocumentOutputFolder.Text = AppLocalization.Translate("Settings.Browse");
        chkCloseEditorAfterDocumentSend.Text = AppLocalization.Translate("Settings.CloseEditorAfterDocumentSend");
        chkCloseAllEditorsOnSessionEnd.Text = AppLocalization.Translate("Settings.CloseAllEditorsOnSessionEnd");
        chkSaveDocumentWithoutPrompt.Text = AppLocalization.Translate("Settings.SaveDocumentWithoutPrompt");
        chkOpenEditor.Text = AppLocalization.Translate("Settings.OpenEditorAfterCapture");
        chkShowToolLabels.Text = AppLocalization.Translate("Settings.ShowToolLabels");
        chkSaveEditorImageWithoutPrompt.Text = AppLocalization.Translate("Settings.SaveEditorImageWithoutPrompt");
        chkCloseEditorOnCopyOrSave.Text = AppLocalization.Translate("Settings.CloseEditorOnCopyOrSave");
        chkAutoCloseEditorWhenInactive.Text = AppLocalization.Translate("Settings.AutoCloseEditorWhenInactive");
        chkRememberLastTool.Text = AppLocalization.Translate("Settings.RememberLastTool");
        lblDefaultEditorTool.Text = AppLocalization.Translate("Settings.DefaultEditorTool");
        chkShowNotification.Text = AppLocalization.Translate("Settings.ShowNotification");
        chkOpenTextResultAfterRecognition.Text = AppLocalization.Translate("Settings.OpenTextResultAfterRecognition");
        chkCloseTextResultAfterCopy.Text = AppLocalization.Translate("Settings.CloseTextResultAfterCopy");
        lblTextRecognitionLanguage.Text = AppLocalization.Translate("Settings.OcrLanguage");
        chkPlaySound.Text = AppLocalization.Translate("Settings.PlaySound");
        chkStartWithWindows.Text = AppLocalization.Translate("Settings.StartWithWindows");
        lblLanguage.Text = AppLocalization.Translate("Settings.LanguageLabel");
        btnSave.Text = AppLocalization.Translate("Settings.Save");
        btnCancel.Text = AppLocalization.Translate("Settings.Cancel");
    }

    private void cmbCaptureAction_SelectedIndexChanged(object? sender, EventArgs e)
    {
        UpdateSaveFolderUi();
    }

    private void UpdateSaveFolderUi()
    {
        var usesDisk = cmbCaptureAction.SelectedIndex is (int)CaptureAction.SaveToDiskOnly or (int)CaptureAction.Both;
        lblSavePath.Enabled = usesDisk;
        txtSaveFolder.Enabled = usesDisk;
        btnBrowse.Enabled = usesDisk;
    }

    private void btnBrowse_Click(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = AppLocalization.Translate("Settings.SelectSaveFolder"),
            SelectedPath = Directory.Exists(txtSaveFolder.Text) ? txtSaveFolder.Text : string.Empty,
            ShowNewFolderButton = true,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            txtSaveFolder.Text = dialog.SelectedPath;
        }
    }

    private void btnBrowseDocumentTemplate_Click(object? sender, EventArgs e)
    {
        var currentDirectory = Path.GetDirectoryName(txtDocumentTemplatePath.Text);
        using var dialog = new OpenFileDialog
        {
            CheckFileExists = true,
            DefaultExt = "docx",
            Filter = AppLocalization.Translate("Settings.DocumentTemplateFilter"),
            InitialDirectory = Directory.Exists(currentDirectory) ? currentDirectory : string.Empty,
            Title = AppLocalization.Translate("Settings.DocumentTemplateLabel"),
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            txtDocumentTemplatePath.Text = dialog.FileName;
        }
    }

    private void btnBrowseDocumentOutputFolder_Click(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = AppLocalization.Translate("Settings.DocumentOutputFolderLabel"),
            SelectedPath = Directory.Exists(txtDocumentOutputFolder.Text)
                ? txtDocumentOutputFolder.Text
                : string.Empty,
            ShowNewFolderButton = true,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            txtDocumentOutputFolder.Text = dialog.SelectedPath;
        }
    }

    private static void PopulateHotkeyKeyOptions(ComboBox comboBox)
    {
        comboBox.Items.Clear();
        foreach (var key in Enum.GetValues<Keys>())
        {
            if (key is >= Keys.A and <= Keys.Z or >= Keys.F1 and <= Keys.F12 or >= Keys.D0 and <= Keys.D9)
            {
                comboBox.Items.Add(key);
            }
        }
    }

    private static void ApplyHotkeyUiState(
        HotkeySettings hotkey,
        CheckBox ctrl,
        CheckBox shift,
        CheckBox alt,
        CheckBox win,
        ComboBox key)
    {
        ctrl.Checked = hotkey.Ctrl;
        shift.Checked = hotkey.Shift;
        alt.Checked = hotkey.Alt;
        win.Checked = hotkey.Win;
        key.SelectedItem = hotkey.Key;
        if (key.SelectedIndex < 0 && key.Items.Count > 0)
        {
            key.SelectedIndex = 0;
        }
    }

    private static HotkeySettings ReadHotkey(
        CheckBox ctrl,
        CheckBox shift,
        CheckBox alt,
        CheckBox win,
        ComboBox key,
        Keys fallbackKey) => new()
    {
        Key = (Keys)(key.SelectedItem ?? fallbackKey),
        Ctrl = ctrl.Checked,
        Shift = shift.Checked,
        Alt = alt.Checked,
        Win = win.Checked,
    };

    private static bool HasModifier(HotkeySettings hotkey) =>
        hotkey.Ctrl || hotkey.Shift || hotkey.Alt || hotkey.Win;

    private static bool HotkeysEqual(HotkeySettings left, HotkeySettings right) =>
        left.Key == right.Key && left.Ctrl == right.Ctrl && left.Shift == right.Shift &&
        left.Alt == right.Alt && left.Win == right.Win;

    internal static bool HasDuplicateHotkeys(params HotkeySettings[] hotkeys)
    {
        for (var i = 0; i < hotkeys.Length; i++)
        {
            for (var j = i + 1; j < hotkeys.Length; j++)
            {
                if (HotkeysEqual(hotkeys[i], hotkeys[j]))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private async void btnSave_Click(object? sender, EventArgs e)
    {
        var action = (CaptureAction)Math.Max(cmbCaptureAction.SelectedIndex, 0);

        if (action is CaptureAction.SaveToDiskOnly or CaptureAction.Both && string.IsNullOrWhiteSpace(txtSaveFolder.Text))
        {
            MessageBox.Show(this, AppLocalization.Translate("Settings.InvalidFolder"), AppLocalization.Translate("Settings.WarningTitle"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!chkForcePrintScreen.Checked && !chkCtrl.Checked && !chkShift.Checked && !chkAlt.Checked && !chkWin.Checked)
        {
            MessageBox.Show(this, AppLocalization.Translate("Settings.SelectModifier"), AppLocalization.Translate("Settings.WarningTitle"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var captureHotkey = new HotkeySettings
        {
            Key = chkForcePrintScreen.Checked ? Keys.PrintScreen : (Keys)(cmbKey.SelectedItem ?? Keys.P),
            Ctrl = !chkForcePrintScreen.Checked && chkCtrl.Checked,
            Shift = !chkForcePrintScreen.Checked && chkShift.Checked,
            Alt = !chkForcePrintScreen.Checked && chkAlt.Checked,
            Win = !chkForcePrintScreen.Checked && chkWin.Checked,
        };
        var startSessionHotkey = ReadHotkey(
            chkStartSessionCtrl, chkStartSessionShift, chkStartSessionAlt, chkStartSessionWin, cmbStartSessionKey, Keys.S);
        var endSessionHotkey = ReadHotkey(
            chkEndSessionCtrl, chkEndSessionShift, chkEndSessionAlt, chkEndSessionWin, cmbEndSessionKey, Keys.E);
        var textRecognitionHotkey = ReadHotkey(
            chkTextRecognitionCtrl, chkTextRecognitionShift, chkTextRecognitionAlt, chkTextRecognitionWin, cmbTextRecognitionKey, Keys.T);
        if (!HasModifier(startSessionHotkey) || !HasModifier(endSessionHotkey) || !HasModifier(textRecognitionHotkey))
        {
            MessageBox.Show(this, AppLocalization.Translate("Settings.SelectModifier"), AppLocalization.Translate("Settings.WarningTitle"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (HasDuplicateHotkeys(captureHotkey, startSessionHotkey, endSessionHotkey, textRecognitionHotkey))
        {
            MessageBox.Show(this, AppLocalization.Translate("Settings.DuplicateHotkeys"), AppLocalization.Translate("Settings.WarningTitle"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!string.IsNullOrWhiteSpace(txtDocumentTemplatePath.Text) &&
            (!string.Equals(Path.GetExtension(txtDocumentTemplatePath.Text), ".docx", StringComparison.OrdinalIgnoreCase) ||
             !File.Exists(txtDocumentTemplatePath.Text)))
        {
            MessageBox.Show(this, AppLocalization.Translate("Settings.InvalidDocumentTemplate"), AppLocalization.Translate("Settings.WarningTitle"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            tabSettings.SelectedTab = tabSession;
            return;
        }

        btnSave.Enabled = false;
        try
        {
            var changed = await StartupManager.SetEnabledAsync(chkStartWithWindows.Checked);
            if (IsDisposed)
            {
                return;
            }
            if (!changed)
            {
                MessageBox.Show(this, AppLocalization.Translate("Settings.StartupBlocked"),
                    AppLocalization.Translate("Settings.WarningTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        catch (Exception ex) when (ex is Win32Exception or COMException or UnauthorizedAccessException or IOException or InvalidOperationException)
        {
            if (!IsDisposed)
            {
                MessageBox.Show(this, AppLocalization.Format("Settings.StartupError", ex.Message),
                    AppLocalization.Translate("Settings.WarningTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return;
        }
        finally
        {
            if (!IsDisposed)
            {
                btnSave.Enabled = true;
            }
        }

        if (IsDisposed)
        {
            return;
        }

        _workingSettings.SaveFolder = txtSaveFolder.Text.Trim();
        _workingSettings.ShowNotificationAfterCapture = chkShowNotification.Checked;
        _workingSettings.OpenTextResultAfterRecognition = chkOpenTextResultAfterRecognition.Checked;
        _workingSettings.CloseTextResultAfterCopy = chkCloseTextResultAfterCopy.Checked;
        _workingSettings.TextRecognitionLanguage = ((LanguageItem)cmbTextRecognitionLanguage.SelectedItem!).Code;
        _workingSettings.OpenEditorAfterCapture = chkOpenEditor.Checked;
        _workingSettings.PlaySoundOnCapture = chkPlaySound.Checked;
        _workingSettings.ShowToolLabels = chkShowToolLabels.Checked;
        _workingSettings.SaveEditorImageWithoutPrompt = chkSaveEditorImageWithoutPrompt.Checked;
        _workingSettings.CloseEditorOnCopyOrSave = chkCloseEditorOnCopyOrSave.Checked;
        _workingSettings.DocumentTemplatePath = txtDocumentTemplatePath.Text.Trim();
        _workingSettings.DocumentOutputFolder = txtDocumentOutputFolder.Text.Trim();
        _workingSettings.CloseEditorAfterDocumentSend = chkCloseEditorAfterDocumentSend.Checked;
        _workingSettings.CloseAllEditorsOnSessionEnd = chkCloseAllEditorsOnSessionEnd.Checked;
        _workingSettings.SaveDocumentWithoutPrompt = chkSaveDocumentWithoutPrompt.Checked;
        _workingSettings.StartSessionHotkey = startSessionHotkey;
        _workingSettings.EndSessionHotkey = endSessionHotkey;
        _workingSettings.TextRecognitionHotkey = textRecognitionHotkey;
        _workingSettings.AutoCloseEditorWhenInactive = chkAutoCloseEditorWhenInactive.Checked;
        _workingSettings.EditorInactivityTimeoutSeconds = cmbEditorInactivityTimeout.SelectedIndex switch
        {
            1 => 60,
            2 => 180,
            3 => 300,
            _ => 30,
        };
        _workingSettings.EditorStartState = (EditorWindowStartState)Math.Max(cmbEditorStartState.SelectedIndex, 0);
        _workingSettings.RememberLastEditorTool = chkRememberLastTool.Checked;
        _workingSettings.DefaultEditorTool = (EditTool)(cmbDefaultEditorTool.SelectedIndex >= 0 ? cmbDefaultEditorTool.SelectedIndex : 0);
        _workingSettings.Language = (cmbLanguage.SelectedItem as LanguageItem)?.Code ?? AppLocalization.SystemLanguageCode;
        _workingSettings.CaptureAction = action;
        _workingSettings.DefaultScreenshotFormat = ScreenshotFileFormats.Normalize(
            (ScreenshotFileFormat)cmbDefaultScreenshotFormat.SelectedIndex);
        _workingSettings.NotificationClickAction = (NotificationClickAction)Math.Max(cmbNotificationClick.SelectedIndex, 0);
        _workingSettings.HotkeyCtrl = captureHotkey.Ctrl;
        _workingSettings.HotkeyShift = captureHotkey.Shift;
        _workingSettings.HotkeyAlt = captureHotkey.Alt;
        _workingSettings.HotkeyWin = captureHotkey.Win;
        _workingSettings.HotkeyKey = captureHotkey.Key;
        _workingSettings.ForcePrintScreen = chkForcePrintScreen.Checked;
        if (chkForcePrintScreen.Checked)
        {
            _workingSettings.HotkeyCtrl = false;
            _workingSettings.HotkeyShift = false;
            _workingSettings.HotkeyAlt = false;
            _workingSettings.HotkeyWin = false;
        }
        _workingSettings.CaptureMode = (CaptureMode)Math.Max(cmbCaptureMode.SelectedIndex, 0);
        _workingSettings.CaptureDelaySeconds = (int)numCaptureDelay.Value;
        _workingSettings.OutsideCaptureClickAction = (OutsideCaptureClickAction)Math.Max(cmbOutsideCaptureClickAction.SelectedIndex, 0);

        SettingsSaved?.Invoke(_workingSettings);
        Close();
    }

    private void btnCancel_Click(object? sender, EventArgs e) => Close();

    private void chkForcePrintScreen_CheckedChanged(object sender, EventArgs e)
    {
        var forcePrintScreen = chkForcePrintScreen.Checked;

        if (forcePrintScreen)
        {
            _previousHotkeyKey = (Keys)(cmbKey.SelectedItem ?? _workingSettings.HotkeyKey);
            _previousHotkeyCtrl = chkCtrl.Checked;
            _previousHotkeyShift = chkShift.Checked;
            _previousHotkeyAlt = chkAlt.Checked;
            _previousHotkeyWin = chkWin.Checked;

            cmbKey.SelectedItem = Keys.PrintScreen;
        }
        else
        {
            ApplyHotkeyUiState(_previousHotkeyKey, _previousHotkeyCtrl, _previousHotkeyShift, _previousHotkeyAlt, _previousHotkeyWin);
        }

        UpdateHotkeyControlsEnabled(forcePrintScreen);
    }

    private void chkOpenEditor_CheckedChanged(object? sender, EventArgs e)
    {
        UpdateEditorStartStateEnabled();
    }

    private void chkShowNotification_CheckedChanged(object? sender, EventArgs e)
    {
        UpdateNotificationComboEnabled();
    }

    private void chkAutoCloseEditorWhenInactive_CheckedChanged(object? sender, EventArgs e)
    {
        cmbEditorInactivityTimeout.Enabled = chkAutoCloseEditorWhenInactive.Checked;
    }
}
