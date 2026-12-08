using Aprint.Features.Settings;

namespace Aprint.Application;

internal sealed class CaptureDelayMenu : ToolStripMenuItem
{
    private static readonly int[] Presets = [0, 3, 5, 10, 15, 30, 60];
    private readonly ToolStripMenuItem _customItem = new() { Enabled = false };

    internal CaptureDelayMenu(Action<int> selectDelay)
    {
        foreach (var seconds in Presets)
        {
            var item = new ToolStripMenuItem { Tag = seconds };
            item.Click += (_, _) => selectDelay(seconds);
            DropDownItems.Add(item);
        }

        DropDownItems.Add(_customItem);
    }

    internal void UpdateSelection(int seconds)
    {
        Text = AppLocalization.Translate("Tray.CaptureDelay");
        foreach (var item in DropDownItems.OfType<ToolStripMenuItem>())
        {
            if (item.Tag is not int preset)
            {
                continue;
            }

            item.Text = preset == 0
                ? AppLocalization.Translate("Tray.NoCaptureDelay")
                : AppLocalization.Format("Tray.CaptureDelaySeconds", preset);
            item.Checked = preset == seconds;
        }

        var isCustom = !Presets.Contains(seconds);
        _customItem.Available = isCustom;
        _customItem.Checked = isCustom;
        if (isCustom)
        {
            _customItem.Text = AppLocalization.Format("Tray.CustomCaptureDelay", seconds);
        }
    }
}
