#nullable enable

using System.Windows;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombLib.WPF.Views;

/// <summary>Displays native WPF material maps and typed properties.</summary>
public partial class MaterialEditorWindow : DialogView
{
    /// <summary>Creates the view and connects its modal view model.</summary>
    public MaterialEditorWindow()
    {
        InitializeComponent();
    }
}
