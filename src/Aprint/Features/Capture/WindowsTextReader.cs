using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Aprint.Features.Settings;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Aprint.Features.Capture;

internal enum TextReadStatus { Success, Empty, Unavailable, Cancelled, Error }

internal sealed record TextReadResult(TextReadStatus Status, string Text = "");

internal static class WindowsTextReader
{
    internal static async Task<TextReadResult> ReadAsync(
        Func<CancellationToken, Task<IReadOnlyList<string>?>> recognize,
        CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var lines = await recognize(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (lines is null)
            {
                return new(TextReadStatus.Unavailable);
            }

            var text = string.Join(Environment.NewLine, lines);
            return string.IsNullOrWhiteSpace(text)
                ? new(TextReadStatus.Empty)
                : new(TextReadStatus.Success, text);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new(TextReadStatus.Cancelled);
        }
        catch (Exception)
        {
            return new(TextReadStatus.Error);
        }
    }

    internal static Task<TextReadResult> ReadAsync(Bitmap bitmap, CancellationToken cancellationToken) =>
        ReadAsync(bitmap, AppLocalization.SystemLanguageCode, cancellationToken);

    internal static Task<TextReadResult> ReadAsync(Bitmap bitmap, string language, CancellationToken cancellationToken) =>
        ReadAsync(token => RecognizeAsync(bitmap, language, token), cancellationToken);

    private static async Task<IReadOnlyList<string>?> RecognizeAsync(
        Bitmap bitmap, string language, CancellationToken cancellationToken)
    {
        var engine = string.Equals(language, AppLocalization.SystemLanguageCode, StringComparison.OrdinalIgnoreCase)
            ? OcrEngine.TryCreateFromUserProfileLanguages()
            : OcrEngine.TryCreateFromLanguage(new Language(language));
        if (engine is null)
        {
            return null;
        }

        using var image = await Task.Run(
            () => PrepareImage(bitmap, checked((int)OcrEngine.MaxImageDimension), cancellationToken),
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var result = await engine.RecognizeAsync(image);
        cancellationToken.ThrowIfCancellationRequested();
        return result.Lines.Select(line => line.Text).ToArray();
    }

    internal static SoftwareBitmap PrepareImage(Bitmap bitmap, int maximumDimension, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDimension);
        cancellationToken.ThrowIfCancellationRequested();
        var scale = Math.Min(1d, (double)maximumDimension / Math.Max(bitmap.Width, bitmap.Height));
        using var copy = new Bitmap(Math.Max(1, (int)(bitmap.Width * scale)), Math.Max(1, (int)(bitmap.Height * scale)), PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(copy))
        {
            graphics.Clear(Color.White);
            if (scale == 1d)
            {
                graphics.DrawImageUnscaled(bitmap, Point.Empty);
            }
            else
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using var attributes = new ImageAttributes();
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                graphics.DrawImage(bitmap, new Rectangle(Point.Empty, copy.Size),
                    0, 0, bitmap.Width, bitmap.Height, GraphicsUnit.Pixel, attributes);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var rowBytes = checked(copy.Width * 4);
        var pixels = new byte[checked(rowBytes * copy.Height)];
        var bits = copy.LockBits(new Rectangle(Point.Empty, copy.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (var y = 0; y < copy.Height; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Marshal.Copy(IntPtr.Add(bits.Scan0, y * bits.Stride), pixels, y * rowBytes, rowBytes);
            }
        }
        finally
        {
            copy.UnlockBits(bits);
        }

        using var writer = new DataWriter();
        writer.WriteBytes(pixels);
        var buffer = writer.DetachBuffer();
        var image = new SoftwareBitmap(BitmapPixelFormat.Bgra8, copy.Width, copy.Height, BitmapAlphaMode.Premultiplied);
        try
        {
            image.CopyFromBuffer(buffer);
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }
}
