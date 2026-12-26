#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Dialogs;
using System;
using TombEditor.Features.Dialogs;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Composition;

/// <summary>
/// Makes and shows the windows that stay open beside the main window. The user can open another level under such a window, so it takes the services of a level as <see cref="Sessions.ICurrent{T}"/>
/// and asks for them at each use; the container of the program, which makes it, has no service of a level to give.
/// </summary>
/// <param name="services">The container of the program.</param>
/// <param name="settings">The settings, which keep where the windows were.</param>
internal sealed class ToolWindows(IServiceProvider services, ISettings settings)
{
    /// <summary>Makes the view model of a window, or a part of it, with the services that its constructor names.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="own">What the constructor takes and no container has.</param>
    /// <returns>The view model. The container does not keep it.</returns>
    public T Create<T>(params object[] own) where T : class
        => ActivatorUtilities.CreateInstance<T>(services, own);

    /// <summary>Shows a window.</summary>
    /// <param name="viewModel">The view model of the window.</param>
    /// <param name="owner">The window that owns the tool: a WPF window or an <see cref="TombLib.Services.IWindowOwner"/>.</param>
    /// <param name="closed">Runs once the window has closed, or when it fails to show.</param>
    public void Show(IDialogViewModel<bool> viewModel, object? owner, Action? closed = null)
        => DialogHost.Current.ShowTool(viewModel, owner, closed, EditorDialogPlaces.Of(viewModel.GetType(), settings));

    /// <summary>Shows a window, or brings the one that is open to the front.</summary>
    /// <typeparam name="TViewModel">The view model of the window.</typeparam>
    /// <param name="owner">The window that owns the tool: a WPF window or an <see cref="TombLib.Services.IWindowOwner"/>.</param>
    public void ShowOrActivate<TViewModel>(object? owner) where TViewModel : class, IDialogViewModel<bool>
        => ShowOrActivate(() => Create<TViewModel>(), owner);

    /// <summary>Shows a window, or brings the one that is open to the front.</summary>
    /// <typeparam name="TViewModel">The view model of the window.</typeparam>
    /// <param name="create">Makes the view model when no window is open.</param>
    /// <param name="owner">The window that owns the tool: a WPF window or an <see cref="TombLib.Services.IWindowOwner"/>.</param>
    /// <param name="closed">Runs once the window has closed.</param>
    public void ShowOrActivate<TViewModel>(Func<TViewModel> create, object? owner, Action? closed = null) where TViewModel : class, IDialogViewModel<bool>
        => DialogHost.Current.ShowOrActivateTool(create, owner, closed, EditorDialogPlaces.Of(typeof(TViewModel), settings));
}
