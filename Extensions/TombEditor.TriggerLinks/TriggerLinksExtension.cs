using System.Threading;
using TombEditor.Extensions;
using TombLib.Extensions;

namespace TombEditor.TriggerLinks;

/// <summary>
/// Draws arrows from triggers to the objects that they act on. Nothing is read or drawn while its command is off, or while nothing with a link can be selected.
/// </summary>
public sealed class TriggerLinksExtension : IExtension
{
    private readonly IExtensionTexts _texts;
    private readonly LinkOptions _options;
    private readonly LinkView _view;

    /// <summary>
    /// Initializes a new instance of the <see cref="TriggerLinksExtension"/> class.
    /// </summary>
    /// <param name="program">Tells when the user can work.</param>
    /// <param name="options">Keeps what the user has set.</param>
    /// <param name="texts">The texts of the extension.</param>
    /// <param name="level">The open level.</param>
    /// <param name="eventSets">The event sets of the level.</param>
    /// <param name="selection">What is selected in it.</param>
    /// <param name="modes">The mode of the 3D view.</param>
    /// <param name="colors">The colors of the 3D view.</param>
    /// <param name="marks">Shows the lines.</param>
    public TriggerLinksExtension(
        IProgram program, IExtensionOptions options, IExtensionTexts texts, IOpenLevel level, ILevelEventSets eventSets, ILevelSelection selection, ILevelModes modes, ILevelColors colors, ILevelMarks marks)
    {
        _texts = texts;
        _options = new LinkOptions(options, texts);
        _view = new LinkView(level, new LevelFollower(level, eventSets), selection, modes, colors, marks, _options, program.CancellationToken);
        program.Ready += _ => _view.StartAsync();
    }

    /// <summary>Gets what shows the links.</summary>
    internal LinkView View => _view;

    /// <summary>Gets the options of the user.</summary>
    internal LinkOptions Options => _options;

    /// <inheritdoc />
    public void Register(IExtensionRegistration registration)
    {
        foreach (ExtensionOption option in _options.All)
            registration.Add(option);

        registration.Add(new ExtensionCommand("draw", _texts["draw"], _ => _options.ToggleAsync())
        {
            Description = _texts["drawDescription"],
            Icon = "Icons/links.png",
            IsChecked = () => _options.IsOn
        });
    }
}
