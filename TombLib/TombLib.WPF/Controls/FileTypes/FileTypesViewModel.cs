using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkUI.WPF;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using TombLib.Updates;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF.Controls.FileTypes;

/// <summary>
/// The state of the page "File types" that the options of every tool of the suite share: the file types of the suite (<c>.prj2</c>, <c>.wad2</c>, <c>.trproj</c>), the program
/// that opens each for the current user now, whether that is this copy, and the action that gives the ticked types to this copy.
/// </summary>
/// <remarks>
/// <para>
/// Windows opens a file type with one program per user, and several copies of the suite can exist on a machine (an install, a build folder, an older copy). The action writes below the
/// registry of the current user and needs no administrator rights. It acts when it is invoked and not on Apply or OK, because it is a command and not a setting, so Cancel does not undo it.
/// </para>
/// <para>The statuses are read when <see cref="RefreshCommand"/> runs (the view runs it when it is shown), not when the model is created.</para>
/// </remarks>
public sealed partial class FileTypesViewModel : ObservableObject
{
    private readonly IFileTypesService _service;
    private readonly ILocalizationService _localization;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    private string _resultMessage = string.Empty;

    [ObservableProperty]
    private StatusSeverity _resultSeverity = StatusSeverity.Information;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileTypesViewModel"/> class.
    /// </summary>
    /// <param name="service">The file types of the current user.</param>
    /// <param name="localization">
    /// An instance of the localization service for the page alone (the service is registered as transient): the model keys it to <c>FileTypes</c> of <c>TombLib.json</c> through
    /// <see cref="ILocalizationService.WithKeysFor"/>, which changes the instance it is given, so an instance that the options window also uses would lose the keys of the window.
    /// </param>
    public FileTypesViewModel(IFileTypesService service, ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(localization);

        _service = service;
        _localization = localization.WithKeysFor(this);
    }

    /// <summary>
    /// Gets the file types of the suite, in the order they are listed.
    /// </summary>
    public ObservableCollection<FileTypeItemViewModel> Items { get; } = [];

    /// <summary>
    /// Gets a value indicating whether <see cref="ResultMessage"/> has something to say about the last action.
    /// </summary>
    public bool HasResult
        => ResultMessage.Length > 0;

    /// <summary>
    /// Reads the program that opens each file type again, and ticks the types that this copy does not open. The message of the last action goes away.
    /// </summary>
    [RelayCommand]
    public void Refresh()
    {
        ResultMessage = string.Empty;

        Load();
    }

    private bool CanUseThisCopy()
        => Items.Any(static item => item.IsSelected && item.IsAvailable);

    /// <summary>
    /// Registers this copy of the suite as the program that opens the ticked file types, and reads the programs again. The message says what became of each type.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanUseThisCopy))]
    private void UseThisCopy()
    {
        string[] extensions = [.. Items.Where(static item => item.IsSelected && item.IsAvailable).Select(static item => item.Extension)];
        var outcomes = _service.Register(extensions);

        Load();

        ResultSeverity = outcomes.All(static outcome => outcome.IsInEffect) ? StatusSeverity.Success : StatusSeverity.Warning;
        ResultMessage = string.Join(Environment.NewLine, outcomes.Select(Describe));
    }

    private string Describe(SuiteFileTypeOutcome outcome)
        => outcome.Result switch
        {
            SuiteFileTypeResult.Registered => _localization.Format("Registered", outcome.Extension),
            SuiteFileTypeResult.AlreadyRegistered => _localization.Format("AlreadyRegistered", outcome.Extension),
            SuiteFileTypeResult.ProgramMissing => _localization.Format("ProgramMissing", outcome.Extension),
            _ => _localization.Format("Failed", outcome.Extension, outcome.Detail ?? string.Empty)
        };

    private void Load()
    {
        foreach (FileTypeItemViewModel item in Items)
            item.PropertyChanged -= HandleItemChanged;

        Items.Clear();

        foreach (var status in _service.GetStatuses())
        {
            var item = new FileTypeItemViewModel(status, _localization);

            item.PropertyChanged += HandleItemChanged;
            Items.Add(item);
        }

        UseThisCopyCommand.NotifyCanExecuteChanged();
    }

    private void HandleItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FileTypeItemViewModel.IsSelected))
            UseThisCopyCommand.NotifyCanExecuteChanged();
    }
}
