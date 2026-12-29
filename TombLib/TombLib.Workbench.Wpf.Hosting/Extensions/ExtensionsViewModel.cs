using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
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
    private readonly IExtensionSettings _settings;
    private readonly IUiDispatcher? _dispatcher;
    private readonly ILocalizationService _text;
    private readonly ExtensionLinkTexts _linkTexts;

    private bool _isFollowing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _error = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionsViewModel"/> class.
    /// </summary>
    /// <param name="host">The extensions of the program.</param>
    /// <param name="program">Names the program in the texts of the page.</param>
    /// <param name="settings">Keeps the options of the extensions, which an extension can change while the page is shown.</param>
    /// <param name="buttons">Runs the buttons among the options.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to show such a change at once.</param>
    /// <param name="text">An instance of the language service for the page alone, because the page sets its keys, or <see langword="null"/> for a new one.</param>
    public ExtensionsViewModel(ExtensionHost host, ExtensionProgram program, IExtensionSettings settings, ExtensionButtons buttons, IUiDispatcher? dispatcher = null, ILocalizationService? text = null)
    {
        _host = host;
        _settings = settings;
        _dispatcher = dispatcher;
        _text = (text ?? new LocalizationService()).WithKeysFor(this);
        _linkTexts = new ExtensionLinkTexts(_text, program.Name);

        Options = new ExtensionOptionsViewModel(host.Running);
        Options.ConnectButtons(buttons);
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

    /// <summary>Gets a value indicating whether <see cref="Error"/> has something to say: why the last button of the page did not do its work.</summary>
    public bool HasError => Error.Length > 0;

    /// <summary>Gets a value indicating whether there are no extensions.</summary>
    public bool IsEmpty => Items.Count == 0;

    /// <summary>Gets a value indicating whether other extensions would start than those that run, so the program has to start again.</summary>
    public bool NeedsRestart
        => Items.Any(item => item.WillStart != _host.Running.Any(running => running.Manifest.Id == item.Id));

    /// <summary>Shows the options as they are now, and follows the extensions that change them until <see cref="EndFollow"/>. It is called when the page comes into view.</summary>
    public void BeginFollow()
    {
        if (!_isFollowing)
            _settings.OptionsChanged += HandleOptionsChanged;

        _isFollowing = true;
        Options.Show(_settings.Options);
        Options.LoadEntries();
    }

    /// <summary>Follows the extensions no longer. It is called when the page goes out of view.</summary>
    public void EndFollow()
    {
        _settings.OptionsChanged -= HandleOptionsChanged;
        _isFollowing = false;
    }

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
        => Open(_host.Folder, "OpenFolderFailed", () => Directory.CreateDirectory(_host.Folder));

    /// <summary>Opens the log of the program, where each line of an extension has its id.</summary>
    [RelayCommand]
    private void OpenLog()
    {
        if (_host.LogFile is { } file)
            Open(file, "OpenLogFailed");
    }

    // The settings can tell it in the middle of a write and on any thread.
    private void HandleOptionsChanged()
    {
        if (_dispatcher is null)
            ShowOptions();
        else
            _dispatcher.Post(ShowOptions);

        void ShowOptions()
        {
            if (_isFollowing)
                Options.Show(_settings.Options);
        }
    }

    private void Open(string path, string failure, Action? prepare = null)
    {
        Error = string.Empty;

        try
        {
            prepare?.Invoke();
            ShellLauncher.Open(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            Error = _text.Format(failure, exception.Message);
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

        return new ExtensionItemViewModel(extension, _host.IsTurnedOn(extension), FindProblem(extension), running, options, _text)
        {
            HasLog = _host.HasFailed(extension) && File.Exists(_host.LogFile)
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
