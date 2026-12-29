using System.Runtime.InteropServices;

namespace TombLib.WPF.Input;

/// <summary>
/// Reads the mouse buttons from the system. WPF's own <c>Mouse.LeftButton</c> can miss a button that the user holds in a native child window, such as the 3D view.
/// </summary>
public static class HeldMouseButtons
{
    private const int LeftButton = 0x01;
    private const int RightButton = 0x02;
    private const int MiddleButton = 0x04;

    /// <summary>Gets a value indicating whether the user holds a mouse button, which means a drag as soon as the mouse moves.</summary>
    public static bool IsAnyDown => IsDown(LeftButton) || IsDown(RightButton) || IsDown(MiddleButton);

    private static bool IsDown(int button)
        => GetKeyState(button) < 0;

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);
}
