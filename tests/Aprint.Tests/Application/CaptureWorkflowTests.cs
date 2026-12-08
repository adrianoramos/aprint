using System.Reflection;
using System.Diagnostics;
using Aprint.Application;
using Aprint.Features.Capture;
using Aprint.Features.Editor;
using Aprint.Features.Settings;

namespace Aprint.Tests.Application;

[Collection("Localization")]
public sealed class CaptureWorkflowTests
{
    [Fact]
    public async Task WindowCaptureUsesExistingDocumentRouting()
    {
        var workflow = new CaptureWorkflow(
            mode =>
            {
                Assert.Equal(CaptureMode.AllScreens, mode);
                return new Bitmap(30, 40);
            },
            selector => ShowWindowSelection(selector, activate: false));
        using var result = await workflow.ExecuteAsync(new AppSettings
        {
            CaptureMode = CaptureMode.SelectWindow,
            CaptureAction = CaptureAction.Both,
            OpenEditorAfterCapture = true,
        }, documentSessionActive: true);

        Assert.NotNull(result);
        Assert.Equal(new Size(3, 4), result.Bitmap.Size);
        Assert.True(result.SendToDocument);
        Assert.False(result.OpenEditor);
        Assert.Null(result.SavedFilePath);
    }

    [Fact]
    public async Task CancellingWindowSelectionPerformsNoActions()
    {
        var workflow = new CaptureWorkflow(_ => new Bitmap(10, 10), _ => DialogResult.Cancel);
        using var result = await workflow.ExecuteAsync(new AppSettings { CaptureMode = CaptureMode.SelectWindow });
        Assert.Null(result);
    }

    [Fact]
    public async Task WindowCaptureUsesConfiguredSaveAndEditorActions()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Aprint.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var workflow = new CaptureWorkflow(_ => new Bitmap(30, 40), selector => ShowWindowSelection(selector, activate: false));
            var settings = new AppSettings
            {
                CaptureMode = CaptureMode.SelectWindow,
                CaptureAction = CaptureAction.SaveToDiskOnly,
                SaveFolder = folder,
            };
            using (var saved = await workflow.ExecuteAsync(settings))
            {
                Assert.NotNull(saved);
                Assert.True(File.Exists(saved.SavedFilePath));
            }
            settings.OpenEditorAfterCapture = true;
            using var editor = await workflow.ExecuteAsync(settings);
            Assert.NotNull(editor);
            Assert.True(editor.OpenEditor);
            Assert.Null(editor.SavedFilePath);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RegionToolbarWindowSelectionUsesDocumentRouting()
    {
        var workflow = new CaptureWorkflow(_ => new Bitmap(30, 40), selector => ShowWindowSelection(selector, activate: true));
        using var result = await workflow.ExecuteAsync(new AppSettings { CaptureMode = CaptureMode.SelectArea }, documentSessionActive: true);
        Assert.NotNull(result);
        Assert.True(result.SendToDocument);
        Assert.Equal(new Size(3, 4), result.Bitmap.Size);
    }

    private static DialogResult ShowWindowSelection(RegionSelectorForm selector, bool activate)
    {
        Exception? error = null;
        var virtualBounds = SystemInformation.VirtualScreen;
        var window = new CaptureWindow(new IntPtr(123), 1, 2);
        selector.FindWindowAt = (_, _) => new WindowHit(window, new Rectangle(virtualBounds.X + 5, virtualBounds.Y + 5, 20, 20));
        selector.CaptureWindow = selected =>
        {
            Assert.Equal(window, selected);
            return new Bitmap(3, 4);
        };
        selector.Shown += (_, _) =>
        {
            try
            {
                var bar = (ToolStrip)typeof(RegionSelectorForm)
                    .GetField("_screenSelectionBar", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(selector)!;
                var button = Assert.Single(bar.Items.OfType<ToolStripButton>(), item =>
                    item.Text == AppLocalization.Translate("Settings.CaptureSelectWindow"));
                Assert.NotNull(button.Image);
                if (activate)
                {
                    Assert.False(button.Checked);
                    button.PerformClick();
                    Assert.True(button.Checked);
                    button.PerformClick();
                    Assert.False(button.Checked);
                    button.PerformClick();
                }
                Assert.True(button.Checked);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var mouse = new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0);
                typeof(RegionSelectorForm).GetMethod("OnMouseMove", flags)!.Invoke(selector, [mouse]);
                typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!.Invoke(selector, [mouse]);
                typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!.Invoke(selector, [mouse]);
            }
            catch (Exception ex)
            {
                error = ex;
                selector.Close();
            }
        };
        var result = selector.ShowDialog();
        if (error is not null)
        {
            throw error;
        }
        return result;
    }

