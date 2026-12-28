#nullable enable

using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells what the user is in the middle of. The members are asked on the UI thread.
/// </summary>
internal interface IUserActivity
{
    /// <summary>Gets whether a window is open that has to be closed before the main window can be used again. A running build has one too.</summary>
    bool IsWindowOpen { get; }

    /// <summary>Gets whether the user holds a mouse button to drag something, such as an object or a stroke of a brush.</summary>
    bool IsDragging { get; }

    /// <summary>Gets whether the user drags something with the left mouse button. The other buttons only move the camera or the map.</summary>
    bool IsDraggingWithLeftButton { get; }
}

/// <summary>
/// Asks WPF and Windows what the user is in the middle of.
/// </summary>
internal sealed class UserActivity : IUserActivity
{
    private const int LeftButton = 0x01;
    private const int RightButton = 0x02;
    private const int MiddleButton = 0x04;

    /// <inheritdoc />
    public bool IsWindowOpen => ComponentDispatcher.IsThreadModal;

    /// <inheritdoc />
    /// <remarks>The WPF controls and the native 3D view take the mouse for a drag. An open menu takes it too, but without a button.</remarks>
    public bool IsDragging => GetCapture() != 0 && (IsDown(LeftButton) || IsDown(RightButton) || IsDown(MiddleButton));

    /// <inheritdoc />
    public bool IsDraggingWithLeftButton => GetCapture() != 0 && IsDown(LeftButton);

    private static bool IsDown(int button)
        => GetKeyState(button) < 0;

    [DllImport("user32.dll")]
    private static extern nint GetCapture();

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int key);
}
