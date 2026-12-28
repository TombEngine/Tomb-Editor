#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Dialogs;
using System;
using TombEditor.Features.Dialogs;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Composition;

/// <summary>
/// Makes and shows the windows that belong to one level: the user ends such a window before the main window can be used again, so it takes the services of its level as they are.
/// </summary>
/// <param name="level">The services of the level session.</param>
/// <param name="settings">The settings, which keep where the windows were.</param>
internal sealed class LevelWindows(IServiceProvider level, ISettings settings)
{
    private int _openCount;

    /// <summary>Gets whether a window of <see cref="Show"/> is open.</summary>
    public bool IsOpen => _openCount > 0;

    /// <summary>Makes the view model of a window, with the services that its constructor names.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="own">What the constructor takes and no container has, such as the object that the window edits.</param>
    /// <returns>The view model. The container does not keep it.</returns>
    public T Create<T>(params object[] own) where T : class
        => ActivatorUtilities.CreateInstance<T>(level, own);

    /// <summary>Shows a window and returns when the user ended it.</summary>
    /// <param name="viewModel">The view model of the window.</param>
    /// <param name="owner">The window that owns the dialog: a WPF window or an <see cref="TombLib.Services.IWindowOwner"/>.</param>
    /// <returns><see langword="true"/> when the user confirmed the window.</returns>
    public bool Show(IDialogViewModel<bool> viewModel, object? owner)
    {
        _openCount++;

        try
        {
            return DialogHost.Show(viewModel, owner, EditorDialogPlaces.Of(viewModel.GetType(), settings));
        }
        finally
        {
            _openCount--;
        }
    }
}