    [Fact]
    public async Task DelayedCaptureWaitsAndSavesUsingConfiguredAction()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Aprint.Tests", Guid.NewGuid().ToString("N"));
        var timer = Stopwatch.StartNew();
        long capturedAt = -1;
        var workflow = new CaptureWorkflow(mode =>
        {
            Assert.Equal(CaptureMode.ScreenWithCursor, mode);
            capturedAt = timer.ElapsedMilliseconds;
            return new Bitmap(2, 2);
        });
        try
        {
            using var result = await workflow.ExecuteAsync(new AppSettings
            {
                CaptureDelaySeconds = 1,
                CaptureMode = CaptureMode.AllScreens,
                CaptureAction = CaptureAction.SaveToDiskOnly,
                SaveFolder = folder,
            }, captureModeOverride: CaptureMode.ScreenWithCursor);

            Assert.True(capturedAt >= 1000, $"Capture occurred after {capturedAt} ms.");
            Assert.NotNull(result);
            Assert.False(result.OpenEditor);
            Assert.NotNull(result.SavedFilePath);
            Assert.True(File.Exists(result.SavedFilePath));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task CancellingCountdownDoesNotCaptureOrPerformPostCaptureActions()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Aprint.Tests", Guid.NewGuid().ToString("N"));
        var captureCount = 0;
        var workflow = new CaptureWorkflow(_ =>
        {
            captureCount++;
            return new Bitmap(2, 2);
        });
        using var cancellation = new CancellationTokenSource();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var capture = workflow.ExecuteAsync(
            new AppSettings { CaptureDelaySeconds = 5, CaptureAction = CaptureAction.Both, SaveFolder = folder },
            cancellationToken: cancellation.Token,
            waitBeforeCapture: async (_, token) =>
            {
                waiting.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            });

        await waiting.Task;
        cancellation.Cancel();
        using var result = await capture;

        Assert.Null(result);
        Assert.Equal(0, captureCount);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task CancelledTokenPreventsImmediateCapture()
    {
        var workflow = new CaptureWorkflow(_ => throw new InvalidOperationException("Capture must not run."));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        using var result = await workflow.ExecuteAsync(new AppSettings(), cancellationToken: cancellation.Token);

        Assert.Null(result);
    }

    [Fact]
    public async Task DelayedCaptureKeepsDocumentSessionRouting()
    {
        var workflow = new CaptureWorkflow(_ => new Bitmap(2, 2));
        using var result = await workflow.ExecuteAsync(
            new AppSettings
            {
                CaptureDelaySeconds = 1,
                CaptureMode = CaptureMode.AllScreens,
                CaptureAction = CaptureAction.Both,
                OpenEditorAfterCapture = true,
            },
            documentSessionActive: true,
            waitBeforeCapture: (_, _) => Task.CompletedTask);

        Assert.NotNull(result);
        Assert.True(result.SendToDocument);
        Assert.False(result.OpenEditor);
        Assert.Null(result.SavedFilePath);
    }

    [Fact]
    public async Task CancellationAfterWaitStillPreventsCapture()
    {
        var workflow = new CaptureWorkflow(_ => throw new InvalidOperationException("Capture must not run."));
        using var cancellation = new CancellationTokenSource();

        using var result = await workflow.ExecuteAsync(
            new AppSettings { CaptureDelaySeconds = 1 },
            cancellationToken: cancellation.Token,
            waitBeforeCapture: (_, _) =>
            {
                cancellation.Cancel();
                return Task.CompletedTask;
            });

        Assert.Null(result);
    }

    [Theory]
    [InlineData(CaptureAction.ClipboardOnly, false, false, true, false)]
    [InlineData(CaptureAction.SaveToDiskOnly, false, false, false, true)]
    [InlineData(CaptureAction.Both, false, false, true, true)]
    [InlineData(CaptureAction.SaveToDiskOnly, true, true, false, false)]
    [InlineData(CaptureAction.Both, true, true, true, false)]
    public void FloatingCaptureFollowsConfiguredPostCaptureFlow(
        CaptureAction captureAction,
        bool openEditorAfterCapture,
        bool expectedOpenEditor,
        bool expectedCopyToClipboard,
        bool expectedSaveToDisk)
    {
        var settings = new AppSettings
        {
            CaptureAction = captureAction,
            OpenEditorAfterCapture = openEditorAfterCapture,
        };

        var actions = ResolveActions(settings, RegionSelectionAction.Capture);

        Assert.Equal(expectedOpenEditor, actions.OpenEditor);
        Assert.Equal(expectedCopyToClipboard, actions.CopyToClipboard);
        Assert.Equal(expectedSaveToDisk, actions.SaveToDisk);
    }

    [Fact]
    public void ExplicitCopyAndSaveActionsOverrideConfiguredPostCaptureFlow()
    {
        var settings = new AppSettings
        {
            CaptureAction = CaptureAction.Both,
            OpenEditorAfterCapture = true,
        };

        Assert.Equal((false, true, false), ResolveActions(settings, RegionSelectionAction.Copy));
        Assert.Equal((false, false, true), ResolveActions(settings, RegionSelectionAction.Save));
    }

    [Fact]
    public void CaptureResultTransfersBitmapOwnership()
    {
        var bitmap = new Bitmap(2, 2);
        bitmap.SetPixel(0, 0, Color.Red);
        using var result = new CaptureResult(bitmap, null, openEditor: true, selectionAction: null);
        using var transferredBitmap = result.TakeBitmap();

        Assert.Same(bitmap, transferredBitmap);
        Assert.Equal(Color.Red.ToArgb(), transferredBitmap.GetPixel(0, 0).ToArgb());
    }

    [Fact]
    public void FloatingToolbarChangesUpdateSharedEditorSettings()
    {
        using var bitmap = new Bitmap(20, 20);
        using var selector = new RegionSelectorForm(bitmap);
        var settings = new AppSettings();
        var saveCount = 0;
        var bindSettings = typeof(CaptureWorkflow).GetMethod("BindSelectorSettings", BindingFlags.Static | BindingFlags.NonPublic)!;
        bindSettings.Invoke(null, [selector, settings, (Action)(() => saveCount++)]);

        void InvokeSelector(string methodName, params object?[] arguments) =>
            typeof(RegionSelectorForm).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(selector, arguments);

        typeof(RegionSelectorForm).GetField("_textFontFamily", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(selector, "Arial");
        InvokeSelector("SetLineColor", Color.Lime);
        InvokeSelector("SetLineWidth", 12);
        InvokeSelector("SetFillColor", Color.Blue);
        InvokeSelector("SetHighlightColor", Color.Yellow);
        InvokeSelector("SetHighlightWidth", 32);
        InvokeSelector("SetMaskColor", Color.Cyan);
        InvokeSelector("SetMaskPixelSize", 24);
        InvokeSelector("SetCounterSize", 64);
        InvokeSelector("SetCounterTextColor", Color.Magenta);
        InvokeSelector("SetCounterCircleColor", Color.Green);
        InvokeSelector("SetTextColor", Color.Purple);
        InvokeSelector("SetTextFontSize", 18F);
        InvokeSelector("SetTextFontStyle", FontStyle.Bold, true);

        var maskDropdown = (ToolStripDropDownButton)typeof(RegionSelectorForm)
            .GetField("_maskDropdownButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(selector)!;
        var solidModeItem = Assert.Single(
            maskDropdown.DropDownItems.OfType<ToolStripMenuItem>(),
            item => item.Tag is MaskMode mode && mode == MaskMode.Solid);
        InvokeSelector("SelectMaskMode", MaskMode.Solid, solidModeItem, solidModeItem.Image!);

        Assert.Equal(Color.Lime.ToArgb(), settings.LastLineColorArgb);
        Assert.Equal(12, settings.LastLineWidth);
        Assert.Equal(Color.Blue.ToArgb(), settings.LastFillColorArgb);
        Assert.Equal(Color.Yellow.ToArgb(), settings.LastHighlightColorArgb);
        Assert.Equal(32, settings.LastHighlightWidth);
        Assert.Equal(Color.Cyan.ToArgb(), settings.LastMaskColorArgb);
        Assert.Equal(24, settings.LastMaskPixelSize);
        Assert.Equal(MaskMode.Solid, settings.MaskMode);
        Assert.Equal(64, settings.LastCounterSize);
        Assert.Equal(Color.Magenta.ToArgb(), settings.LastCounterTextColorArgb);
        Assert.Equal(Color.Green.ToArgb(), settings.LastCounterCircleColorArgb);
        Assert.Equal(Color.Purple.ToArgb(), settings.LastTextColorArgb);
        Assert.Equal("Arial", settings.LastTextFontFamily);
        Assert.Equal(18F, settings.LastTextFontSize);
        Assert.Equal(FontStyle.Bold, settings.LastTextFontStyle);
        Assert.Equal(14, saveCount);
    }

    private static (bool OpenEditor, bool CopyToClipboard, bool SaveToDisk) ResolveActions(
        AppSettings settings,
        RegionSelectionAction? selectionAction)
    {
        var method = typeof(CaptureWorkflow).GetMethod("ResolveActions", BindingFlags.Static | BindingFlags.NonPublic)!;
        return ((bool OpenEditor, bool CopyToClipboard, bool SaveToDisk))method.Invoke(null, [settings, selectionAction])!;
    }
}