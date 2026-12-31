using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TombLib.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>The row of an option with the path of a file or a folder.</summary>
/// <param name="option">The option.</param>
public sealed partial class FileOptionRow(FileOption option) : ExtensionOptionRow(option)
{
    [ObservableProperty]
    private string _path = string.Empty;

    /// <inheritdoc />
    public override object Value { get => Path; set => Path = (string)value; }

    [RelayCommand]
    private void Browse()
        => Path = FileDialogs.Pick(Title, option.Kind, option.Types, Path) ?? Path;
}
