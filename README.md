# Aprint

Aprint is a Windows application for capturing, annotating, redacting, and sharing screenshots. It stays in the system tray and is designed for people who repeat this workflow for documentation, support, training, and software development: capture, highlight what matters, review, then copy or save without opening a separate editor for every image.

## Features

- Capture all monitors, the monitor under the cursor, a selected rectangular region, or a selected window.
- Annotate while selecting a region or afterward in a dedicated editing window.
- Freehand drawing, lines, arrows, rectangles, circles, translucent highlighting, formatted text, and numbered markers.
- Solid or pixelated masks, applied manually or to text regions suggested by Windows OCR.
- Cropping, undo/redo, and tool preferences remembered between captures.
- Create capture sessions from a Word `.docx` template, append screenshots to a working copy, and save the finished document to a configured folder or chosen path.
- Configurable workflows to copy, save, open in the editor, or copy and save; global shortcuts, notifications, and startup with Windows.

## Getting Started

Download the installer from [GitHub Releases](https://github.com/adrianoramos/aprint/releases).

You can also install and update Aprint with:

```powershell
winget install --id adrianoramos.Aprint --exact --source winget
winget upgrade --id adrianoramos.Aprint --exact --source winget
```

WinGet installs the required .NET 10 Desktop Runtime dependency automatically. The installer requires administrator privileges.

On the first launch, Aprint shows a short guide to its features, including local text recognition, its system-tray location, and main shortcuts. Afterward, look for its icon in the system tray. The application does not need to keep a main window open.

To start a capture, press `Ctrl+Alt+P` (the default shortcut), double-click the tray icon, or choose **Capture** from its menu. You can also configure `Print Screen` as the shortcut. The tray menu lets you switch between the configured capture mode and region selection. By default, Aprint starts in region mode and copies the completed capture to the clipboard.

Under **Settings > Capture**, choose a mode:

- **All screens** captures the combined virtual area of all monitors.
- **Screen under cursor** captures the monitor where the pointer is located.
- **Select region** lets you drag a rectangle across the virtual screen area. With multiple monitors, the bar at the top also lets you capture all monitors, the monitor under the cursor, or a specific monitor.
- **Select window** opens the capture overlay with window selection enabled. Move the pointer over a visible application window to highlight it, then click to capture it. Taskbars, desktop surfaces, non-activating windows, and tool windows that do not identify themselves as application windows are excluded; regular owned dialogs remain selectable. Press `Esc` to cancel. The window icon on the region selection bar also toggles this mode; click it again to return to region selection.

Window capture requests the window's own rendering, so overlapping windows are not included. It captures the DWM visible frame (including its border, but excluding the external shadow and invisible resize margins), in physical pixels at the window's monitor DPI. A partly off-screen window retains its full frame; a window entirely outside the monitors, minimized, hidden, closed, or on another virtual desktop is unavailable. Some applications or protected content do not support window rendering and may return blank or incomplete images even when Windows reports success. A reported failure is shown in the overlay, where you can select another window or retry; Aprint does not fall back to a screen capture that might include other windows. Window captures use the same configured copy, save, editor, and document-session actions as screen captures.

When selecting a region, drag to define the rectangle. You can choose what happens when you click outside the selection: start a new selection, exit capture mode, or ignore the click. Press `Esc` to cancel.

Set **Capture delay** under **Settings > Capture** to 0–60 seconds (0 captures immediately), or use **Capture delay** in the tray menu to choose no delay or a preset of 3, 5, 10, 15, 30, or 60 seconds. Both change the same saved setting; a custom value remains visible in the menu. A change during a countdown applies to subsequent captures. During the countdown, use **Cancel**, close the countdown window, or press the capture shortcut again to cancel; other capture requests are ignored. No image is captured on cancellation. The countdown closes before the screen is captured, and the selected mode and post-capture actions apply as usual.

## Annotate While Capturing

Once a region is selected, use the floating toolbar to mark it before completing the capture. Select a tool and drag over the region; open its dropdown to adjust the options. This workflow includes freehand drawing, lines, arrows, rectangles, circles, counters, text, highlighting, and masks. Rectangles and circles can be filled. Color, stroke width, size, and text settings are shared with the editor.

Choose an action from the floating toolbar or use:

| Shortcut | Action |
| --- | --- |
| `Enter` | Complete the capture using the configured actions |
| `Ctrl+Enter` | Send the image to the editor |
| `Ctrl+C` | Copy the image to the clipboard |
| `Ctrl+S` | Save the image |
| `Esc` | Cancel the selection |

## Edit the Capture

Choose **Send to editor** on the floating toolbar or enable **Open editor after capture** in Settings. In the editor window, select a tool from the toolbar and drag over the image. The new capture button starts another capture without requiring you to return to the tray menu.

- **Drawing and shapes:** freehand drawing, lines, and arrows; rectangles and circles with or without fill. Adjust the stroke color and width.
- **Highlighting:** mark areas with a translucent stroke; adjust its color and width.
- **Text:** add text and choose its font, size, color, and styles such as bold, italic, underline, and strikethrough.
- **Counter:** add numbered markers to indicate steps; adjust the marker size and the number and circle colors.
- **Masks:** cover an area with a solid color or pixelate it. Choose the mask color and pixel size. Press `F8` to switch mask modes.
- **Crop:** activate the tool, drag the handles to adjust the framing, and press `Enter` to apply; `Esc` cancels the crop.
- **Review:** use undo/redo to move through recent changes.
- **Recognize text:** open a copyable text result from the current image without changing it.

Tool appearance settings are saved and reused for future captures. To copy or save, use the toolbar buttons or press `Ctrl+C` and `Ctrl+S`. Automatic saving uses the configured folder; **Save without confirmation** controls whether the editor opens a save dialog. The dialog supports PNG, JPEG, and BMP. PNG and JPEG files include metadata identifying Aprint.

### Editor Shortcuts

| Shortcut | Action |
| --- | --- |
| `F2` | Freehand drawing |
| `F3` / `F4` | Line / arrow |
| `F5` / `F6` | Rectangle / circle |
| `F7` / `F8` | Highlight / mask |
| `F9` / `F10` | Counter / text |
| `,` / `F11` | Activate crop |
| `Ctrl+F8` | Start automatic masking |
| `Ctrl+Z` / `Ctrl+Y` | Undo / redo |
| `Ctrl+C` / `Ctrl+S` | Copy / save |
| `Ctrl+N` | Start a new capture |

## Document Sessions

Choose a `.docx` template and output folder under **Settings > Session**, then configure the start/end shortcuts under **Settings > Shortcut**. Start a session from the tray menu or its configured global shortcut. If the configured template is missing or invalid, Aprint asks whether to use a blank Word document. With **Save document without asking** enabled, Aprint saves a uniquely named document in the configured folder; otherwise, it prompts with that folder and a suggested name. The template is not modified. While the session is active, the selection toolbar's primary button and `Enter` send the capture to the document. `Ctrl+C`, `Ctrl+S`, and `Ctrl+Enter` keep their existing meanings. The editor has a separate **Send to document** button for the edited image; pending masks are applied before it is added.

End the session from the tray menu or its configured shortcut to publish the document. Captures are appended at the end of the template, with page breaks between images. Ending an empty session creates no output. The tray icon changes while a session is active. Session settings can close the editor after a successful send and close all open editors after the document is saved.

The document writer is isolated in `Aprint.DocumentSession` and uses the Open XML SDK; Word does not need to be installed. The host depends on a format-neutral `IDocumentSessionWriter` contract that accepts image bytes and session operations, so a future PDF writer can implement the same contract without exposing Word-specific types to the capture workflow.

## Automatic Masking

In the editor, choose **Automatic mask** from the mask tool menu or press `Ctrl+F8`. During region capture, the same option is available in the floating toolbar's mask menu.

Aprint uses Windows OCR locally to suggest rectangles around lines of text. Wait for detection, click each region to include or exclude its mask, and drag to add areas manually. Hold `Space` to temporarily reveal the original image, then release it to hide the image again. Press `Enter` or choose **Apply masks** to confirm; `Esc` cancels.

This feature applies visual masks; it does not validate detected text, and detection may not find every sensitive item. Review the suggestions and add manual masks before sharing. Recognition runs locally and depends on the OCR languages installed in Windows. If the required engine or language is unavailable, use manual masks.

### Recognize and Copy Text

Choose **Recognize text** in the editor to scan the current image, use the last button on the monitor selection bar, or press the global shortcut `Ctrl+Alt+T` to select a region directly. The shortcut can be changed under **Settings > Shortcut**; Windows may reject it if another application already uses it. The configured capture delay also applies to the shortcut. After selecting a region, its border flashes while recognition runs; press `Esc` to cancel. Recognized text is automatically copied to the clipboard and the capture closes. Unless the text result window opens, a brief confirmation appears at the monitor selection bar's position without taking focus. If no text is recognized, the capture closes and a separate message is shown; the clipboard is unchanged. The editor's result window preserves recognized lines and lets you select or copy text. If copying fails, the result remains available so you can retry. Recognition does not change the image or masks.

While a screen capture is waiting for an area to be selected, the text recognition shortcut switches that same capture to text selection. Likewise, the capture shortcut switches an idle text selection to capture-area selection. Press `Esc` to cancel the operation. An existing selection or an in-progress drag is left unchanged.

Windows OCR runs entirely locally. Install OCR support for the required language in Windows language settings. Under **Settings > Text recognition**, choose an installed OCR language matching the text, independently of Aprint's interface language. The default **Automatic** uses Windows preferred languages, which must include an OCR-capable language. Recognition uses one language at a time; it does not automatically detect or combine languages. If the selected language is removed or no engine is available, Aprint reports this separately from an image with no recognized text. Recognition is not guaranteed to be accurate, especially for small, distorted, or mixed-language text; review the result. Images larger than the Windows OCR dimension limit are scaled down, which can reduce accuracy. Cancellation may wait for an in-progress Windows OCR operation to finish.

Enable **Open the editor after recognizing text** under **Settings > Text recognition** to show the editable text result after a successful region recognition. Automatic copying still occurs; empty results do not open the editor. Editing marks the text as changed until it is copied again. Press `Enter` to insert a line break. `Ctrl+C` copies selected text, or the entire result when nothing is selected. By default, the text editor closes after a successful manual copy; disable **Close the editor after copying text** to keep it open. This also applies to the text result opened from the image editor; copying the screenshot itself is unaffected.

## Settings

Open **Settings** from the tray menu. Options include:

- **Shortcut:** choose a global modifier-and-key combination or use `Print Screen`.
- **Capture:** default mode, action on completion (clipboard, disk, or both), destination folder, and what happens when you click outside the selected region.
- **Session:** Word document template, output folder, save prompt, and editor closing behavior. **Shortcut** also configures the session start/end shortcuts.
- **Editor:** automatic opening, initial window state, default or last-used tool, tool labels, saving without a dialog, closing after copying/saving, and closing after inactivity (30 seconds, 1, 3, or 5 minutes).
- **General:** notifications and click behavior (do nothing, open the folder, open the file, or open the capture in the editor), capture sound, language, and startup with Windows.

The language can follow Windows or be set to Brazilian Portuguese, U.S. English, Spanish, or Japanese. Changes in the Settings window are applied when you save.

## What Makes Aprint Useful

Aprint brings capture, annotation, and image delivery together in one continuous workflow. A selected region can be annotated before completing the capture or sent to the editor for review, cropping, and adjustments; the image can then be copied, saved, or routed according to your preferences.

The workflow is customizable for recurring tasks: choose a global shortcut, default mode and destination, starting tools, and visual preferences that are reused between captures. Numbered markers help document steps, while solid and pixelated masks and local OCR suggestions help redact information before sharing.

As a tray application, Aprint stays available without keeping a main window open. Captures, edits, and text recognition are processed locally; images and recognized text are not sent to external services.

## Privacy and Processing

Capturing, editing, document generation, and text detection happen locally on your computer; Aprint does not send images or recognized text to external services. Session documents are written to the path selected by the user. An interrupted application can leave its temporary working `.docx` beside that destination; remove it if the session will not be resumed. Depending on your selected actions, an image can also be copied to the clipboard or saved to disk. Automatic masking is an aid, not a substitute for manual review, and temporarily revealing the image with `Space` displays its original content on screen.

## Requirements

- Windows 10 version 1809 or later.
- .NET 10 SDK for development.
- .NET 10 Desktop Runtime to run a framework-dependent publish.
- Inno Setup 6 to build the installer.
- Windows SDK with MakeAppx.exe to build the MSIX package.

## Project Structure

```text
src/Aprint/          WinForms application and product features
src/Aprint.DocumentSession/  DOCX session writer module
tests/Aprint.Tests/  Automated tests
installer/scripts/   Installer, MSIX, and release automation
installer/msix/      Microsoft Store package manifest
artifacts/           Local publish and build outputs
```

## Development

The executable manifest declares PerMonitorV2 DPI awareness, matching the WinForms application configuration. Keep both settings aligned when changing DPI behavior.

Restore dependencies and build the solution:

```powershell
dotnet restore Aprint.sln
dotnet build Aprint.sln
```

Run the tests:

```powershell
dotnet test Aprint.sln
```

Run the application:

```powershell
dotnet run --project src/Aprint/Aprint.csproj
```

## Publishing and Installer

Publish the application to `artifacts/publish`:

```powershell
$Version = '1.0.0'
dotnet publish src/Aprint/Aprint.csproj --configuration Release --output artifacts/publish "-p:Version=$Version"
```

Build the publish output and installer in one step:

```powershell
.\installer\scripts\build-installer.ps1 -Version 1.0.0
```

The script uses the version provided in the command for both the application and installer. The GitHub workflow also calculates the version and applies it to the build, publish output, and installer. There is no default version stored in a shared MSBuild file.

The installer is framework-dependent and requires the .NET 10 Desktop Runtime on the target computer. Microsoft's .NET 10 support on Windows 10 is limited to LTSC and Enterprise editions. The outputs in `artifacts/`, `bin/`, and `obj/` are generated locally and should not be committed.

### Microsoft Store MSIX

Build an x64 MSIX with the Partner Center identity:

```powershell
.\installer\scripts\build-msix.ps1 -Version 1.2.2
```

The script publishes a self-contained application and writes `artifacts/msix/Aprint-1.2.2-x64.msix`. It includes the .NET Desktop runtime and does not replace the Inno Setup installer. Use a stable `major.minor.patch` version with a nonzero major and components at most 65535; the MSIX version is `major.minor.patch.0`. Prerelease versions are not mapped to MSIX versions.

The package is unsigned and intended for submission to Partner Center, not direct installation. The Store signs packages it publishes. For local testing or distribution outside the Store, sign it with a certificate whose subject matches the manifest publisher and establish trust on the test device. Run the Windows App Certification Kit and verify the submitted package in Partner Center before publishing.

The GitHub workflow builds and tests the MSIX as a separate `Aprint-MSIX-Store-<version>` artifact for stable versions; prerelease tags skip MSIX generation. The existing GitHub release and WinGet installer remain unchanged. Choose a Store version deliberately for submission: workflow run-number versions are for CI and may not be suitable for a Store update.

User settings are loaded and saved by `SettingsStore`. The application is Windows-only and uses Windows APIs for the system tray, global shortcuts, clipboard, screen capture, and OCR.
