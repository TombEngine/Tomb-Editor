#nullable enable

using System;
using System.Windows;
using TombLib.LevelData;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;

namespace TombEditor.Features.Dialogs.ImportedGeometryEditor;

public partial class ImportedGeometryWindow : DialogView
{
    public ImportedGeometryWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => WindowConfiguration.ConfigureWindow(this, Editor.Instance.Configuration, "FormImportedGeometry");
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

    private void OnEditMaterialsRequested(object? sender, ImportedGeometry model)
    {
        MaterialEditorDialog.Show(model.Textures, Editor.Instance.Configuration);
    }
}
