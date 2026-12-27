using CommunityToolkit.Mvvm.ComponentModel;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// One extension of the page "Extensions": a section with the switch in its heading, which shows the options when it is open.
/// </summary>
public sealed partial class ExtensionItemViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isTurnedOn;

    [ObservableProperty]
    private bool _isOpen;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionItemViewModel"/> class.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="isTurnedOn">Whether it is turned on in the settings.</param>
    /// <param name="problem">Why it does not run, or <see langword="null"/>.</param>
    /// <param name="running">The extension while it runs, or <see langword="null"/>.</param>
    /// <param name="options">Its options, or <see langword="null"/> when it does not run or has none.</param>
    /// <param name="text">The language of the user, with the keys of the page.</param>
    public ExtensionItemViewModel(FoundExtension extension, bool isTurnedOn, string? problem, RunningExtension? running, ExtensionOptionForm? options, ILocalizationService text)
    {
        _isTurnedOn = isTurnedOn;
        _isOpen = problem is not null;
        Id = extension.Manifest?.Id;
        Name = extension.Name;
        Folder = extension.Folder;
        Problem = problem ?? string.Empty;
        Options = options;
        SwitchText = text.Format("TurnOn", extension.Name);

        // A problem already says why there is nothing to set.
        if (options is null && problem is null)
            OptionsNote = text[running is null ? "OptionsWhileRunning" : "NoOptions"];

        if (extension.Manifest is { } manifest)
        {
            Details = manifest.Author.Length > 0 ? text.Format("VersionAndAuthor", manifest.Version, manifest.Author) : text.Format("Version", manifest.Version);
            Description = manifest.Description;
        }
    }

    /// <summary>Gets the id, or <see langword="null"/> when the description file cannot be used.</summary>
    public string? Id { get; }

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    /// <summary>Gets the version and the author.</summary>
    public string Details { get; } = string.Empty;

    /// <summary>Gets what the extension does.</summary>
    public string Description { get; } = string.Empty;

    /// <summary>Gets what a screen reader calls the switch, which stands beside the name for everybody else.</summary>
    public string SwitchText { get; }

    /// <summary>Gets the options, or <see langword="null"/> when there are none to show.</summary>
    public ExtensionOptionForm? Options { get; }

    /// <summary>Gets why there are no options to show; empty when there are some, or when <see cref="Problem"/> says it.</summary>
    public string OptionsNote { get; } = string.Empty;

    /// <summary>Gets a value indicating whether <see cref="OptionsNote"/> has something to say.</summary>
    public bool HasOptionsNote => OptionsNote.Length > 0;

    /// <summary>Gets the full path of its folder.</summary>
    public string Folder { get; }

    /// <summary>Gets why it does not run; empty when nothing is wrong.</summary>
    public string Problem { get; }

    /// <summary>Gets a value indicating whether <see cref="Problem"/> has something to say.</summary>
    public bool HasProblem => Problem.Length > 0;

    /// <summary>Gets a value indicating whether <see cref="Description"/> has something to say.</summary>
    public bool HasDescription => Description.Length > 0;

    /// <summary>Gets a value indicating whether the user can turn it on or off. One with a problem can still be turned off.</summary>
    public bool CanSwitch => Id is not null;
}
