#nullable enable

using Nickelony.Toolkit.Commands;
using System.Linq;
using TombEditor.Composition;
using TombEditor.Services;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The core of the level guide group (see <see cref="ILevelGuideServices"/>). The service holds no state: it reads the game version and the movement setting of the level of the
/// editor when the core runs, and the text from <see cref="LevelBuildingGuide.Embedded"/>.
/// </summary>
/// <param name="editor">Gives the editor whose level the guide follows.</param>
public sealed class LevelGuideServices(EditorAccessor editor) : ILevelGuideServices
{
    // The guide reads only the level, so it takes the editor as the level it holds.
    private ILevelContext Context
        => editor.Current;

    /// <inheritdoc />
    public LevelGuideAnswer Read(LevelGuideArguments arguments)
    {
        LevelSettings settings = Context.Level.Settings;
        MovementProfile profile = settings.MovementProfile.ForGame(settings.GameVersion);
        LevelBuildingGuide guide = LevelBuildingGuide.Embedded;

        string text;

        if (arguments.Section is null)
        {
            text = guide.Render(profile);
        }
        else
        {
            text = guide.RenderSection(arguments.Section, profile)
                ?? throw new CommandInvalidArgumentsException($"The guide has no section {arguments.Section}. Its sections are {string.Join(", ", guide.Sections.Select(static section => section.Id))}.");
        }

        var answer = new LevelGuideAnswer(settings.GameVersion, settings.MovementProfile == MovementProfile.Default, guide.Sections, arguments.Section, text, string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }
}
