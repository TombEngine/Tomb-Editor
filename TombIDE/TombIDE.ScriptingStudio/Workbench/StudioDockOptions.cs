using System;
using System.Windows;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// What a test or a host changes about the docking surface.
/// </summary>
/// <param name="EnableKeyboardInterop">
/// Gives a floating window the keyboard of a host that needs a bridge for it, or <see langword="null"/> for none (a WPF host window needs none).
/// </param>
public sealed record StudioDockOptions(Action<Window>? EnableKeyboardInterop = null);
