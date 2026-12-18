using Aprint.Application;
using Aprint.Features.Settings;
using Aprint.Infrastructure.Windows;
using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;

namespace Aprint;

internal static class Program
{
    // Carregado uma única vez e compartilhado entre a bandeja e os formulários.
    public static Icon AppIcon { get; } = IconProvider.LoadAppIcon();
    public static Icon SessionIcon { get; } = IconProvider.LoadSessionIcon();

    [STAThread]
    private static void Main()
    {
        var settingsStore = new SettingsStore();
        var isFirstRun = !settingsStore.SettingsFileExists;
        var settings = settingsStore.Load();
        AppLocalization.ApplyCulture(settings.Language);

        // Garante uma única instância do aplicativo em execução por vez.
        using var singleInstanceMutex = new Mutex(true, "Aprint.SingleInstance.Mutex", out var isNewInstance);
        if (!isNewInstance)
        {
            if (ShouldShowAlreadyRunningMessage(GetActivationKind()))
            {
                MessageBox.Show(AppLocalization.Translate("App.AlreadyRunning"), AppLocalization.Translate("App.Name"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            return;
        }

        ApplicationConfiguration.Initialize();
        System.Windows.Forms.Application.Run(new TrayApplicationContext(settings, settingsStore, isFirstRun));
    }

    internal static bool ShouldShowAlreadyRunningMessage(ActivationKind? activationKind) =>
        activationKind != ActivationKind.ToastNotification;

    internal static ActivationKind? GetActivationKind()
    {
        try
        {
            return AppInstance.GetActivatedEventArgs()?.Kind;
        }
        catch (COMException)
        {
            return null;
        }
    }
}
