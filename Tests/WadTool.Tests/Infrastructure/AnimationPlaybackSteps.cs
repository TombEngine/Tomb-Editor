using System;
using System.Diagnostics;
using System.Reflection;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Tests.Infrastructure;

/// <summary>Drives the playback of the animation editor without its timer.</summary>
internal static class AnimationPlaybackSteps
{
    /// <summary>Advances the playback by one game frame.</summary>
    /// <param name="editor">The view model.</param>
    public static void Advance(AnimationEditorWindowViewModel editor)
        => _ = Find("OnPlayTick").Invoke(editor.Playback, null);

    /// <summary>Lets the timer tick when the next game frame should have been shown some time ago.</summary>
    /// <param name="editor">The view model.</param>
    /// <param name="late">The time.</param>
    /// <returns>The time from now to the game frame after the ones that the tick showed.</returns>
    public static TimeSpan TickLate(AnimationEditorWindowViewModel editor, TimeSpan late)
    {
        AnimationEditorPlayback playback = editor.Playback;
        FieldInfo next = playback.GetType().GetField("_playNextTick", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var clock = (Stopwatch)playback.GetType().GetField("_playClock", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(playback)!;

        next.SetValue(playback, clock.Elapsed - late);
        _ = Find("OnPlayTimerTick").Invoke(playback, null);

        return (TimeSpan)next.GetValue(playback)! - clock.Elapsed;
    }

    private static MethodInfo Find(string method)
        => typeof(AnimationEditorPlayback).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("The method has another name: " + method);
}
