#nullable enable

using System.Collections.Generic;
using TombLib.GeometryIO;
using TombLib.Services;
using TombLib.WPF.Dialogs;
using TombLib.WPF.ViewModels;

namespace WadTool.Services;

/// <summary>The settings window of the 3D files that the editors import and export: the settings that the user chose, and the preset they came from.</summary>
/// <param name="Settings">The settings.</param>
/// <param name="Preset">The name of the preset, which the configuration remembers as the one used last, or <see langword="null"/>.</param>
internal sealed record GeometrySettingsChoice(IOGeometrySettings Settings, string? Preset);

/// <summary>Asks for the settings of a 3D file in the settings window, starting on the preset that was used last.</summary>
internal static class GeometrySettingsPrompt
{
    /// <summary>Shows the settings window.</summary>
    /// <param name="presets">The presets that the window offers.</param>
    /// <param name="purpose">What the settings are for (an import of a mesh, an export, an import of animations).</param>
    /// <param name="lastUsedPreset">The name of the preset that was used last, which the window starts on when it offers it.</param>
    /// <param name="owner">The owner of the window.</param>
    /// <returns>The choice, or <see langword="null"/> when the user cancels.</returns>
    public static GeometrySettingsChoice? Ask(IReadOnlyList<IOGeometrySettingsPreset> presets, IOGeometryInternalSettings purpose, string? lastUsedPreset, IWindowOwner owner)
    {
        var viewModel = new GeometryIOSettingsWindowViewModel(presets, purpose);

        if (lastUsedPreset is not null)
            viewModel.SelectPreset(lastUsedPreset);

        DialogHost.Show(viewModel, owner);

        return viewModel.DialogResult == true ? new(viewModel.GetCurrentSettings(), viewModel.SelectedPreset?.Name) : null;
    }
}
