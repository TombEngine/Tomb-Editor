#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;

namespace WadTool.Features.Main;

/// <summary>The texts that the main window shows: its title, the statistics of the destination wad and the header of the source tree.</summary>
public partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty] private string _title = "WadTool";
    [ObservableProperty] private string _statistics = string.Empty;
    [ObservableProperty] private string _sourceHeader = "Source";
}
