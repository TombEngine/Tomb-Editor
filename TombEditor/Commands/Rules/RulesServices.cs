#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Commands.Spatial;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombEditor.Commands.Rules;

/// <summary>
/// The cores of the Rules group (see <see cref="IRulesServices"/>). The service belongs to one level session.
/// </summary>
/// <param name="session">The level session whose level the cores read and change.</param>
/// <param name="history">The undo history of the level, which takes the changes of its settings.</param>
public sealed class RulesServices(LevelSession session, EditorUndoManager history) : IRulesServices
{
    /// <inheritdoc />
    public RulesAnswer Get()
    {
        LevelSettings settings = session.Level.Settings;
        TRVersion.Game game = settings.GameVersion;

        var answer = new RulesAnswer(
            game,
            MovementLimits.Of(MovementProfile.Of(settings)),
            MovementProfile.IsDefaultOf(settings),
            MovementLimits.Of(MovementProfile.Default.ForGame(game)),
            settings.Engine.Sectors.HeightGrain,
            EngineDiagonalSteps.Of(settings.Engine.Sectors),
            JumpNumbers.Default,
            EngineMoves.Of(settings),
            TriangleRules.Of(settings),
            EngineLimitsInfo.Of(settings.Engine.Limits),
            string.Empty);

        return answer with { Fingerprint = QueryFingerprint.Of(answer) };
    }

    /// <inheritdoc />
    public MovementResult SetMovement(SetMovementArguments arguments)
    {
        if (arguments == new SetMovementArguments())
            throw new CommandInvalidArgumentsException("Give at least one limit to change.");

        LevelSettings settings = session.Level.Settings;

        bool? crawls = ChooseCrawling(settings, arguments);

        // The values are judged as the level uses them, so the crawl height that a level without crawling ignores does not count.
        MovementProfile profile = Apply(settings.MovementProfile, arguments);
        IReadOnlyList<string> problems = profile.ForGame(settings.GameVersion, crawls).FindProblems();

        if (problems.Count > 0)
            throw new CommandInvalidArgumentsException(string.Join(" ", problems));

        return Change(profile, crawls);
    }

    /// <inheritdoc />
    public MovementResult ResetMovement()
        => Change(MovementProfile.Default, null);

    /// <inheritdoc />
    public OnlySquaresResult SetOnlySquares(SetOnlySquaresArguments arguments)
    {
        LevelSettings settings = session.Level.Settings;

        if (!settings.Engine.Sectors.HasTriangles)
        {
            throw new CommandRefusedException(
                $"{settings.Engine.Name} has no triangles in its collision, so agents make none in its levels and there is nothing to set.", PopupType.Info);
        }

        bool changed = arguments.OnlySquares != settings.OnlySquareSurfaces;

        if (changed)
            Replace(replacement => replacement.OnlySquareSurfaces = arguments.OnlySquares);

        RulesAnswer rules = Get();

        return new OnlySquaresResult(changed, rules.Triangles, rules.Fingerprint);
    }

    // What the level stores about crawling after the change, once it is sure that the arguments fit the engine and each other.
    private static bool? ChooseCrawling(LevelSettings settings, SetMovementArguments arguments)
    {
        LaraRules lara = settings.Engine.Lara;

        if (!lara.CanCrawl)
        {
            if (arguments.Crawl is true || arguments.CrawlHeight is not null)
                throw new CommandRefusedException($"{settings.Engine.Name} has no crawling. Leave crawl and crawlHeight out.", PopupType.Info);

            return settings.LaraCanCrawl;
        }

        if (arguments is { Crawl: true, CrawlHeight: 0 })
            throw new CommandInvalidArgumentsException("A crawl height of 0 means that Lara never crawls. Give a height, or leave crawlHeight out.");

        bool? crawls = arguments.Crawl is { } chosen ? lara.ChoiceOf(chosen) : settings.LaraCanCrawl;

        if (arguments.CrawlHeight is not null && !lara.Crawls(crawls))
        {
            throw new CommandRefusedException(
                "The box \"Lara can crawl\" of the level settings is not ticked, so the level has no crawl height. Leave crawlHeight out, or give crawl: true with it when the user asked for crawling.",
                PopupType.Info);
        }

        return crawls;
    }

    // Every given limit over the current profile. Crawling that is switched on needs a height, which a level that never crawls has not.
    private static MovementProfile Apply(MovementProfile profile, SetMovementArguments arguments)
    {
        if (arguments.Crawl is true && !profile.CanCrawl)
            profile = profile with { CrawlHeight = MovementProfile.Default.CrawlHeight };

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

    // Puts the movement limits into the level settings, unless the level has them already.
    private MovementResult Change(MovementProfile profile, bool? crawls)
    {
        LevelSettings settings = session.Level.Settings;
        List<string> changed = Differences(settings.MovementProfile, profile);

        if (crawls != settings.LaraCanCrawl)
            changed.Insert(0, "crawl");

        if (changed.Count > 0)
        {
            Replace(replacement =>
            {
                replacement.MovementProfile = profile;
                replacement.LaraCanCrawl = crawls;
            });
        }

        // The answer of rules.get after the change, so the fingerprint is the one that rules.get gives now.
        RulesAnswer rules = Get();

        return new MovementResult(changed, rules.Movement, rules.MovementIsDefault, rules.Fingerprint);
    }

    // Changes the level settings as one undo step.
    private void Replace(Action<LevelSettings> change)
    {
        if (!history.EnsureNoResourceChangePending())
            throw new CommandRefusedException("A level resource is still being reloaded; try again when it finishes.", PopupType.Info);

        LevelSettings replacement = session.Level.Settings.Clone();

        change(replacement);
        history.UpdateLevelSettingsWithUndo(replacement);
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
