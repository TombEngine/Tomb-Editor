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
    public static MaterialEditorResult Show(IEnumerable<Texture> textures, Texture? selectedTexture = null)
    {
        var viewModel = new MaterialEditorWindowViewModel(textures, selectedTexture);
        bool accepted = DialogHost.Show(viewModel);
        return new MaterialEditorResult(accepted, viewModel.MaterialChanged, viewModel.MaterialFileName);
    }
}
