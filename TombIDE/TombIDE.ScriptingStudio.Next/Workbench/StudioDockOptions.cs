using System;
using System.Windows;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// What a test or a host changes about the docking surface.
/// </summary>
/// <param name="EnableKeyboardInterop">
/// Gives a floating window the keyboard of the WinForms host, or <see langword="null"/> for <c>ElementHost.EnableModelessKeyboardInterop</c>.
/// </param>
public sealed record StudioDockOptions(Action<Window>? EnableKeyboardInterop = null);
