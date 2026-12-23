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
    /// <param name="placements">Where the size and the position of the editor window are kept.</param>
    /// <param name="selectedTexture">The texture to select first, or <see langword="null"/> for the first one.</param>
    /// <param name="placementKey">The key of the editor window in the store.</param>
    public static MaterialEditorResult Show(IEnumerable<Texture> textures, IWindowPlacementStore placements, Texture? selectedTexture = null, string placementKey = "FormMaterialEditor")
    {
        var viewModel = new MaterialEditorWindowViewModel(textures, selectedTexture);
        bool accepted = DialogHost.Show(viewModel, placement: new DialogPlacement(placements, placementKey));
        return new MaterialEditorResult(accepted, viewModel.MaterialChanged, viewModel.MaterialFileName);
    }
}
