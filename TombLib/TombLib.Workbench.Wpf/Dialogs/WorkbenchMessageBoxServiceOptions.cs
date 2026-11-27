using System;
using System.Windows;
using System.Windows.Threading;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;

namespace TombLib.Workbench.Wpf.Dialogs;

/// <summary>
/// The settings of a <see cref="WorkbenchMessageBoxService"/>.
/// </summary>
public sealed record WorkbenchMessageBoxServiceOptions
{
    /// <summary>
    /// Gets the dispatcher of the UI thread that shows the boxes, or <see langword="null"/> for the dispatcher of the application.
    /// A call from another thread is marshalled to it.
    /// </summary>
    public Dispatcher? Dispatcher { get; init; }

    /// <summary>
    /// Gets the callback that returns the WPF window a box belongs to, or <see langword="null"/> for the active window of the
    /// application and then its main window.
    /// </summary>
    public Func<Window?>? GetOwner { get; init; }

    /// <summary>
    /// Gets the callback that returns the native handle of the owner when the host is a WinForms window with WPF inside, or
    /// <see langword="null"/> for none. It applies only when <see cref="GetOwner"/> finds no WPF window.
    /// </summary>
    public Func<nint>? GetOwnerHandle { get; init; }

    /// <summary>
    /// Gets the texts of the preset buttons, so the studio can translate them (T3), or <see langword="null"/> for the English labels.
    /// </summary>
    public MessageBoxLabels? Labels { get; init; }

    /// <summary>
    /// Gets where the boxes show. The default is <see cref="ModalPresentationMode.Window"/>: a box that can be canceled by a
    /// token must be a window, so a token forces it whatever this says.
    /// </summary>
    public ModalPresentationMode Presentation { get; init; } = ModalPresentationMode.Window;
}
