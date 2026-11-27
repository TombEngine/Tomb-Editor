using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.Modal;
using Nickelony.Toolkit.Modal.Wpf;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;
using TombLib.Services;
using TombLib.WPF.Services;
using ToolkitDialogService = Nickelony.Toolkit.Dialogs.Wpf.DialogService;

namespace TombLib.WPF.Dialogs;

/// <summary>Shows the editor dialogs of a <see cref="DialogCatalog"/> in the windows of the dialog service.</summary>
/// <remarks>
/// A view model opens a dialog through <see cref="IDialogService"/> and awaits it. The code that cannot await yet, such as a command of the
/// WinForms editor that opens a dialog and reads its result in the next line, calls <see cref="Show"/>, which blocks the caller on the dialog
/// as <c>Window.ShowDialog</c> did.
/// </remarks>
public sealed class DialogHost
{
    private readonly Dictionary<Type, IDialogViewModel<bool>> _tools = [];
    private readonly DialogCatalog _catalog;
    private readonly ToolkitDialogService _service;

    /// <summary>Creates a host over a catalog.</summary>
    /// <param name="catalog">The views and the options of the dialogs.</param>
    /// <param name="service">The service that shows the dialogs, which finds its views in the locator of <paramref name="catalog"/>.</param>
    public DialogHost(DialogCatalog catalog, ToolkitDialogService service)
    {
        _catalog = catalog;
        _service = service;
    }

    /// <summary>Gets the options of the service: every dialog is a window of the editor and has no taskbar button.</summary>
    public static DialogServiceOptions ServiceOptions { get; } = DialogServiceOptions.Default with
    {
        Dialog = DialogOptions.Default with { Presentation = ModalPresentationMode.Window },
        Modal = ModalOptions.Default with { Presentation = ModalPresentationMode.Window }
    };

    /// <summary>Gets the host that the application registered.</summary>
    public static DialogHost Current
        => ServiceLocator.ResolveService<DialogHost>();

    /// <summary>Shows a dialog over a native window and blocks the caller until the dialog ends.</summary>
    /// <param name="viewModel">The view model of the dialog.</param>
    /// <param name="owner">A WPF <see cref="Window"/> or an <see cref="IWindowOwner"/> that owns the dialog, or <see langword="null"/> for the owner of the application.</param>
    /// <returns><see langword="true"/> when the dialog was accepted.</returns>
    public static bool Show(IDialogViewModel<bool> viewModel, object? owner = null)
        => Current.ShowModal(viewModel, owner);

    /// <summary>Shows a dialog over a native window and blocks the caller until the dialog ends.</summary>
    /// <param name="viewModel">The view model of the dialog.</param>
    /// <param name="owner">A WPF <see cref="Window"/> or an <see cref="IWindowOwner"/> that owns the dialog, or <see langword="null"/> for the owner of the application.</param>
    /// <returns><see langword="true"/> when the dialog was accepted.</returns>
    public bool ShowModal(IDialogViewModel<bool> viewModel, object? owner = null)
        => _service.ShowDialog(null, viewModel, _catalog.OptionsFor(viewModel) with { OwnerHandle = GetOwnerHandle(owner) });

    /// <summary>Gets the open tool window of a view model type, or <see langword="null"/> when none is open.</summary>
    /// <typeparam name="TViewModel">The view model of the window.</typeparam>
    public TViewModel? FindTool<TViewModel>()
        where TViewModel : class, IDialogViewModel<bool>
        => _tools.GetValueOrDefault(typeof(TViewModel)) as TViewModel;

    /// <summary>Brings the open tool window of a view model forward.</summary>
    /// <param name="viewModel">The view model of the window.</param>
    /// <returns><see langword="false"/> when the window is not open.</returns>
    public bool ActivateTool(IDialogViewModel<bool> viewModel)
        => _service.Activate(viewModel);

    /// <summary>Closes the open tool window of a view model.</summary>
    /// <param name="viewModel">The view model of the window.</param>
    /// <returns><see langword="false"/> when the window is not open.</returns>
    public bool CloseTool(IDialogViewModel<bool> viewModel)
        => _service.Close(viewModel);

    /// <summary>
    /// Shows a dialog in a window beside its owner, which stays usable, and returns at once. The editor keeps one such window for each view model
    /// type, which <see cref="FindTool{TViewModel}"/> finds until the window closes.
    /// </summary>
    /// <param name="viewModel">The view model of the dialog.</param>
    /// <param name="owner">A WPF <see cref="Window"/> or an <see cref="IWindowOwner"/> that owns the window, or <see langword="null"/> for the owner of the application.</param>
    /// <param name="closed">Runs once the window has closed.</param>
    // The call is an edge of a UI command that cannot wait, so a failure to show reaches the unhandled exception handler of the application.
    public async void ShowTool(IDialogViewModel<bool> viewModel, object? owner = null, Action? closed = null)
    {
        Type type = viewModel.GetType();

        _tools[type] = viewModel;

        try
        {
            _ = await _service.ShowAsync(null, viewModel, _catalog.OptionsFor(viewModel) with { OwnerHandle = GetOwnerHandle(owner) });
        }
        finally
        {
            if (_tools.GetValueOrDefault(type) == viewModel)
                _ = _tools.Remove(type);

            closed?.Invoke();
        }
    }

    /// <summary>Shows a tool window, or brings the one that is open forward.</summary>
    /// <typeparam name="TViewModel">The view model of the window.</typeparam>
    /// <param name="create">Creates the view model when no window is open.</param>
    /// <param name="owner">A WPF <see cref="Window"/> or an <see cref="IWindowOwner"/> that owns the window, or <see langword="null"/> for the owner of the application.</param>
    /// <param name="closed">Runs once the window has closed.</param>
    public void ShowOrActivateTool<TViewModel>(Func<TViewModel> create, object? owner = null, Action? closed = null)
        where TViewModel : class, IDialogViewModel<bool>
    {
        if (FindTool<TViewModel>() is { } open && ActivateTool(open))
            return;

        ShowTool(create(), owner, closed);
    }

    private static nint GetOwnerHandle(object? owner)
        => owner switch
        {
            Window window => new WindowInteropHelper(window).EnsureHandle(),
            IWindowOwner nativeOwner => nativeOwner.Handle,
            _ => DialogOwner.Handle
        };
}
