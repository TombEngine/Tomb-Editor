#nullable enable

using System.Collections.Generic;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.ViewModels;

namespace TombLib.WPF.Services;

/// <summary>Opens the shared WPF material editor over the active window of the application.</summary>
public static class MaterialEditorDialog
{
    /// <summary>Edits sidecars and reports persisted changes, including saves made before cancellation.</summary>
    /// <param name="textures">The textures whose materials the editor lists.</param>
    /// <param name="configuration">The configuration that keeps the size and the position of the editor window.</param>
    /// <param name="selectedTexture">The texture to select first, or <see langword="null"/> for the first one.</param>
    public static MaterialEditorResult Show(IEnumerable<Texture> textures, ConfigurationBase configuration, Texture? selectedTexture = null)
    {
        var viewModel = new MaterialEditorWindowViewModel(textures, selectedTexture);
        bool accepted = DialogHost.Show(viewModel, placement: new DialogPlacement(configuration, "FormMaterialEditor"));
        return new MaterialEditorResult(accepted, viewModel.MaterialChanged, viewModel.MaterialFileName);
    }
}
