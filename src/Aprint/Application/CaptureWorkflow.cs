using Aprint.Features.Capture;
using Aprint.Features.Editor;
using Aprint.Features.Settings;
using Aprint.Infrastructure.Windows;

namespace Aprint.Application;

/// <summary>Executa o fluxo de captura e entrega o resultado pronto para apresentação.</summary>
public sealed class CaptureWorkflow
{
    private readonly Func<CaptureMode, Bitmap> _captureScreen;
    private readonly Func<RegionSelectorForm, DialogResult> _showSelector;
    private RegionSelectorForm? _activeSelector;
    internal event Action<Rectangle, TextReadStatus, string?, bool>? TextRecognitionCompleted;

    public CaptureWorkflow() : this(ScreenshotService.CaptureScreen)
    {
    }

    internal CaptureWorkflow(Func<CaptureMode, Bitmap> captureScreen, Func<RegionSelectorForm, DialogResult>? showSelector = null)
    {
        _captureScreen = captureScreen;
        _showSelector = showSelector ?? (selector => selector.ShowDialog());
    }

    internal bool TryStartTextRecognition() =>
        _activeSelector is { Visible: true } selector && selector.TryStartTextRecognitionFromShortcut();

    internal bool TryStartCaptureSelection() =>
        _activeSelector is { Visible: true } selector && selector.TryStartCaptureSelectionFromShortcut();

