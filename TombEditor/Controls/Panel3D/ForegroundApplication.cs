#nullable enable

using System;
using System.Runtime.InteropServices;

namespace TombEditor.Controls.Panel3D;

/// <summary>Tells which application the user works with.</summary>
internal static class ForegroundApplication
{
    /// <summary>Tells whether a window of this process is in front, a dialog or a floating panel included.</summary>
    public static bool IsThisOne()
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out uint process);
        return process == Environment.ProcessId;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
}
