namespace Aprint.Features.Capture;

/// <summary>Área da tela a ser capturada.</summary>
public enum CaptureMode
{
    AllScreens,
    ScreenWithCursor,
    SelectArea,
    SelectWindow,
}

public enum OutsideCaptureClickAction
{
    SelectNewArea,
    ExitCaptureMode,
    None,
}
