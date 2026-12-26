#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Windows;
using TombEditor.LevelResources;
using TombLib.LevelData;
using TombLib.WPF;
using LevelSettingsData = TombLib.LevelData.LevelSettings;

namespace TombEditor.Features.Dialogs.LevelSettings;

/// <summary>Base class of the grid rows whose file can be reconnected with the shared reload logic of the editor.</summary>
/// <param name="replacement">Asks for the new file.</param>
public abstract class ReloadableRow(ResourceReplacement replacement) : ObservableObject
{
    /// <summary>Raises a change notification for every displayed column.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    /// <summary>Asks for a new file and reconnects the resource (and other missing siblings) with the shared reload logic.</summary>
    protected void ReloadFromNewFile(LevelSettingsData settings, IReloadableResource resource, Action? changed = null)
        => replacement.Ask(WPFUtils.GetWindowOwner(), settings, resource, () => RefreshOnUiThread(changed));

    private void RefreshOnUiThread(Action? changed)
        => Application.Current.Dispatcher.BeginInvoke(() =>
        {
            Refresh();
            changed?.Invoke();
        });
}
