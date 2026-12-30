using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using Nickelony.Toolkit.Dialogs;
using TombLib.GeometryIO;
using TombLib.Services;
using TombLib.WPF.ViewModels;

namespace TombLib.WPF.Dialogs;

/// <summary>The settings of a 3D file that the user chose, and the preset they came from.</summary>
/// <param name="Settings">The settings.</param>
/// <param name="Preset">The name of the preset, which the program remembers as the one used last, or <see langword="null"/>.</param>
public sealed record GeometrySettingsChoice(IOGeometrySettings Settings, string? Preset);

/// <summary>Asks for the settings of a 3D file in the settings window, starting on the preset that was used last. The caller keeps the name of that preset.</summary>
public static class GeometrySettingsPrompt
{
    /// <summary>Shows the settings window and blocks the caller until it closes.</summary>
    /// <param name="presets">The presets that the window offers.</param>
    /// <param name="purpose">What the settings are for (an import of a mesh, an export, an import of animations).</param>
    /// <param name="lastUsedPreset">The name of the preset that was used last, which the window starts on when it offers it.</param>
    /// <param name="owner">The owner of the window, or <see langword="null"/> for the owner of the application.</param>
    /// <returns>The choice, or <see langword="null"/> when the user cancels.</returns>
    public static GeometrySettingsChoice? Ask(
        IReadOnlyList<IOGeometrySettingsPreset> presets, IOGeometryInternalSettings purpose, string? lastUsedPreset, IWindowOwner? owner)
    {
        GeometryIOSettingsWindowViewModel window = CreateWindow(presets, purpose, lastUsedPreset);

        return DialogHost.Show(window, owner) ? GetChoice(window) : null;
    }

    /// <summary>Shows the settings window over the window of a view model.</summary>
    /// <param name="presets">The presets that the window offers.</param>
    /// <param name="purpose">What the settings are for (an import of a mesh, an export, an import of animations).</param>
    /// <param name="lastUsedPreset">The name of the preset that was used last, which the window starts on when it offers it.</param>
    /// <param name="dialogs">The service that shows the window.</param>
    /// <param name="owner">The view model of the window that owns the settings window.</param>
    /// <returns>The choice, or <see langword="null"/> when the user cancels.</returns>
    public static async Task<GeometrySettingsChoice?> AskAsync(
        IReadOnlyList<IOGeometrySettingsPreset> presets, IOGeometryInternalSettings purpose, string? lastUsedPreset, IDialogService dialogs, INotifyPropertyChanged owner)
    {
        GeometryIOSettingsWindowViewModel window = CreateWindow(presets, purpose, lastUsedPreset);

        return await dialogs.ShowDialogAsync(owner, window) ? GetChoice(window) : null;
    }

    private static GeometryIOSettingsWindowViewModel CreateWindow(IReadOnlyList<IOGeometrySettingsPreset> presets, IOGeometryInternalSettings purpose, string? lastUsedPreset)
    {
        var window = new GeometryIOSettingsWindowViewModel(presets, purpose);

        if (lastUsedPreset is not null)
            window.SelectPreset(lastUsedPreset);

        return window;
    }

    private static GeometrySettingsChoice GetChoice(GeometryIOSettingsWindowViewModel window)
        => new(window.GetCurrentSettings(), window.SelectedPreset?.Name);
}
