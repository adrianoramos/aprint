namespace Aprint.Features.Capture;

internal static class FloatingBarStyle
{
    internal static Point LocationForScreen(Rectangle screen, int width) => new(
        Math.Clamp(screen.Left + (screen.Width - width) / 2, screen.Left, Math.Max(screen.Left, screen.Right - width)),
        screen.Top + 12);

    internal static void UpdateRoundedRegion(Control control, int radius)
    {
        if (control.Width <= 0 || control.Height <= 0)
        {
            return;
        }

        radius = Math.Min(radius, Math.Min(control.Width, control.Height) / 2);
        var roundedRegion = new Region(control.ClientRectangle);
        for (var row = 0; row < radius; row++)
        {
            var verticalDistance = radius - row - 0.5;
            var inset = (int)Math.Ceiling(radius - Math.Sqrt(radius * radius - verticalDistance * verticalDistance) - 0.5);
            roundedRegion.Exclude(new Rectangle(0, row, inset, 1));
            roundedRegion.Exclude(new Rectangle(control.Width - inset, row, inset, 1));
            roundedRegion.Exclude(new Rectangle(0, control.Height - 1 - row, inset, 1));
            roundedRegion.Exclude(new Rectangle(control.Width - inset, control.Height - 1 - row, inset, 1));
        }

        var previousRegion = control.Region;
        control.Region = roundedRegion;
        previousRegion?.Dispose();
    }
}
