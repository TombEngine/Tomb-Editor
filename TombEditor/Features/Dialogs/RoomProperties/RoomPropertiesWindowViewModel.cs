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
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.RoomProperties;

internal partial class RoomPropertiesWindowViewModel : DialogViewModel, IDisposable
{
    /// <summary>What the window offers under one caption.</summary>
    /// <param name="names">The names of the properties that have the caption, which are copied together.</param>
    /// <param name="displayName">The caption.</param>
    public partial class PropertyRow(IReadOnlyList<string> names, string displayName) : ObservableObject
    {
        [ObservableProperty] private bool _replace;
        public IReadOnlyList<string> Names { get; } = names;
        public string DisplayName { get; } = displayName;
    }

    private readonly ViewMessages _messages;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<RoomPropertyCopy> _copy;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _localizationService;

    public ObservableCollection<PropertyRow> Rows { get; } = new();

    public RoomPropertiesWindowViewModel(
        ViewMessages messages,
        ICurrent<ISelectionService> selection,
        ICurrent<RoomPropertyCopy> copy,
        INotificationService notifications,
        ILocalizationService? localizationService = null)
    {
        _messages = messages;
        _selection = selection;
        _copy = copy;
        _notifications = notifications;
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        foreach (IGrouping<string, PropertyDescriptor> caption in TypeDescriptor.GetProperties(typeof(TombLib.LevelData.RoomProperties)).Cast<PropertyDescriptor>().GroupBy(static p => p.DisplayName))
        {
            var row = new PropertyRow([.. caption.Select(static p => p.Name)], caption.Key);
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
        ISelectionService selection = _selection.Value;

        _copy.Value.Copy(selection.Room, selection.Rooms.Skip(1), [.. Rows.Where(static row => row.Replace).SelectMany(static row => row.Names)]);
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
