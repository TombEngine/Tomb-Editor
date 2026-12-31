using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.Modal;
using Nickelony.Toolkit.Modal.Wpf;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Services;
using TombLib.WPF.Services;

namespace TombLib.WPF.Dialogs;

/// <summary>Shows the editor dialogs of a <see cref="DialogCatalog"/> in the windows of the dialog service.</summary>
/// <remarks>
/// <para>
/// A view model opens a dialog through <see cref="IDialogService"/> and awaits it. The code that cannot await, such as a synchronous
/// command that opens a dialog and reads its result in the next line, calls <see cref="Show"/>, which blocks the caller on the dialog
/// as <c>Window.ShowDialog</c> does.
/// </para>
/// <para>
/// An owner given as an <see cref="IWindowOwner"/> whose handle is a shown WPF window owns the dialog as that WPF window, as
/// <c>WindowExtensions.SetOwner</c> does, so the dialog centers on it; any other handle owns it natively. A dialog that names no owner is owned by the registered
/// owner (<see cref="DialogOwner"/>) in the same way.
/// </para>
/// </remarks>
public sealed class DialogHost
{
    private static readonly ConditionalWeakTable<object, DialogPlacement> s_placements = new();

    // The service tells owners by reference, so one carrier stands for a window in every call.
    private static readonly ConditionalWeakTable<Window, DialogWindowOwner> s_windowOwners = new();

    private readonly Dictionary<Type, IDialogViewModel<bool>> _tools = [];
    private readonly DialogCatalog _catalog;
    private readonly DialogService _service;
    private int _openModalCount;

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
    /// <remarks>It finds the window that shows an owner view model, and answers the window of a <see cref="DialogWindowOwner"/>, which the host passes for a call of its own.</remarks>
    public static IDialogOwnerResolver<Window> OwnerResolver { get; } = new DialogOwnerResolver();

    /// <summary>Gets whether a dialog of <see cref="ShowModal"/> is open.</summary>
    public bool IsModalOpen => _openModalCount > 0;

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

        _openModalCount++;

        try
        {
            return _service.ShowDialog(ownerWindow, viewModel, options);
        }
        finally
        {
            _openModalCount--;
        }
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
    /// <param name="placement">Where the size and the position of the window are kept between sessions, or <see langword="null"/> to keep none.</param>
    /// <remarks>A window that fails to show throws to the caller, as <c>Window.Show</c> did.</remarks>
    public void ShowTool(IDialogViewModel<bool> viewModel, object? owner = null, Action? closed = null, DialogPlacement? placement = null)
    {
        Type type = viewModel.GetType();
        (INotifyPropertyChanged? ownerWindow, DialogOptions options) = Prepare(viewModel, owner, placement);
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
    /// <param name="placement">Where the size and the position of the window are kept between sessions, or <see langword="null"/> to keep none.</param>
    public void ShowOrActivateTool<TViewModel>(Func<TViewModel> create, object? owner = null, Action? closed = null, DialogPlacement? placement = null)
        where TViewModel : class, IDialogViewModel<bool>
    {
        if (FindTool<TViewModel>() is { } open && ActivateTool(open))
            return;

        ShowTool(create(), owner, closed, placement);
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

    internal (INotifyPropertyChanged? Owner, DialogOptions Options) Prepare(IDialogViewModel<bool> viewModel, object? owner, DialogPlacement? placement)
    {
        if (placement is not null)
            s_placements.AddOrUpdate(viewModel, placement);
        else
            _ = s_placements.Remove(viewModel);

        DialogOptions options = _catalog.OptionsFor(viewModel);
        Window? ownerWindow = FindOwnerWindow(owner);

        if (ownerWindow is not null)
            return (s_windowOwners.GetValue(ownerWindow, static window => new DialogWindowOwner(window)), options);

        // A zero handle (no owner is registered) leaves the owner to the service, which finds a window of the application.
        return (null, options with { NativeOwner = DialogOwner.NativeOwnerOf(owner is IWindowOwner nativeOwner ? nativeOwner.Handle : DialogOwner.Handle) });
    }

    // The WPF window of a handle owns the dialog as a WPF window, so the dialog centers on it and closes with it; the registered owner is the one for a dialog that names none.
    private static Window? FindOwnerWindow(object? owner)
        => owner switch
        {
            Window window => window,
            IWindowOwner { Handle: var handle } => DialogOwner.FindWindow(handle),
            null => DialogOwner.GetWindow(),
            _ => null
        };
}

/// <summary>Names where the window of a dialog keeps its size, position and maximized state between sessions.</summary>
/// <param name="Store">Where the places of the windows are kept.</param>
/// <param name="Key">The key of the window in the store.</param>
public sealed record DialogPlacement(IWindowPlacementStore Store, string Key)
{
    /// <summary>Initializes a new instance of the <see cref="DialogPlacement"/> class over the <c>Window_&lt;key&gt;_*</c> properties of a configuration.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="key">The key of the window in the configuration.</param>
    public DialogPlacement(ConfigurationBase configuration, string key)
        : this(new ConfigurationWindowPlacementStore(configuration), key)
    { }
}
