using Aprint.Features.Capture;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Aprint.Tests.Capture;

public sealed class WindowsTextReaderTests
{
    [Fact]
    public async Task FormatsRecognizedLinesWithoutChangingTheirText()
    {
        var result = await WindowsTextReader.ReadAsync(
            _ => Task.FromResult<IReadOnlyList<string>?>(new[] { "First line", "  ", "日本語", "Last line" }),
            CancellationToken.None);

        Assert.Equal(TextReadStatus.Success, result.Status);
        Assert.Equal(string.Join(Environment.NewLine, "First line", "  ", "日本語", "Last line"), result.Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DistinguishesUnavailableFromEmpty(bool unavailable)
    {
        var result = await WindowsTextReader.ReadAsync(
            _ => Task.FromResult<IReadOnlyList<string>?>(unavailable ? null : new[] { "", " " }),
            CancellationToken.None);
        Assert.Equal(unavailable ? TextReadStatus.Unavailable : TextReadStatus.Empty, result.Status);
        Assert.Empty(result.Text);
    }

    [Fact]
    public async Task ReportsRecognitionErrorsAndCancellation()
    {
        var error = await WindowsTextReader.ReadAsync(
            _ => throw new InvalidOperationException("OCR failed"), CancellationToken.None);
        Assert.Equal(TextReadStatus.Error, error.Status);

        using var cancellation = new CancellationTokenSource();
        var cancelled = await WindowsTextReader.ReadAsync(_ =>
        {
            cancellation.Cancel();
            return Task.FromResult<IReadOnlyList<string>?>(new[] { "discarded" });
        }, cancellation.Token);
        Assert.Equal(TextReadStatus.Cancelled, cancelled.Status);
        Assert.Empty(cancelled.Text);
    }

    [Fact]
    public void PreparingLargeImageDoesNotModifySource()
    {
        using var source = new Bitmap(8, 4);
        using (var graphics = Graphics.FromImage(source))
        {
            graphics.Clear(Color.Red);
        }

        using var prepared = WindowsTextReader.PrepareImage(source, 4, CancellationToken.None);
        Assert.Equal(4, prepared.PixelWidth);
        Assert.Equal(2, prepared.PixelHeight);
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, ReadPixels(prepared)[..4]);
        Assert.Equal(new Size(8, 4), source.Size);
        Assert.Equal(Color.Red.ToArgb(), source.GetPixel(2, 2).ToArgb());
    }

    [Fact]
    public void PreparingUnscaledImagePreservesPixelsAndCompositesTransparencyOnWhite()
    {
        using var source = new Bitmap(3, 1);
        source.SetPixel(0, 0, Color.Black);
        source.SetPixel(1, 0, Color.White);
        source.SetPixel(2, 0, Color.FromArgb(0, 255, 0, 0));

        using var prepared = WindowsTextReader.PrepareImage(source, 10, CancellationToken.None);

        Assert.Equal(new byte[]
        {
            0, 0, 0, 255,
            255, 255, 255, 255,
            255, 255, 255, 255,
        }, ReadPixels(prepared));
        Assert.Equal(0, source.GetPixel(2, 0).A);
    }

    [Fact]
    public void PreparingImageHonorsCancellation()
    {
        using var source = new Bitmap(2, 2);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            WindowsTextReader.PrepareImage(source, 10, cancellation.Token));
    }

    private static byte[] ReadPixels(SoftwareBitmap image)
    {
        var buffer = new Windows.Storage.Streams.Buffer((uint)(image.PixelWidth * image.PixelHeight * 4));
        image.CopyToBuffer(buffer);
        using var reader = DataReader.FromBuffer(buffer);
        var bytes = new byte[buffer.Length];
        reader.ReadBytes(bytes);
        return bytes;
    }
}
