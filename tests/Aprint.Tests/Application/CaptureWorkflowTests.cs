using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Aprint.Application;
using Aprint.Features.Capture;
using Aprint.Features.Editor;
using Aprint.Features.Settings;
using Aprint.Infrastructure.Windows;

namespace Aprint.Tests.Application;

[Collection("Localization")]
public sealed class CaptureWorkflowTests
{
    [Fact]
    public async Task CaptureHotkeySwitchesIdleRecognitionAndUsesExistingScreenshot()
    {
        var captureCount = 0;
        var reads = 0;
        var copies = 0;
        var notifications = 0;
        var switched = false;
        var posted = false;
        var timedOut = false;
        CaptureWorkflow? workflow = null;
        RegionSelectorForm? shown = null;
        using var manager = new GlobalHotkeyManager();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var commands = (Dictionary<int, GlobalHotkeyCommand>)typeof(GlobalHotkeyManager)
            .GetField("_commandsById", flags)!.GetValue(manager)!;
        commands.Add(42, GlobalHotkeyCommand.Capture);
        manager.CommandPressed += command =>
        {
            if (command != GlobalHotkeyCommand.Capture)
            {
                return;
            }

            switched = workflow!.TryStartCaptureSelection();
            if (!switched)
            {
                shown!.Close();
                return;
            }

            typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
                .Invoke(shown, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
            typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!
                .Invoke(shown, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
            typeof(RegionSelectorForm).GetMethod("CompleteSelection", flags, null, [typeof(RegionSelectionAction)], null)!
                .Invoke(shown, [RegionSelectionAction.Capture]);
        };
        using var timer = new System.Windows.Forms.Timer { Interval = 5000 };
        workflow = new CaptureWorkflow(_ =>
        {
            captureCount++;
            var bitmap = new Bitmap(100, 100);
            bitmap.SetPixel(20, 20, Color.Red);
            return bitmap;
        }, selector =>
        {
            shown = selector;
            selector.ReadText = (_, _) =>
            {
                reads++;
                return Task.FromResult(new TextReadResult(TextReadStatus.Empty));
            };
            selector.CopyRecognizedText = _ => copies++;
            timer.Tick += (_, _) => { timedOut = true; timer.Stop(); selector.Close(); };
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                var window = (NativeWindow)typeof(GlobalHotkeyManager).GetField("_window", flags)!.GetValue(manager)!;
                posted = PostMessage(window.Handle, 0x0312, (IntPtr)42, IntPtr.Zero);
                if (!posted)
                {
                    selector.Close();
                }
            });
            timer.Start();
            var result = selector.ShowDialog();
            timer.Stop();
            return result;
        });
        workflow.TextRecognitionCompleted += (_, _, _, _) => notifications++;

        Assert.False(workflow.TryStartCaptureSelection());
        using var result = await workflow.ExecuteAsync(new AppSettings(), documentSessionActive: true, recognizeText: true);

        Assert.False(timedOut);
        Assert.True(posted);
        Assert.True(switched);
        Assert.Equal(1, captureCount);
        Assert.Equal(0, reads);
        Assert.Equal(0, copies);
        Assert.Equal(0, notifications);
        Assert.NotNull(result);
        Assert.True(result.SendToDocument);
        Assert.Equal(new Size(30, 25), result.Bitmap.Size);
        Assert.Equal(Color.Red.ToArgb(), result.Bitmap.GetPixel(10, 10).ToArgb());
        Assert.False(workflow.TryStartCaptureSelection());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EscapeCancelsSwitchedRecognitionWithoutCopyingOrCapturing(bool dragging)
    {
        var switched = false;
        var handled = false;
        var reads = 0;
        var copies = 0;
        var notifications = 0;
        CaptureWorkflow? workflow = null;
        workflow = new CaptureWorkflow(_ => new Bitmap(100, 100), selector =>
        {
            selector.ReadText = (_, _) =>
            {
                reads++;
                return Task.FromResult(new TextReadResult(TextReadStatus.Success, "Text"));
            };
            selector.CopyRecognizedText = _ => copies++;
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                switched = workflow!.TryStartTextRecognition();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                if (dragging)
                {
                    typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
                        .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
                }
                var args = new object[] { new Message(), Keys.Escape };
                handled = (bool)typeof(RegionSelectorForm).GetMethod("ProcessCmdKey", flags)!.Invoke(selector, args)!;
            });
            return selector.ShowDialog();
        });
        workflow.TextRecognitionCompleted += (_, _, _, _) => notifications++;

        using var result = await workflow.ExecuteAsync(new AppSettings());

