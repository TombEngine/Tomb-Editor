#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.WadValidation;

/// <summary>The checks of the animations of a moveable for <see cref="WadValidator"/>: their frames, their links and state changes, their key frames and their commands.</summary>
internal static class WadAnimationChecks
{
    // The words of a classic key frame before its rotations: the bounding box (6) and the offset (3); TR1 adds the number of rotations.
    private const int ClassicFrameHeaderWords = 9;

    /// <summary>Checks every animation of a moveable.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="version">The game version of the wad.</param>
    /// <param name="problems">The list that the problems are added to.</param>
    public static void Check(WadMoveable moveable, TRVersion.Game version, List<WadProblem> problems)
    {
        for (int index = 0; index < moveable.Animations.Count; index++)
        {
            var animation = moveable.Animations[index];

            CheckFrames(moveable, index, animation, problems);
            CheckNext(moveable, index, animation, problems);
            CheckStateChanges(moveable, index, animation, problems);
            CheckKeyFrames(moveable, index, animation, version, problems);
            CheckCommands(moveable, index, animation, version, problems);
        }
    }

    private static void CheckFrames(WadMoveable moveable, int index, WadAnimation animation, List<WadProblem> problems)
    {
        if (animation.KeyFrames.Count == 0)
        {
            Add(problems, WadProblemSeverity.Error, WadProblemKind.NoKeyFrames, moveable, index,
                "Animation " + index + " has no key frames, so it has no pose to show; the level compilers write it with no frames.");
        }
        else if (WadAnimationRules.IsEndFramePastFrames(animation))
        {
            int frames = animation.GetRealNumberOfFrames();

            Add(problems, WadProblemSeverity.Error, WadProblemKind.EndFramePastFrames, moveable, index,
                "The end frame of animation " + index + " is " + animation.EndFrame + ", but its " + animation.KeyFrames.Count + " key frames at a frame rate of " + animation.FrameRate
                + " make " + frames + " game frames (0 to " + (frames - 1) + "); the level compilers cut it at frame " + (frames - 1) + ".");
        }
    }

    private static void CheckNext(WadMoveable moveable, int index, WadAnimation animation, List<WadProblem> problems)
    {
        int count = moveable.Animations.Count;

        if (WadAnimationRules.IsNextAnimationMissing(animation, count))
        {
            Add(problems, WadProblemSeverity.Error, WadProblemKind.NextAnimationMissing, moveable, index,
                "Animation " + index + " goes on to animation " + animation.NextAnimation + ", but the moveable has " + count + " animations (0 to " + (count - 1)
                + "); the level compilers send it to animation 0 instead.");
            return;
        }

        var next = moveable.Animations[animation.NextAnimation];

        if (WadAnimationRules.IsNextFramePastEnd(animation, next))
        {
            Add(problems, WadProblemSeverity.Error, WadProblemKind.NextFramePastEnd, moveable, index,
                "Animation " + index + " goes on to frame " + animation.NextFrame + " of animation " + animation.NextAnimation + ", whose end frame is " + next.EndFrame
                + "; the game would start in the frames of another animation.");
        }
    }

    private static void CheckStateChanges(WadMoveable moveable, int index, WadAnimation animation, List<WadProblem> problems)
    {
        int count = moveable.Animations.Count;
        int row = 0;

        foreach (var stateChange in animation.StateChanges)
        {
            foreach (var dispatch in stateChange.Dispatches)
            {
                string where = "State change " + row + " of animation " + index + " (state " + stateChange.StateId + ")";

                if (WadAnimationRules.IsHighFramePastFrames(dispatch, animation))
                {
                    AddStateChange(problems, WadProblemKind.StateChangeFramesPastAnimation, moveable, index, row,
                        where + " ends at frame " + dispatch.OutFrame + ", past the " + animation.GetRealNumberOfFrames() + " game frames of the animation.");
                }

                if (WadAnimationRules.IsLowFrameAfterHighFrame(dispatch))
                {
                    AddStateChange(problems, WadProblemKind.StateChangeLowFrameAfterHighFrame, moveable, index, row,
                        where + " starts at frame " + dispatch.InFrame + ", after its end at frame " + dispatch.OutFrame + ", so it never happens.");
                }

                if (WadAnimationRules.IsNextAnimationMissing(dispatch, count))
                {
                    AddStateChange(problems, WadProblemKind.StateChangeNextAnimationMissing, moveable, index, row,
                        where + " goes to animation " + dispatch.NextAnimation + ", but the moveable has " + count + " animations; the level compilers drop it.");
                }
                else if (WadAnimationRules.IsNextFramePastEnd(dispatch, moveable.Animations[dispatch.NextAnimation]))
                {
                    AddStateChange(problems, WadProblemKind.StateChangeNextFramePastEnd, moveable, index, row,
                        where + " goes to frame " + dispatch.NextLowFrame + " of animation " + dispatch.NextAnimation + ", whose end frame is "
                        + moveable.Animations[dispatch.NextAnimation].EndFrame + "; the game would start in the frames of another animation.");
                }

                row++;
            }
        }
    }

