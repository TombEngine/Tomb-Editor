#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Sessions;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.SelectRoomByTags;

internal partial class SelectRoomByTagsWindowViewModel : DialogViewModel
{
    [ObservableProperty] private string _tagSearchText = string.Empty;
    [ObservableProperty] private bool _findAllTags;

    public IReadOnlyList<string> AutocompleteTags { get; }

    public SelectRoomByTagsWindowViewModel(
        LevelSession session)
    {

        AutocompleteTags = session.Level.Rooms
            .Where(r => r is not null && r.ExistsInLevel)
            .SelectMany(r => r.Properties.Tags)
            .Distinct()
            .OrderBy(t => t)
            .ToList();
    }

    [RelayCommand]
    private void Confirm()
    {
        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel()
    {
        RequestClose(false);
    }
}
