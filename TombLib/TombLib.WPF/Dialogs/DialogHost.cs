using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.Modal;
using Nickelony.Toolkit.Modal.Wpf;
using Nickelony.Toolkit.Windowing;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using TombLib.Services;
using TombLib.WPF.Services;

namespace TombLib.WPF.Dialogs;

/// <summary>Shows the editor dialogs of a <see cref="DialogCatalog"/> in the windows of the dialog service.</summary>
/// <remarks>
/// <para>
/// A view model opens a dialog through <see cref="IDialogService"/> and awaits it. The code that cannot await yet, such as a command of the
/// WinForms editor that opens a dialog and reads its result in the next line, calls <see cref="Show"/>, which blocks the caller on the dialog
/// as <c>Window.ShowDialog</c> did.
/// </para>
/// <para>
/// An owner given as an <see cref="IWindowOwner"/> whose handle is a shown WPF window owns the dialog as that WPF window, as
/// <c>WindowExtensions.SetOwner</c> did, so the dialog centers on it; any other handle owns it natively.
/// </para>
/// </remarks>
public sealed class DialogHost
{
    private static readonly ConditionalWeakTable<object, DialogPlacement> s_placements = new();

    private readonly Dictionary<Type, IDialogViewModel<bool>> _tools = [];
    private readonly DialogCatalog _catalog;
    private readonly DialogService _service;

    /// <summary>Creates a host over a catalog.</summary>
    /// <param name="catalog">The views and the options of the dialogs.</param>
    /// <param name="service">
    /// The service that shows the dialogs, which finds its views in the locator of <paramref name="catalog"/> and its owners with
    /// <see cref="OwnerResolver"/>.
    /// </param>
    public DialogHost(DialogCatalog catalog, DialogService service)
    {
        _catalog = catalog;
        _service = service;
    }

    /// <summary>Gets the options of the service: every dialog is a window of the editor and has no taskbar button.</summary>
    /// <remarks>A dialog that nothing owns, as in batch mode, gets a taskbar button from its <see cref="DialogView"/>.</remarks>
    public static DialogServiceOptions ServiceOptions { get; } = DialogServiceOptions.Default with
    {
        Dialog = DialogOptions.Default with { Presentation = ModalPresentationMode.Window },
        Modal = ModalOptions.Default with { Presentation = ModalPresentationMode.Window }
    };

    /// <summary>Gets the resolver that the service of the host finds the owner of a dialog with.</summary>
    /// <remarks>It finds the window that shows an owner view model, and the WPF window that the host names for a call of its own.</remarks>
    public static IDialogOwnerResolver<Window> OwnerResolver { get; } = new HostOwnerResolver();

    /// <summary>Gets the host that the application registered.</summary>
    public static DialogHost Current
        => ServiceLocator.ResolveService<DialogHost>();

    /// <summary>Shows a dialog over a native window and blocks the caller until the dialog ends.</summary>
    /// <param name="viewModel">The view model of the dialog.</param>
    /// <param name="owner">A WPF <see cref="Window"/> or an <see cref="IWindowOwner"/> that owns the dialog, or <see langword="null"/> for the owner of the application.</param>
    /// <param name="placement">Where the size and the position of the window are kept between sessions, or <see langword="null"/> to keep none.</param>
    /// <returns><see langword="true"/> when the dialog was accepted.</returns>
    public static bool Show(IDialogViewModel<bool> viewModel, object? owner = null, DialogPlacement? placement = null)
        => Current.ShowModal(viewModel, owner, placement);