    private static void CheckKeyFrames(WadMoveable moveable, int index, WadAnimation animation, TRVersion.Game version, List<WadProblem> problems)
    {
        int bones = moveable.Bones.Count;
        int[] mismatched = [.. animation.KeyFrames.Select(static (frame, position) => (frame, position)).Where(entry => entry.frame.Angles.Count != bones).Select(static entry => entry.position)];

        if (mismatched.Length > 0)
        {
            problems.Add(new WadProblem(
                WadProblemSeverity.Error,
                WadProblemKind.KeyFrameBoneCount,
                moveable.Id,
                mismatched.Length + " key frames of animation " + index + " rotate another number of bones than the " + bones + " of the moveable (key frame "
                + mismatched[0] + " rotates " + animation.KeyFrames[mismatched[0]].Angles.Count + "); the game reads them as the rotations of the wrong bones.")
            {
                Animation = index,
                KeyFrames = mismatched
            });
        }

        if (!EngineSpec.OfOrUnknown(version).Wads.HasKeyFrameLimit || animation.KeyFrames.Count == 0)
            return;

        int longest = animation.KeyFrames.Max(frame => ClassicFrameWords(frame, version));

        if (longest > WadValidator.ClassicMaxFrameWords)
        {
            Add(problems, WadProblemSeverity.Error, WadProblemKind.FrameTooLarge, moveable, index,
                "The key frames of animation " + index + " take up to " + longest + " words in the level file, and " + version + " stores at most " + WadValidator.ClassicMaxFrameWords
                + " per frame, so the level compiler fails; the moveable has too many bones for the game.");
        }
    }

    // The length of a key frame in the classic level formats, measured with the writer of the classic compiler: a rotation about one axis takes one word, others take two.
    private static int ClassicFrameWords(WadKeyFrame frame, TRVersion.Game version)
    {
        bool isTr1 = version.Native() == TRVersion.Game.TR1;
        var words = new List<short>();

        foreach (var angle in frame.Angles)
            WadKeyFrameRotation.ToTrAngle(angle, words, isTr1, isTr4Or5: false);

        return ClassicFrameHeaderWords + (isTr1 ? 1 : 0) + words.Count;
    }

    private static void CheckCommands(WadMoveable moveable, int index, WadAnimation animation, TRVersion.Game version, List<WadProblem> problems)
    {
        if (EngineSpec.OfOrUnknown(version).Wads.AnimCommands.Contains(WadAnimCommandType.DisableInterpolation))
            return;

        for (int position = 0; position < animation.AnimCommands.Count; position++)
        {
            var command = animation.AnimCommands[position];

            if (command.Type <= WadAnimCommandType.FlipEffect)
                continue;

            problems.Add(new WadProblem(
                WadProblemSeverity.Warning,
                WadProblemKind.CommandNotInGame,
                moveable.Id,
                "Command " + position + " of animation " + index + " is a " + command.Type + " command, which only TombEngine has; the level compiler of " + version + " leaves it out.")
            {
                Animation = index,
                Command = position
            });
        }
    }

    private static void Add(List<WadProblem> problems, WadProblemSeverity severity, WadProblemKind kind, WadMoveable moveable, int index, string message)
        => problems.Add(new WadProblem(severity, kind, moveable.Id, message) { Animation = index });

    private static void AddStateChange(List<WadProblem> problems, WadProblemKind kind, WadMoveable moveable, int index, int row, string message)
        => problems.Add(new WadProblem(WadProblemSeverity.Error, kind, moveable.Id, message) { Animation = index, StateChange = row });
}
