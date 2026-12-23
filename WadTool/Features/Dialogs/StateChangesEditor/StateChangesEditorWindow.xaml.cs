#nullable enable

using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using DarkUI.WPF.Extensions;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using WadTool.Features.Dialogs.BlendCurveEditor;

namespace WadTool.Features.Dialogs.StateChangesEditor;

public partial class StateChangesEditorWindow : DialogView
{
    private StateChangesEditorWindowViewModel? _vm;

    public StateChangesEditorWindow()
    {
        InitializeComponent();
        dataGrid.AddHandler(PreviewTextInputEvent, new TextCompositionEventHandler(OnGridPreviewTextInput), true);
        // A cell in edit mode (the text box) handles the double click, so it has to be received even when handled.
        dataGrid.AddHandler(MouseDoubleClickEvent, new MouseButtonEventHandler(OnGridMouseDoubleClick), true);

        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Closed += (_, _) => _vm?.Detach();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.BlendCurveEditRequested -= OnBlendCurveEditRequested;
            _vm.RowAdded -= OnRowAdded;
            _vm.CommitRequested -= OnCommitRequested;
        }

        _vm = e.NewValue as StateChangesEditorWindowViewModel;
        if (_vm is null)
            return;

        _vm.BlendCurveEditRequested += OnBlendCurveEditRequested;
        _vm.RowAdded += OnRowAdded;
        _vm.CommitRequested += OnCommitRequested;

        // TEN-only columns.
        var tenColumnVisibility = _vm.IsTombEngine ? Visibility.Visible : Visibility.Collapsed;
        columnNextHighFrame.Visibility = tenColumnVisibility;
        columnBlendFrames.Visibility = tenColumnVisibility;
        columnBlendCurve.Visibility = tenColumnVisibility;
    }

    // Cell parsing: only a valid number can be typed, and a value outside the Int16 range is replaced by the
    // previous value of the cell when the edit ends. The number reaches the row when the cell is left, not when the
    // whole row is, so the buttons, another animation and a closed window find what the cell shows.
    private void OnGridPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (e.OriginalSource is not TextBox textBox)
            return;

        var text = textBox.Text.Remove(textBox.SelectionStart, textBox.SelectionLength).Insert(textBox.SelectionStart, e.Text);
        e.Handled = !Regex.IsMatch(text, "^-?[0-9]*$") || (text.Length > 0 && text != "-" && !short.TryParse(text, out _));
    }

    private void OnGridCellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || e.EditingElement is not TextBox textBox)
            return;

        if (!short.TryParse(textBox.Text, out _))
        {
            var path = ((e.Column as DataGridBoundColumn)?.Binding as Binding)?.Path.Path;
            var property = path is null ? null : e.Row.Item?.GetType().GetProperty(path);
            textBox.Text = Convert.ToString(property?.GetValue(e.Row.Item), CultureInfo.CurrentCulture) ?? string.Empty;
        }

        textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }

    // Play the state change on a cell double click, except in the blend curve column.
    private void OnGridMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm is null)
            return;

        var source = e.OriginalSource as DependencyObject;
        var cell = source as DataGridCell ?? source?.FindAncestor<DataGridCell>();
        if (cell is null || ReferenceEquals(cell.Column, columnBlendCurve))
            return;

        if (_vm.PlayStateChangeCommand.CanExecute(null))
            _vm.PlayStateChangeCommand.Execute(null);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_vm is null)
            return;

        // The key FormStateChangesEditor is kept so the window placement stored in existing user configs still applies.
        WindowConfiguration.ConfigureWindow(this, _vm.Configuration, key: "FormStateChangesEditor");

        // Select and reveal the state change appended by the ctor.
        if (_vm.CreatedNew && dataGrid.Items.Count > 0)
        {
            object lastRow = dataGrid.Items[dataGrid.Items.Count - 1];
            dataGrid.SelectedItems.Clear();
            dataGrid.SelectedItem = lastRow;
            dataGrid.ScrollIntoView(lastRow);
        }
    }

    private void OnCommitRequested() => dataGrid.CommitEdit(DataGridEditingUnit.Row, true);

    private void OnRowAdded(StateChangeRow row) => dataGrid.ScrollIntoView(row);

    private void OnBlendCurveEditRequested(StateChangeRow row)
    {
        // Edit the curve in the BlendCurveEditor dialog.
        var viewModel = new BlendCurveEditorWindowViewModel(row.BlendCurve);
        if (DialogHost.Show(viewModel, HostWindow))
            _vm?.ApplyBlendCurve(row, viewModel.ResultCurve);
    }
}
