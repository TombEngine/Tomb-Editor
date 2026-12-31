#nullable enable

using System;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;
using TombLib.Utils;
using TombLib.WPF.ViewModels;

namespace TombEditor.Features.DockableViews.ItemPropertiesPanel;

/// <summary>
/// Loads the Lua properties of the selected object into the grid of the item properties panel, and announces what the user changes there.
/// </summary>
internal sealed class ItemPropertiesTracker
{
    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<ILevelDocument> _document;
    private readonly INotificationService _notifications;
    private readonly ItemPropertyUndo _undo;

    private ItemInstance? _currentObject;

    /// <summary>Initializes a new instance of the <see cref="ItemPropertiesTracker"/> class, which follows the selection until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="document">Announces the changes of the object.</param>
    /// <param name="notifications">Shows messages to the user.</param>
    /// <param name="undo">Makes the changes undo steps.</param>
    public ItemPropertiesTracker(
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<ISelectionService> selection,
        ICurrent<ILevelDocument> document,
        INotificationService notifications,
        ItemPropertyUndo undo)
    {
        _messages = messages;
        _sessions = sessions;
        _selection = selection;
        _document = document;
        _notifications = notifications;
        _undo = undo;

        Grid.PropertyValueChanged += OnPropertyValueChanged;
        Grid.EditEnded += OnEditEnded;

        messages.For(this)
            .On<ObjectSelectionChangedMessage>(static (tracker, _) => tracker.ShowSelectedObject())
            .On<RoomSelectionChangedMessage>(static (tracker, change) =>
            {
                if (change.IsOtherRoom)
                    tracker.ShowSelectedObject();
            })
            .On<ObjectChangedMessage>(static (tracker, change) =>
            {
                // Object property changes from elsewhere (e.g. OCB or slot changed externally).
                if (change.Object == tracker._currentObject)
                    tracker.ShowSelectedObject();
            })
            .On<LoadedWadsChangedMessage>(static (tracker, _) => tracker.ShowSelectedObject())
            .On<GameVersionChangedMessage>(static (tracker, _) => tracker.ShowSelectedObject())
            .On<LevelOpenedMessage>(static (tracker, _) =>
            {
                tracker._undo.Forget();
                tracker.ShowSelectedObject();
            });
    }

    /// <summary>Gets the grid with the properties.</summary>
    public LuaPropertyGridViewModel Grid { get; } = new();

    /// <summary>Stops following the selection.</summary>
    public void Cleanup()
    {
        _messages.Stop(this);
        Grid.PropertyValueChanged -= OnPropertyValueChanged;
        Grid.EditEnded -= OnEditEnded;
    }

    /// <summary>Loads the properties of the selected object, or clears the grid when it has none.</summary>
    public void ShowSelectedObject()
    {
        LoadPropertyGrid();

        // The colors that are only tried out in the color picker belong to the edit that is still open.
        if (!Grid.IsEditOpen)
            _undo.Track(_currentObject);
    }

    private void LoadPropertyGrid()
    {
        var selected = _selection.Value.Object;
        LevelSettings settings = _sessions.Current!.Level.Settings;

        if (!settings.Engine.Objects.HasLuaProperties)
        {
            Grid.Clear();
            Grid.Title = "Item Properties";
            Grid.StatusMessage = "Not supported for this engine target.";
            _currentObject = null;
            return;
        }

        if (selected is MoveableInstance moveable)
        {
            _currentObject = moveable;
            var definitions = ItemLuaProperties.Definitions(moveable, settings);
            var globalDefaults = ItemLuaProperties.WadDefaults(moveable, settings);

            Grid.Title = $"Properties: {moveable.ItemType}";
            Grid.Load(definitions, moveable.LuaProperties, globalDefaults, moveable.Ocb != 0);
            Grid.StatusMessage = "No properties defined for this moveable type.";

            // Warn if legacy OCB is set on a moveable that has properties replacing OCB functionality.
            if (moveable.Ocb != 0 && definitions.Any(d => d.ReplacesOCB))
            {
                string defName = definitions.Count(d => d.ReplacesOCB) > 1
                    ? "some properties"
                    : "\"" + definitions.First(d => d.ReplacesOCB).DisplayName + "\" property";

                _notifications.NotifyOrClear("A legacy OCB field overrides " + defName + " for this moveable." + "\n" +
                    "Reset OCB to 0 and use properties instead to solve conflict.", PopupType.Warning);
            }
        }
        else if (selected is StaticInstance staticObj)
        {
            _currentObject = staticObj;
            var definitions = ItemLuaProperties.Definitions(staticObj, settings);
            var globalDefaults = ItemLuaProperties.WadDefaults(staticObj, settings);

            Grid.Title = $"Properties: {staticObj.ItemType}";
            Grid.Load(definitions, staticObj.LuaProperties, globalDefaults, staticObj.Ocb != 0);
            Grid.StatusMessage = "No properties defined for this static mesh slot.";
        }
        else
        {
            _currentObject = null;
            Grid.Clear();
            Grid.Title = "Item Properties";
            Grid.StatusMessage = "Select a valid object to edit properties.";
        }
    }

    private void OnPropertyValueChanged(object? sender, EventArgs e)
    {
        if (_currentObject is null)
            return;

        if (!Grid.IsEditOpen && sender is LuaPropertyRowViewModel row)
            _undo.Commit(row.Definition.InternalName);

        _document.Value.AnnounceObjectChange(_currentObject, ObjectChangeType.Change);
    }

    private void OnEditEnded(object? sender, EventArgs e)
    {
        if (sender is LuaPropertyRowViewModel row)
            _undo.Commit(row.Definition.InternalName);
    }
}