    public async Task<CaptureResult?> ExecuteAsync(
        AppSettings settings,
        CaptureMode? captureModeOverride = null,
        Action<Bitmap>? sendToEditor = null,
        Action? settingsChanged = null,
        Func<Bitmap, bool>? sendToEditorWithOwnership = null,
        bool documentSessionActive = false,
        CancellationToken cancellationToken = default,
        Func<int, CancellationToken, Task>? waitBeforeCapture = null,
        bool recognizeText = false)
    {
        var delay = settings.CaptureDelaySeconds;
        if (delay is < 0 or > AppSettings.MaximumCaptureDelaySeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(settings), "Invalid capture delay.");
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (delay > 0)
            {
                if (waitBeforeCapture is null)
                {
                    await Task.Delay(TimeSpan.FromSeconds(delay), cancellationToken);
                }
                else
                {
                    await waitBeforeCapture(delay, cancellationToken);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        var selectedMode = recognizeText ? CaptureMode.SelectArea : captureModeOverride ?? settings.CaptureMode;
        var captureMode = selectedMode is CaptureMode.SelectArea or CaptureMode.SelectWindow
            ? CaptureMode.AllScreens
            : selectedMode;
        Bitmap? fullBitmap = _captureScreen(captureMode);
        Bitmap? selectedRegionBitmap = null;
        RegionSelectionAction? regionAction = null;
        var transferFullBitmap = false;
        var transferSelectedRegionBitmap = false;

        try
        {
            selectedRegionBitmap = GetSelectedRegionOrNull(
                fullBitmap,
                selectedMode,
                settings,
                sendToEditor,
                sendToEditorWithOwnership,
                settingsChanged,
                documentSessionActive,
                recognizeText,
                out var lastCaptureTool,
                out var wasCancelled,
                out regionAction);
            settings.LastCaptureTool = lastCaptureTool;
            if (wasCancelled)
            {
                return null;
            }

            if (selectedRegionBitmap is not null)
            {
                fullBitmap.Dispose();
                fullBitmap = null;
            }

            var bitmap = selectedRegionBitmap ?? fullBitmap!;
            var sendToDocument = documentSessionActive &&
                (regionAction is null or RegionSelectionAction.Capture or RegionSelectionAction.SendToDocument);
            var actions = sendToDocument
                ? (OpenEditor: false, CopyToClipboard: false, SaveToDisk: false)
                : ResolveActions(settings, regionAction);

            if (settings.PlaySoundOnCapture)
            {
                NotificationSound.Play();
            }

            if (actions.CopyToClipboard)
            {
                Clipboard.SetImage(bitmap);
            }

            string? filePath = null;
            if (actions.SaveToDisk)
            {
                if (regionAction == RegionSelectionAction.Save && !settings.SaveEditorImageWithoutPrompt)
                {
                    filePath = await ScreenshotService.SaveToDiskWithPromptAsync(
                        bitmap,
                        settings.SaveFolder,
                        settings.DefaultScreenshotFormat);
                    if (filePath is null)
                    {
                        return null;
                    }
                }
                else
                {
                    filePath = await ScreenshotService.SaveToDiskAsync(
                        bitmap,
                        settings.SaveFolder,
                        settings.DefaultScreenshotFormat);
                }
            }

            var result = new CaptureResult(bitmap, filePath, actions.OpenEditor, regionAction, sendToDocument);
            transferSelectedRegionBitmap = selectedRegionBitmap is not null;
            transferFullBitmap = selectedRegionBitmap is null;
            return result;
        }
        finally
        {
            if (!transferSelectedRegionBitmap)
            {
                selectedRegionBitmap?.Dispose();
            }

            if (!transferFullBitmap)
            {
                fullBitmap?.Dispose();
            }
        }
    }

    private static (bool OpenEditor, bool CopyToClipboard, bool SaveToDisk) ResolveActions(
        AppSettings settings,
        RegionSelectionAction? selectionAction)
    {
        var usesConfiguredAction = selectionAction is null or RegionSelectionAction.Capture;
        var openEditor = selectionAction is RegionSelectionAction.Copy or RegionSelectionAction.Save
            ? false
            : settings.OpenEditorAfterCapture;
        var copyToClipboard = selectionAction == RegionSelectionAction.Copy ||
            (usesConfiguredAction && settings.CaptureAction is CaptureAction.ClipboardOnly or CaptureAction.Both);
        var saveToDisk = selectionAction == RegionSelectionAction.Save ||
            (usesConfiguredAction && !openEditor && settings.CaptureAction is CaptureAction.SaveToDiskOnly or CaptureAction.Both);

        return (openEditor, copyToClipboard, saveToDisk);
    }

    private Bitmap? GetSelectedRegionOrNull(
        Bitmap fullBitmap,
        CaptureMode captureMode,
        AppSettings settings,
        Action<Bitmap>? sendToEditor,
        Func<Bitmap, bool>? sendToEditorWithOwnership,
        Action? settingsChanged,
        bool documentSessionActive,
        bool recognizeText,
        out EditTool selectedCaptureTool,
        out bool wasCancelled,
        out RegionSelectionAction? selectedAction)
    {
        wasCancelled = false;
        selectedCaptureTool = settings.LastCaptureTool;
        selectedAction = null;
        if (captureMode is not (CaptureMode.SelectArea or CaptureMode.SelectWindow))
        {
            return null;
        }

        using var selector = new RegionSelectorForm(
            fullBitmap,
            settings.OutsideCaptureClickAction,
            settings.MaskMode,
            settings.LastMaskPixelSize,
            settings.LastLineColorArgb,
            settings.LastHighlightWidth,
            settings.LastFillColorArgb,
            settings.LastTextFontFamily,
            settings.LastTextFontSize,
            settings.LastTextFontStyle,
            settings.LastTextColorArgb,
            settings.ShowToolLabels,
            settings.LastCaptureTool,
            settings.LastHighlightColorArgb,
            settings.LastMaskColorArgb,
            settings.LastCounterSize,
            settings.LastCounterTextColorArgb,
            settings.LastCounterCircleColorArgb,
            settings.LastLineWidth,
            documentSessionActive,
            captureMode == CaptureMode.SelectWindow);
        selector.OpenTextResultAfterRecognition = settings.OpenTextResultAfterRecognition;
        selector.TextRecognitionLanguage = settings.TextRecognitionLanguage;
        if (recognizeText)
        {
            selector.StartTextRecognition(direct: true);
        }
        BindSelectorSettings(selector, settings, settingsChanged);
        if (sendToEditorWithOwnership is not null)
        {
            selector.SendToEditorOwnershipRequested += sendToEditorWithOwnership;
        }
        else if (sendToEditor is not null)
        {
            selector.SendToEditorRequested += sendToEditor;
        }

        DialogResult dialogResult;
        _activeSelector = selector;
        try
        {
            dialogResult = _showSelector(selector);
        }
        finally
        {
            _activeSelector = null;
        }
        if (selector.TextRecognitionFeedback is { } feedback)
        {
            TextRecognitionCompleted?.Invoke(feedback.ScreenBounds, feedback.Status, selector.RecognizedText, selector.TextCopyFailed);
        }
        selectedCaptureTool = selector.LastUsedTool;
        if (dialogResult == DialogResult.OK && selector.TakeWindowBitmap() is { } windowBitmap)
        {
            selectedAction = RegionSelectionAction.Capture;
            return windowBitmap;
        }
        if (dialogResult != DialogResult.OK || selector.SelectedRegion is not { } region || selector.SelectedAction is not { } action)
        {
            wasCancelled = true;
            return null;
        }

        selectedAction = action;

        var bitmapBounds = new Rectangle(Point.Empty, fullBitmap.Size);
        var boundedRegion = Rectangle.Intersect(region, bitmapBounds);
        if (boundedRegion.Width <= 0 || boundedRegion.Height <= 0)
        {
            wasCancelled = true;
            return null;
        }

        return fullBitmap.Clone(boundedRegion, fullBitmap.PixelFormat);
    }

    private static void BindSelectorSettings(
        RegionSelectorForm selector,
        AppSettings settings,
        Action? settingsChanged)
    {
        void SaveSettings() => settingsChanged?.Invoke();

        selector.LineColorChanged += color =>
        {
            settings.LastLineColorArgb = color.ToArgb();
            SaveSettings();
        };
        selector.LineWidthChanged += width =>
        {
            settings.LastLineWidth = width;
            SaveSettings();
        };
        selector.FillColorChanged += color =>
        {
            settings.LastFillColorArgb = color?.ToArgb();
            SaveSettings();
        };
        selector.HighlightColorChanged += color =>
        {
            settings.LastHighlightColorArgb = color.ToArgb();
            SaveSettings();
        };
        selector.HighlightWidthChanged += width =>
        {
            settings.LastHighlightWidth = width;
            SaveSettings();
        };
        selector.MaskColorChanged += color =>
        {
            settings.LastMaskColorArgb = color.ToArgb();
            SaveSettings();
        };
        selector.MaskPixelSizeChanged += size =>
        {
            settings.LastMaskPixelSize = size;
            SaveSettings();
        };
        selector.MaskModeChanged += mode =>
        {
            settings.MaskMode = mode;
            SaveSettings();
        };
        selector.CounterSizeChanged += size =>
        {
            settings.LastCounterSize = size;
            SaveSettings();
        };
        selector.CounterTextColorChanged += color =>
        {
            settings.LastCounterTextColorArgb = color.ToArgb();
            SaveSettings();
        };
        selector.CounterCircleColorChanged += color =>
        {
            settings.LastCounterCircleColorArgb = color.ToArgb();
            SaveSettings();
        };
        selector.TextColorChanged += color =>
        {
            settings.LastTextColorArgb = color.ToArgb();
            SaveSettings();
        };
        selector.TextFormattingChanged += (fontFamily, fontSize, fontStyle) =>
        {
            settings.LastTextFontFamily = fontFamily;
            settings.LastTextFontSize = fontSize;
            settings.LastTextFontStyle = fontStyle;
            SaveSettings();
        };
    }
}

public sealed class CaptureResult : IDisposable
{
    private Bitmap? _bitmap;

    public CaptureResult(
        Bitmap bitmap,
        string? savedFilePath,
        bool openEditor,
        RegionSelectionAction? selectionAction,
        bool sendToDocument = false)
    {
        _bitmap = bitmap;
        SavedFilePath = savedFilePath;
        OpenEditor = openEditor;
        SelectionAction = selectionAction;
        SendToDocument = sendToDocument;
    }

    public Bitmap Bitmap => _bitmap ?? throw new ObjectDisposedException(nameof(CaptureResult));

    public string? SavedFilePath { get; }

    public bool OpenEditor { get; }

    public RegionSelectionAction? SelectionAction { get; }

    public bool SendToDocument { get; }

    public Bitmap TakeBitmap()
    {
        var bitmap = Bitmap;
        _bitmap = null;
        return bitmap;
    }

    public void Dispose()
    {
        _bitmap?.Dispose();
        _bitmap = null;
    }
}
