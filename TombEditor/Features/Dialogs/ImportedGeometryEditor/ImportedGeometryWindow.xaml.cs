#nullable enable

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombLib.LevelData;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;

namespace TombEditor.Features.Dialogs.ImportedGeometryEditor;

public partial class ImportedGeometryWindow : DialogView
{
    public ImportedGeometryWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Closed += (_, _) => (DataContext as IDisposable)?.Dispose();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ImportedGeometryWindowViewModel oldViewModel)
            oldViewModel.EditMaterialsRequested -= OnEditMaterialsRequested;

        if (e.NewValue is ImportedGeometryWindowViewModel newViewModel)
            newViewModel.EditMaterialsRequested += OnEditMaterialsRequested;
    }

    // A double click assigns the model, so its second click does not edit the text of a cell; a later click on the selected cell does.
    private void OnBeginningEdit(object? sender, DataGridBeginningEditEventArgs e)
    {
        if (e.Column is DataGridTextColumn && e.EditingEventArgs is MouseButtonEventArgs { ClickCount: > 1 })
            e.Cancel = true;
    }

    private void OnEditMaterialsRequested(object? sender, ImportedGeometry model)
    {
        if (sender is ImportedGeometryWindowViewModel viewModel)
            MaterialEditorDialog.Show(model.Textures, viewModel.WindowPlaces, placementKey: "MaterialEditor");
    }
}
