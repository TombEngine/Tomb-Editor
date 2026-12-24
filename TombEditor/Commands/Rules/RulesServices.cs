#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Commands.Spatial;
using TombEditor.Composition;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.Rules;

/// <summary>
/// The cores of the Rules group (see <see cref="IRulesServices"/>). The service holds no state: it reads the level of the editor when a core runs.
/// </summary>
/// <param name="editor">Gives the editor whose level the cores read and change.</param>
public sealed class RulesServices(EditorAccessor editor) : IRulesServices
{
    private Editor Current
        => editor.Current;

    /// <inheritdoc />
    public RulesAnswer Get()
    {
        LevelSettings settings = Current.Level.Settings;
        TRVersion.Game game = settings.GameVersion;

        var answer = new RulesAnswer(
            game,
            MovementLimits.Of(settings.MovementProfile.ForGame(game)),
            settings.MovementProfile == MovementProfile.Default,
            MovementLimits.Of(MovementProfile.Default.ForGame(game)),
            settings.Engine.Sectors.HeightGrain,
            EngineDiagonalSteps.Of(settings.Engine.Sectors),
            JumpNumbers.Default,
            EngineMoves.Of(game),
            EngineLimitsInfo.Of(settings.Engine.Limits),
            string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    /// <inheritdoc />
    public MovementResult SetMovement(SetMovementArguments arguments)
    {
        if (arguments == new SetMovementArguments())
            throw new CommandInvalidArgumentsException("Give at least one limit to change.");

        LevelSettings settings = Current.Level.Settings;

        if (arguments.CrawlHeight is not null && !settings.Engine.Lara.StartsWithCrawling)
        {
            string reason = settings.Engine.Lara.CanCrawl
                ? $"Lara can crawl in {settings.GameVersion}, but a level for it is judged without crawling, because a player can switch it off"
                : $"The engine of {settings.GameVersion} has no crawling";

            throw new CommandRefusedException(reason + ", so the level has no crawl height. Leave crawlHeight out.", PopupType.Info);
        }

        // The values are judged as the level uses them, so the crawl height that a level without crawling ignores does not count.
        MovementProfile profile = Apply(settings.MovementProfile, arguments);
        IReadOnlyList<string> problems = profile.ForGame(settings.GameVersion).FindProblems();

        if (problems.Count > 0)
            throw new CommandInvalidArgumentsException(string.Join(" ", problems));

        return Change(profile);
    }

    /// <inheritdoc />
    public MovementResult ResetMovement()
        => Change(MovementProfile.Default);

    // Every given limit over the current profile.
    private static MovementProfile Apply(MovementProfile profile, SetMovementArguments arguments)
    {
        return new MovementProfile(
            arguments.StepHeight ?? profile.StepHeight,
            arguments.ClimbHeight ?? profile.ClimbHeight,
            arguments.CrawlHeight ?? profile.CrawlHeight,
            arguments.Headroom ?? profile.Headroom,
            arguments.SwimHeight ?? profile.SwimHeight,
            arguments.SafeDropHeight ?? profile.SafeDropHeight,
            arguments.WaterExitHeight ?? profile.WaterExitHeight,
            arguments.LandingGap ?? profile.LandingGap,
            arguments.GrabGap ?? profile.GrabGap,
            arguments.JumpLandingRise ?? profile.JumpLandingRise,
            arguments.JumpGrabRise ?? profile.JumpGrabRise);
    }

    // Puts a profile into the level settings as one undo step of the settings, and none when the level has it already.
    private MovementResult Change(MovementProfile profile)
    {
        Editor current = Current;
        LevelSettings settings = current.Level.Settings;
        List<string> changed = Differences(settings.MovementProfile, profile);

        if (changed.Count > 0)
        {
            if (!current.EnsureNoResourceChangePending())
                throw new CommandRefusedException("A level resource is still being reloaded; try again when it finishes.", PopupType.Info);

            LevelSettings replacement = settings.Clone();

            replacement.MovementProfile = profile;
            current.UpdateLevelSettingsWithUndo(replacement);
        }

        // The answer of rules.get after the change, so the fingerprint is the one that rules.get gives now.
        RulesAnswer rules = Get();

        return new MovementResult(changed, rules.Movement, rules.MovementIsDefault, rules.Fingerprint);
    }

    private static List<string> Differences(MovementProfile before, MovementProfile after)
    {
        var changed = new List<string>();

        void Compare<T>(string name, T first, T second)
        {
            if (!EqualityComparer<T>.Default.Equals(first, second))
                changed.Add(name);
        }

        Compare("stepHeight", before.StepHeight, after.StepHeight);
        Compare("climbHeight", before.ClimbHeight, after.ClimbHeight);
        Compare("crawlHeight", before.CrawlHeight, after.CrawlHeight);
        Compare("headroom", before.Headroom, after.Headroom);
        Compare("swimHeight", before.SwimHeight, after.SwimHeight);
        Compare("safeDropHeight", before.SafeDropHeight, after.SafeDropHeight);
        Compare("waterExitHeight", before.WaterExitHeight, after.WaterExitHeight);
        Compare("landingGap", before.LandingGap, after.LandingGap);
        Compare("grabGap", before.GrabGap, after.GrabGap);
        Compare("jumpLandingRise", before.JumpLandingRise, after.JumpLandingRise);
        Compare("jumpGrabRise", before.JumpGrabRise, after.JumpGrabRise);

        return changed;
    }
}
