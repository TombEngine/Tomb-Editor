using CommunityToolkit.Mvvm.ComponentModel;
using TombLib.Updates;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF.Controls.FileTypes;

/// <summary>
/// One row of the page of the file types: a file type, the program that opens it now, and the box that ticks it for <see cref="FileTypesViewModel.UseThisCopyCommand"/>.
/// </summary>
public sealed partial class FileTypeItemViewModel : ObservableObject
{
    private readonly SuiteFileTypeStatus _status;
    private readonly ILocalizationService _localization;

    [ObservableProperty]
    private bool _isSelected;

    internal FileTypeItemViewModel(SuiteFileTypeStatus status, ILocalizationService localization)
    {
        _status = status;
        _localization = localization;

        // A type that another program opens is ticked, so the action fixes what is wrong without a choice.
        _isSelected = status.IsAvailable && !status.IsThisCopy;
    }

    /// <summary>
    /// Gets the extension with its leading dot.
    /// </summary>
    public string Extension => _status.Extension;

    /// <summary>
    /// Gets the name of the file type.
    /// </summary>
    public string TypeName => _status.Description;

    /// <summary>
    /// Gets the program that opens the type now, as a path, or the text that says that none does.
    /// </summary>
    public string OpenedBy => _status.OpenedBy ?? _localization["NoProgram"];

    /// <summary>
    /// Gets the text that says whether the program is this copy.
    /// </summary>
    public string StatusText
        => _status.IsThisCopy ? _localization["ThisCopy"] : _status.OpenedBy is null ? _localization["NotSet"] : _localization["OtherProgram"];

    /// <summary>
    /// Gets a value indicating whether this copy opens the type now.
    /// </summary>
    public bool IsThisCopy => _status.IsThisCopy;

    /// <summary>
    /// Gets a value indicating whether this copy has the program of the type, so the type can be given to it.
    /// </summary>
    public bool IsAvailable => _status.IsAvailable;

    /// <summary>
    /// Gets the tooltip of the row: the name of the type, or the reason why the row cannot be ticked.
    /// </summary>
    public string ToolTipText
        => _status.IsAvailable ? _status.Description : _localization.Format("NotInThisCopy", _status.App.ExecutableName);
}
