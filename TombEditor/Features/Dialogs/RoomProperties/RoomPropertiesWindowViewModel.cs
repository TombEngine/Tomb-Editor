#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Lighting;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.RoomProperties;

internal partial class RoomPropertiesWindowViewModel : DialogViewModel, IDisposable
{
    public partial class PropertyRow : ObservableObject
    {
        [ObservableProperty] private bool _replace;
        public string Name { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
    }

    private readonly ViewMessages _messages;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<EditorUndoManager> _undo;
    private readonly ICurrent<ILevelDocument> _document;
    private readonly ICurrent<ILevelLighting> _lighting;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _localizationService;

    public ObservableCollection<PropertyRow> Rows { get; } = new();

    public RoomPropertiesWindowViewModel(
        ViewMessages messages,
        ICurrent<ISelectionService> selection,
        ICurrent<EditorUndoManager> undo,
        ICurrent<ILevelDocument> document,
        ICurrent<ILevelLighting> lighting,
        INotificationService notifications,
        ILocalizationService? localizationService = null)
    {
        _messages = messages;
        _selection = selection;
        _undo = undo;
        _document = document;
        _lighting = lighting;
        _notifications = notifications;
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        // Collect every property of RoomProperties exactly once (by DisplayName).
        var seen = new HashSet<string>();
        foreach (PropertyDescriptor p in TypeDescriptor.GetProperties(typeof(TombLib.LevelData.RoomProperties)))
        {
            if (!seen.Add(p.DisplayName))
                continue;

            var row = new PropertyRow { Name = p.Name, DisplayName = p.DisplayName };
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
        }

        messages.For(this)
            .On<RoomSelectionChangedMessage>(static (window, _) => window.Refresh())
            .On<RoomListChangedMessage>(static (window, _) => window.Refresh())
            .On<LevelOpenedMessage>(static (window, _) => window.Refresh());

        Refresh();
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
        => ApplyCommand.NotifyCanExecuteChanged();

    private bool CanApply
        => Rows.Any(r => r.Replace) && _selection.Value.Rooms.Count > 1;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private void Apply()
    {
        var undoList = new List<UndoRedoInstance>();
        var propInfo = typeof(TombLib.LevelData.RoomProperties).GetProperties();
        ISelectionService selection = _selection.Value;
        EditorUndoManager history = _undo.Value;
        var curr = selection.Room;

        foreach (var r in selection.Rooms.Skip(1))
        {
            undoList.Add(new RoomPropertyUndoInstance(history, r));

            // Clone so reference-type properties (e.g. room tags) don't get aliased across rooms.
            var newProp = curr.Properties.Clone();

            foreach (var row in Rows)
            {
                if (!row.Replace)
                    continue;

                foreach (var prop in propInfo)
                {
                    var attrib = prop.GetCustomAttributes(typeof(DisplayNameAttribute), true).FirstOrDefault();
                    if (attrib is DisplayNameAttribute dna && dna.DisplayName == row.DisplayName)
                    {
                        prop.SetValue(r.Properties, prop.GetValue(newProp));

                        // HACK: rebuild lighting when AmbientLight changes.
                        if (prop.Name == nameof(r.Properties.AmbientLight))
                            _lighting.Value.UpdateRoom(r);
                    }
                }
            }

            _document.Value.AnnounceRoomPropertiesChange(r);
        }

        history.Push(undoList);
        _notifications.NotifyOrClear(_localizationService["PropertiesAppliedMessage"], PopupType.Info, true);
    }

    [RelayCommand]
    private void Close() => RequestClose(false);

    public void Dispose()
    {
        foreach (var row in Rows)
            row.PropertyChanged -= OnRowChanged;
        _messages.Stop(this);
    }
}