    /// <summary>Shows a dialog over a native window and blocks the caller until the dialog ends.</summary>
    /// <param name="viewModel">The view model of the dialog.</param>
    /// <param name="owner">A WPF <see cref="Window"/> or an <see cref="IWindowOwner"/> that owns the dialog, or <see langword="null"/> for the owner of the application.</param>
    /// <param name="placement">Where the size and the position of the window are kept between sessions, or <see langword="null"/> to keep none.</param>
    /// <returns><see langword="true"/> when the dialog was accepted.</returns>
    public bool ShowModal(IDialogViewModel<bool> viewModel, object? owner = null, DialogPlacement? placement = null)
    {
        (INotifyPropertyChanged? ownerWindow, DialogOptions options) = Prepare(viewModel, owner, placement);

        return _service.ShowDialog(ownerWindow, viewModel, options);
    }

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
    /// <param name="closed">Runs once the window has closed, or when it fails to show.</param>
    /// <remarks>A window that fails to show throws to the caller, as <c>Window.Show</c> did.</remarks>
    public void ShowTool(IDialogViewModel<bool> viewModel, object? owner = null, Action? closed = null)
    {
        Type type = viewModel.GetType();
        (INotifyPropertyChanged? ownerWindow, DialogOptions options) = Prepare(viewModel, owner, placement: null);
        Task<bool> shown;

        _tools[type] = viewModel;

        try
        {
            shown = _service.ShowAsync(ownerWindow, viewModel, options);
        }
        catch
        {
            Forget(type, viewModel);
            closed?.Invoke();
            throw;
        }

        TrackTool(type, viewModel, shown, closed);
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

    /// <summary>Gets where the window of a dialog that the host shows keeps its size and position, if anywhere.</summary>
    /// <param name="viewModel">The view model of the dialog.</param>
    internal static DialogPlacement? GetPlacement(object? viewModel)
        => viewModel is not null && s_placements.TryGetValue(viewModel, out DialogPlacement? placement) ? placement : null;

    // The tool window ends long after the command that opened it, so the end is awaited apart from the call, and a failure of the window once it
    // is open reaches the unhandled exception handler of the application.
    private async void TrackTool(Type type, IDialogViewModel<bool> viewModel, Task<bool> shown, Action? closed)
    {
        try
        {
            _ = await shown;
        }
        finally
        {
            Forget(type, viewModel);
            closed?.Invoke();
        }
    }

    private void Forget(Type type, IDialogViewModel<bool> viewModel)
    {
        if (_tools.GetValueOrDefault(type) == viewModel)
            _ = _tools.Remove(type);
    }

    private (INotifyPropertyChanged? Owner, DialogOptions Options) Prepare(IDialogViewModel<bool> viewModel, object? owner, DialogPlacement? placement)
    {
        if (placement is not null)
            s_placements.AddOrUpdate(viewModel, placement);
        else
            _ = s_placements.Remove(viewModel);

        DialogOptions options = _catalog.OptionsFor(viewModel);
        Window? ownerWindow = FindOwnerWindow(owner);

        if (ownerWindow is not null)
            return (new OwnerWindow(ownerWindow), options);

        return (null, options with { NativeOwner = new NativeWindow(owner is IWindowOwner nativeOwner ? nativeOwner.Handle : DialogOwner.Handle, NativeWindowKind.Win32) });
    }

    private static Window? FindOwnerWindow(object? owner)
    {
        if (owner is Window window)
            return window;

        if (owner is not IWindowOwner { Handle: var handle } || handle == IntPtr.Zero)
            return null;

        // The WPF window of the handle owns the dialog as a WPF window, so the dialog centers on it.
        return WPFUtils.GetOwnerWindow(handle) is { IsVisible: true } candidate && new WindowInteropHelper(candidate).Handle == handle ? candidate : null;
    }

    // Carries a WPF window to the resolver as the owner of a call.
    private sealed class OwnerWindow(Window window) : INotifyPropertyChanged
    {
        public Window Window { get; } = window;

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add { }
            remove { }
        }
    }

    private sealed class HostOwnerResolver : IDialogOwnerResolver<Window>
    {
        private readonly DialogOwnerResolver _views = new();

        public Window? Resolve(INotifyPropertyChanged viewModel)
            => viewModel is OwnerWindow owner ? owner.Window : _views.Resolve(viewModel);
    }
}

/// <summary>Names where the window of a dialog keeps its size, position and maximized state between sessions.</summary>
/// <param name="Configuration">The configuration that holds the <c>Window_&lt;key&gt;_*</c> properties.</param>
/// <param name="Key">The key of the window in the configuration.</param>
public sealed record DialogPlacement(ConfigurationBase Configuration, string Key);
