using System.Diagnostics;
using System.Text.Json;

namespace Aprint.Features.Settings;

/// <summary>Persiste as configurações do aplicativo em JSON.</summary>
public sealed class SettingsStore
{
    private readonly string _settingsFilePath;

    public SettingsStore(string? settingsFilePath = null)
    {
        _settingsFilePath = settingsFilePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Aprint",
            "settings.json");
    }

    internal bool SettingsFileExists => File.Exists(_settingsFilePath);

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                var json = File.ReadAllText(_settingsFilePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json);
                if (settings is not null)
                {
                    NormalizeHotkeySettings(settings);
                    NormalizeSessionSettings(settings);
                    NormalizeCaptureDelay(settings);
                    return settings;
                }
            }
        }
        catch (Exception ex) when (!Debugger.IsAttached && ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Usa os valores padrão quando o arquivo está corrompido ou inacessível.
        }

        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        NormalizeHotkeySettings(settings);
        NormalizeSessionSettings(settings);
        NormalizeCaptureDelay(settings);
        var directory = Path.GetDirectoryName(_settingsFilePath)!;
        Directory.CreateDirectory(directory);
        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_settingsFilePath, json);
    }

    private static void NormalizeHotkeySettings(AppSettings settings)
    {
        if (!settings.ForcePrintScreen)
        {
            return;
        }

        settings.HotkeyKey = Keys.PrintScreen;
        settings.HotkeyCtrl = false;
        settings.HotkeyShift = false;
        settings.HotkeyAlt = false;
        settings.HotkeyWin = false;
    }

    private static void NormalizeCaptureDelay(AppSettings settings)
    {
        if (settings.CaptureDelaySeconds is < 0 or > AppSettings.MaximumCaptureDelaySeconds)
        {
            Trace.TraceWarning("Invalid capture delay {0}; using 0 seconds.", settings.CaptureDelaySeconds);
            settings.CaptureDelaySeconds = 0;
        }
    }

    private static void NormalizeSessionSettings(AppSettings settings)
    {
        settings.DocumentTemplatePath ??= string.Empty;
        settings.DocumentOutputFolder ??= AppSettings.GetDefaultDocumentOutputFolder();
        settings.TextRecognitionLanguage ??= AppLocalization.SystemLanguageCode;
        settings.StartSessionHotkey ??= new HotkeySettings { Key = Keys.S, Ctrl = true, Alt = true };
        settings.EndSessionHotkey ??= new HotkeySettings { Key = Keys.E, Ctrl = true, Alt = true };
        settings.TextRecognitionHotkey ??= new HotkeySettings { Key = Keys.T, Ctrl = true, Alt = true };
        NormalizeConfigurableHotkey(settings.StartSessionHotkey, Keys.S);
        NormalizeConfigurableHotkey(settings.EndSessionHotkey, Keys.E);
        NormalizeConfigurableHotkey(settings.TextRecognitionHotkey, Keys.T);
    }

    private static void NormalizeConfigurableHotkey(HotkeySettings hotkey, Keys fallbackKey)
    {
        if (hotkey.Key is < Keys.A or > Keys.Z and not (>= Keys.F1 and <= Keys.F12) and not (>= Keys.D0 and <= Keys.D9))
        {
            hotkey.Key = fallbackKey;
        }

        if (!hotkey.Ctrl && !hotkey.Shift && !hotkey.Alt && !hotkey.Win)
        {
            hotkey.Ctrl = true;
            hotkey.Alt = true;
        }
    }
}
