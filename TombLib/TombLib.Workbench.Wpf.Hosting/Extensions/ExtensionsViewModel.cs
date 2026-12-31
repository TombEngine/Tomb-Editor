using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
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
    private readonly ExtensionStatusItems _statusItems;
    private readonly ILocalizationService _text;
    private readonly ExtensionLinkTexts _linkTexts;
    private readonly ExtensionInstaller _installer;
    private readonly ExtensionInstallDialogs _installDialogs;
    private readonly ExtensionStartMarks _marks;
    private readonly ExtensionButtons _buttons;
    private readonly string _programName;

    private bool _isFollowing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _error = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    private string _notice = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionsViewModel"/> class.
    /// </summary>
    /// <param name="host">The extensions of the program.</param>
    /// <param name="program">Names the program in the texts of the page.</param>
    /// <param name="statusItems">What the extensions show in the status bar.</param>
    /// <param name="settings">Keeps the options of the extensions, which an extension can change while the page is shown.</param>
    /// <param name="buttons">Runs the buttons among the options.</param>
    /// <param name="installer">Installs and removes extensions.</param>
    /// <param name="installDialogs">Asks the user before.</param>
    /// <param name="marks">Knows which extensions ended the program while they started.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to show such a change at once.</param>
    /// <param name="text">An instance of the language service for the page alone, because the page sets its keys, or <see langword="null"/> for a new one.</param>
    /// <param name="colorPicker">Shows the color picker of the program, or <see langword="null"/> for one that keeps no colors of the user.</param>
    public ExtensionsViewModel(
        ExtensionHost host, ExtensionProgram program, ExtensionStatusItems statusItems, IExtensionSettings settings, ExtensionButtons buttons, ExtensionInstaller installer, ExtensionInstallDialogs installDialogs,
        ExtensionStartMarks marks, IUiDispatcher? dispatcher = null, ILocalizationService? text = null, IColorPickerService? colorPicker = null)
    {
        _host = host;
        _statusItems = statusItems;
        _settings = settings;
        _dispatcher = dispatcher;
        _installer = installer;
        _installDialogs = installDialogs;
        _marks = marks;
        _buttons = buttons;
        _programName = program.Name;
        _text = (text ?? new LocalizationService()).WithKeysFor(this);
        _linkTexts = new ExtensionLinkTexts(_text, program.Name);

        Options = new ExtensionOptionsViewModel(host.Running, colorPicker);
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

    /// <summary>Gets a value indicating whether <see cref="Notice"/> has something to say: what the last button of the page did.</summary>
    public bool HasNotice => Notice.Length > 0;

    /// <summary>Gets a value indicating whether there are no extensions.</summary>
    public bool IsEmpty => Items.Count == 0;

    /// <summary>Gets a value indicating whether the next start makes a difference: other extensions would start than those that run, or one is replaced or removed.</summary>
    public bool NeedsRestart
        => Items.Where(static item => !item.Extension.IsForThisRun).Any(item => item.HasChange || item.WillStart != _host.Running.Any(running => running.Manifest.Id == item.Id));

    private IEnumerable<IExtensionSettings> AllSettings => _host.Running.Select(static extension => extension.RunSettings).OfType<IExtensionSettings>().Prepend(_settings);

    /// <summary>Shows the options as they are now, and follows the extensions that change them until <see cref="EndFollow"/>. It is called when the page comes into view.</summary>
    public void BeginFollow()
    {
        if (!_isFollowing)
        {
            foreach (IExtensionSettings settings in AllSettings)
                settings.OptionsChanged += HandleOptionsChanged;
        }

        _isFollowing = true;
        Options.Show(_settings.Options);
        Options.LoadEntries();
    }

    /// <summary>Shows the buttons whose work goes on since an earlier page. It is called when the window of the page has become modal, since what such a button asks opens over the window that is modal then.</summary>
    public void JoinRunningButtons()
        => Options.ShowRunningButtons(_buttons);

    /// <summary>Follows the extensions no longer. It is called when the page goes out of view.</summary>
    public void EndFollow()
    {
        foreach (IExtensionSettings settings in AllSettings)
            settings.OptionsChanged -= HandleOptionsChanged;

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
        // One of the command line stands in for the installed one, whose switch stays as it is.
        ExtensionItemViewModel[] installed = [.. Items.Where(static item => !item.Extension.IsForThisRun)];
        IEnumerable<string> absent = stored.Where(id => !installed.Any(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase)));

        return [.. absent, .. installed.Where(static item => item.IsTurnedOn).Select(static item => item.Id).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];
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

    /// <summary>Installs an extension from a file that the user picks. The user sees what it holds before anything is written.</summary>
    [RelayCommand]
    private async Task InstallAsync()
    {
        if (_installDialogs.PickFile() is not { } file)
            return;

        await ChangeAsync("InstallFailed", async () =>
        {
            using ExtensionPackage package = await Task.Run(() => _installer.Open(file));

            if (!await _installDialogs.ConfirmInstallAsync(package, _installer.FindInstalled(package)))
                return null;

            bool isNew = _installer.FindInstalled(package) is null;
            bool isThere = await Task.Run(() => _installer.Install(package, _host.Running));
            string name = ExtensionInstallDialogs.Clean(package.Manifest.Name);

            if (!isThere)
                return _text.Format("InstalledLater", name, package.Manifest.Version);

            if (!package.Programs.Contains(_host.ProgramId))
                return _text.Format("InstalledElsewhere", name, _programName, ExtensionInstallDialogs.GetPrograms(package));

            return _text.Format(isNew ? "InstalledNew" : "InstalledUpdate", name, package.Manifest.Version);
        });
    }

    /// <summary>Has the next start remove an extension, after a question.</summary>
    [RelayCommand]
    private Task RemoveAsync(ExtensionItemViewModel item)
        => ChangeAsync("RemoveFailed", async () =>
        {
            if (await _installDialogs.ConfirmRemoveAsync(item.Extension, _installer.HasData(item.Extension)) is { } withData)
                _installer.Remove(item.Extension, withData);

            return null;
        });

    /// <summary>Takes back what waits for the next start.</summary>
    [RelayCommand]
    private Task UndoChangeAsync(ExtensionItemViewModel item)
        => ChangeAsync("RemoveFailed", () =>
        {
            _installer.Undo(item.Extension);

            return Task.FromResult<string?>(null);
        });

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

    /// <summary>Has the next start try an extension again that ended the program while it started.</summary>
    [RelayCommand]
    private Task TryAgainAsync(ExtensionItemViewModel item)
        => ChangeAsync("RemoveFailed", () =>
        {
            _marks.Unblock(item.Extension);

            return Task.FromResult<string?>(null);
        });

    // The other switches stay as the user has left them, also those that are not stored yet.
    private async Task ChangeAsync(string failure, Func<Task<string?>> change)
    {
        Error = Notice = string.Empty;

        try
        {
            Notice = await change() ?? string.Empty;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Error = _text.Format(failure, exception.Message);
        }

        Dictionary<string, (bool IsTurnedOn, bool IsInStatusBar)> switches = Items.ToDictionary(static item => item.Folder, static item => (item.IsTurnedOn, item.IsInStatusBar));

        _host.Find();
        Load();

        foreach (ExtensionItemViewModel item in Items)
        {
            if (switches.TryGetValue(item.Folder, out (bool IsTurnedOn, bool IsInStatusBar) old))
                (item.IsTurnedOn, item.IsInStatusBar) = old;
        }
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
        Error = Notice = string.Empty;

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
        if (Items.Any(item => item.Extension == extension && item.IsTurnedOn && !extension.IsRemoved))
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
            IsInStatusBar = id is not null && !_statusItems.IsHidden(id),
            HasLog = _host.HasFailed(extension) && File.Exists(_host.LogFile)
        };
    }

    // An extension that failed is turned off, and the page keeps the reason until the next start.
    private string? FindProblem(FoundExtension extension)
        => extension.IsBlocked ? _text.Format("IsBlocked", _programName) : extension.Problem ?? _host.Failures.FirstOrDefault(failure => failure.Extension.Folder == extension.Folder)?.Reason;

    private void HandleItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ExtensionItemViewModel.IsTurnedOn))
            ShowLinks();
    }
}
