#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using TombLib.LevelData;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.ChooseRoom;

public partial class ChooseRoomWindowViewModel : DialogViewModel
{
    private readonly Action<Room>? _roomSelectionChanged;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private Room? _selectedRoom;

    public string Prompt { get; }

    public ObservableCollection<Room> Rooms { get; }

    public ChooseRoomWindowViewModel(
        string prompt,
        IEnumerable<Room> rooms,
        Action<Room>? roomSelectionChanged = null)
    {
        Prompt = prompt;
        Rooms = new ObservableCollection<Room>(rooms);
        _roomSelectionChanged = roomSelectionChanged;
    }

    partial void OnSelectedRoomChanged(Room? value)
    {
        if (value is not null)
            _roomSelectionChanged?.Invoke(value);
    }

    private bool CanConfirm() => SelectedRoom is not null;

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm() => RequestClose(true);

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
