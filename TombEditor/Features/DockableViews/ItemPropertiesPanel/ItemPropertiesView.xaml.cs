#nullable enable

using System;
using System.Linq;
using System.Windows.Controls;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;
using TombLib.Utils;
using TombLib.WPF.ViewModels;

namespace TombEditor.Features.DockableViews.ItemPropertiesPanel;

/// <summary>
/// Item properties panel. It hosts <c>LuaPropertyGridControl</c> with its <c>LuaPropertyGridViewModel</c>
/// and only adds the editor-selection tracking around them.
/// </summary>
public partial class ItemPropertiesView : UserControl
{
    private readonly Editor _editor;
    private readonly LuaPropertyGridViewModel _viewModel;
    private readonly ItemPropertyUndo _undo;

    private ItemInstance? _currentObject;

    public ItemPropertiesView()
    {
        InitializeComponent();

        _editor = Editor.Instance;
        _undo = new ItemPropertyUndo(_editor);

        _viewModel = new LuaPropertyGridViewModel();
        _viewModel.PropertyValueChanged += OnPropertyValueChanged;
        _viewModel.EditEnded += OnEditEnded;
        propertyGrid.ViewModel = _viewModel;

        _editor.EditorEventRaised += EditorEventRaised;

        UpdatePropertyGrid();
    }

    public void Cleanup()
    {
        _editor.EditorEventRaised -= EditorEventRaised;
        _viewModel.PropertyValueChanged -= OnPropertyValueChanged;
        _viewModel.EditEnded -= OnEditEnded;
    }

    private void EditorEventRaised(IEditorEvent obj)
    {
        if (obj is Editor.SelectedObjectChangedEvent ||
            obj is Editor.SelectedRoomChangedEvent)
        {
            UpdatePropertyGrid();
        }

        // Object property changes from elsewhere (e.g. OCB or slot changed externally).
        if (obj is Editor.ObjectChangedEvent objEvent && objEvent.Object == _currentObject)
            UpdatePropertyGrid();

        if (obj is Editor.LoadedWadsChangedEvent ||
            obj is Editor.GameVersionChangedEvent ||
            obj is Editor.LevelChangedEvent ||
            obj is Editor.InitEvent)
        {
            UpdatePropertyGrid();
        }
    }

    private void UpdatePropertyGrid()
    {
        LoadPropertyGrid();

        // The colors that are only tried out in the color picker belong to the edit that is still open.
        if (!_viewModel.IsEditOpen)
            _undo.Track(_currentObject);
    }

    private void LoadPropertyGrid()
    {
        var selected = _editor.SelectedObject;

        if (!_editor.Level.Settings.Engine.Objects.HasLuaProperties)
        {
            _viewModel.Clear();
            _viewModel.Title = "Item Properties";
            _viewModel.StatusMessage = "Not supported for this engine target.";
            _currentObject = null;
            return;
        }

        if (selected is MoveableInstance moveable)
        {
            _currentObject = moveable;
            var definitions = ItemLuaProperties.Definitions(moveable, _editor.Level.Settings);
            var globalDefaults = ItemLuaProperties.WadDefaults(moveable, _editor.Level.Settings);

            _viewModel.Title = $"Properties: {moveable.ItemType}";
            _viewModel.Load(definitions, moveable.LuaProperties, globalDefaults, moveable.Ocb != 0);
            _viewModel.StatusMessage = "No properties defined for this moveable type.";

            // Warn if legacy OCB is set on a moveable that has properties replacing OCB functionality.
            if (moveable.Ocb != 0 && definitions.Any(d => d.ReplacesOCB))
            {
                string defName = definitions.Count(d => d.ReplacesOCB) > 1
                    ? "some properties"
                    : "\"" + definitions.First(d => d.ReplacesOCB).DisplayName + "\" property";

                _editor.SendMessage("A legacy OCB field overrides " + defName + " for this moveable." + "\n" +
                    "Reset OCB to 0 and use properties instead to solve conflict.", PopupType.Warning);
            }
        }
        else if (selected is StaticInstance staticObj)
        {
            _currentObject = staticObj;
            var definitions = ItemLuaProperties.Definitions(staticObj, _editor.Level.Settings);
            var globalDefaults = ItemLuaProperties.WadDefaults(staticObj, _editor.Level.Settings);

            _viewModel.Title = $"Properties: {staticObj.ItemType}";
            _viewModel.Load(definitions, staticObj.LuaProperties, globalDefaults, staticObj.Ocb != 0);
            _viewModel.StatusMessage = "No properties defined for this static mesh slot.";
        }
        else
        {
            _currentObject = null;
            _viewModel.Clear();
            _viewModel.Title = "Item Properties";
            _viewModel.StatusMessage = "Select a valid object to edit properties.";
        }
    }

    private void OnPropertyValueChanged(object? sender, EventArgs e)
    {
        if (_currentObject is null)
            return;

        if (!_viewModel.IsEditOpen && sender is LuaPropertyRowViewModel row)
            _undo.Commit(row.Definition.InternalName);

        _editor.ObjectChange(_currentObject, ObjectChangeType.Change);
    }

    private void OnEditEnded(object? sender, EventArgs e)
    {
        if (sender is LuaPropertyRowViewModel row)
            _undo.Commit(row.Definition.InternalName);
    }
}