        Assert.True(switched);
        Assert.True(handled);
        Assert.Null(result);
        Assert.Equal(0, reads);
        Assert.Equal(0, copies);
        Assert.Equal(0, notifications);
        Assert.False(workflow.TryStartTextRecognition());
    }

    [Fact]
    public async Task RecognitionHotkeySwitchesOpenCaptureWithoutTakingAnotherScreenshot()
    {
        var captureCount = 0;
        var switched = false;
        var timedOut = false;
        var posted = false;
        string? copied = null;
        Size? readSize = null;
        CaptureWorkflow? workflow = null;
        RegionSelectorForm? shown = null;
        using var manager = new GlobalHotkeyManager();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var commands = (Dictionary<int, GlobalHotkeyCommand>)typeof(GlobalHotkeyManager)
            .GetField("_commandsById", flags)!.GetValue(manager)!;
        commands.Add(42, GlobalHotkeyCommand.RecognizeText);
        manager.CommandPressed += command =>
        {
            if (command == GlobalHotkeyCommand.RecognizeText)
            {
                switched = workflow!.TryStartTextRecognition();
                if (!switched)
                {
                    shown!.Close();
                    return;
                }

                typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
                    .Invoke(shown, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
                typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!
                    .Invoke(shown, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
            }
        };
        using var timer = new System.Windows.Forms.Timer { Interval = 5000 };
        workflow = new CaptureWorkflow(mode =>
        {
            captureCount++;
            Assert.Equal(CaptureMode.AllScreens, mode);
            return new Bitmap(100, 100);
        }, selector =>
        {
            shown = selector;
            selector.ReadText = (image, _) =>
            {
                readSize = image.Size;
                return Task.FromResult(new TextReadResult(TextReadStatus.Success, "Recognized"));
            };
            selector.CopyRecognizedText = text => copied = text;
            timer.Tick += (_, _) => { timedOut = true; timer.Stop(); selector.Close(); };
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                var window = (NativeWindow)typeof(GlobalHotkeyManager).GetField("_window", flags)!.GetValue(manager)!;
                posted = PostMessage(window.Handle, 0x0312, (IntPtr)42, IntPtr.Zero);
                if (!posted)
                {
                    selector.Close();
                }
            });
            timer.Start();
            var result = selector.ShowDialog();
            timer.Stop();
            return result;
        });
        var notifications = new List<string?>();
        workflow.TextRecognitionCompleted += (_, _, text, _) => notifications.Add(text);

        Assert.False(workflow.TryStartTextRecognition());
        using var result = await workflow.ExecuteAsync(new AppSettings { OpenTextResultAfterRecognition = true });

        Assert.False(timedOut);
        Assert.True(posted);
        Assert.True(switched);
        Assert.Equal(1, captureCount);
        Assert.Null(result);
        Assert.Equal(new Size(30, 25), readSize);
        Assert.Equal("Recognized", copied);
        Assert.Equal("Recognized", Assert.Single(notifications));
        Assert.False(workflow.TryStartTextRecognition());
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    public async Task RecognitionResultIsDeliveredAfterCaptureClosesWhenEnabled(bool enabled, bool recognized, bool direct)
    {
        RegionSelectorForm? shown = null;
        string? copied = null;
        var source = new Bitmap(100, 100);
        source.SetPixel(20, 20, Color.Red);
        var workflow = new CaptureWorkflow(_ => source, selector =>
        {
            shown = selector;
            Assert.Equal(enabled, selector.OpenTextResultAfterRecognition);
            Assert.Equal("fr-FR", selector.TextRecognitionLanguage);
            selector.CopyRecognizedText = text => copied = text;
            selector.ReadText = (_, _) => Task.FromResult(recognized
                ? new TextReadResult(TextReadStatus.Success, "First\nSecond")
                : new TextReadResult(TextReadStatus.Empty));
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                if (!direct)
                {
                    selector.StartTextRecognition(direct: false);
                }
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
                typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
            });
            return selector.ShowDialog();
        });
        var notifications = new List<(TextReadStatus Status, string? Text, bool SelectorVisible)>();
        workflow.TextRecognitionCompleted += (_, status, text, copyFailed) =>
        {
            Assert.False(copyFailed);
            Assert.Equal(Color.Red.ToArgb(), source.GetPixel(20, 20).ToArgb());
            notifications.Add((status, text, shown!.Visible));
        };

        using var result = await workflow.ExecuteAsync(new AppSettings
        {
            CaptureMode = CaptureMode.SelectArea,
            OpenTextResultAfterRecognition = enabled,
            TextRecognitionLanguage = "fr-FR",
        }, recognizeText: direct);

        Assert.Null(result);
        Assert.Equal(recognized ? "First\nSecond" : null, copied);
        Assert.Equal((recognized ? TextReadStatus.Success : TextReadStatus.Empty,
            enabled && recognized ? "First\nSecond" : null, false), Assert.Single(notifications));
        var notification = Assert.Single(notifications);
        Assert.Equal(!enabled || !recognized,
            TextRecognitionFeedbackForm.ShouldShow(notification.Status, copyFailed: false, notification.Text is not null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShortcutStartsDirectTextSelectionAndDoesNotCaptureAnImage(bool recognized)
    {
        var calls = 0;
        var notifications = new List<TextReadStatus>();
        var workflow = new CaptureWorkflow(mode =>
        {
            calls++;
            Assert.Equal(CaptureMode.AllScreens, mode);
            return new Bitmap(100, 100);
        }, selector =>
        {
            Assert.Equal(Cursors.Cross, selector.Cursor);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var bar = (ToolStrip)typeof(RegionSelectorForm).GetField("_screenSelectionBar", flags)!.GetValue(selector)!;
            Assert.False(bar.Visible);
            selector.CopyRecognizedText = _ => { };
            selector.ReadText = (_, _) => Task.FromResult(recognized
                ? new TextReadResult(TextReadStatus.Success, "Text")
                : new TextReadResult(TextReadStatus.Empty));
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
                typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
            });
            return selector.ShowDialog();
        });
        workflow.TextRecognitionCompleted += (_, status, _, _) => notifications.Add(status);

        using var result = await workflow.ExecuteAsync(new AppSettings
        {
            CaptureMode = CaptureMode.ScreenWithCursor,
            OpenEditorAfterCapture = true,
        }, documentSessionActive: true, recognizeText: true);

        Assert.Null(result);
        Assert.Equal(1, calls);
        Assert.Equal(recognized ? TextReadStatus.Success : TextReadStatus.Empty, Assert.Single(notifications));
    }

    [Fact]
    public async Task CancellingDirectTextSelectionDoesNotTriggerCaptureOrFeedback()
    {
        var workflow = new CaptureWorkflow(_ => new Bitmap(100, 100), selector =>
        {
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                var message = Message.Create(selector.Handle, 0x100, (IntPtr)Keys.Escape, IntPtr.Zero);
                var args = new object[] { message, Keys.Escape };
                typeof(RegionSelectorForm).GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(selector, args);
            });
            return selector.ShowDialog();
        });
        var notified = false;
        workflow.TextRecognitionCompleted += (_, _, _, _) => notified = true;

        using var result = await workflow.ExecuteAsync(new AppSettings(), recognizeText: true);

        Assert.Null(result);
        Assert.False(notified);
    }

    [Fact]
    public async Task UnavailableTextRecognitionExitsDirectSelectionAndReportsStatus()
    {
        var workflow = new CaptureWorkflow(_ => new Bitmap(100, 100), selector =>
        {
            selector.ReadText = (_, _) => Task.FromResult(new TextReadResult(TextReadStatus.Unavailable));
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
                typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
            });
            return selector.ShowDialog();
        });
        var notifications = new List<TextReadStatus>();
        workflow.TextRecognitionCompleted += (_, status, _, _) => notifications.Add(status);

        using var result = await workflow.ExecuteAsync(new AppSettings(), recognizeText: true);

        Assert.Null(result);
        Assert.Equal(TextReadStatus.Unavailable, Assert.Single(notifications));
    }

    [Fact]
    public async Task CancelDuringRecognitionWaitsForReaderAndNeverCopiesText()
    {
        var completion = new TaskCompletionSource<TextReadResult>();
        CancellationToken token = default;
        var copies = 0;
        var workflow = new CaptureWorkflow(_ => new Bitmap(100, 100), selector =>
        {
            selector.ReadText = (_, cancellation) =>
            {
                token = cancellation;
                return completion.Task;
            };
            selector.CopyRecognizedText = _ => copies++;
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
                typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
                Assert.True(selector.Visible);
                var message = Message.Create(selector.Handle, 0x100, (IntPtr)Keys.Escape, IntPtr.Zero);
                typeof(RegionSelectorForm).GetMethod("ProcessCmdKey", flags)!.Invoke(selector, [message, Keys.Escape]);
                Assert.True(token.IsCancellationRequested);
                Assert.True(selector.Visible);
                selector.Close();
                Assert.True(selector.Visible);
                completion.SetResult(new TextReadResult(TextReadStatus.Success, "Text"));
            });
            return selector.ShowDialog();
        });
        var notifications = new List<TextReadStatus>();
        workflow.TextRecognitionCompleted += (_, status, _, _) => notifications.Add(status);

        using var result = await workflow.ExecuteAsync(new AppSettings(), recognizeText: true);

        Assert.Null(result);
        Assert.Equal(0, copies);
        Assert.Equal(TextReadStatus.Cancelled, Assert.Single(notifications));
    }

    [Fact]
    public async Task ClipboardFailurePreservesRecognizedTextForRetry()
    {
        var workflow = new CaptureWorkflow(_ => new Bitmap(100, 100), selector =>
        {
            selector.ReadText = (_, _) => Task.FromResult(new TextReadResult(TextReadStatus.Success, "Recognized"));
            selector.CopyRecognizedText = _ => throw new ExternalException();
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
                typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
            });
            return selector.ShowDialog();
        });
        var notifications = new List<(TextReadStatus Status, string? Text, bool CopyFailed)>();
        workflow.TextRecognitionCompleted += (_, status, text, failed) => notifications.Add((status, text, failed));

        using var result = await workflow.ExecuteAsync(new AppSettings
        {
            OpenTextResultAfterRecognition = false,
        }, recognizeText: true);

        Assert.Null(result);
        Assert.Equal((TextReadStatus.Success, "Recognized", true), Assert.Single(notifications));
        var notification = Assert.Single(notifications);
        Assert.True(TextRecognitionFeedbackForm.ShouldShow(notification.Status, notification.CopyFailed, notification.Text is not null));
    }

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
        var notifications = 0;
        workflow.TextRecognitionCompleted += (_, _, _, _) => notifications++;
        using var result = await workflow.ExecuteAsync(new AppSettings { CaptureMode = CaptureMode.SelectWindow });
        Assert.Null(result);
        Assert.Equal(0, notifications);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TextRecognitionNotifiesAfterCaptureClosesWithoutCapturingImage(bool recognized)
    {
        RegionSelectorForm? shownSelector = null;
        var workflow = new CaptureWorkflow(_ => new Bitmap(100, 100), selector =>
        {
            shownSelector = selector;
            selector.CopyRecognizedText = _ => { };
            selector.ReadText = (_, _) => Task.FromResult(recognized
                ? new TextReadResult(TextReadStatus.Success, "Text")
                : new TextReadResult(TextReadStatus.Empty));
            selector.Shown += (_, _) => selector.BeginInvoke(() =>
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var bar = (ToolStrip)typeof(RegionSelectorForm).GetField("_screenSelectionBar", flags)!.GetValue(selector)!;
                bar.Items.OfType<ToolStripButton>()
                    .Single(item => item.AccessibleName == AppLocalization.Translate("Ocr.Title")).PerformClick();
                typeof(RegionSelectorForm).GetMethod("OnMouseDown", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0)]);
                typeof(RegionSelectorForm).GetMethod("OnMouseUp", flags)!
                    .Invoke(selector, [new MouseEventArgs(MouseButtons.Left, 1, 40, 35, 0)]);
            });
            return selector.ShowDialog();
        });
        var notifications = new List<(Rectangle Area, TextReadStatus Status)>();
        var selectorVisibleAtNotification = true;
        workflow.TextRecognitionCompleted += (area, status, _, _) =>
        {
            selectorVisibleAtNotification = shownSelector!.Visible;
            notifications.Add((area, status));
        };

        using var result = await workflow.ExecuteAsync(new AppSettings
        {
            CaptureMode = CaptureMode.SelectArea,
            OpenEditorAfterCapture = true,
        });

        Assert.Null(result);
        Assert.False(selectorVisibleAtNotification);
        var barScreen = (Rectangle)typeof(RegionSelectorForm)
            .GetField("_screenUnderCursorAtStart", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(shownSelector)!;
        Assert.Equal((barScreen, recognized ? TextReadStatus.Success : TextReadStatus.Empty),
            Assert.Single(notifications));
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

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    private static (bool OpenEditor, bool CopyToClipboard, bool SaveToDisk) ResolveActions(
        AppSettings settings,
        RegionSelectionAction? selectionAction)
    {
        var method = typeof(CaptureWorkflow).GetMethod("ResolveActions", BindingFlags.Static | BindingFlags.NonPublic)!;
        return ((bool OpenEditor, bool CopyToClipboard, bool SaveToDisk))method.Invoke(null, [settings, selectionAction])!;
    }
}