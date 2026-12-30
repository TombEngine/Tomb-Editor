#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;

namespace WadTool.Operations;

/// <summary>What the Import button of the animation editor checks and tells about key frames that go into an animation.</summary>
internal static class WadAnimationImport
{
    /// <summary>Checks that an animation is not too long with the key frames of another one.</summary>
    /// <param name="animation">The animation that gets the key frames.</param>
    /// <param name="source">The animation with the key frames.</param>
    /// <param name="hasTiming">Whether the frame rate of <paramref name="source"/> is real.</param>
    /// <exception cref="ArgumentException">The animation would be too long.</exception>
    public static void RequireLength(WadAnimation animation, WadAnimation source, bool hasTiming)
        => RequireLength(source.KeyFrames.Count, KeyFrameImport.GetFrameRate(animation, source, hasTiming));

    /// <summary>Checks that an animation of some key frames is not too long.</summary>
    /// <param name="keyFrames">The number of key frames.</param>
    /// <param name="frameRate">The game frames per key frame.</param>
    /// <exception cref="ArgumentException">The animation would be too long.</exception>
    public static void RequireLength(long keyFrames, int frameRate)
    {
        long last = (keyFrames - 1) * Math.Max(frameRate, 1);

        if (last > WadAnimationEdits.MaxEndFrame)
            throw new ArgumentException("The animation would end at game frame " + last + "; the last one that an animation can have is " + WadAnimationEdits.MaxEndFrame + ".");
    }

    /// <summary>Tells in words what an import of key frames changed besides the key frames.</summary>
    /// <param name="report">What the import changed.</param>
    /// <param name="linksMoved">Whether a link of an animation led to a frame past the new end.</param>
    /// <returns>The sentences; empty when the new key frames fit the old ones.</returns>
    public static IReadOnlyList<string> Describe(KeyFrameImportReport report, bool linksMoved)
    {
        List<string> notes = [];
        var map = report.Map;

        if (map.NewLast != map.OldLast)
        {
            notes.Add("The animation has " + (map.NewLast + 1) + " game frames now instead of " + (map.OldLast + 1) + ". Its commands and state changes keep their frame numbers"
                + (map.NewLast > map.OldLast ? "; a state change that covered the whole animation still does." : "."));
        }

        if (report.MovedCommands > 0)
            notes.Add("Commands past the new end, now at the last frame: " + report.MovedCommands + ".");

        if (report.ShortenedRanges > 0)
            notes.Add("State changes past the new end, now ending at the last frame: " + report.ShortenedRanges + ".");

        if (linksMoved)
            notes.Add("Animations that led to a frame past the new end lead to the last frame now.");

        if (report.FrameRate != report.OldFrameRate)
            notes.Add("The frame rate is " + report.FrameRate + " now instead of " + report.OldFrameRate + ", as in the file.");

        if (report.KeepsOldBoxes)
            notes.Add("The collision boxes are still the ones from before, because the file has none.");

        return notes;
    }
}
