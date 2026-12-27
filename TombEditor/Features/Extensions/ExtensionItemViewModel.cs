#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using TombEditor.ExtensionHosting;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Extensions;

/// <summary>
/// One extension of the page "Extensions".
/// </summary>
public sealed partial class ExtensionItemViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isTurnedOn;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionItemViewModel"/> class.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="isTurnedOn">Whether it is turned on in the settings.</param>
    /// <param name="problem">Why it does not run, or <see langword="null"/>.</param>
    /// <param name="text">The language of the user, with the keys of the page.</param>
    public ExtensionItemViewModel(FoundExtension extension, bool isTurnedOn, string? problem, ILocalizationService text)
    {
        _isTurnedOn = isTurnedOn;
        Id = extension.Manifest?.Id;
        Name = extension.Name;
        Folder = extension.Folder;
        Problem = problem ?? string.Empty;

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
