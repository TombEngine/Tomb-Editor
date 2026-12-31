using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// The colors in which the views of the editor show a level, which the user chooses in the options, for marks that match the view, or for a legend. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <example>
/// Lines in the color of the triggers, which change when the user chooses other colors:
/// <code>
/// colors.Changed += now =&gt; { Show(now.Trigger); return Task.CompletedTask; };
/// Show(colors.Current.Trigger);
///
/// void Show(Vector3 color) =&gt; marks.ShowLines([.. lines.Select(line =&gt; line with { Color = color })]);
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Marks)]
public interface ILevelColors
{
    /// <summary>Raised on the UI thread after the user chose another color scheme or changed a color of it, with the colors that count now.</summary>
    event Func<LevelColors, Task> Changed;

    /// <summary>Gets the colors that count now.</summary>
    LevelColors Current { get; }
}

/// <summary>
/// The colors of the views: red, green and blue from 0 to 1. A sector has the color of what is most important on it.
/// </summary>
[Experimental(ExperimentalTypes.Marks)]
public sealed record LevelColors
{
    /// <summary>Gets the color of what is selected.</summary>
    public Vector3 Selection { get; init; }

    /// <summary>Gets the color of floors.</summary>
    public Vector3 Floor { get; init; }

    /// <summary>Gets the color of walls.</summary>
    public Vector3 Wall { get; init; }

    /// <summary>Gets the color of the walls round a room.</summary>
    public Vector3 BorderWall { get; init; }

    /// <summary>Gets the color of portals.</summary>
    public Vector3 Portal { get; init; }

    /// <summary>Gets the color of triggers and volumes.</summary>
    public Vector3 Trigger { get; init; }

    /// <summary>Gets the color of deadly sectors.</summary>
    public Vector3 Death { get; init; }

    /// <summary>Gets the color of sectors that are climbed.</summary>
    public Vector3 Climb { get; init; }

    /// <summary>Gets the color of the ceilings on which Lara swings.</summary>
    public Vector3 Monkey { get; init; }

    /// <summary>Gets the color of box sectors, which enemies avoid.</summary>
    public Vector3 Box { get; init; }

    /// <summary>Gets the color of sectors that enemies cannot walk on.</summary>
    public Vector3 NotWalkable { get; init; }

    /// <summary>Gets the color behind the rooms in the 3D view.</summary>
    public Vector3 Background3D { get; init; }

    /// <summary>Gets the color behind the rooms on the 2D map.</summary>
    public Vector3 BackgroundMap { get; init; }
}
