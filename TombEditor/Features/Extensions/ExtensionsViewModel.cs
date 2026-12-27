#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using TombEditor.ExtensionHosting;
using TombEditor.Settings;
using TombLib.Utils;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Extensions;

/// <summary>
/// The page "Extensions" of the options: the extensions in the folder of the extensions, and which of them are turned on.
/// </summary>
/// <remarks>
/// The switches are stored with the other options, by OK and Apply. They count from the next start on, which the page says as soon as they differ from what the program started with.
/// </remarks>
public sealed partial class ExtensionsViewModel : ObservableObject
{
    private readonly ExtensionHost _host;
    private readonly ILocalizationService _text;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFolderError))]
    private string _folderError = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionsViewModel"/> class.
    /// </summary>
    /// <param name="host">The extensions of the editor.</param>
    /// <param name="text">An instance of the language service for the page alone, because the page sets its keys, or <see langword="null"/> for a new one.</param>
    public ExtensionsViewModel(ExtensionHost host, ILocalizationService? text = null)
    {
        _host = host;
        _text = (text ?? new LocalizationService()).WithKeysFor(this);

        Options = new ExtensionOptionRows(host.Running);

        Load();
    }

    /// <summary>Gets the options of the extensions that run, which the window shows below the page.</summary>
    public ExtensionOptionRows Options { get; }

    /// <summary>Gets the extensions by name.</summary>
    public ObservableCollection<ExtensionItemViewModel> Items { get; } = [];

    /// <summary>Gets a value indicating whether <see cref="FolderError"/> has something to say.</summary>
    public bool HasFolderError => FolderError.Length > 0;

    /// <summary>Gets a value indicating whether there are no extensions.</summary>
    public bool IsEmpty => Items.Count == 0;

    /// <summary>Gets a value indicating whether other extensions are turned on than those that run, so the editor has to start again.</summary>
    public bool NeedsRestart
        => Items.Any(item => !item.HasProblem && item.IsTurnedOn != _host.Running.Any(running => running.Manifest.Id == item.Id));

    /// <summary>
    /// Gets the ids of the extensions that are turned on, as <see cref="ExtensionSettings.TurnedOn"/> stores them. An extension that is not in the folder now keeps its place.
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
        foreach (ExtensionItemViewModel item in Items)
            item.PropertyChanged -= HandleItemChanged;

        Items.Clear();

        foreach (FoundExtension extension in _host.Found)
        {
            var item = new ExtensionItemViewModel(extension, _host.IsTurnedOn(extension), FindProblem(extension), _text);

            item.PropertyChanged += HandleItemChanged;
            Items.Add(item);
        }

        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(NeedsRestart));
    }

    // An extension that failed is turned off, and the page keeps the reason until the next start.
    private string? FindProblem(FoundExtension extension)
        => extension.Problem ?? _host.Failures.FirstOrDefault(failure => failure.Extension.Folder == extension.Folder)?.Reason;

    private void HandleItemChanged(object? sender, PropertyChangedEventArgs e)
        => OnPropertyChanged(nameof(NeedsRestart));
}
