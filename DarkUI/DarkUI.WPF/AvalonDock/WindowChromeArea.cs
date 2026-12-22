namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// The parts of a window without a frame of the system. The values are the answers of the window system to a hit test (<c>HTCLIENT</c> and the others).
/// </summary>
public enum WindowChromeArea
{
    Client = 1,
    Caption = 2,
    Left = 10,
    Right = 11,
    Top = 12,
    TopLeft = 13,
    TopRight = 14,
    Bottom = 15,
    BottomLeft = 16,
    BottomRight = 17
}
