using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The page "Extensions" of the options: the extensions in the folder of the extensions, which of them are turned on, and the options of the ones that run.
/// </summary>
/// <remarks>
/// The switches are stored with the other options, by OK and Apply. They count from the next start on, which the page says as soon as they differ from what the program started with.
/// </remarks>
public sealed partial class ExtensionsViewModel : ObservableObject
{
    private readonly ExtensionHost _host;
    private readonly ExtensionStatusItems _statusItems;
    private readonly ILocalizationService _text;
    private readonly ExtensionLinkTexts _linkTexts;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFolderError))]
    private string _folderError = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionsViewModel"/> class.
    /// </summary>
    /// <param name="host">The extensions of the program.</param>
    /// <param name="program">Names the program in the texts of the page.</param>
    /// <param name="statusItems">What the extensions show in the status bar.</param>
    /// <param name="text">An instance of the language service for the page alone, because the page sets its keys, or <see langword="null"/> for a new one.</param>
    public ExtensionsViewModel(ExtensionHost host, ExtensionProgram program, ExtensionStatusItems statusItems, ILocalizationService? text = null)
    {
        _host = host;
        _statusItems = statusItems;
        _text = (text ?? new LocalizationService()).WithKeysFor(this);
        _linkTexts = new ExtensionLinkTexts(_text, program.Name);

        Options = new ExtensionOptionsViewModel(host.Running);
        Description = _text.Format("Description", program.Name);
        RestartNotice = _text.Format("NeedsRestart", program.Name);

        Load();
    }

    /// <summary>Gets what extensions are and whom to trust.</summary>
    public string Description { get; }

    /// <summary>Gets what the page says while <see cref="NeedsRestart"/> is set.</summary>
    public string RestartNotice { get; }

    /// <summary>Gets the options of the extensions that run.</summary>
    public ExtensionOptionsViewModel Options { get; }

    /// <summary>Gets the extensions by name.</summary>
    public ObservableCollection<ExtensionItemViewModel> Items { get; } = [];

    /// <summary>Gets a value indicating whether <see cref="FolderError"/> has something to say.</summary>
    public bool HasFolderError => FolderError.Length > 0;

    /// <summary>Gets a value indicating whether there are no extensions.</summary>
    public bool IsEmpty => Items.Count == 0;

    /// <summary>Gets a value indicating whether other extensions would start than those that run, so the program has to start again.</summary>
    public bool NeedsRestart
        => Items.Any(item => item.WillStart != _host.Running.Any(running => running.Manifest.Id == item.Id));

    /// <summary>
    /// Gets what a search in the options finds the page by: its label, the extensions and the titles of their options.
    /// </summary>
    /// <param name="label">The label of the page.</param>
    /// <returns>The texts, one in each line.</returns>
    public string GetSearchText(string label)
        => string.Join('\n', Items.Select(static item => item.Name).Concat(Options.Groups.SelectMany(static group => group.Rows).Select(static row => row.Title)).Prepend(label));

    /// <summary>
    /// Gets the ids of the extensions that are turned on, as <see cref="IExtensionSettings.TurnedOn"/> stores them. An extension that is not in the folder now keeps its place.
    /// </summary>
    /// <param name="stored">The ids that are stored now.</param>
    /// <returns>The ids.</returns>
    public IReadOnlyList<string> GetTurnedOn(IReadOnlyList<string> stored)
    {
        IEnumerable<string> absent = stored.Where(id => !Items.Any(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase)));

        return [.. absent, .. Items.Where(static item => item.IsTurnedOn).Select(static item => item.Id).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// Gets the ids of the extensions whose item in the status bar is hidden, as <see cref="IExtensionSettings.HiddenStatusItems"/> stores them. An extension without a choice on the page keeps its place.
    /// </summary>
    /// <param name="stored">The ids that are stored now.</param>
    /// <returns>The ids.</returns>
    public IReadOnlyList<string> GetHiddenStatusItems(IReadOnlyList<string> stored)
    {
        ExtensionItemViewModel[] choices = [.. Items.Where(static item => item.HasStatusItem)];
        IEnumerable<string> others = stored.Where(id => !choices.Any(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase)));

        return [.. others, .. choices.Where(static item => !item.IsInStatusBar).Select(static item => item.Id).OfType<string>()];
    }

    /// <summary>Looks into the folder of the extensions again. The switches show what is stored.</summary>
    [RelayCommand]
    private void Refresh()
    {
        _host.Find();
        Load();
    }

    /// <summary>Opens the folder of the extensions, which is made when it is not there.</summary>
    [RelayCommand]
    private void OpenFolder()
    {
        FolderError = string.Empty;

        try
        {
            Directory.CreateDirectory(_host.Folder);
            ShellLauncher.Open(_host.Folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            FolderError = _text.Format("OpenFolderFailed", exception.Message);
        }
    }

    private void Load()
    {
        // The user finds the same sections open after a refresh.
        Dictionary<string, bool> wasOpen = Items.ToDictionary(static item => item.Folder, static item => item.IsOpen);

        foreach (ExtensionItemViewModel item in Items)
            item.PropertyChanged -= HandleItemChanged;

        Items.Clear();

        foreach (FoundExtension extension in _host.Found)
        {
            ExtensionItemViewModel item = CreateItem(extension);

            if (wasOpen.TryGetValue(extension.Folder, out bool isOpen))
                item.IsOpen = isOpen;

            item.PropertyChanged += HandleItemChanged;
            Items.Add(item);
        }

        ShowLinks();
        OnPropertyChanged(nameof(IsEmpty));
    }

    // The page answers for the switches as they are now, also before they are stored.
    private void ShowLinks()
    {
        var links = new ExtensionLinks([.. Items.Select(static item => item.Extension)], GetState);

        foreach (ExtensionItemViewModel item in Items)
            item.ShowLinks(links, _linkTexts);

        OnPropertyChanged(nameof(NeedsRestart));
    }

    private ExtensionState GetState(FoundExtension extension)
    {
        if (Items.Any(item => item.Extension == extension && item.IsTurnedOn))
            return ExtensionState.TurnedOn;

        return _host.GetState(extension) is ExtensionState.Failed ? ExtensionState.Failed : ExtensionState.TurnedOff;
    }

    private ExtensionItemViewModel CreateItem(FoundExtension extension)
    {
        RunningExtension? running = _host.Running.FirstOrDefault(candidate => candidate.Folder == extension.Folder);
        ExtensionOptionForm? options = Options.Groups.FirstOrDefault(group => group.Extension == running)?.Form;

        string? id = extension.Manifest?.Id;

        return new ExtensionItemViewModel(extension, _host.IsTurnedOn(extension), FindProblem(extension), running, options, _text)
        {
            HasStatusItem = id is not null && _statusItems.HasItem(id),
            IsInStatusBar = id is not null && !_statusItems.IsHidden(id)
        };
    }

    // An extension that failed is turned off, and the page keeps the reason until the next start.
    private string? FindProblem(FoundExtension extension)
        => extension.Problem ?? _host.Failures.FirstOrDefault(failure => failure.Extension.Folder == extension.Folder)?.Reason;

    private void HandleItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ExtensionItemViewModel.IsTurnedOn))
            ShowLinks();
    }
}
