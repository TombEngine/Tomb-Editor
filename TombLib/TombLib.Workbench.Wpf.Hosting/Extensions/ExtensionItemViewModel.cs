using CommunityToolkit.Mvvm.ComponentModel;
using System.Linq;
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

    [ObservableProperty]
    private bool _isInStatusBar;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem), nameof(HasOptionsNote))]
    private string _problem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUsersNote))]
    private string _usersNote = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLinksNote))]
    private string _linksNote = string.Empty;

    private readonly string _ownProblem;
    private bool _hadWarning;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionItemViewModel"/> class.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="isTurnedOn">Whether it is turned on in the settings.</param>
    /// <param name="problem">What is wrong with it apart from the extensions that it uses, or <see langword="null"/>.</param>
    /// <param name="running">The extension while it runs, or <see langword="null"/>.</param>
    /// <param name="options">Its options, or <see langword="null"/> when it does not run or has none.</param>
    /// <param name="text">The language of the user, with the keys of the page.</param>
    public ExtensionItemViewModel(FoundExtension extension, bool isTurnedOn, string? problem, RunningExtension? running, ExtensionOptionForm? options, ILocalizationService text)
    {
        _isTurnedOn = isTurnedOn;
        _ownProblem = _problem = problem ?? string.Empty;
        Extension = extension;
        Id = extension.Manifest?.Id;
        Name = extension.Name;
        Folder = extension.Folder;
        Options = options;
        SwitchText = text.Format("TurnOn", extension.Name);

        if (options is null)
            OptionsNote = text[running is null ? "OptionsWhileRunning" : "NoOptions"];

        if (extension.IsRemoved)
            ChangeNote = text["IsRemoved"];
        else if (extension.NextVersion is { } version)
            ChangeNote = text.Format("IsReplaced", version);

        if (extension.Manifest is { } manifest)
        {
            Details = manifest.Author.Length > 0 ? text.Format("VersionAndAuthor", manifest.Version, manifest.Author) : text.Format("Version", manifest.Version);
            Description = manifest.Description;
        }
    }

    /// <summary>Gets the extension as it was found on the disk.</summary>
    public FoundExtension Extension { get; }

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

    /// <summary>Gets why there are no options to show; empty when there are some.</summary>
    public string OptionsNote { get; } = string.Empty;

    /// <summary>Gets a value indicating whether the user can choose about its item in the status bar: it has shown one, or the user has hidden it.</summary>
    public bool HasStatusItem { get; init; }

    /// <summary>Gets a value indicating whether <see cref="OptionsNote"/> has something to say. A problem already says why there is nothing to set.</summary>
    public bool HasOptionsNote => OptionsNote.Length > 0 && !HasProblem;

    /// <summary>Gets the full path of its folder.</summary>
    public string Folder { get; }

    /// <summary>Gets a value indicating whether <see cref="Problem"/> has something to say: why it does not run, or would not when it is turned on.</summary>
    public bool HasProblem => Problem.Length > 0;

    /// <summary>Gets a value indicating whether the log of the program says more about a failure of it in this run.</summary>
    public bool HasLog { get; init; }

    /// <summary>Gets a value indicating whether <see cref="UsersNote"/> has something to say: which extensions do not start because this one does not.</summary>
    public bool HasUsersNote => UsersNote.Length > 0;

    /// <summary>Gets a value indicating whether <see cref="LinksNote"/> has something to say: which others it could work with, but does not need.</summary>
    public bool HasLinksNote => LinksNote.Length > 0;

    /// <summary>Gets what the next start does with it: replace it by another version or remove it. Empty when nothing waits.</summary>
    public string ChangeNote { get; } = string.Empty;

    /// <summary>Gets a value indicating whether <see cref="ChangeNote"/> has something to say.</summary>
    public bool HasChange => ChangeNote.Length > 0;

    /// <summary>Gets a value indicating whether the user can remove it.</summary>
    public bool CanRemove => !Extension.IsRemoved && !Extension.IsForThisRun && !Extension.IsSupplied;

    /// <summary>Gets a value indicating whether it runs after the next start of the program.</summary>
    public bool WillStart => IsTurnedOn && !HasProblem && !Extension.IsRemoved;

    /// <summary>Gets a value indicating whether <see cref="Description"/> has something to say.</summary>
    public bool HasDescription => Description.Length > 0;

    /// <summary>Gets a value indicating whether the user can turn it on or off. One with a problem can still be turned off.</summary>
    public bool CanSwitch => Id is not null && !Extension.IsRemoved && !Extension.IsForThisRun;

    /// <summary>
    /// Shows how it depends on the other extensions, as they are switched now. The section opens for a new warning, so it is in sight.
    /// </summary>
    /// <param name="links">The extensions of the page.</param>
    /// <param name="texts">Says it in the language of the user.</param>
    internal void ShowLinks(ExtensionLinks links, ExtensionLinkTexts texts)
    {
        ILookup<bool, ExtensionLinkProblem> problems = links.FindProblems(Extension).ToLookup(static problem => problem.KeepsFromStarting);
        bool hasOwnProblem = _ownProblem.Length > 0;

        Problem = hasOwnProblem ? _ownProblem : texts.Describe(problems[true]);
        LinksNote = HasProblem ? string.Empty : texts.Describe(problems[false]);
        UsersNote = hasOwnProblem || !IsTurnedOn ? texts.DescribeUsers(Extension, links.FindThoseThatNeed(Extension)) : string.Empty;

        // An extension that is off needs nothing yet, so its section stays as it is.
        bool hasWarning = hasOwnProblem || (HasProblem && IsTurnedOn) || HasUsersNote;

        if (hasWarning && !_hadWarning)
            IsOpen = true;

        _hadWarning = hasWarning;
    }
}
